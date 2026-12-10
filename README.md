# PCEdit

[![CI](https://github.com/Valkerran/PCEdit/actions/workflows/ci.yml/badge.svg)](https://github.com/Valkerran/PCEdit/actions/workflows/ci.yml)
[![Release](https://github.com/Valkerran/PCEdit/actions/workflows/release.yml/badge.svg)](https://github.com/Valkerran/PCEdit/actions/workflows/release.yml)
[![Latest release](https://img.shields.io/github/v/release/Valkerran/PCEdit)](https://github.com/Valkerran/PCEdit/releases/latest)
[![License: GPL v3 or later](https://img.shields.io/github/license/Valkerran/PCEdit)](LICENSE)

A save-file editor for the game *[The Planet Crafter](https://www.plaentcrafter.com/)*.
View and edit players, world terraforming, inventories, terra tokens, and teleport a
player between locations.

Unofficial fan tool — not affiliated with or endorsed by the developers of The Planet Crafter.

> [!WARNING]
> Editing a save can corrupt it. PCEdit copies your save aside before it first writes to it,
> but that is a safety net, not a substitute — **keep your own backup as well.** See
> [DISCLAIMER.md](DISCLAIMER.md). Provided as is, without warranty of any kind.

**Game versions.** Tested against The Planet Crafter **2.008**, **2.102** (the *Skeo* update),
**2.103**, **2.104** and **2.206** (the *Magnetaris* DLC update) — 2.008 and 2.102 on both Steam
and Xbox / PC Game Pass, the rest on Steam. 2.206 changed a few keys in the save format; PCEdit
1.10.0 and later reads both, and saves from any of these versions open and save back unchanged.
Content that PCEdit does not have a friendly name for yet shows up under its raw in-game id — it is
still editable and moves between inventories normally.

## Documentation

The [**PCEdit wiki**](https://github.com/Valkerran/PCEdit/wiki) is the full documentation —
a page per editor feature, and a development section covering the save-file format and the
code that reads it.

| | |
|---|---|
| [Installation](https://github.com/Valkerran/PCEdit/wiki/Installation) | Downloads and per-platform notes |
| [Save File Locations](https://github.com/Valkerran/PCEdit/wiki/Save-File-Locations) | Where the game keeps its saves |
| [Quick Start](https://github.com/Valkerran/PCEdit/wiki/Quick-Start) | The first edit, end to end |
| [FAQ & Troubleshooting](https://github.com/Valkerran/PCEdit/wiki/FAQ-and-Troubleshooting) | When something does not work |
| [Architecture](https://github.com/Valkerran/PCEdit/wiki/Architecture) · [Save File Format](https://github.com/Valkerran/PCEdit/wiki/Save-File-Format) | How PCEdit is built, and the format it edits |
| [Contributing](https://github.com/Valkerran/PCEdit/wiki/Contributing) | The change workflow and house rules |

## Download

**Linux:** grab the `.AppImage` (e.g. `PCEdit-1.5.0-16.x86_64.AppImage`) from the
[latest release](https://github.com/Valkerran/PCEdit/releases/latest). It is a native
build that carries its own ICU — no install needed. It needs glibc 2.34 or newer (Ubuntu 22.04,
Debian 12, Fedora 35, RHEL 9 or later); on an older distro, use
[v1.8.10](https://github.com/Valkerran/PCEdit/releases/tag/v1.8.10).

```bash
chmod +x PCEdit-*.AppImage
./PCEdit-*.AppImage
```

If your distro has no FUSE, either install it or run `./PCEdit-*.AppImage --appimage-extract-and-run`.
For CJK menus, install your distro's Noto CJK font package.

**Windows:** Just grab the appropriate zip file, extract and run PCEdit.exe

**macOS:** Requires macOS 12.0 (Monterey) or later. This is untested at the moment as I do not have access to a Mac.

The UI ships in 15 languages (English (US/UK), French, German, Spanish, Simplified &
Traditional Chinese, Russian, Polish, Portuguese (PT/BR), Korean, Japanese, Italian,
Turkish); it follows the OS language on first run and can be switched in-app.

**Note** - all non-english languages are AI translated. If anyone spots any translation issues, raise an issue request.

## Using the editor

### Worlds (planets)

Saves from the interplanetary update span more than one planet (Prime, Aqualis, Selenea, …).
Where PCEdit can work out which world something belongs to, it shows it:

- **Inventories** — on a multi-world save a **World** filter appears; it narrows the list to one
  planet. Player and equipment inventories are placed by their owner's current planet; containers
  by the placed object they belong to. Inventories with no owner (drones, vehicles, rockets,
  unplaced buffers) can't be matched and fall under **Unknown world** — they're still shown under
  *All worlds*.
- **Teleport** — each landmark shows the planet it sits on, and the landmark list is trimmed to
  your chosen destination world (tick *Show landmarks from all worlds* to see every one).
- **Move** — the destination picker has the same **World** filter. It opens on the world the item
  is already on; under *All worlds* each destination shows its planet.

### Inventories and saves changed by mods

- **Identical items** in a container can show as one row with a count. The *Identical items*
  setting on the Inventories page chooses: *Automatic* (only on a save with containers that need
  attention), *Grouped* or *One by one*. **Move** on a row asks how many to move.
- Each container is tagged **Built by you**, **Map** (placed by the developers) or **Wreck**;
  the **Built by you** filter lists just your own, on the Inventories page and in the Move dialog.
- A save altered by an inventory-stacking mod can leave containers holding far more than their
  size. PCEdit flags them (an Overview banner, badges, and a **Needs attention** filter), and
  **Repair…** on the Overview trims them back, optionally moving chosen item types into free
  slots in your own storage first. The repair is written to **a new save file**; the save you
  opened is never changed.

### Teleport

Teleport edits **only the player selected in the dropdown**. It writes that player's position and
their current planet — no other player is touched. Switching the selected player reloads the whole
form (world + X/Y/Z) from that player.

- Picking a destination world **different** from where the player currently stands fills X/Y/Z from
  that world's arrival point (its interplanetary escape pod, or a teleporter) so you land somewhere
  valid. Pick a landmark or type coordinates for a precise spot. Picking the player's own world
  again restores their real position.
- Coordinates from one planet are meaningless on another — if you change worlds, use the
  auto-filled arrival point or a landmark rather than leaving stale coordinates, or the game may
  drop the player out of bounds and relocate them.

> [!NOTE]
> **Multiplayer:** PCEdit writes the save correctly for any player, but only the **host** player's
> position and planet are reliably applied when the save loads. A non-host player's position is
> managed by their own game client and synced when they connect — edit a non-host player while
> they are offline, and confirm the result in-game.

## Run from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project PCEdit.Desktop/PCEdit.Desktop.csproj
```

## Privacy

PCEdit works entirely offline. It reads and writes the save files you point it at, plus its own
settings and backup folders and a small log file for unexpected errors, and makes no network
connections — there is no update check, no crash reporting and no analytics. The log stays on your
computer; it contains file paths, so look it over before attaching it to a bug report.

Building from source does not phone home either. Avalonia, the UI framework, normally reports
each build to its authors; PCEdit excludes that component, and CI fails if it ever returns.
Running the tests is the same: the test framework's optional reporting package is kept out of
the project altogether, and CI fails if it ever returns. One
thing is outside the project's control: the .NET SDK itself reports the commands you run, for
any project including this one. Opt out with `DOTNET_CLI_TELEMETRY_OPTOUT=1`; PCEdit's own CI
and release builds set it.

## Project layout

| | |
|---|---|
| `PCEdit.SaveFileHandler` | Save-file parse / edit / re-serialize (no dependencies) |
| `PCEdit.App.Core` | Portable app layer (ViewModels, services, localization) behind the UI head |
| `PCEdit.Desktop` | Avalonia UI head — Linux, Windows, macOS |
| `deploy/` | AppImage packaging ([details](deploy/README.md)) |

Architecture, the save-file format, the localization workflow, testing and packaging are all
covered in the [wiki](https://github.com/Valkerran/PCEdit/wiki); the working agreement for
changes is in [CLAUDE.md](CLAUDE.md).

## Building the AppImage

```bash
deploy/build-appimage.sh
```

Build on Ubuntu 22.04, which sets the glibc 2.34 floor — see [deploy/README.md](deploy/README.md).

## License

PCEdit is free software: you can redistribute it and/or modify it under the terms of the
**GNU General Public License** as published by the Free Software Foundation, either version 3
of the License, or (at your option) any later version. See [LICENSE](LICENSE).

It is distributed in the hope that it will be useful, but **without any warranty** — see also
[DISCLAIMER.md](DISCLAIMER.md).

*The Planet Crafter* is a trademark of its respective owners; PCEdit is an unofficial fan tool
and is not affiliated with or endorsed by them.

## Game Save Locations

Below are the expected default paths for save files

- **Windows – Steam** – `%UserProfile%\AppData\LocalLow\MijuGames\Planet Crafter`

- **Windows – Xbox** – `%LocalAppData%\Packages\MijuGames.ThePlanetCrafter_ta6nvwnbx9v7t\SystemAppData\wgs`

- **Linux – Steam (Proton)** – `~/.steam/steam/steamapps/compatdata/1284190/pfx/drive_c/users/steamuser/AppData/LocalLow/MijuGames/Planet Crafter/`

- **macOS** – `~/Library/Application Support/MijuGames/Planet Crafter`

These are also listed on the **About** page in the app.

### Notes

The xbox save files do not use world names for the file name. Instead they use a random alpha numeric name that is regenerated with a new name each time it is saved.

Linux Steam locations may depend on the drive you have installed the game to. Replace "~/.steam/steam" with the folder you installed your steam library to.

## Changelog

What changed in each release is in [CHANGELOG.md](CHANGELOG.md). Downloads are on the
[Releases page](https://github.com/Valkerran/PCEdit/releases).
