---
id: spec
title: AutoCutBlight Detailed Specification
---

# 1. Overview and Target Environment

## 1.1 Purpose
`AutoCutBlight` is a RimWorld mod that automatically designates blighted
plants for cutting after a user-configured delay in growing zones and
plant-growing facilities where auto-cutting is enabled. Once designated,
colonists cut the blighted plants and replant the area using standard RimWorld
sowing behavior.

## 1.2 Target Platform and Dependencies
- Game version: RimWorld `1.7` (`Krafs.Rimworld.Ref` `1.7.5028`)
- Target framework: `.NET 10.0` (`net10.0`)
- Runtime dependency: Harmony (`Lib.Harmony` `3.0.0-rc.10`, mod dependency
  `brrainz.harmony`)
- Output assembly: `1.7/Assemblies/AutoCutBlight.dll`

## 1.3 Mod Directory Layout
```text
AutoCutBlight/
  About/
    About.xml
  LoadFolders.xml
  1.7/
    Assemblies/
      AutoCutBlight.dll
    Defs/ (optional if XML patches are not used)
  Languages/
    English/
      Keyed/
        AutoCutBlight.xml
    Japanese/
      Keyed/
        AutoCutBlight.xml
    ChineseTraditional/
      Keyed/
        AutoCutBlight.xml
    Korean/
      Keyed/
        AutoCutBlight.xml
```

---

# 2. Requirements Traceability

- Mod Options numeric delay input (`10` to `180,000` ticks, default `10`),
  ticks-per-hour text display, and auto-cut notification message checkbox
  (default `ON`): Section 3.
- Command palette toggle button (default `ON`) on growing zones, hydroponics
  basins, bonsai/plant pots, and mod-added plant-growing facilities: Section 4.
- Multi-selection toggle propagation across all selected facilities: Section
  4.3.
- Automatic `CutPlant` designation after configured tick delay, optional
  notification message on designation, and pawn replanting: Section 5.
- Save/load persistence of per-zone and per-facility toggle state: Section 6.
- Language definition files for English, Japanese, Taiwanese (Traditional
  Chinese), and Korean: Section 7.

---

# 3. Mod Options Specification

## 3.1 Entry Point and Settings Model
Implement `AutoCutBlightMod : Verse.Mod` and
`AutoCutBlightSettings : Verse.ModSettings`:

- `SettingsCategory()` returns the localized mod name
  (`"AutoCutBlight.SettingsTitle".Translate()`).
- `AutoCutBlightSettings` stores:
  - `CutDelayTicks` (`int`): delay from blight occurrence until `CutPlant`
    designation.
    - Minimum: `10`
    - Maximum: `180000` (`72` in-game hours / `3` in-game days)
    - Default: `10`
  - `NotifyOnAutoCut` (`bool`): whether to show an in-game notification
    message when blighted plants are automatically marked for cutting.
    - Default: `true` (`ON`)
- Helper clamping logic:
  - `ClampCutDelayTicks(int value)` returns `Math.Clamp(value, 10, 180000)`.
  - Clamping is applied on load (`ExposeData`), on UI edits, and before saving
    (`WriteSettings`).

## 3.2 Settings UI Layout (`DoSettingsWindowContents`)
Render the settings screen using `Verse.Listing_Standard`:

1. **Ticks-per-hour informational text**:
   - Display the number of ticks per in-game hour as plain text using
     `RimWorld.GenDate.TicksPerHour` (`2500`).
   - Example text: `"1 in-game hour = 2,500 ticks."` (localized via keyed
     string with `{0}` formatted from `GenDate.TicksPerHour`).
   - Optionally display the current setting's equivalent in-game hours next
     to or below the input for user clarity (e.g., `cutDelayTicks / 2500f`).
2. **Numeric delay input (ticks)**:
   - Use a numeric text input (`Listing_Standard.TextFieldNumeric<int>` or
     `Widgets.TextFieldNumeric<int>`) rather than a slider.
   - Maintain a persistent `string cutDelayBuffer` field initialized from
     `settings.CutDelayTicks.ToString()` so partial typing does not reset on
     every IMGUI repaint.
   - Pass `min: 10` and `max: 180000` to `TextFieldNumeric`.
   - Display the valid range (`10 - 180,000 ticks`) and default (`10`) in the
     label or tooltip.
