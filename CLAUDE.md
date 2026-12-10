# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

PCEdit is a save-file editor for the game *The Planet Crafter*: open a save, view players / world
terraforming / inventories, move items between inventories, grant terra tokens, edit terraform
levels, and teleport a player.

| Project | TFM | Role |
|---|---|---|
| **PCEdit.SaveFileHandler** | `net10.0` | Dependency-free library: parse, edit, re-serialize save files. The real work. |
| **PCEdit.App.Core** | `net10.0` | Portable app layer behind the UI head: ViewModels, services, view-models-for-view, the item catalog, localization, and the platform-abstraction interfaces. No UI-framework dependency. |
| **PCEdit.Desktop** | `net10.0` | The UI head (Linux + Windows + macOS) — Avalonia. Published as a Linux AppImage. |
| **PCEdit.SaveFileHandler.Tests** | `net10.0` | xUnit — serializer / round-trip. |
| **PCEdit.App.Core.Tests** | `net10.0` | xUnit — ViewModels, services, localization-catalog parity. |
| **PCEdit.Desktop.Tests** | `net10.0` | xUnit **v3** + Avalonia headless — the real main window and dialogs, no display. |

`PCEdit.App.Core` keeps a strict UI-framework-agnostic boundary (platform concerns sit behind
interfaces) — a legacy of when a second, MAUI mobile head shared it. That head has been removed;
Avalonia is now the only UI.

**License**: GNU GPL v3-or-later (`LICENSE` at the repo root). The SPDX id `GPL-3.0-or-later` is
set once in `Directory.Build.props` (`<PackageLicenseExpression>`, `<Copyright>`) and mirrored in
`deploy/pcedit.pupnet.conf` (`AppLicenseId`) and the generated AppStream `<project_license>`
(`tools/i18n/gen_metainfo.py`). Keep those in sync. GPL headers are **not** applied per source
file — the `LICENSE` file plus the README section cover the whole repo.

## Working on a change

This is the flow for **any feature, behaviour change, or bug fix**. It does not apply to
answering a question or read-only investigation — those need no plan and no branch.

### 1. Plan first, in phases

Investigate the real code and data before proposing anything, then write a **multi-phase plan**.
Each phase must end in a working, committable state — tests green, nothing half-applied — so the
work can stop or be reviewed at any phase boundary.

The plan states: why the change is being made, what each phase does, the specific files it
touches, existing helpers it reuses, and how to verify the result end to end. Where a decision is
open, **give a recommendation** — name the option to take and why, rather than listing choices
neutrally. Flag anything genuinely blocked on information only the user has, finish everything
that is not, and say plainly what was left out.

### 2. Stress-test the plan before it is accepted

Run the `grill-me` skill (or an equivalent interrogation) on the draft plan so each branch of the
decision tree is challenged and assumptions surface while they are still cheap to change. Raise
concerns with the request as specified at this point, not after the code is written. If the user
reaffirms the request, that is the decision — build it in full.

### 3. Branch only once the plan is accepted

Take a fresh branch from an **up-to-date** `main`. Never commit directly to `main`.

```bash
git checkout main && git pull --ff-only && git checkout -b <topic-branch>
```

If `main` cannot fast-forward, stop and resolve that before branching.

### 4. Commit at the end of every phase

