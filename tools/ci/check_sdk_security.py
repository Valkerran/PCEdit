#!/usr/bin/env python3
"""Fail when global.json pins a .NET SDK that a later security release has superseded.

Native AOT compiles the runtime into the executable, so the SDK pin decides which runtime
fixes PCEdit ships. The runtime pack is not in any lock file, so Dependabot never raises an
alert for it; this reads Microsoft's release metadata instead.
"""
import json
from pathlib import Path
import sys
import urllib.request

ROOT = Path(__file__).resolve().parents[2]
METADATA = 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/{channel}/releases.json'


def check(sdk: str, releases: list[dict]) -> list[str]:
    """`releases` is releases.json's list, newest first. Returns one error per missed security release."""
    pinned = next((i for i, r in enumerate(releases)
                   if any(s.get('version') == sdk for s in r.get('sdks', []))), None)
    if pinned is None:
        return [f'SDK {sdk} is not in the release metadata for its channel']
    band = sdk[:sdk.rindex('.') + 2]  # 10.0.405 -> "10.0.4": the feature band to stay in
    errors = []
    for release in releases[:pinned]:
        if not release.get('security'):
            continue
        fix = next((s['version'] for s in release.get('sdks', []) if s['version'].startswith(band)),
                   release['sdk']['version'])
        cves = ', '.join(c['cve-id'] for c in release.get('cve-list') or []) or 'no CVE ids listed'
        errors.append(f'.NET {release["release-version"]} ({release["release-date"]}) is a security '
                      f'release; global.json pins SDK {sdk}. Move to SDK {fix}. Fixes: {cves}')
    return errors


if __name__ == '__main__':
    sdk = json.loads((ROOT / 'global.json').read_text())['sdk']['version']
    url = METADATA.format(channel='.'.join(sdk.split('.')[:2]))
    with urllib.request.urlopen(url, timeout=60) as response:
        releases = json.load(response)['releases']
    errors = check(sdk, releases)
    for error in errors:
        print(f'::error file=global.json::{error}')
    if errors:
        sys.exit(1)
    print(f'>> SDK {sdk} has every .NET security release of its channel.')