3. **Auto-cut notification checkbox**:
   - Render using `Listing_Standard.CheckboxLabeled(...)`:
     - Label: `"AutoCutBlight.NotifyOnAutoCutLabel".Translate()`
     - Tooltip: `"AutoCutBlight.NotifyOnAutoCutTooltip".Translate()`
   - Binds to `settings.NotifyOnAutoCut` (defaults to `true` / `ON`).

## 3.3 Settings Persistence
In `AutoCutBlightSettings.ExposeData()`:

- Call `base.ExposeData()`.
- Call `Scribe_Values.Look(ref cutDelayTicks, "cutDelayTicks", 10)`.
- Call `Scribe_Values.Look(ref notifyOnAutoCut, "notifyOnAutoCut", true)`.
- On `Scribe.mode == LoadSaveMode.PostLoadInit`, clamp `cutDelayTicks` to
  `[10, 180000]` and refresh the UI edit buffer.

---

# 4. Command Palette (Gizmo) Specification

## 4.1 Toggle Button Definition
Provide a `Verse.Command_Toggle` gizmo for every supported growing zone and
plant-growing building:

- `defaultLabel`: localized short label (e.g., `"Auto-cut blight"`).
- `defaultDesc`: localized tooltip explaining that blighted plants in this
  zone or facility are automatically marked for cutting after the configured
  delay.
- `icon`: `RimWorld.Plant.CutAllBlightTex` (built-in RimWorld blight-cutting
  icon texture; avoids external texture failure and ensures visual
  consistency).
- `isActive`: returns the current boolean state for that zone/facility
  (defaults to `true` / `ON`).
- `toggleAction`: updates the state for that zone/facility and triggers
  immediate evaluation if toggled `ON` (see Section 5.5).
- `activateIfAmbiguous`: `true` (when selected facilities have mixed ON/OFF
  states, clicking sets them consistently rather than failing silently).

## 4.2 Supported Zones and Facilities
The gizmo must appear on all of the following:

1. **Growing zones**:
   - `RimWorld.Zone_Growing` (via Harmony postfix on
     `Zone_Growing.GetGizmos()`).
2. **Hydroponics basins**:
   - Vanilla `HydroponicsBasin` (`Building_PlantGrower`).
3. **Bonsai pots and plant pots**:
   - Vanilla `PlantPot`, `PlantPot_Bonsai`, and any other pot buildings using
     `Building_PlantGrower`.
4. **Mod-added plant-growing facilities**:
   - Any `ThingDef` whose `thingClass` is assignable to
     `RimWorld.Building_PlantGrower` or implements
     `RimWorld.IPlantToGrowSettable` (provided `thingClass` derives from
     `Verse.ThingWithComps`, which `Verse.Building` does).
   - Integration mechanism:
     - At startup (`[StaticConstructorOnStartup]`), iterate
       `DefDatabase<ThingDef>.AllDefsListForReading` and inject
       `CompProperties_AutoCutBlight` into `def.comps` for every `ThingDef`
       matching `typeof(Building).IsAssignableFrom(def.thingClass)` and
       `typeof(IPlantToGrowSettable).IsAssignableFrom(def.thingClass)` (which
       includes all `Building_PlantGrower` subclasses and any custom
       `IPlantToGrowSettable` buildings).
     - `CompAutoCutBlight.CompGetGizmosExtra()` yields the `Command_Toggle`
       gizmo for that building.
     - Note: Check `def.comps` for duplicates before adding.

## 4.3 Multi-Selection Behavior
When the player selects multiple facilities (e.g., multiple hydroponics
basins, multiple plant pots, multiple growing zones, or a mix of growing
zones and plant-growing buildings):

- Assign a single constant `groupKey` integer (e.g., a deterministic hash
  such as `"AutoCutBlight.Toggle".GetHashCode()`) to every `Command_Toggle`
  instance created by this mod.
