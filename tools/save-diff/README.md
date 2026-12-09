# Save-file diff

`diff_saves.py` compares two Planet Crafter save files at the level that matters when the game
ships a new version: **did the save format change, and where?**

```bash
python tools/save-diff/diff_saves.py OLD_SAVE NEW_SAVE
```

It reports BOM presence, section count, per-section record counts, JSON keys added/removed per
section, and a full value diff of the three single-object sections (0 unlocks, 5 statistics,
8 metadata). It reads a Steam save and a raw Xbox / PC Game Pass (WGS) blob equally — the framing
is identical, only the BOM differs.

## Procedure for a new game version

1. **Before updating the game**, copy the whole save folder for each platform into
   `<compare-root>/<old-version>/`.
2. Update the game, load each save once, and save in-game so the new build rewrites the file.
3. Copy the folders again into `<compare-root>/<new-version>/`.
4. Run `diff_saves.py` for each matching pair, on **both** platforms — a schema change that shows
   up on one and not the other would be a packaging difference worth knowing about.

Layout that has worked (`D:\DevTest\Planet Crafter`):

```
<compare-root>/
  <version>/
    steam/                      Backup.json, Chill-1.json, Standard-2.json, ...
    xbox gamepass windows/      GUID-named blobs + container.NNN
```

The Game Pass blobs are GUID-named with no extension; `container.NNN` is the WGS index and is not
a save. The largest two GUID files are usually the save and its backup — `diff_saves.py` will
reject anything that is not a save, so pointing it at the wrong blob is safe.

Then run `tools/item-catalog/report_missing.py` over the new saves to find content ids the app's
catalogs do not cover yet.

## Result for 2.008 → 2.102 (Skeo update)

Framing, section count/order, BOM behaviour, and every key in sections 1–9 were unchanged on both
platforms. The only schema change was **`logisticsPaused` added to section 0 (unlocks)** — modelled
as `SaveFileUnlocks.LogisticsPaused` (nullable, so a pre-2.102 save does not gain the key on save).

## Result for 2.102 → 2.103

Checked on Steam only, on the same world before and after: `Chill-1` (Humble), saved by 2.102
(`Humble-2.102.json`) and then loaded and saved in-game by 2.103 (`Humble-2.103.json`). Framing,
section count/order, BOM behaviour and **every key in all ten sections were unchanged**; the only
metadata difference was `version`. Two unrelated 2.103 Prime saves (7,000+ world objects each)
confirmed it: no key absent from every 2.008 / 2.102 sample, byte-identical PCEdit round-trip, and
`report_missing.py` found no uncovered content ids. No model change was needed.

## Result for 2.104 → 2.206 (Magnetaris DLC)

Checked on Steam only, on six saves re-saved by 2.206 — one per start world (Prime, Humble,
Toxicity, Magnetaris, Selenea, and Prime with the player on Aqualis) — against the same worlds
saved by 2.102 / 2.103. `Chill-1` (Humble) and `Chill-2` (Toxicity) were not played in between, so
their diff is the pure format change. Framing, section count/order and BOM behaviour were
unchanged. Changed keys:

- **Section 2:** `playerGaugeToxic` renamed `playerGaugeDamages` in every save, on every planet
  (same position). Both are nullable on `PlayerData`; each save keeps its own spelling.
- **Section 1:** `unitMagneticStabilizationLevel` and `specificUnlocks` added to every record; the
  "no purification" value became float.MinValue (`-3.4028234663852887e38`) instead of `-1.0`.
- **Section 3:** `hunger` (on `DNASequence`) and `liPlanet` (on `InterplanetaryExchangePlatform1`)
  appeared; preserved in place by `WorldObjectConverter`.

`report_missing.py` found six new ids in the Magnetaris save; the game's own name table showed
57 named ids the catalog lacked. `Magnetaris-2.206.json` is the fixture. Full audit: issues
#197–#202.
