# UI string catalog & translations

`Strings.resx` is the source of truth for keys, order, and the canonical **en-US** text.
The 14 satellite `Strings.<culture>.resx` files are **generated** — do not edit them by hand.

## Workflow

1. Add / change a key in `Strings.resx`.
2. Add / change the same key in **every** `tools/i18n/<culture>.json`.
3. Regenerate: `python tools/i18n/gen_satellites.py` (run from the repo root).
4. `dotnet test PCEdit.App.Core.Tests` — the `LocalizationCatalogTests` enforce:
   - every satellite has exactly the neutral key set, no empty values;
   - `{0}`, `{1}`, … placeholders match the neutral string;
   - every `LocKeys` constant exists in the neutral catalog.

Keys referenced from C# live in `Localization/LocKeys.cs`. XAML uses the key literally via each
head's `Translate` / `TranslateFormat` markup extension.

## Review status

Initial translations were produced by a machine-translation pass and need a native-speaker review
pass. Mark a locale reviewed once a fluent speaker has checked it in-app.

The UI-usability pass (Inventories search/filter, empty-state prompts, unsaved-close guard,
teleport "reset to current position", single-sentence Overview location/progress lines) added a
batch of keys — `Common_OpenSaveFile`, `Common_CloseWithoutSaving`, `Common_KeepEditing`,
`Quit_Discard*`, `Overview_Player{Location,Progress}`, `Inventories_{Search*,NoMatch,Filter*}`,
`SelectInv_Search`, `Teleport_{UseCurrentPosition,PositionReset}` — all still machine-translated.

The accessibility pass (screen-reader names for the nav list and previously-unlabelled controls)
added `Shell_NavA11y` — also machine-translated. The nav list's name is spoken on focus; the
destination page name is announced via the live region on every navigation.

The inventory/world-matching pass (filter inventories and teleport landmarks by planet) added
`Inventories_{FilterWorldA11y,WorldAll,WorldUnknown}` and
`Teleport_{LandmarkAllWorlds,AimedAtWorld,MultiplayerNote}` — all machine-translated. "World" is
the game's term for a planet. `Teleport_AimedAtWorld` is shown when picking a destination world
auto-fills X/Y/Z from that world's arrival point; `Teleport_MultiplayerNote` is the per-player /
host-only caption shown only on multiplayer saves. The same pass added
`About_SaveLocations{Heading,Note}` for the About page's save-folder card (the paths and platform
names themselves are literal, not catalog keys).

The logistics-editor pass (editing a container's demand / supply groups + priority on the
Inventories page) added the `Logistics_*` keys and `Inventories_{LogisticsSummary,EditLogistics,
EditLogisticsA11y}` — all machine-translated. `Logistics_Priority{Lowest…Highest}` are the game's
7 named priority levels; the romance-language forms agree with "priority" (feminine).
`Logistics_{SelectAll,Clear,Everything}` cover the demand/supply bulk controls (a list holding
every known group collapses to "Everything"). `Logistics_PriorityUnknown` ("Unknown ({0})") labels
a saved priority outside the game's -3..3 range — carried through an edit untouched.

The inventory-ids pass (issue #3: show and search inventory / item ids) added
`Inventories_ItemId`, `Inventories_ShowingSome` (the "Showing {0} of {1} items" caption on a card
a search has narrowed to some of its contents) and reworded `Inventories_{Search,SearchA11y,MoveA11y}` and
`SelectInv_Search` — all machine-translated. `Inventories_ItemId` is the item's number label, so
it follows each locale's existing number sign from `Inv_Fallback` (`#`, `nº`, `n.º`, `Nr.`, `nr`,
`n.`, `№`) rather than a literal `#`; `Inventories_MoveA11y` gained a `{1}` (the item id) so a
screen reader can tell two identical items apart. The inventory-id caption on the Inventories
cards and the Move dialog's destinations reuses `Inv_Fallback` itself.