- Because `Zone_Growing.IsMultiselectable` is `true` and `Building` instances
  are multiselectable, RimWorld's gizmo grid groups commands sharing the same
  `groupKey` and applies the toggle interaction across all selected gizmos
  in the group.
- Ensure mixed-selection behavior is deterministic:
  - When multiple facilities with mixed states (`ON` and `OFF`) are selected,
    `Command_Toggle` checks `activateIfAmbiguous` and `InheritInteractionsFrom`
    so all selected facilities transition cleanly to the target state.
  - Verify via Harmony/custom `Command_AutoCutBlight : Command_Toggle` if
    needed so that toggling mixed states sets all selected facilities to
    `!firstOrMajority` or `true` uniformly without per-facility inversion.
    Specifically, override or configure `ProcessInput` /
    `InheritInteractionsFrom` so that clicking the grouped gizmo sets all
    grouped facilities to the exact same resolved target state (`ON` if any
    is `OFF` when `activateIfAmbiguous` is `true`, or `OFF` if all are `ON`),
    rather than flipping each individual facility relative to itself.

---

# 5. Functional Behavior: Blight Detection, Timing, and Cutting

## 5.1 Blight Occurrence Detection
Track blight occurrences per `Map` in `MapComponent_AutoCutBlight`:

- Hook `RimWorld.Blight.SpawnSetup(Map map, bool respawningAfterLoad)` with a
  Harmony postfix:
  - When `!respawningAfterLoad`: record `(blight, GenTicks.TicksGame)` in
    `MapComponent_AutoCutBlight`.
  - When `respawningAfterLoad`: if `blight` is not already in the map's
    persisted tracking table (for example, when adding the mod to an existing
    save), record `(blight, GenTicks.TicksGame)` as its baseline tick.
- Hook `RimWorld.Blight.DeSpawn(DestroyMode mode)` (or prune dead/despawned
  entries during evaluation) to remove entries once a blight is destroyed or
  cut.

## 5.2 Delay Evaluation and Performance
- Do **not** scan every cell or every plant on the map each tick.
- Maintain a per-map collection of active, un-designated blights
  (`Dictionary<Blight, int>` mapping `Blight` to `spawnTick`).
- On `MapComponentTick()`:
  - If the active blight collection is empty, return immediately (`O(1)`).
  - Read `delayTicks = AutoCutBlightMod.Settings.CutDelayTicks` and
    `currentTick = GenTicks.TicksGame`.
  - Iterate over tracked entries (using a reusable scratch list to avoid
    per-tick allocations and safe removal during iteration):
    - If `blight == null || blight.Destroyed || !blight.Spawned`: remove from
      tracking.
    - Let `plant = blight.Plant`. If `plant == null || plant.Destroyed ||
      !plant.Spawned || !plant.Blighted`: remove from tracking.
    - If `currentTick - spawnTick < delayTicks`: keep in tracking and
      continue waiting.
    - Otherwise (`elapsed >= delayTicks`), evaluate eligibility (Section
      5.3).

## 5.3 Facility/Zone Eligibility Check
Given a blighted `plant` at `IntVec3 cell = plant.Position` on `Map map`:

1. Check if `cell` belongs to a `Zone_Growing`:
   - `Zone zone = map.zoneManager.ZoneAt(cell);`
   - If `zone is Zone_Growing growingZone`, check
     `mapComp.IsAutoCutEnabled(growingZone)`. If `true`, the plant is
     eligible.
2. Check if `cell` contains an eligible plant-growing building:
   - Inspect `map.thingGrid.ThingsListAtFast(cell)`:
     - Find any `Building` that implements `IPlantToGrowSettable` (or has
       `CompAutoCutBlight`).
     - If found and `comp.AutoCutEnabled` is `true`, the plant is eligible.
3. Priority / overlap rule:
   - A `Zone_Growing` and a `Building_PlantGrower` normally do not overlap on
     the same cell, as zones cannot cover buildings that block zones, or
     buildings override cell plants. If both somehow exist on a cell, enable
     auto-cutting if either owning growing container has auto-cutting `ON`.
