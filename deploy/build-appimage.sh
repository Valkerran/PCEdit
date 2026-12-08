#!/usr/bin/env bash
# Build the self-contained x86_64 AppImage for PCEdit (Avalonia desktop head).
#
# Usage:
#   deploy/build-appimage.sh [VERSION]
#
# VERSION is an optional "version[release]" string (e.g. 1.2.0[1]) passed to pupnet;
# if omitted, <VersionPrefix> from the repo-root Directory.Build.props is used (and
# failing that, AppVersionRelease from pcedit.pupnet.conf).
#
# Requirements: .NET 10 SDK, python3. The KuiperZone.PupNet global tool and appimagetool
# are downloaded by this script if missing. FUSE is not required at build time;
# APPIMAGE_EXTRACT_AND_RUN is exported for FUSE-less environments (WSL, CI).
#
# Build on the OLDEST practical glibc base (Ubuntu 22.04 / 20.04, or the CI container) so
# the bundled .NET runtime links against an old glibc and the AppImage runs on newer
# distros. Do NOT publish an artifact built on a bleeding-edge distro.
set -euo pipefail

PUPNET_VERSION="1.9.0"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
CONF="$SCRIPT_DIR/pcedit.pupnet.conf"
ARTIFACTS="$REPO_ROOT/artifacts"

export APPIMAGE_EXTRACT_AND_RUN=1
export PATH="$PATH:$HOME/.dotnet/tools:$HOME/.local/bin"

# PupNet shells out to `appimagetool-x86_64.AppImage`; fetch it if it is not on PATH.
#
# Pinned to a release and verified by SHA-256 before it is made executable: this binary runs
# with the full privileges of the release job, so "whatever the URL serves today" is not good
# enough (#39). The `continuous` tag is re-pointed at every new build. To upgrade, change both
# values together - the hash is the asset's `digest` on the GitHub release page.
APPIMAGETOOL_VERSION="1.9.1"
APPIMAGETOOL_SHA256="ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0"
if ! command -v appimagetool-x86_64.AppImage >/dev/null 2>&1; then
    echo ">> Downloading appimagetool $APPIMAGETOOL_VERSION"
    mkdir -p "$HOME/.local/bin"
    _tool="$HOME/.local/bin/appimagetool-x86_64.AppImage"
    _dl="$(mktemp)"
    trap 'rm -f "$_dl"' EXIT
    curl -fSL -o "$_dl" \
        "https://github.com/AppImage/appimagetool/releases/download/$APPIMAGETOOL_VERSION/appimagetool-x86_64.AppImage"
    # A failed or truncated download fails here too, so nothing unverified is ever installed.
    if ! echo "$APPIMAGETOOL_SHA256  $_dl" | sha256sum -c --quiet -; then
        echo "error: appimagetool $APPIMAGETOOL_VERSION did not match its pinned SHA-256; refusing to run it." >&2
        exit 1
    fi
    install -m 0755 "$_dl" "$_tool"
    rm -f "$_dl"
    trap - EXIT
fi

# PupNet targets net8.0; let it run on a machine that only ships the .NET 10 runtime.
export DOTNET_ROLL_FORWARD="${DOTNET_ROLL_FORWARD:-Major}"

# PupNet is a .NET tool; if the SDK was installed to a non-standard prefix (e.g. via
# dotnet-install.sh) its apphost needs DOTNET_ROOT to find the shared runtime.
if [ -z "${DOTNET_ROOT:-}" ] && command -v dotnet >/dev/null 2>&1; then
    _dotnet_dir="$(dirname "$(readlink -f "$(command -v dotnet)")")"
    [ -d "$_dotnet_dir/shared/Microsoft.NETCore.App" ] && export DOTNET_ROOT="$_dotnet_dir"
fi

if ! command -v pupnet >/dev/null 2>&1; then
    echo ">> Installing KuiperZone.PupNet $PUPNET_VERSION"
    dotnet tool install -g KuiperZone.PupNet --version "$PUPNET_VERSION"
fi

# One RID-agnostic restore before PupNet's publish, which passes --no-restore (see
# DotnetPublishArgs in pcedit.pupnet.conf): the committed packages.lock.json files describe that
# restore (locked when CI=true), and a RID-specific restore would not match them.
echo ">> dotnet restore"
dotnet restore "$REPO_ROOT/PCEdit.Desktop/PCEdit.Desktop.csproj"

echo ">> pupnet $(pupnet --version | head -n1)"
echo ">> Regenerating AppStream metadata from the string catalog"
python3 "$REPO_ROOT/tools/i18n/gen_metainfo.py"

VERSION_ARG=()
if [ "${1:-}" != "" ]; then
    VERSION_ARG=(--app-version "$1")
else
    _v="$(sed -n 's|.*<VersionPrefix>\([^<]*\)</VersionPrefix>.*|\1|p' "$REPO_ROOT/Directory.Build.props")"
    [ -n "$_v" ] && VERSION_ARG=(--app-version "$_v")
fi

# Only artifacts from this invocation may be copied and ICU-verified (#108).
rm -rf "$SCRIPT_DIR/OUT"
echo ">> Building AppImage (linux-x64, self-contained)"
pupnet "$CONF" \
    --kind appimage \
    --runtime linux-x64 \
    --build Release \
    --skip-yes \
    --verbose \
    "${VERSION_ARG[@]}"

mkdir -p "$ARTIFACTS"
found=0
for f in "$SCRIPT_DIR"/OUT/*.AppImage; do
    [ -e "$f" ] || continue
    cp -v "$f" "$ARTIFACTS/"
    APPIMAGE="$ARTIFACTS/$(basename "$f")"
    found=1
done

if [ "$found" -eq 0 ]; then
    echo "!! No .AppImage produced in $SCRIPT_DIR/OUT" >&2
    exit 1
fi

# The AppImage must carry its own ICU - see deploy/verify-app-local-icu.sh (issue #4).
echo ">> Verifying app-local ICU in $APPIMAGE"
_icu_check="$(mktemp -d)"
trap 'rm -rf "$_icu_check"' EXIT
( cd "$_icu_check" && "$APPIMAGE" --appimage-extract >/dev/null )
"$SCRIPT_DIR/verify-app-local-icu.sh" "$_icu_check/squashfs-root"

# Native AOT links PCEdit against the build host's glibc (issue #182). 2.34 is the floor v1.9.0
# documents (Ubuntu 22.04); a build from a newer host would silently raise it, so it must not ship.
GLIBC_FLOOR=GLIBC_2.34
_needs="$(find "$_icu_check/squashfs-root" -type f \( -name PCEdit -o -name '*.so*' \) -exec objdump -T {} + 2>/dev/null \
    | grep -o 'GLIBC_[0-9.]*' | sort -uV | tail -1)"
if [ "$(printf '%s\n' "$_needs" "$GLIBC_FLOOR" | sort -V | tail -1)" != "$GLIBC_FLOOR" ]; then
    echo "!! The AppImage needs $_needs, above the documented $GLIBC_FLOOR: build on Ubuntu 22.04." >&2
    exit 1
fi
echo ">> glibc floor: $_needs (documented: $GLIBC_FLOOR)"

echo ">> Done. Artifacts in $ARTIFACTS:"
ls -la "$ARTIFACTS"/*.AppImage