One commit per completed phase, not one commit for the whole plan. Before each commit: build,
run both test projects, commit any `packages.lock.json` a `PackageReference` change updated, and
regenerate any generated file the phase touched — the localization
satellites and AppStream metainfo via `tools/i18n/` (CI **fails** on drift here), the item and
logistics catalogs via `tools/item-catalog/` (no CI guard — only a hand-edited `gen_*.py`
followed by a re-run keeps the JSON honest). Commit messages say what changed and why; see
[Git commit conventions](#git-commit-conventions) for the trailer rule.

### 5. Bump the version and write the changelog entry, before opening the PR

The final phase bumps `<VersionPrefix>` in the repo-root `Directory.Build.props` (semver:
patch for a bug fix, minor for a feature or new game-version support, major for a breaking
change). Doing it inside the PR is what leaves `main` immediately releasable after the merge —
Actions → **Release** → *Run workflow* reads `<VersionPrefix>`, creates the matching `vX.Y.Z`
tag and publishes the artifacts, with no follow-up commit needed.

CI's `version-guard` job fails if `<VersionPrefix>` is malformed or *behind* the newest release
tag, and the Release workflow refuses to build if a pushed tag disagrees with it. The full
release procedure is in `RELEASING.md`.

**The same phase adds the entry to `CHANGELOG.md`** — a `## vX.Y.Z` section for the version
being bumped to, at the top of the list, in the voice of the existing entries: what changed
for someone *using* the app, not what changed in the code. A version bump carrying
user-visible change but no entry is an incomplete phase: the next release ships straight from
`main`, and no later step would catch the omission — which is exactly how v1.2.0 and v1.2.1
came to ship undocumented.

Call out anything user-visible beyond the fix itself: a size change, a new or dropped runtime
dependency, a renamed artifact, a raised minimum OS — and say which platforms are *not*
affected. `RELEASING.md` step 4 mirrors the entry into the GitHub Release body, and step 5
audits the wiki and the repository docs against the release so they do not go stale.

## Commands

```bash
# Fast inner loop — the library only, no workloads:
dotnet build PCEdit.SaveFileHandler/PCEdit.SaveFileHandler.csproj

# Tests:
dotnet test PCEdit.SaveFileHandler.Tests/PCEdit.SaveFileHandler.Tests.csproj
dotnet test PCEdit.App.Core.Tests/PCEdit.App.Core.Tests.csproj
dotnet test PCEdit.Desktop.Tests/PCEdit.Desktop.Tests.csproj    # headless UI tests

# Run the desktop app (Linux, Windows, macOS):
dotnet run --project PCEdit.Desktop/PCEdit.Desktop.csproj

# Package the desktop head (self-contained; version defaults to Directory.Build.props <VersionPrefix>):
deploy/build-appimage.sh          # Linux AppImage   (toolchain + glibc rule in deploy/README.md)
deploy/build-windows.ps1          # Windows win-x64 zip
deploy/build-macos.sh osx-arm64   # macOS .app zip   (osx-x64 | osx-arm64)
```

`dotnet build PCEdit.slnx` builds everything. `global.json` pins the SDK **exactly** (`rollForward: disable`):
the SDK version decides the `Microsoft.NET.ILLink.Tasks` / ILCompiler packages the lock files record
(Native AOT, #182), so a floating SDK broke locked restore on every new patch. Dependabot proposes SDK
bumps; run `dotnet restore PCEdit.slnx` on that PR and commit the updated lock files. The pin also decides
which runtime security fixes ship, since AOT compiles the runtime in, and the runtime is in no lock file, so
Dependabot raises no alert for it: `version-guard` runs `tools/ci/check_sdk_security.py`, which fails while a
newer .NET security release exists for the pinned channel (and so blocks a release too).

**NuGet lock files**: every project commits a `packages.lock.json`, and restore is locked
wherever `CI=true` (`Directory.Build.props`), so CI fails with `NU1004` if the graph drifts.
**Changing a `PackageReference` means running `dotnet restore` and committing the updated lock
files with it.** After changing `<VersionPrefix>`, run
`dotnet restore PCEdit.slnx --force-evaluate` and commit the updated lock files too;
`python3 tools/ci/check_lock_versions.py` checks the project-reference versions that locked
restore does not validate (issue #148). The lock files describe a restore with no RuntimeIdentifier, so never publish
with an implicit RID-specific restore: `dotnet restore` first, then `dotnet publish -r <rid>
--no-restore` (the `deploy/` scripts already do). The app-local ICU package is referenced for
every build for the same reason — see Packaging.

**Versioning**: the repo-root `Directory.Build.props` `<VersionPrefix>` is the single source of
truth for every project's version. See `RELEASING.md` for the bump→merge→tag flow and the rules
the pipelines enforce.

Both workflows set `DOTNET_CLI_TELEMETRY_OPTOUT=1` for every job: the README says building does not
phone home, so the project's own pipelines opt out of the SDK's telemetry too (#143).

CI (`.github/workflows/ci.yml`) restores in locked mode, runs the three test projects, builds
`PCEdit.Desktop`, fails if the Avalonia build-telemetry targets are imported, checks a `linux-x64`
Native AOT publish carries app-local ICU and starts (under `xvfb-run`), and fails if the localization satellites, the AppStream metadata or
the item catalog are out of sync with their generators. `test-cross-os` repeats the locked
restore and runs the same three test projects on Windows and macOS runners, then packages each with its
`deploy/` script and starts the result (the Linux-only checks stay in `build-test`), and `version-guard` fails if `<VersionPrefix>` is malformed or
behind the latest release tag, or if `global.json` pins an SDK a .NET security release has superseded. Dependabot (`.github/dependabot.yml`) proposes NuGet and Actions
updates weekly; if one misses a lock file (dependabot-core#13950), CI fails it with `NU1004` — run
`dotnet restore` on the branch and commit the lock. `release.yml` runs on a `vX.Y.Z`
tag push **or** manual dispatch from `main` (which creates the tag); it refuses to build if the tag
and `<VersionPrefix>` disagree, then builds the AppImage (`ubuntu-22.04`), the Windows zip
(`windows-latest`), and the macOS `.app` zips for `osx-x64` + `osx-arm64` (`macos-latest`, unsigned)
and attaches them plus `SHA256SUMS.txt` to a GitHub Release.

## Architecture: the save-file format

A Planet Crafter save file is a single UTF-8 text file, not JSON overall. The framing (see
`PlanetCrafterSaveFileSerializer`): a leading `\r`, then the 10 sections (index 0–9) joined by
`\r@\r`, then a trailing `\r@`. A section holds either one JSON object or a list of JSON objects
joined by `|\n`. The **Steam** build writes the file with a leading UTF-8 BOM; the **Xbox / PC
Game Pass** (WGS) build writes it without one — a spurious BOM makes the game reject the save
("file error"), so `PlanetCrafterSaveFileStore.Save` preserves whatever the file already on disk
has (BOM only for a brand-new path). `Serialize` returns everything after the BOM. Reproduce this
exactly — an unedited load→save is asserted byte-identical, so a diff after an edit shows only the edit.
`PlanetCrafterSaveFileSerializer` (`PCEdit.SaveFileHandler/PlanetCrafterSaveFileSerializer.cs`)
hard-codes the section order — keep it in sync with `PlanetCrafterSaveFile`
(`PCEdit.SaveFileHandler/Models/PlanetCrafterSaveFile.cs`):

| # | Section | Model |
|---|---------|-------|
| 0 | Unlocks | `SaveFileUnlocks` (single object) |
| 1 | Terraformation | `List<PlanetTerraformation>` (one entry per planet) |
| 2 | Players | `List<PlayerData>` |
| 3 | World objects | `List<WorldObject>` |
| 4 | Inventories | `List<Inventory>` |
| 5 | Statistics | `SaveFileStatistics` (single object) |
| 6 | Read messages | `List<ReadMessage>` |
| 7 | Story events | `List<StoryEvent>` |
| 8 | Metadata | `SaveFileMetadata` (single object) |
| 9 | Procedural instances | `List<ProceduralInstance>` |

`PCEdit.SaveFileHandler/Standard-2.json` (despite the `.json` extension) is a real sample save file
in this format — a hand-maintained reference/fixture. Do not let a load→save round-trip overwrite it.
`PCEdit.SaveFileHandler/mini-save.json` is a tiny hand-authored save in the real framing (BOM,
`\r@\r`, `|\n`) exercising the rarer object shapes (ore vein `count`, `ToxicWaterCollector`
`linkedWo`, a labelled container `text`, a logistics container, a deliberately-unknown key); `PCEdit.SaveFileHandler.Tests` links it into `TestData/`. Regenerate it with a byte-writing script, not an editor —
it has no trailing newline and must keep its exact bytes (`.gitattributes` marks it `-text`).

Four more real fixtures cover **game versions 2.102, 2.103 and 2.206**, all byte-exact and all `-text`:

| Fixture | Game | Platform | BOM | Shape |
|---|---|---|---|---|
| `Standard-2.json` | 2.103 | Steam | yes | single planet (Prime); replaced its 2.008 original in Sep 2026, so `mini-save.json` is now the only 2.008 fixture |
| `mini-save.json` | 2.008 | hand-authored | yes | the rare object shapes + an unknown key |
| `Humble-2.102.json` | 2.102 | Steam | yes | single planet (Humble) |
| `Humble-2.103.json` | 2.103 | Steam | yes | the same Humble world, re-saved by 2.103 |
| `Interplanetary-2.102.json` | 2.102 | Xbox / PC Game Pass (WGS) | **no** | Prime + Aqualis + Selenea |
| `Magnetaris-2.206.json` | 2.206 | Steam | yes | a new Magnetaris world ("Magnus"): `playerGaugeDamages`, float.MinValue purification |

`Interplanetary-2.102.json` is a raw WGS blob exactly as the game wrote it, so it is the only
fixture that proves the BOM-less Game Pass path end-to-end on real bytes
(`Save_OverARealBomLessGamePassSave_KeepsItBomLess`) — **it must never gain a BOM**. It is also
the only multi-planet fixture, so it backs the `PlanetHash`/`PlanetIndex` hash-to-planet bridge
against real data. Note it cannot join
`SaveThenLoad_OfAnUnchangedSave_IsByteIdenticalOnDisk`: that theory saves to a path that does not
exist yet, which is "Save As" and correctly emits a BOM.

**Game versions.** The save format was unchanged from 2.008 to 2.102 ("Skeo" update) apart from a
single key: `logisticsPaused` on the unlocks section. It is modelled as
`SaveFileUnlocks.LogisticsPaused` and is **`bool?`, not `bool`, on purpose** — the serializer
ignores nulls when writing, so a pre-2.102 save that never carried the key does not gain a
`"logisticsPaused":false` on save and keeps round-tripping byte-for-byte. Apply the same rule to
any future version-added field. 2.103 changed nothing: the same Humble world saved by 2.102 and by
2.103 has identical keys in every section (Steam only; no 2.103 Game Pass save has been checked).
2.104 changed nothing either: a Steam 2.104 Prime save has the same keys as `Standard-2.json`
(2.103) and round-trips byte-identical; it added one content id, `SpaceMultiplierPurification`.
**2.206** (the Magnetaris DLC update) renamed the player's `playerGaugeToxic` to
`playerGaugeDamages` in every save, whatever planet the player is on: both are `GameNumber?`
on `PlayerData`, in the game's key order, so each save keeps exactly the key it was written with
(the Overview shows whichever is present). It also marks a planet with no purification as
`-3.4028234663852887e38` (float.MinValue) instead of `-1.0`, so `PlanetTerraformViewModel`
treats any negative purification as "not applicable". Every terraformation gains
`unitMagneticStabilizationLevel` (Magnetaris's own level; float.MinValue elsewhere), modelled as
`PlanetTerraformation.UnitMagneticStabilizationLevel` (`GameNumber?`, so an older save does not
gain it) and editable on the Overview where it is 0 or more, by the same rule as purification.
New keys left to `ExtensionData`, which keeps them in place: `specificUnlocks` on every
terraformation, and `hunger` / `liPlanet` on world objects. `Magnetaris-2.206.json` ("Magnus") is
the fixture; issues #197-#202 hold the full 2.206 audit.
`tools/save-diff/diff_saves.py` produces this comparison for a new game build (see `tools/save-diff/README.md`); `tools/item-catalog/report_missing.py` then lists the
content ids the app's catalogs do not cover yet.

Layering, each with a small interface for testability/DI:

- `IJsonRecordSerializer` / `JsonRecordSerializer` — wraps `System.Text.Json` with camelCase naming and `WhenWritingNull` ignore semantics; writes text through `MinimalJsonEncoder`, escaping only what JSON requires, so player-typed text round-trips byte-for-byte (#70); deserializes/serializes a single record (section or list item) and wraps `JsonException` in `InvalidDataException` with the offending section (index and name), the record number and the JSON path or key (#115). A key that appears twice in a record is refused (`AllowDuplicateProperties = false`, and `WorldObjectConverter` checks for itself because it parses the record directly) (#126). A `null` in any key a model names is refused, optional keys included; an unknown key holding `null` is preserved (#125). Also holds `GameNumberConverter`: the game's float fields are `GameNumber` (a double plus the exact text it was read with), so an unedited number is written back character for character and an edited one is written shortest round-trip with `.0` (`N.0`, never `N`); never go back to `decimal` (#85). Every leaf model has a `[JsonExtensionData] ExtensionData` dictionary, so a JSON key no model names is **preserved** across a round-trip, not silently dropped. `WorldObject` goes further: the game's world-object key order is not stable (proven — the same pair of keys appears in both orders across records), so `WorldObjectConverter` records each record's key order on read and replays it on write, keeping unknown keys in place too. Tests: `RoundTrip_RealSampleSaveFile_ReserializesCharacterForCharacter` (whole-file, string-exact) and `PlanetCrafterSaveFileStoreTests.SaveThenLoad_...IsByteIdenticalOnDisk` (with BOM); `WorldObjectConverterTests` / `GameNumberFormatTests` for the pieces; `GameFormatKeyMappingTests` pins the abbreviated-key spellings a symmetric model round-trip can't catch.
- `IPlanetCrafterSaveFileSerializer` / `PlanetCrafterSaveFileSerializer` — splits/joins the 10 sections (framing above), delegating record-level (de)serialization to `IJsonRecordSerializer`. `Deserialize` is lenient about whitespace/line-endings; `Serialize` reproduces the game framing exactly. The section split matches an `@` **only when the framing line breaks bracket it** — an `@` inside a JSON string is player-typed free text (a container/sign label, a player name) and must not split the file; splitting on the bare character truncated those saves, and in one placement dropped data with no error at all (#38). Do not simplify it back to `Split('@')`. Records inside a list section split the same way, on a `|` **followed by a line break** (`RecordSplitter`, #71), so a `|` typed into a label stays in its JSON string; do not simplify it to `Split('|')`.
- `IPlanetCrafterSaveFileStore` / `PlanetCrafterSaveFileStore` — file I/O (`Load`/`Save` by path). `Load` strips a UTF-8 BOM and decodes strictly: a file that is not valid UTF-8 is refused (#77); `Save` re-checks the target file's first bytes and writes UTF-8 with a BOM only if the existing file had one (or the path is new) — matching Steam-with-BOM and Game-Pass-without. A save the store loaded and that has since been removed is written back with the framing it was loaded with, not the new-path default: the changed-on-disk prompt can lead there, and a Game Pass save must not gain a BOM. It writes through `AtomicFile.WriteAllBytes` (public, shared with the settings store): a sibling `<name>.<guid>.pcedit-tmp` file, flushed to disk, then swapped in with an atomic `File.Move(overwrite: true)`, so an interrupted write can never leave a truncated save (#36); the BOM probe therefore has to read the **original** path, before the swap, not the temp file. The temp name is unique per write, so two writers cannot delete each other's staging file (#88), and same-target temp files older than a day are cleared as abandoned. `AtomicFile` resolves the path with `RealPath.Of` first, so a save that is a symlink is written where it really lives and stays a link; it refuses an existing read-only file with `UnauthorizedAccessException` and keeps the old file's Unix mode, best-effort (#87). `RealPath` follows links one hop at a time from the folder each really sits in - never `ResolveLinkTarget(returnFinalTarget: true)`, which takes a relative `..` hop from the spelled path and lands in the wrong folder. `Fingerprint(path)` is the real file's size and last-write time (null when missing), for noticing that something else rewrote the save (#116). `SaveCopy(source, target, save)` writes to a new file through the same atomic write but takes its framing from the **source** - a repaired copy of a BOM-less Game Pass save must stay BOM-less - and refuses a target that is the source itself (compared as `RealPath.Of` paths, so a symlinked directory such as Steam's `~/.steam/steam` does not get past it (#78), case-insensitively on Windows/macOS; Windows 8.3 short names and Linux case-folding directories are not canonicalized).

Model conventions worth knowing before adding/editing a model in `PCEdit.SaveFileHandler/Models/`:
- Fields that are always present in the save file are `required` properties; fields the game may omit are nullable (`GameNumber?`, `string?`, etc.) — get this right or `Save`/round-trip will crash or lose data. The serializer runs with `RespectNullableAnnotations = true`, so a `null` in a non-nullable key is rejected rather than loaded and dropped on save (#76), and every record id (`Inventory.Id`, `PlayerData.Id`, `WorldObject.Id`) is `required`, so a record without one is rejected instead of being written back as `0` (#86). A value key the game always writes carries `[JsonRequired]`, so a record without it is refused instead of gaining an invented `0` on save (#127); use `[JsonRequired]`, not C# `required`, so initializers in tests and app code are not forced to set it. If a real save from some game version turns out to lack such a key, make that one key nullable instead, exactly as `logisticsPaused` was.
- Most JSON property names differ from the C# names only in that the JSON uses camelCase — `System.Text.Json`'s `CamelCase` naming policy handles that automatically. Only use an explicit `[JsonPropertyName]` when the JSON key is actually abbreviated/irregular (e.g. `pos`/`rot`/`liId`/`pnls`/`count`/`linkedWo` on `WorldObject`, `woIds`/`demandGrps`/`supplyGrps` on `Inventory`). When you add a model property, verify the real key against `Standard-2.json` / `mini-save.json` — a wrong `[JsonPropertyName]` no longer loses data (the `ExtensionData` catch-all preserves the bytes) but it does mean the property never populates. **`WorldObject` is serialized by `WorldObjectConverter`, not attribute-driven** — a new key needs a `case` in both its `Read` switch and `WriteKey`, plus an entry in `HasValue` and `DefaultOrder` (or just leave it to `ExtensionData`, which the converter still positions correctly).

**A critical consequence for editing code**: every model in `PCEdit.SaveFileHandler.Models`
(including the root `PlanetCrafterSaveFile`) is a `sealed record` with `{ get; init; }` properties —
use a `with` expression to change one field, never hand-copy every property (that is how
`demandGrps`/`supplyGrps` came to be dropped on every save). `PlanetCrafterSaveFile.Unlocks`/
`.Metadata`/`.Statistics` are singular `required init`-only root properties, so changing one is
`save with { Unlocks = … }` — see `SaveFileWorkspace.MutateUnlocks`.
`Terraformations`/`Players`/`WorldObjects`/`Inventories`/etc. are `List<T>` — the list *instance*
stays mutable after construction even though the property is `init`-only, so editing one
planet/player/inventory just replaces that element in the existing list
(`SaveFileWorkspace.ReplaceTerraformation`/`ReplacePlayer`/`ReplaceInventory`, matched by
`PlanetId`/`Id`/`Id` respectively) — no root rebuild needed there.
- **JSON metadata is source-generated** (Native AOT has no reflection serializer, #182): `SaveFileJsonContext` lists every record type, so a new save model needs a `[JsonSerializable]` line there. Generated code fills `init` properties through the constructor, which has two consequences: `ExtensionData` is `{ get; set; }` (an `init` one cannot bind), and an `init` property's declared default is lost when its key is missing (the item catalog's private DTOs are settable for that reason). The #125 null rule is a scan of the record's top-level keys before deserializing, not a setter wrapper, because those properties have no setter to wrap. The three test projects run with `JsonSerializerIsReflectionEnabledByDefault=false`, and both libraries are `IsAotCompatible` with the trim/AOT analyzer warnings as errors.
- Record value-equality now includes the `ExtensionData` dictionary, which compares by reference —
  so two models parsed from identical bytes are not `==`. Nothing in the codebase compares models;
  don't start.

## Architecture: PCEdit.App.Core (shared app layer)

Everything that is not a specific UI framework lives here. The UI head is thin: a set of views plus
implementations of a handful of interfaces.

**Mutation is centralized in `Services/ISaveFileWorkspace` (`SaveFileWorkspace`)** — the DI singleton
holding the loaded `PlanetCrafterSaveFile`, its path, `IsDirty`, and `SaveStatus`. ViewModels never
build a modified model themselves; they call `MutateUnlocks` / `ReplaceTerraformation` /
`ReplacePlayer` / `ReplaceInventory` / `GrantTerraTokens`, which apply the
root-rebuild-vs-list-replace pattern above and flip `IsDirty`. `Save` first copies the file aside via `ISaveBackupService`, once per load rather than once per save — by the second save the file on disk is already PCEdit's own output, and the pristine copy is the only one that cannot be reconstructed. A failed backup is traced and the save proceeds, with the status `Save_OkNoBackup` in place of `Save_Ok`, as an error, so the player knows the safety copy is missing: refusing the user's edit because a safety copy failed inverts the priority. Note the backups deliberately sit under `LocalApplicationData`, **not** the `ApplicationData` holding `settings.json` — on Windows that is the roaming profile, and megabytes of save copies should not sync between machines. `SaveCopy(path)` writes the loaded save to a new file and switches `FilePath` to it, so later saves go to the copy and the file it came from is never written (the repair, below, depends on this); it marks the backup as taken, since the copy is PCEdit's own output. `RemoveWorldObjects(ids)` deletes world-object records - callers take the items out of every inventory first. `Close()` unloads the save and discards unsaved edits. The workspace records the store's `Fingerprint` at load and after each of its own writes: `HasChangedOnDisk` is true when something else rewrote or removed the file since, and `Save` refuses while it is. `Save` is a plain method, not a command: the shell's `MainWindowViewModel.SaveCommand` asks Overwrite / Cancel first, then calls `AcceptDiskChange()`, which also re-arms the once-per-load backup so the game's newer file is copied aside before it is overwritten (#116). A save refused for permissions (`UnauthorizedAccessException`, which is what a read-only file gives) gets its own status, `Save_FailedNoPermission`.

**Reporting errors to the user.** A new error picks its surface from this table; a dialog and a
status line never report the same failure.

| Situation | Surface |
|---|---|
| The user's own input was refused and can be corrected in place | Status line on the page (`StatusKind` + `StatusMessage` on the view model) |
| The outcome of Save, good or bad | Header status, coloured by `ISaveFileWorkspace.SaveStatusKind` |
| Something failed that the user did not directly ask for, or that changed what is open | Error dialog (`IDialogService.ShowErrorAsync`) |
| A page could not be shown | Banner under the header (`MainWindowViewModel.PageError`) |

Every status is announced through `IScreenReaderAnnouncer.Announce(localizer, kind, message)`
(`Services/ScreenReaderAnnouncerExtensions`), the only place the "Error: " prefix is added: an
error must not depend on colour alone. `SaveStatusKind` is `Success` for "Saved." and `Error` for a
save that failed, was refused, or went ahead without its backup; the header binds it to the
`status` / `success` / `error` style classes, so never give that `TextBlock` a local `Foreground`.
The banner needs no key: a page whose `Load()` failed is not marked loaded, so a language change
retries it and reports again in the new language.
The announcer speaks through a live region in the main window, which a screen reader may not read
while a modal has the focus: a status line inside a modal that is the only report of an error (the
Move dialog's) is a live region itself (`AutomationProperties.LiveSetting`), and its view model
clears the message before each attempt so a repeated failure is still a change.

**Page ViewModels re-read workspace state in a `Load()` method** (`ViewModels/ILoadable`) rather than
caching it, so switching pages always reflects the latest in-memory edits. Page ViewModels are
`Singleton` and the shell calls `Load()` only when a workspace-revision counter changed since that
page last loaded (see `PCEdit.Desktop/ViewModels/MainWindowViewModel`). A page that holds typed input also implements `ViewModels/IRelocalizable`: on a language
change the shell calls `Relocalize()` instead of `Load()`, so the page refreshes its translated text
and keeps what the user entered (#94). Overview, Teleport and Terra Tokens do; the other pages are
simply reloaded.

**`Services/IInventoryEditor` (`InventoryEditor`)** holds inventory-item domain logic: an item is "in"
an inventory when its `WorldObject.Id` appears in that `Inventory.WorldObjectIds` comma-string
(`Services/WorldObjectIdsCodec`, which **skips entries it cannot read and carries them through a rewrite untouched** — a save can hold a non-int in that list, and dropping it on a move would be data loss, #37); `TryMoveItems` (with `TryMoveItem` as its one-item case) moves items from one inventory into another, all or none: it fails without changing anything unless they are all in one source and the destination has room for every one against its stored `Inventory.Size`, so PCEdit never makes an inventory over-full; moving *out of* an over-full one is always allowed. A corrupt save can list an item in two inventories: the source is looked up among inventories other than the destination first, ids the destination already lists are not appended again, and only the items actually arriving need room (#91). **`Services/InventoryContents.HeldIds` is the one rule for what an inventory holds** — ids naming an existing world object, each once — and the card (`Items`, so `TotalItemCount` / `Fill`), the Move dialog's count, the move's room check, `OverflowRepair` and `FreeStorage` all go through it; do not count `WorldObjectIdsCodec.Parse(...)` directly (#90). `BuildInventoryGroups` is O(n) — it
pre-indexes world objects and container→inventory links (a real save has ~500 inventories /
~5000 world objects) and tags each `InventoryGroup` with an `InventoryKind` for the page's type
filter, a `PlanetId` (via `IPlanetIndex`) for its world filter, and a `ContainerOrigin`. A machine's second (output) inventory is linked through `siIds`, not `liId`; `BuildContainerLookup` indexes both, `liId` winning. `Services/PositionCodec` handles the `"x,y,z"` string shared by `PlayerData.PlayerPosition` / `WorldObject.Position`; use `TryParse` for anything read out of a save — `Parse` throws and is only for a position already known to be well-formed. `Services/NumberInput` is the one place typed numbers are parsed (Teleport X/Y/Z, terraform levels, the terra-token amount): invariant culture, `NumberStyles.Float`, so a comma is refused, not read as a thousands separator (#72). Do not parse user input with `NumberStyles.Number` or the current culture.

**Over-full containers (issue #64).** An inventory-stacking mod keeps a container's `size` but lists every stacked item, leaving `count(woIds) > size`. The pieces:
- `InventoryGroup.Fill` (`Models/InventoryFill`): over-full (more items than slots) or near the load limit (over 7,200 items, 90% of the game's 8,000-per-inventory load cap). It drives the capacity badge, the "Needs attention" filter and the Overview banner, which all count the same cards.
- Stack rows: `InventoryGroup.Stacks` groups items sharing `Services/ItemStackKey` - the item minus its id and where it lay (`pos`/`rot`/`planet`), so genetic traits and crops at different growth stay apart. Whether a card groups is the "Identical items" setting (`Models/StackingMode`, stored by `IInventoryDisplayStore`): Automatic groups only a save with containers needing attention; any card over `InventoryGroup.MaxItemsListedOneByOne` (500) groups regardless, even for an id search - a row per item on a 7,738-item chest froze the page for 6 s.
- `Services/ContainerOrigins` classifies a placed object: **Map** (id 100,000,000-199,999,999 - the developers' objects, the same ids in every save), **Wreck** (wreck-only types, or listed in a procedural instance's `woIdsGenerated`), **Built** (a runtime id whose type never also spawns in wrecks), else **Unknown** - countertops, fridges and the vault also turn up as wreck furniture and section 9 is incomplete on some saves, so they are not guessed.
- The repair: `Services/OverflowRepair` trims every inventory to N x its size (never past 7,200), removing the last items and their world-object records but never an item that owns an inventory or an entry it cannot read. Ticked item types first move into free slots via `Services/FreeStorage` - Built `Container1/2/3` only, not logistics, same planet as the source, a crate already holding the type before the emptiest. `RepairViewModel` previews it, then applies it and writes the result with `SaveCopy`: the opened save is never written, and a failed apply or copy reopens the original, which is why the repair waits for other unsaved edits to be saved first. If the original cannot be reopened either, the save is closed (`ISaveFileWorkspace.Close`) and the shell returns to Open File, so the repaired data is never left loaded against the original's path (#73).

**`Services/IPlanetIndex` (`PlanetIndex`)** resolves the worlds in a save: `KnownPlanetIds()` is the
ordered union of every `PlanetId` (metadata + terraformations + players), and `ResolvePlanetId(int?)`
maps a `WorldObject.Planet` hash back to one of them through `PlanetHash.Of`. It backs the
Inventories "World" filter, the Move dialog's World filter and the Teleport landmark-by-world filter;
the `TeleportViewModel` planet dropdown also sources its list here. Both World filters build their
entries with `WorldFilterOption.ListFor` ("All worlds", each planet in name order, then "Unknown
world" when anything has none).

**The Move dialog (`SelectInventoryViewModel`)** filters `GetDestinationOptions` the way the
Inventories page filters its cards (#208): the page's `InventoryFilter` chips minus *Needs
attention* (full destinations are never offered), and a World filter that opens on
`IInventoryEditor.GetSourcePlanetId` — the planet of the inventory the item comes from — or on
*All worlds* when that is null or the save has one world. Each `InventoryOptionView` carries its
`PlanetId` and `Origin`; the view model sets `RequiredRoom`, `ShowPlanet` (true under *All worlds*
on a multi-world save) and the localized `AccessibleName` on each row it shows.
`IsFilteredEmpty` ("no destination matches") and `HasNoDestinations` ("none has room") are never
both true. A fresh view model is made for each opening (transient), so filters always start reset.

`OverviewViewModel.Players` exposes `PlayerOverviewRow` records (location / progress are
pre-formatted single sentences via `ILocalizer.Format` — no fragment concatenation in XAML).
`OverviewViewModel.Terraforms` holds one `PlanetTerraformViewModel` per `save.Terraformations` entry,
rendered as an accordion (header = planet id + a chevron rotated by `ChevronRotation`).
`PlanetTerraformViewModel` treats `UnitPurificationLevel == -1` as "not applicable to this planet"
(`HasPurification`) — hides that row and preserves the `-1` on apply. A typed level must be 0 or
more; a negative one is accepted only when it is what the save already holds, so such a save does
not lock the planet's other levels (#72).

Every `ILoadable` page VM (Overview / Inventories / TerraTokens / Teleport) takes `INavigationService`
and exposes an `OpenFileCommand` for its "no file loaded" empty state; `TeleportViewModel` also has
`UseCurrentPositionCommand` (re-reads the selected player's position into X/Y/Z).

Note: `WorldObject.Planet` (an int hash-hint) and the string `PlanetId` used everywhere else
(`PlayerData` / `PlanetTerraformation` / `SaveFileMetadata`) are **the same identity in two
encodings** — `WorldObject.Planet == PlanetHash.Of(planetId)`, the game's Unity
`GetStableHashCode` (`PCEdit.SaveFileHandler/PlanetHash.cs`). `Services/IPlanetIndex` (`PlanetIndex`)
uses that bridge to resolve a `WorldObject.Planet` back to a known planet id: it powers
`InventoryGroup.PlanetId` (the Inventories page "World" filter, shown only on multi-world saves) and
the Teleport page's per-world landmark filter. Not every `WorldObject` carries `planet` — placed
top-level objects (pods, teleporters, containers) do; items inside inventories and child objects
usually don't, so an inventory's world is derived from its owner (player `PlanetId` or owning
container's `Planet`) and is `null` for orphan inventories.

### Platform-abstraction interfaces (`PCEdit.App.Core/Services/` + `Localization/`)

| Interface | Avalonia impl |
|---|---|
| `IFilePickerService` | `AvaloniaFilePickerService` (`IStorageProvider`: open, and the save-as for a repaired copy, owned by the active window so it opens over the repair dialog). Returns a `FilePick`, not a path: a pick with no local path (a portal or remote location) is `FilePick.NotLocal`, which Open File reports on its status line and Repair in its error dialog, rather than looking like Cancel (#107). Picked storage items are disposed |
| `INavigationService` | `AvaloniaNavigationService` (drives `MainWindowViewModel` + a modal `Window`) |
| `IDialogService` | `AvaloniaDialogService` (`MessageDialog` window) |
| `IScreenReaderAnnouncer` | `AvaloniaScreenReaderAnnouncer` (hidden live-region `TextBlock`; a live region speaks only on a change, so a repeated message is cleared and set again on the next tick, and a newer message overtakes a pending repeat, #103) |
| `IAppVersionInfo` | `AvaloniaAppVersionInfo` |
| `ILanguageStore`, `IDisclaimerGate`, `IInventoryDisplayStore` | `JsonSettingsStore` in `PCEdit.App.Core/Services` (`~/.config/PCEdit/settings.json`; an unreadable stored value falls back to the default; re-reads the file before each change and writes through `AtomicFile`, #100; a failed write raises `WriteFailed`, which `MainWindowViewModel` shows in an error dialog, one at a time, since the setting still applies for the session and nothing else would give the failure away) |
| `ISaveBackupService` | `FileSaveBackupService` in `PCEdit.App.Core/Services` (`<LocalApplicationData>/PCEdit/backups`; names are `name.<hash8 of the save's full path>.<yyyyMMdd-HHmmss-fff>.bak`, five kept per save; backups in the older hash-less format are never pruned, #101) |

The settings store and the backup service are plain file I/O, so they live in Core where they are
tested; the head only says where their files go (`PCEdit.Desktop/Platform/AppPaths`: settings,
backups, log).

The head wires these in its composition root (`PCEdit.Desktop/App.axaml.cs`), registering the Core
services as singletons and page ViewModels per the pattern above. The interfaces stay UI-agnostic so
`PCEdit.App.Core` never takes an Avalonia dependency.

`Presentation/VitalStatus` classifies a vital gauge value. Colour never comes from a converter that
resolves a brush - that keeps the old theme's colour after a live light/dark switch. Instead thin
converters (`VitalLevelIsConverter`, `StatusKindIsConverter`, `EnumIsConverter` for radio groups)
set style classes, and `Styles/Controls.axaml` colours them with `DynamicResource`
(`TextBlock.vitalLow` / `.vitalCritical`, `TextBlock.status` / `.status.success` / `.status.error`).
When two matching styles set the same property the later one wins, so order them general first.

## Architecture: the Avalonia head (`PCEdit.Desktop`)

`Program.cs` → `App.axaml(.cs)` builds an `IServiceProvider`, applies the stored culture, then shows
`MainWindow`. Before anything else it starts the log (`Platform/LogFile`: `Trace` output to
`<LocalApplicationData>/PCEdit/pcedit.log`, rolled to `.old` past 1 MB, through Core's `QuietTraceListener`, which never throws into its
caller - diagnostics are written from catch blocks, and a log on a full disk must not replace
"Save failed" with an exception - and stops at the same limit within a session; a release build
has no other trace listener) and hooks unhandled exceptions: on the UI thread they go to Core's
`UnexpectedErrorReporter` (logged, one error dialog at a time, `Handled = true` so the app and the
open save survive); `AppDomain` and unobserved-task errors are only logged (#74). `ViewLocator` maps `PCEdit.App.Core.ViewModels.XxxViewModel`
→ `PCEdit.Desktop.Views.XxxView` and **caches the view per (singleton) ViewModel instance** so
re-navigation doesn't rebuild the visual tree.

`MainWindow.axaml` is a `SplitView`: nav pane (`ListBox Classes="nav"` bound to
`MainWindowViewModel.SelectedNavItem`, `TwoWay`; the selected row shows the `TerraformSpectrum`
gradient on its leading edge over a faint tint), a 15-locale language `ComboBox`, and a footer with
the loaded-file path. `SplitView.Content` is a `Grid`: row 0 a **header bar** (current page title +
the primary **Save** button + save/dirty state; its shortcut is a window `KeyBinding` added in
`MainWindow.axaml.cs` from `PlatformSettings.HotkeyConfiguration.CommandModifiers` - Cmd+S on macOS,
Ctrl+S elsewhere; Avalonia does not map Ctrl to Cmd, #106), row 1 an **error banner**
shown only when `MainWindowViewModel.PageError` is set (a page's `Load()` threw — the shell catches
it so a malformed save cannot take the app down with the file still open, #37), row 2 a
`ContentControl` bound to `CurrentPage`. `MainWindow.axaml.cs` handles `Closing`: if `Workspace.IsDirty` it cancels
the close and shows the `Quit_Discard*` confirm dialog - one at a time: a close request while it is open is
cancelled and ignored (#102). On first open the disclaimer dialog shows if
`!IDisclaimerGate.HasAcknowledged`, and is acknowledged only when its button is clicked
(`IDialogService.ShowDisclaimerAsync` returns whether it was); closed any other way it shows again next
launch (#99). The other page views are pre-built at `Background` priority so
first navigation isn't a stall.

Palette / theme: `App.axaml` defines colour tokens (`SurfacePage`, `SurfaceCard`, `BrandFill`,
`Status*Text`, …) in `ResourceDictionary.ThemeDictionaries` (`Light` + `Dark`) — a Planet-Crafter
terraforming palette (rust world → blue sky → green biosphere; brand accent is a muted biosphere
green). `RequestedThemeVariant="Default"` so the desktop head follows the OS theme. The token **keys**
are referenced by name from the styles and views, always as `DynamicResource` — keep them stable.
`Styles/Controls.axaml` holds the type scale (`h1` hero / `pageHeading` / `h2` section / `caption` /
`micro`) and `Border.headingRule` (the green bar left of every section heading). Inter is the
app-wide font (`Program.cs` `WithInterFont()`).

**UI tests (`PCEdit.Desktop.Tests`).** Each test builds a `UiHarness`: fresh services from
`App.BuildServices` (its `configure` callback registers last, so it replaces a default with a
fake), a private data root through `AppPaths.RootOverride` so nothing reads or writes the real
settings, backups or log, and a `Localizer` of its own. Text a view model provides follows that
localizer; text bound in XAML with `{m:Loc}` stays on the process-wide `Loc.Instance`, so assert
language changes on view-model text. Dialogs are real `MessageDialog` windows, found through
`Window.OwnedWindows`. A dialog opens over the innermost open window (`MainWindowAccessor.ActiveWindow()`),
so one raised while another dialog is up belongs to that dialog, not the main window: `ui.Dialogs` lists only
the main window's own, so count nested ones when that matters (`ShellSmokeTests.AllDialogs`). `Pump()` runs the UI thread's queue. The app's keep-running handler marks
an exception on the UI thread as handled, which would let a broken test pass, so the harness
records them and fails the test on dispose unless it set `ExpectUnexpectedError`. The headless
runner makes a new `App` for every test, which is why `LogFile.Start` is once-per-process and why
the assembly disables test parallelization: the harness redirects process-wide state, and a plain
`[Fact]` would otherwise run beside it. Controls the
tests look up carry an `x:Name` (`PageTitle`, `SaveStatusText`, `SaveButton`, `PageErrorText`,
and `WorldFilter` on the Inventories page, found through the visual tree since it sits in the page's own name scope):
keep those names. The project is on xUnit v3 because the headless package is built on it and
cannot be mixed with xUnit 2; the other two test projects stay on 2. It references
**`xunit.v3.mtp-off`, not `xunit.v3`**: the plain package pulls in Microsoft.Testing.Platform and
its telemetry extension, which the README promises is not there. Nothing uses that platform (the
tests run through `xunit.runner.visualstudio`), so it is out of the graph entirely, and CI fails
if any lock file names `Microsoft.Testing.Extensions.Telemetry` (#143). It carries the same
`Avalonia.BuildServices` exclusion as the app, and CI's telemetry guard checks both.

XAML notes:
- Avalonia 12 uses `xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"` (**not** `2009`).
- Compiled bindings are **on** (`AvaloniaUseCompiledBindingsByDefault=true`, #182): every view and
  `DataTemplate` declares `x:DataType`, and a binding that leaves its data context casts its way
  back (`$parent[UserControl].((vm:InventoriesViewModel)DataContext).MoveStackCommand`). A wrong
  path fails the build. `{m:LocFormat}` takes its arguments as bindings, not paths:
  `{m:LocFormat Key=Shell_File, Arg={Binding FilePath}}` (`Arg2` for a second one).
- `ViewLocator` maps each view model to its view in an explicit `switch`, not by reflection: a new
  page needs a line there (`LocalizedBindingTests` fails until it has one).
- `<AssemblyName>PCEdit</AssemblyName>`, so asset URIs are `avares://PCEdit/...` and the published
  executable is `PCEdit` (which is what the AppImage packaging expects).
- The Inventories list virtualizes (a `ListBox`, **not** wrapped in a `ScrollViewer`) — a wrapping
  scroll viewer gives it infinite height and defeats virtualization. The page has a search box +
  type-filter radio group above it (All / Players / Equipment / Containers / Built by you / Needs
  attention), then the "Identical items" chips; the VM (`InventoriesViewModel`) filters a prebuilt
  `_allGroups` into `Groups` in memory (`InventoryGroup.NarrowTo` / `.Kind`). A card's rows are
  `Stacks`, not items; its capacity badge takes the `overFull` / `nearLoadLimit` classes, and an
  origin tag ("Built by you" / "Map" / "Wreck") sits beside the inventory id. The glyphs for both
  live in `App.axaml` (`OverFullGlyph`, `NearLoadLimitGlyph`, `BuiltGlyph`); the `Border.originTag`
  styles live in `Styles/Controls.axaml`, shared with the Move dialog's rows.
- The Move dialog's destination list is an `ItemsControl` with a `VirtualizingStackPanel`, inside
  the dialog's `ScrollViewer` (the panel virtualizes against its effective viewport, so the outer
  scroll viewer is fine here). *All worlds* lists 800+ rows on a real multi-world save, and building
  every row froze the dialog for over 2 s. Tab cannot reach a row that is not built, so the view's
  code-behind handles Tab / Shift+Tab inside the list itself: it scrolls the next row that has room
  into view by index, then focuses it. Do not rely on `CacheLength` instead: the panel rebuilds
  only when the viewport leaves the area it last built, and scrolling to the focused row never does.
  `MoveDialogFilterTests` pins both. Its chips sit in a `WrapPanel` so longer languages wrap at
  the 560 px window width.
- `TextBox` placeholder is `PlaceholderText` (not the obsolete `Watermark`).

## Localization

`PCEdit.App.Core/Resources/Strings.resx` is the **source of truth** for keys, order, and canonical
**en-US** text. The 14 satellite `Strings.<culture>.resx` are **generated** — never hand-edit them.
`ILocalizer` (`Localization/Localizer.cs`) exposes `this[key]` + `Format(key, args)` and raises
`CultureChanged` on `SetCulture`. `Loc.Instance` is the DI singleton, also the source for the Avalonia
XAML markup extensions `{m:Loc}` / `{m:LocFormat}`. They bind `ILocalizer.Current` with a converter
(built in code with `CompiledBinding.Create`; **not** the string indexer, whose `[key]` path is not
re-read on an `Item[]` notification), so text re-reads live on a language change. Status strings held in ViewModels
are stored as a *key* + args and re-formatted on `CultureChanged`.

To add or change a UI string:

1. Add/change the key in `Strings.resx`.
2. Add/change the same key in **every** `tools/i18n/<culture>.json` (14 files).
3. `python tools/i18n/gen_satellites.py` — regenerates the satellite `.resx`.
4. `python tools/i18n/gen_metainfo.py` — if the key feeds the store listing
   (`Shell_Title`, `About_Tagline`, `OpenFile_Intro`, `Disclaimer_Body`).
5. `dotnet test PCEdit.App.Core.Tests` — `LocalizationCatalogTests` enforce key parity, non-empty
   values, matching `{0}` placeholders, and that every `LocKeys` constant exists. CI also fails if
   the generated files are not committed in sync.

Keys referenced from C# are constants in `Localization/LocKeys.cs`. See
`PCEdit.App.Core/Resources/TRANSLATIONS.md` for the review-status table.

The disclaimer ("use at your own risk / back up your saves") has one source — `DISCLAIMER.md` at the
repo root — mirrored by `Disclaimer_Body` in the catalog and the AppStream `<description>`.

## Packaging

`deploy/` holds one build script per platform, all defaulting the version to
`Directory.Build.props` `<VersionPrefix>`. Every build is **Native AOT** (`PublishAot` in
`PCEdit.Desktop.csproj`, #182): one native executable plus Avalonia's native libraries, no .NET
runtime or IL assemblies. It needs the platform's C toolchain at publish time (Linux: `clang` +
`zlib1g-dev`; Windows: the MSVC C++ build tools; macOS: Xcode command-line tools) and cannot
cross-compile between OSes. `PublishTrimmed=false` is refused under AOT, so no script passes it.
CI publishes and starts the real app on all three OSes (`tools/ci/smoke_start.py`: still running
after 10 s) - a missing AOT metadata path shows only at run time.

- `build-appimage.sh` — Linux x86_64 AppImage via PupNet Deploy. `deploy/README.md` has the
  **glibc / oldest-practical-base** rule, the CJK-font (OS-fallback) note, and the WSL distro-matrix
  portability procedure. `deploy/*.metainfo.xml` is generated by `tools/i18n/gen_metainfo.py`.
- `build-windows.ps1` — `win-x64` `dotnet publish` zipped with `Compress-Archive`. Unsigned.
- `build-macos.sh <rid>` — assembles an unsigned `PCEdit.app` (generated `Info.plist`; `.icns` from
  `deploy/icon/` via `sips`+`iconutil` on macOS only) and zips it with `ditto`.
- `verify-app-local-icu.sh <dir>` — asserts a Linux build carries its own ICU.

**libicu is bundled on Linux, and only on Linux.** A self-contained publish does *not*
include it — .NET `dlopen()`s the system copy and FailFasts at startup on a distro that has
none (openSUSE Tumbleweed), which made the AppImage unlaunchable there. So
`PCEdit.Desktop.csproj` references `Microsoft.ICU.ICU4C.Runtime.linux-x64` and sets
`System.Globalization.AppLocalIcu` for the `linux-x64` RID only; **the package version
(`<AppLocalIcuVersion>`) and the switch value must stay identical** — the switch *is* the
`libicu*.so.<version>` filename suffix. Neither is visible to `ldd` (it is a `dlopen`), so
`verify-app-local-icu.sh` guards both from `build-appimage.sh` and from CI. The *package* is
referenced **unconditionally** (the per-RID package, not the `Microsoft.ICU.ICU4C.Runtime`
meta-package): restore must not depend on the RID, or the single locked restore that every
`--no-restore` publish relies on would leave the Linux build without ICU. Its assets live under
`runtimes/linux-x64/native`, so Windows and macOS publishes carry none of it; only the *switch* is
RID-conditional. Do not widen the switch to other Linux RIDs without a package that carries ICU
for them. Under AOT the switch is compiled into the executable and ICU is loaded by bare file name
before `Main`, so the executable also carries a `$ORIGIN` runpath (`LinkerArg` in the csproj);
`verify-app-local-icu.sh` checks both.

Release automation and the versioning rules live in `RELEASING.md`.

## Git commit conventions
- **Never add `Co-Authored-By: Claude ...` (or any AI assistant) trailer to commit messages.**