4. Non-eligible plants (wild plants outside growing zones/facilities, or
   plants in zones/facilities with auto-cutting `OFF`):
   - Do **not** place a `CutPlant` designation.
   - Keep or drop tracking based on toggle behavior (see Section 5.5).

## 5.4 Cut Designation and Replanting
When an eligible plant reaches `elapsed >= delayTicks`:

- Check if `map.designationManager.DesignationOn(plant,
  DesignationDefOf.CutPlant)` is already non-null.
  - If already designated, remove the blight from the pending queue (no
    duplicate designation).
- If a `DesignationDefOf.HarvestPlant` designation exists on `plant`, remove
  it or leave RimWorld's `AddDesignation` rules intact; standard RimWorld
  allows `CutPlant` to take precedence or replace harvest designations.
  Specifically, remove `HarvestPlant` if present on the blighted plant so
  pawns prioritize cutting the blight instead of harvesting, then add
  `new Designation(plant, DesignationDefOf.CutPlant)`.
- Add the designation via:
  `map.designationManager.AddDesignation(new Designation(plant,
  DesignationDefOf.CutPlant));`
- Once designated, remove the blight from the pending-designation queue so it
  is not re-designated if the player manually cancels the designation later.
- **Notification Message**:
  - Track newly designated plants during the current evaluation pass (e.g.,
    one `MapComponentTick()` or immediate toggle evaluation).
  - If at least one plant is newly marked for `CutPlant` and
    `AutoCutBlightMod.Settings.NotifyOnAutoCut` is `true`, display an in-game
    message at that exact timing via `Verse.Messages.Message`:
    - Text: `"AutoCutBlight.AutoCutMessage".Translate(newlyMarkedPlants.Count)`
    - Look targets: `new LookTargets(newlyMarkedPlants)` (so clicking the
      message focuses the marked plant(s))
    - Message type: `MessageTypeDefOf.NeutralEvent`
  - If `NotifyOnAutoCut` is `false`, or if no new `CutPlant` designation was
    added (e.g., the plant already had `CutPlant`), do not display a message.
- **Replanting**:
  - No custom sowing logic is required. Once a colonist cuts the designated
    blighted plant, RimWorld's vanilla growing AI (`WorkGiver_GrowerSow`)
    automatically detects the empty sowable cell in the `Zone_Growing` (if
    `allowSow` is `true`) or `Building_PlantGrower` (`CanAcceptSowNow()`)
    and queues a pawn to replant the configured `plantDefToGrow`.

## 5.5 Edge Cases
1. **Dynamic change of `CutDelayTicks` in Mod Options**:
   - Because `spawnTick` is stored rather than `deadlineTick`, lowering or
     raising `CutDelayTicks` mid-game immediately applies to all pending
     blights on the next `MapComponentTick()`.
2. **Toggling facility from `OFF` to `ON` while blights already exist**:
   - Retain pending blights in tracking (or scan `Blight` things in
     `map.listerThings.ThingsOfDef(ThingDefOf.Blight)` when a zone/facility is
     toggled `ON`).
   - Any existing blighted plant in that zone/facility whose
     `currentTick - spawnTick >= delayTicks` is marked for cutting on the
     next tick (or immediately upon toggle).
3. **Toggling facility from `ON` to `OFF` before delay expires**:
   - When `delayTicks` elapses, eligibility returns `false`, so no `CutPlant`
     designation is added.
   - Any `CutPlant` designation already placed before toggling `OFF` remains
     until completed or manually canceled by the player.
4. **Plant dies or blight is manually cut before delay expires**:
   - Despawned/destroyed `Blight` or `Plant` entries are pruned cleanly with
     no errors.
5. **Zone deletion or cell shrinking**:
   - Hook `Zone.Deregister()` (or prune dead zones during `ExposeData()` and
     `MapComponentTick()`) to remove deleted zones from persisted state.
6. **Building minification / reinstallation / gravship or map transfer**:
   - Because building toggle state lives on `CompAutoCutBlight`, uninstalling
     (`MinifiedThing`) and reinstalling a hydroponics basin or bonsai pot
     preserves its `ON`/`OFF` state.
