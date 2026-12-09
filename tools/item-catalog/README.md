# Item catalog generators

These scripts (re)generate the app-bundled item catalog used by the Inventories
page. It provides presentation, logistics eligibility, deprecation, and game-version
metadata for each known item id. The catalog is **app-only** — it is never read from
or written to a save file.

Run both from the repo root:

```bash
python tools/item-catalog/gen_catalog.py   # -> PCEdit.App.Core/Data/ItemCatalog.json
python tools/item-catalog/gen_icons.py     # -> PCEdit.Desktop/Assets/Icons/cat_*.svg
```

## `gen_catalog.py`

Holds the curated `GId -> (displayName, category)` table, logistics membership,
and the category table (`category -> displayName, icon`). Edit the tables at the top
and re-run. Every item's category must exist in `CATEGORIES` (the script asserts this, and
`ItemCatalogTests.EmbeddedCatalog_ParsesAndEveryItemCategoryIsDefined` re-checks
it at build time).

Every generated item has `canDemand` and `canSupply` flags, an explicit `deprecated`
flag, and nullable `addedIn` / `deprecatedIn` game-version strings. Deprecated items
remain resolvable for existing saves but are omitted from logistics pickers. Until an
authoritative version is known, leave the corresponding version field null.

The `items` map was originally seeded from `PCEdit.SaveFileHandler/Standard-2.json`
alone -- a single-planet *Prime* save -- which left most Humble / Toxicity / Aqualis /
Selenea content uncovered. It now covers every distinct `GId` (world objects +
`unlockedGroups` + inventory demand/supply groups) across every sample save available,
on game versions 2.008 and 2.102 (Steam and Game Pass), 2.103 (Steam; it added no ids), 2.104 (Steam)
and 2.206 (Steam, the Magnetaris DLC: 58 new ids plus 17 unnamed internal variants, #200). Ids are named from the game's own
English table (`GROUP_NAME_<id>` in `Planet Crafter_Data/resources.assets`); a few internal
ids have no entry there and are named after their siblings. Every id that table names is catalogued except `KeyCard1`, a case
variant of the `Keycard1` that saves actually write. Logistics membership for 2.206 items is
inferred from analogues, not observed, and kept in its own commented set. Add new ids as the game adds
content; unknown ids still render at runtime (raw id + the `misc` fallback icon).

To find what a newer game build (or a save on a planet the seed save never visited) is missing:

```bash
python tools/item-catalog/report_missing.py <save> [<save> ...]
```

It lists every `WorldObject.gId` and `unlockedGroups` entry absent from `ItemCatalog.json`, plus
every `demandGrps` or `supplyGrps` id without the corresponding catalog capability. Occurrence
counts put the ids worth naming first at the top. Curate the output into `ITEMS` and
`LOGISTICS_IDS`, then regenerate the catalog.

To swap in real per-item art later, drop `item_<name>.png`/`.svg` into
`PCEdit.Desktop/Assets/Icons/` and add an `"icon": "item_<name>.png"` field to
that item's entry — it overrides the category icon, no code change needed.

## `gen_icons.py`

Emits one 64×64 rounded-tile SVG per category (coloured background, white
pictogram) so the icons read on both the light and dark inventory cards. The
SVGs are the source; each `<name>.png` shipped beside them is rasterised out of
band.