The over-full warning pass (issue #64, phase 1: flag inventories holding more items than slots,
as an inventory-stacking mod leaves them) added `Inventories_FilterAttention` (the "Needs
attention ({0})" filter chip, `{0}` = flagged inventory count), `Inventories_Fill{OverFull,
NearLoadLimit}` (the word shown in a card's capacity badge) and `Inventories_Fill{OverFull,
NearLoadLimit}Help` (the badge tooltip, also its screen-reader help text) — all
machine-translated. The 8,000 in `Inventories_FillNearLoadLimitHelp` is the game's per-inventory
load cap, written in each locale's own digit grouping.

The stack-rows pass (issue #64, phase 2: one row per stack of identical items on an Inventories
card) added `Inventories_StackCount` ("× {0}", the count beside a stacked row) and
`Inventories_MoveStackA11y` (the Move button's screen-reader name on a stack, `{0}` = item name,
`{1}` = stack size) — machine-translated. A one-item row keeps `Inventories_ItemId` /
`Inventories_MoveA11y`.

The Overview attention banner (issue #64: a summary on the landing page when a save holds
over-full containers) added `Overview_Attention{Heading,OverCapacity,NearLoadLimit,Show,ShowA11y}`
— machine-translated. The two count lines put the number after a colon ("…: {0}.") so no locale
needs plural forms.

The partial-stack move (issue #64, phase 3: choose how many of a stack the Move dialog moves)
added `Inv_DestNoRoom` ("…: {0} free, {1} to move."), `SelectInv_{Quantity,QuantityA11y,All,AllA11y}`
(`{0}` = the stack size) and `SelectInv_MovedMany` ("Items moved to {1}: {0}.") — all
machine-translated. Full and over-full destinations are not offered at all; a disabled one's
screen-reader name ("…, room for {N}, …") was built in English until the Move-dialog filters
(#208, below) localized it.

The repair (issue #64, phase 6: trim over-full containers into a new copy of the save) added
`Overview_AttentionRepair{,A11y}` and `Repair_*` — all machine-translated. `Repair_Preview` and
`Repair_Done` put counts after a colon, like the banner, so no locale needs plural forms;
`Repair_TypeCount` is the "{0}: {1}" line per item type (French and the CJK locales use their own
colon). `Repair_KeepHint` names the 7,200-item ceiling in each locale's own digit grouping.

The identical-items setting (issue #64, phase 2b: one row per item or per stack on the Inventories
page) added `Inventories_Stacking{Label,A11y,Auto,AutoHint,Always,Never}` and
`Inventories_GroupedForSize` — machine-translated. "Grouped" / "One by one" are the chip labels
for always grouping and never grouping; `Inventories_StackingAutoHint` is the Automatic chip's
tooltip and screen-reader help text.

The move-first repair (issue #64, phase 6b: move chosen item types into free storage before the
repair removes anything) added `Repair_{MoveFirstHeading,MoveFirstHint,FreeSlots,PreviewMoved,
TypeChoiceA11y,MoveUp,MoveDown,MoveUpA11y,MoveDownA11y,DoneMoved}` and dropped `Repair_MostRemoved`
(the checklist replaced that list) — machine-translated. "Storage Crates and Lockers" in
`Repair_MoveFirstHint` means the game's general-purpose storage; use the game's own names where
the locale has them.

The origin markers (issue #64: tag each Inventories card with who placed its container) added
`Inventories_Origin{Built,Map,Wreck}` (the tag), `Inventories_Origin{Built,Map,Wreck}Help` (its
tooltip and screen-reader help text) and `Inventories_FilterBuilt` (the filter chip) —
machine-translated. "Map" means placed in the game's map by the developers, not a planet: the
page's world filter already uses "world" for planets, so keep the two words distinct.

The malformed-save message (issue #115: say which section, record and key a refused save fails on)
added `OpenFile_LoadFailedDetail` — machine-translated, the generic `OpenFile_LoadFailed` sentence
plus "Details: {0}". `{0}` is the English diagnostic from the save layer and is not translated.

The number-input fix (issue #72: a comma was silently read as a thousands separator) reworded
`Teleport_InvalidCoords`, `Terraform_InvalidLevels` and `Terraform_InvalidPurification` to say how to
fix the input — machine-translated. The example `12.5` is written with a dot in **every** language,
including those that normally write decimals with a comma: PCEdit shows and reads numbers with a
dot, and telling the user so is the point of the message. Do not localize it to `12,5`;
`LocalizationCatalogTests` requires the literal `12.5` in each.

The Teleport fixes (issue #92: a player whose saved position cannot be read) added
`Teleport_PositionUnreadable` — machine-translated, phrased to match each language's existing
`Teleport_PositionReset` (the same way of referring to the player, `{0}`).

The safe file I/O work (issues #73, #74, #87, #116) added `Save_FailedNoPermission`,
`Save_ChangedOnDisk`, `Save_ChangedTitle`, `Save_ChangedBody`, `Save_ChangedOverwrite`,
`Repair_FailedClosed`, `Error_UnexpectedTitle` and `Error_UnexpectedBody` — machine-translated,
phrased to match each language's existing `Save_Failed` and `Repair_Failed`. `{0}` in
`Error_UnexpectedBody` is the path of the log file and is not translated.

The visible-failure fixes (v1.8.1) added `Save_OkNoBackup`, `Settings_WriteFailedTitle` and `Settings_WriteFailed` —
machine-translated, `Save_OkNoBackup` opening with each language's existing `Save_Ok` word.

The consistent error reporting (v1.8.2, issue #134) removed `Save_FailedAnnounce` (a failed save is
now announced as `Announce_ErrorPrefix` around `Save_Failed`) and `SelectInv_MoveFailedTitle` (the
dialog it titled is gone).

The game 2.206 (Magnetaris) pass added `Terraform_MagneticStabilization` and
`Terraform_InvalidMagneticStabilization`. In every non-English locale the label is the game's own
translation (`WORLDUNIT_MagneticStabilization` in its text table; pt-BR and pt-PT share the game's
single Portuguese string), and en-GB spells it "stabilisation". The error messages follow each
locale's `Terraform_InvalidPurification` and are machine-translated.

The dialog accessibility pass (v1.8.9, issues #80 and #104) added
`Logistics_{ClearDemand,ClearSupply,AddDemand,AddSupply}A11y` — screen-reader names only, never
shown — machine-translated with each language's existing words from `Logistics_DemandHeading` /
`Logistics_SupplyHeading`, so demand and supply stay told apart. The Move dialog's search box
reuses `SelectInv_Search` as its name. Issue #107 added `FilePicker_NotLocal`, shown when a picked
file or save location has no path on this computer — machine-translated in each language's
existing register (the du / tú / vous choice of its `OpenFile_DiscardBody`).

The Move-dialog filters (v1.11.0, issue #208: type chips and a World filter, as on the
Inventories page) reuse the page's `Inventories_Filter*`, `Inventories_World*` and
`Inventories_Origin*` keys, and added `SelectInv_NoMatch` (shown when the search and filters hide
every destination) and `SelectInv_Option{,NoRoom,Tag}A11y`, which build each destination's
screen-reader name: label and capacity (`{0}, {1}`), or with the room left when it is too small
(`{0}, room for {1}, {2}`), then each tag — origin, planet — appended by `{0}, {1}`. They are
machine-translated; Japanese and Chinese use their own list separator (`、` / `，`).

| Culture | Language | Reviewed |
|---|---|---|
| en-US | English (United States) | n/a (source) |
| en-GB | English (United Kingdom) | n/a (copy of en-US; adjust only where usage differs) |
| fr | French | ☐ |
| de | German | ☐ |
| es-ES | Spanish (Spain) | ☐ |
| zh-Hans | Chinese (Simplified) | ☐ |
| ru | Russian | ☐ |
| pl | Polish | ☐ |
| pt-PT | Portuguese (Portugal) | ☐ |
| ko | Korean | ☐ |
| ja | Japanese | ☐ |
| pt-BR | Portuguese (Brazil) | ☐ |
| it | Italian | ☐ |
| zh-Hant | Chinese (Traditional) | ☐ |
| tr | Turkish | ☐ |

## Not yet localized

- **Item catalog display names** (`Data/ItemCatalog.json`) — ~1000 in-game item names stay English
  for now. Localizing them is a separate data effort (per-locale column in
  `tools/item-catalog/gen_catalog.py`).
- A few accessibility labels on data-template items where the visible text is already localized.