7. **Simultaneous designations and message batching**:
   - When multiple blighted plants reach `delayTicks` on the same tick (or
     when toggling a facility `ON` with multiple overdue blights), batch all
     newly marked plants in that evaluation pass into a single
     `Messages.Message` call with `LookTargets` containing those plants so
     the player is notified promptly without flooding the message log.

---

# 6. Save Data Persistence

## 6.1 Zone Toggle State (`MapComponent_AutoCutBlight`)
- Store disabled zone IDs (or `Dictionary<Zone, bool>` / `HashSet<int>`) in
  `MapComponent_AutoCutBlight.ExposeData()`.
- Recommended representation: `HashSet<int> disabledZoneIds` (storing only
  zones explicitly toggled `OFF`, since default is `ON`).
  - Keyed by `zone.ID` (`Verse.Zone.ID`, which RimWorld persists via
    `Scribe_Values.Look(ref ID, "ID")`).
  - Advantages:
    - O(1) lookup.
    - New zones and pre-mod saves automatically default to `ON` (`true`) with
      zero migration code.
    - No `ILoadReferenceable` dangling-reference warnings if a zone is deleted.
  - Prune `disabledZoneIds` in `FinalizeInit()` and `ExposeData()` (before
    saving) against `map.zoneManager.AllZones` so stale IDs never accumulate.

## 6.2 Building Toggle State (`CompAutoCutBlight`)
- In `CompAutoCutBlight.PostExposeData()`:
  - `base.PostExposeData();`
  - `Scribe_Values.Look(ref autoCutEnabled, "autoCutEnabled", true);`
- Default value `true` guarantees:
  - Newly constructed facilities default to `ON`.
  - Pre-existing facilities in saves created before installing this mod
    default to `ON`.

## 6.3 Pending Blight Timers (`MapComponent_AutoCutBlight`)
- Persist `Dictionary<Blight, int> blightSpawnTicks` in
  `MapComponent_AutoCutBlight.ExposeData()` using
  `Scribe_Collections.Look(ref blightSpawnTicks, "blightSpawnTicks",
  LookMode.Reference, LookMode.Value, ref tmpBlightsWorkingList,
  ref tmpTicksWorkingList)`.
- Before saving (`Scribe.mode == LoadSaveMode.Saving`) and on
  `LoadSaveMode.PostLoadInit`, prune null, destroyed, or despawned `Blight`
  keys so no invalid references are written or retained.

---

# 7. Localization Specification

Provide keyed XML translation files under `Languages/<Lang>/Keyed/`.
Use consistent keys across all four supported languages:

- `AutoCutBlight.SettingsTitle`
- `AutoCutBlight.CutDelayLabel`
- `AutoCutBlight.CutDelayTooltip`
- `AutoCutBlight.TicksPerHourInfo`
- `AutoCutBlight.CutDelayRangeNote`
- `AutoCutBlight.NotifyOnAutoCutLabel`
- `AutoCutBlight.NotifyOnAutoCutTooltip`
- `AutoCutBlight.AutoCutMessage`
- `AutoCutBlight.GizmoLabel`
- `AutoCutBlight.GizmoDesc`

## 7.1 English (`Languages/English/Keyed/AutoCutBlight.xml`)
- `AutoCutBlight.SettingsTitle`: `AutoCutBlight`
- `AutoCutBlight.CutDelayLabel`:
  `Delay before marking blighted plants (ticks)`
- `AutoCutBlight.CutDelayTooltip`:
  `Number of in-game ticks after blight appears before plants are marked
  for cutting (10 to 180,000; default: 10).`
- `AutoCutBlight.TicksPerHourInfo`:
  `Note: 1 in-game hour = {0} ticks.`
- `AutoCutBlight.CutDelayRangeNote`:
  `Range: 10 - 180,000 ticks (Default: 10)`
- `AutoCutBlight.NotifyOnAutoCutLabel`:
  `Show message when auto-cutting blight`
- `AutoCutBlight.NotifyOnAutoCutTooltip`:
  `When enabled, displays an in-game message when blighted plants are
  automatically marked for cutting.`
- `AutoCutBlight.AutoCutMessage`:
  `Auto-cut designated for {0} blighted plant(s).`
- `AutoCutBlight.GizmoLabel`: `Auto-cut blight`
- `AutoCutBlight.GizmoDesc`:
  `When enabled, blighted plants in this growing zone or facility are
  automatically marked for cutting after the configured delay.`

## 7.2 Japanese (`Languages/Japanese/Keyed/AutoCutBlight.xml`)
- `AutoCutBlight.SettingsTitle`: `AutoCutBlight`
- `AutoCutBlight.CutDelayLabel`:
  `病害発生から伐採指示までの待機時間 (tick)`
- `AutoCutBlight.CutDelayTooltip`:
  `植物が病害に感染してから伐採指示を出すまでのゲーム内tick数です
  （10～180,000、既定値: 10）。`
- `AutoCutBlight.TicksPerHourInfo`:
  `参考: ゲーム内1時間あたりの経過tick数 = {0} ticks`
- `AutoCutBlight.CutDelayRangeNote`:
  `指定範囲: 10 ～ 180,000 ticks（既定値: 10）`
- `AutoCutBlight.NotifyOnAutoCutLabel`:
  `病害の自動伐採時にメッセージを表示`
- `AutoCutBlight.NotifyOnAutoCutTooltip`:
  `オンにすると、病害植物の自動伐採を指定したタイミングでゲーム内に
  メッセージを表示します。`
- `AutoCutBlight.AutoCutMessage`:
  `病害植物 {0} 本の自動伐採を指定しました。`
- `AutoCutBlight.GizmoLabel`: `病害の自動伐採`
- `AutoCutBlight.GizmoDesc`:
  `オンにすると、この栽培ゾーンや栽培設備で発生した病害植物を、設定
  時間の経過後に自動で伐採対象として指定します。`

## 7.3 Taiwanese / Traditional Chinese
File: `Languages/ChineseTraditional/Keyed/AutoCutBlight.xml`
- `AutoCutBlight.SettingsTitle`: `AutoCutBlight`
- `AutoCutBlight.CutDelayLabel`:
  `枯萎病發生後標記砍除的延遲時間 (ticks)`
- `AutoCutBlight.CutDelayTooltip`:
  `植物感染枯萎病後，經過多少遊戲內 ticks 才自動標記為砍除
  （範圍：10 至 180,000，預設：10）。`
- `AutoCutBlight.TicksPerHourInfo`:
  `說明：遊戲內每 1 小時經過的 tick 數 = {0} ticks`
- `AutoCutBlight.CutDelayRangeNote`:
  `可設定範圍：10 - 180,000 ticks（預設：10）`
- `AutoCutBlight.NotifyOnAutoCutLabel`:
  `自動砍除枯萎植物時顯示訊息`
- `AutoCutBlight.NotifyOnAutoCutTooltip`:
  `開啟後，在自動標記砍除染病植物時於遊戲內顯示通知訊息。`
- `AutoCutBlight.AutoCutMessage`:
  `已自動標記砍除 {0} 株枯萎植物。`
- `AutoCutBlight.GizmoLabel`: `自動砍除枯萎植物`
- `AutoCutBlight.GizmoDesc`:
  `開啟後，此種植區或種植設施中的染病植物將在經過設定的延遲時間後自動
  標記為砍除。`

## 7.4 Korean (`Languages/Korean/Keyed/AutoCutBlight.xml`)
- `AutoCutBlight.SettingsTitle`: `AutoCutBlight`
- `AutoCutBlight.CutDelayLabel`:
  `역병 발생 후 베기 지정까지의 대기 시간 (틱)`
- `AutoCutBlight.CutDelayTooltip`:
  `작물이 역병에 걸린 후 자동으로 베기 지정을 내릴 때까지 대기할 게임 내
  틱 수입니다 (10 ~ 180,000, 기본값: 10).`
- `AutoCutBlight.TicksPerHourInfo`:
  `참고: 게임 내 1시간당 경과 틱 수 = {0} ticks`
- `AutoCutBlight.CutDelayRangeNote`:
  `설정 범위: 10 - 180,000 ticks (기본값: 10)`
- `AutoCutBlight.NotifyOnAutoCutLabel`:
  `역병 자동 베기 시 메시지 표시`
- `AutoCutBlight.NotifyOnAutoCutTooltip`:
  `활성화하면 역병에 걸린 작물을 자동으로 베기 지정할 때 게임 내 메시지를
  표시합니다.`
- `AutoCutBlight.AutoCutMessage`:
  `역병에 걸린 작물 {0}그루에 자동 베기를 지정했습니다.`
- `AutoCutBlight.GizmoLabel`: `역병 자동 베기`
- `AutoCutBlight.GizmoDesc`:
  `활성화하면 이 재배 구역이나 재배 시설에서 발생한 역병 작물을 설정된
  대기 시간 이후 자동으로 베기 지정합니다.`

---

# 8. Architecture, Concurrency, and Verification Plan

## 8.1 Module Structure
Separate pure domain logic from RimWorld/Unity runtime adapters so core logic
is testable without a running game instance:

- `AutoCutBlightSettingsLogic` (pure C#):
  - Constants `MinCutDelayTicks = 10`, `MaxCutDelayTicks = 180000`,
    `DefaultCutDelayTicks = 10`, `DefaultNotifyOnAutoCut = true`.
  - `ClampCutDelayTicks(int value)` and `TicksToHours(int ticks, int
    ticksPerHour)`.
- `BlightDelayTracker` (pure C#, thread-safe via `Lock` / synchronization):
  - Tracks `(id -> spawnTick)` and evaluates due items given
    `(currentTick, delayTicks)`.
  - Unit-testable in isolation using `dotnet test`.
- RimWorld integration layer:
  - `AutoCutBlightMod` & `AutoCutBlightSettings`
  - `CompProperties_AutoCutBlight` & `CompAutoCutBlight`
  - `Command_AutoCutBlight` (`Command_Toggle` subclass)
  - `MapComponent_AutoCutBlight`
  - `AutoCutBlightStartup` (`[StaticConstructorOnStartup]` for Harmony
    patching and `ThingDef` comp injection)
  - Harmony patches:
    - `Zone_Growing.GetGizmos` (postfix to append toggle gizmo)
    - `Zone.Deregister` (postfix to clean up zone toggle state)
    - `Blight.SpawnSetup` (postfix to record blight occurrence tick)
    - `Blight.DeSpawn` (postfix to remove cleared/destroyed blight)

## 8.2 Verification Plan
1. **Automated Unit Tests (`dotnet test --no-restore -c Debug`)**:
   - Delay clamping below `10`, within `[10, 180000]`, and above `180000`.
   - Due-tick evaluation at boundary `elapsed == delayTicks - 1` (not due) and
     `elapsed == delayTicks` (due).
   - Dynamic delay update while blights are pending.
   - Multi-selection target state resolution (`all ON -> OFF`, `all OFF -> ON`,
     `mixed -> ON`).
   - Thread-safety test on `BlightDelayTracker` under concurrent access.
2. **In-Game Integration Checklist**:
   - Verify Mod Options renders ticks-per-hour text, numeric input field (no
     slider, enforcing `10..180000`), and the notification checkbox (default
     `ON`), and persists all settings across restarts.
   - Verify toggle gizmo defaults to `ON` on growing zones, hydroponics
     basins, plant pots, bonsai pots, and mod-added `IPlantToGrowSettable`
     buildings.
   - Verify multi-selecting multiple zones/buildings toggles all selected
     items uniformly.
   - Verify blighted plants are designated `CutPlant` after the configured
     tick delay when `ON`, ignored when `OFF`, and cut/replanted by pawns.
   - Verify the auto-cut notification message appears at designation time
     when the Mod Options checkbox is `ON` and is suppressed when `OFF`.
   - Verify save/load restores both facility toggle states and pending blight
     timers, and cleanly loads pre-existing saves without errors.
   - Verify all 4 languages load cleanly without missing translation keys.
