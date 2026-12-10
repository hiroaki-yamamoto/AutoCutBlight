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
  AutoCutBlight/ (C# mod source project)
  AutoCutBlight.Tests/ (xUnit test project)
  AutoCutBlight.slnx
```

`LoadFolders.xml` registers `/` before `1.7` under `<v1.7>` so RimWorld loads
the root `Languages/` directory alongside the `1.7` assembly folder. XML
patches under `1.7/Defs/` are not used.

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
- Save/load persistence of per-zone/per-facility toggle state and pending
  blight occurrence ticks: Section 6.
- Language definition files for English, Japanese, Taiwanese (Traditional
  Chinese), and Korean: Section 7.

---

# 3. Mod Options Specification

## 3.1 Entry Point and Settings Model
Implement `AutoCutBlightMod : Verse.Mod` and
`AutoCutBlightSettings : Verse.ModSettings`:

- `AutoCutBlightMod.Settings` provides thread-safe lazy fallback
  initialization via `Volatile.Read` and `Interlocked.CompareExchange`, and is
  assigned in the `AutoCutBlightMod(ModContentPack)` constructor after
  initializing localization and clamping loaded settings.
- `SettingsCategory()` returns the localized mod name via
  `AutoCutBlightLocalization.Translate(
  AutoCutBlightLocalizationKeys.SettingsTitle)`.
- `AutoCutBlightSettings` stores thread-safe fields accessed with
  `Volatile.Read` / `Volatile.Write`:
  - `CutDelayTicks` (`int`): delay from blight occurrence until `CutPlant`
    designation.
    - Minimum: `10`
    - Maximum: `180000` (`72` in-game hours / `3` in-game days)
    - Default: `10`
    - Setter always clamps via
      `AutoCutBlightSettingsLogic.ClampCutDelayTicks(value)`.
  - `NotifyOnAutoCut` (`bool`): whether to show an in-game notification
    message when blighted plants are automatically marked for cutting.
    - Default: `true` (`ON`)
- Helper clamping and conversion logic (`AutoCutBlightSettingsLogic`):
  - `ClampCutDelayTicks(int value)` returns `Math.Clamp(value, 10, 180000)`.
  - `TicksToHours(int ticks, int ticksPerHour)` returns `(float)ticks /
    ticksPerHour` (or `0f` if `ticksPerHour <= 0`).
  - Clamping is applied on constructor load (`loaded.Clamp()`), on
    `ExposeData()` assignment, on UI edits, and before saving
    (`WriteSettings()`).

## 3.2 Settings UI Layout (`DoSettingsWindowContents`)
Render the settings screen under `uiLock` using `Verse.Listing_Standard` and
`AutoCutBlightLocalization.Translate(...)`:

1. **Ticks-per-hour informational text**:
   - Display the number of ticks per in-game hour as plain text using
     `RimWorld.GenDate.TicksPerHour` (`2500`).
   - English text: `"Note: 1 in-game hour = 2500 ticks."` (localized via
     `AutoCutBlight.TicksPerHourInfo` with `{0}` set to
     `GenDate.TicksPerHour`).
   - Follow with `listing.Gap(6f)`.
2. **Numeric delay input (ticks)**:
   - Label (`AutoCutBlight.CutDelayLabel`) with tooltip
     (`AutoCutBlight.CutDelayTooltip`).
   - Use a numeric text input (`Listing_Standard.TextFieldNumeric<int>`) rather
     than a slider.
   - Maintain a persistent `string? cutDelayBuffer` field on
     `AutoCutBlightMod`, initialized in the constructor, lazily initialized via
     `??=` in `DoSettingsWindowContents`, and refreshed in `WriteSettings()`,
     so partial typing does not reset on IMGUI repaints.
   - Pass `min: 10` and `max: 180000` to `TextFieldNumeric`.
   - Below the input, render `listing.SubLabel($"{rangeNote} ({hours:0.##} h)",
     1f)` combining `AutoCutBlight.CutDelayRangeNote` and the current
     setting's equivalent in-game hours from
     `AutoCutBlightSettingsLogic.TicksToHours(current.CutDelayTicks,
     GenDate.TicksPerHour)`.
   - Follow with `listing.Gap(12f)`.
3. **Auto-cut notification checkbox**:
   - Render using `Listing_Standard.CheckboxLabeled(...)`:
     - Label: `AutoCutBlight.NotifyOnAutoCutLabel`
     - Tooltip: `AutoCutBlight.NotifyOnAutoCutTooltip`
   - Binds to `settings.NotifyOnAutoCut` (defaults to `true` / `ON`).

## 3.3 Settings Persistence
In `AutoCutBlightSettings.ExposeData()`:

- Call `base.ExposeData()`.
- Copy `CutDelayTicks` and `NotifyOnAutoCut` into local variables `delay` and
  `notify`.
- Call `Scribe_Values.Look(ref delay, "cutDelayTicks", 10)`.
- Call `Scribe_Values.Look(ref notify, "notifyOnAutoCut", true)`.
- Assign `CutDelayTicks = delay` (which automatically clamps to `[10, 180000]`)
  and `NotifyOnAutoCut = notify`.
- `AutoCutBlightMod` updates `cutDelayBuffer` in its constructor after
  `GetSettings<AutoCutBlightSettings>()` and in `WriteSettings()`, rather than
  inside `ExposeData()`.

---

# 4. Command Palette (Gizmo) Specification

## 4.1 Toggle Button Definition
Provide `Command_AutoCutBlight : Verse.Command_Toggle` for every supported
growing zone and plant-growing building:

- `defaultLabel`:
  `AutoCutBlightLocalization.Translate("AutoCutBlight.GizmoLabel")` (e.g.,
  `"Auto-cut blight"`).
- `defaultDesc`:
  `AutoCutBlightLocalization.Translate("AutoCutBlight.GizmoDesc")` explaining
  that blighted plants in this zone or facility are automatically marked for
  cutting after the configured delay.
- `icon`: resolved lazily once and cached thread-safely under `IconLock`:
  1. `ContentFinder<Texture2D>.Get("UI/Commands/CutAllBlight",
     reportFailure: false)`
  2. Fallback to `ContentFinder<Texture2D>.Get("UI/Designators/CutPlants",
     reportFailure: false)`
  3. Final fallback to `BaseContent.BadTex`
- `isActive`: returns the current boolean state for that zone/facility
  (defaults to `true` / `ON`).
- `toggleAction`: applies `resolvedTargetState` if set during group input
  processing (otherwise `!getState()`), calling `setState(target)` which
  triggers immediate evaluation if toggled `ON` (see Section 5.5).
- `activateIfAmbiguous`: `true`.
- `groupKey`: `Command_AutoCutBlight.ToggleGroupKey` (`0x41434254`, ASCII
  `"ACBT"`).

## 4.2 Supported Zones and Facilities
The gizmo must appear on all of the following:

1. **Growing zones**:
   - `RimWorld.Zone_Growing` via a Harmony postfix on
     `Zone_Growing.GetGizmos()`, yielding `Command_AutoCutBlight` when
     `MapComponent_AutoCutBlight.GetForMap(__instance.Map)` is non-null.
2. **Hydroponics basins**:
   - Vanilla `HydroponicsBasin` (`Building_PlantGrower`).
3. **Bonsai pots and plant pots**:
   - Vanilla `PlantPot`, `PlantPot_Bonsai`, and any other pot buildings using
     `Building_PlantGrower`.
4. **Mod-added plant-growing facilities**:
   - Any `ThingDef` whose `thingClass` is assignable to `Verse.Building` and
     implements `RimWorld.IPlantToGrowSettable` (which includes
     `Building_PlantGrower` subclasses and custom `IPlantToGrowSettable`
     buildings).
   - Integration mechanism:
     - At startup (`[StaticConstructorOnStartup]`), iterate
       `DefDatabase<ThingDef>.AllDefsListForReading` and inject
       `CompProperties_AutoCutBlight` into `def.comps` for every matching
       `ThingDef`.
     - Check `def.comps` for duplicates matching either
       `comp is CompProperties_AutoCutBlight` or
       `comp.compClass == typeof(CompAutoCutBlight)` before adding.
     - `CompAutoCutBlight.CompGetGizmosExtra()` yields base gizmos first and
       then yields `Command_AutoCutBlight` if `parent is IPlantToGrowSettable`.

## 4.3 Multi-Selection Behavior
When the player selects multiple facilities (e.g., multiple hydroponics
basins, multiple plant pots, multiple growing zones, or a mix of growing
zones and plant-growing buildings):

- Assign the fixed constant `ToggleGroupKey = 0x41434254` to every
  `Command_AutoCutBlight` instance so `groupKey` is deterministic across
  processes and mixed zone/building selections.
- Because `Zone_Growing.IsMultiselectable` is `true` and `Building` instances
  are multiselectable, RimWorld's gizmo grid groups commands sharing the same
  `groupKey`.
- Deterministic mixed-selection handling in `Command_AutoCutBlight` and
  `AutoCutBlightToggleLogic.ResolveGroupTargetState`:
  - `ProcessInput(Event ev)` enumerates the enabled state of every selected
    `Zone_Growing` and every selected `ThingWithComps` carrying
    `CompAutoCutBlight` from `Find.Selector?.SelectedObjects` (falling back to
    `isActive()` if none are found).
  - `AutoCutBlightToggleLogic.ResolveGroupTargetState` resolves the uniform
    target state: returns `false` (`OFF`) **only** when at least one facility
    is selected and all are currently `true` (`ON`); returns `true` (`ON`) when
    all are `OFF`, mixed `ON`/`OFF`, or empty.
  - `ProcessInput` stores the resolved state in `resolvedTargetState` before
    calling `base.ProcessInput(ev)`.
  - `InheritInteractionsFrom(Gizmo other)` copies `resolvedTargetState` from
    the clicked `Command_AutoCutBlight` and calls `setState(targetState)`
    only when `isActive() != targetState`, returning whether the state changed.

---

# 5. Functional Behavior: Blight Detection, Timing, and Cutting

## 5.1 Blight Occurrence Detection
Track blight occurrences per `Map` in `MapComponent_AutoCutBlight`:

- Hook `RimWorld.Blight.SpawnSetup(Map map, bool respawningAfterLoad)` with a
  Harmony postfix calling `MapComponent_AutoCutBlight.NotifyBlightSpawned`:
  - When `!respawningAfterLoad`: remove any stale entry from `deferredBlights`
    and record `(blight, GenTicks.TicksGame)` in `pendingBlights` with
    `overwriteExisting: true`.
  - When `respawningAfterLoad`: if `blight` is not already in
    `deferredBlights`, record `(blight, GenTicks.TicksGame)` in
    `pendingBlights` with `overwriteExisting: false` (preserving persisted
    occurrence ticks while establishing a baseline for pre-mod saves).
- Hook `Verse.Thing.DeSpawn(DestroyMode mode)` with a Harmony **prefix**
  (because `Blight` inherits `Thing.DeSpawn` without overriding it, and
  `blight.Map` must be read before despawn):
  - When `__instance is Blight blight`, call `GetForMap(blight.Map)` and
    `NotifyBlightDespawned(blight)` on `MapComponent_AutoCutBlight` to remove
    `blight` from both `pendingBlights` and `deferredBlights`.

## 5.2 Delay Evaluation and Performance
- Do **not** scan every cell or every plant on the map each tick.
- Maintain two thread-safe `BlightDelayTracker<Blight>` instances per map:
  - `pendingBlights`: newly spawned or loaded blights awaiting their delay or
    first due check.
  - `deferredBlights`: blights that reached `delayTicks` while ineligible
    (e.g., wild plants or facilities/zones toggled `OFF`).
- `BlightDelayTracker<TKey>` maintains `Dictionary<TKey, int> spawnTicks`,
  `SortedDictionary<int, HashSet<TKey>> tickBuckets`, and `minSpawnTick` under
  a `Lock`:
  - `HasDue(currentTick, delayTicks)` runs in `O(1)` time by comparing
    `(long)currentTick - minSpawnTick >= delayTicks`.
  - `CollectDue(currentTick, delayTicks, dueResults)` returns in `O(1)` when
    nothing is due and visits only due buckets in `O(K)` time for `K` due
    entries.
- On `MapComponentTick()`:
  - Read `currentTick = GenTicks.TicksGame` and
    `delayTicks = AutoCutBlightMod.Settings.CutDelayTicks`.
  - Compute `includeDeferred = (currentTick % GenTicks.TickRareInterval) == 0
    && deferredBlights.Count > 0` (`TickRareInterval` = `250` ticks).
  - If `!pendingBlights.HasDue(currentTick, delayTicks) && !includeDeferred`,
    return immediately (`O(1)`).
  - Otherwise call `EvaluateDueBlights(delayTicks, includeDeferred)`:
    - Acquire `evalLock`, evaluate due `deferredBlights` (if `includeDeferred`
      and `deferredBlights.HasDue`, with `deferWhenIneligible: false`), then
      evaluate due `pendingBlights` (if `pendingBlights.HasDue`, with
      `deferWhenIneligible: true`).
    - Use reusable scratch lists (`scratchDueBlights`, `scratchMarkedPlants`,
      `scratchKeys`) to avoid per-tick allocations.
    - For each due `blight`, validate `blight` and `plant = blight.Plant` via
      `IsValidBlightedPlant` (`!Destroyed`, `Spawned`, `plant.Blighted`); if
      invalid, remove from the current tracker.
    - If `!IsPlantEligible(plant)`: when `deferWhenIneligible` is `true`, move
      `(blight, spawnTick)` from `pendingBlights` to `deferredBlights`
      (`overwriteExisting: false`); otherwise leave it in `deferredBlights`.

## 5.3 Facility/Zone Eligibility Check
Given a blighted `plant` at `IntVec3 cell = plant.Position` on `Map map`:

1. Check if `cell` belongs to a `Zone_Growing`:
   - `Zone? zone = map.zoneManager?.ZoneAt(cell);`
   - If `zone is Zone_Growing growingZone` and `IsAutoCutEnabled(growingZone)`
     is `true`, return `true`.
2. Check if `cell` contains an eligible plant-growing building:
   - Inspect `map.thingGrid?.ThingsListAtFast(cell)`:
     - Find any `Thing` satisfying both `things[i] is Building building` and
       `building is IPlantToGrowSettable`.
     - Check `building.GetComp<CompAutoCutBlight>()`; if non-null and
       `comp.AutoCutEnabled` is `true`, return `true`.
3. Priority / overlap rule:
   - A `Zone_Growing` and a `Building_PlantGrower` normally do not overlap on
     the same cell. If both exist on a cell, auto-cutting is enabled if either
     owning growing container has auto-cutting `ON`.
4. Non-eligible plants (wild plants outside growing zones/facilities, or
   plants in zones/facilities with auto-cutting `OFF`):
   - Do **not** place a `CutPlant` designation.
   - Move from `pendingBlights` to `deferredBlights` (keeping `spawnTick`) so
     subsequent re-evaluations only run every `TickRareInterval` or when a
     zone/facility is toggled `ON`.

## 5.4 Cut Designation and Replanting
When an eligible plant reaches `elapsed >= delayTicks`:

- Check if `map.designationManager.DesignationOn(plant,
  DesignationDefOf.CutPlant)` is already non-null.
  - If already designated, remove the blight from the current tracker (no
    duplicate designation or notification).
- Call `map.designationManager.TryRemoveDesignationOn(plant,
  DesignationDefOf.HarvestPlant)` so pawns prioritize cutting the blight
  instead of harvesting.
- Add the designation via:
  `map.designationManager.AddDesignation(new Designation(plant,
  DesignationDefOf.CutPlant));`
- Once designated, remove the blight from the tracker so it is not
  re-designated if the player manually cancels the designation later.
- **Notification Message**:
  - Collect newly designated plants in `scratchMarkedPlants` during the
    evaluation pass.
  - After evaluating trackers in `EvaluateDueBlights`, if
    `scratchMarkedPlants.Count > 0` and
    `AutoCutBlightMod.Settings.NotifyOnAutoCut` is `true`, display a single
    in-game message via `Verse.Messages.Message`:
    - Text: `AutoCutBlightLocalization.Translate(
      "AutoCutBlight.AutoCutMessage", scratchMarkedPlants.Count)`
    - Look targets: `new LookTargets(scratchMarkedPlants)` (so clicking the
      message focuses the marked plant(s))
    - Message type: `MessageTypeDefOf.NeutralEvent`
  - If `NotifyOnAutoCut` is `false`, or if no new `CutPlant` designation was
    added, do not display a message.
- **Replanting**:
  - No custom sowing logic is required. Once a colonist cuts the designated
    blighted plant, RimWorld's vanilla growing AI (`WorkGiver_GrowerSow`)
    automatically detects the empty sowable cell in the `Zone_Growing` (if
    `allowSow` is `true`) or `Building_PlantGrower` (`CanAcceptSowNow()`)
    and queues a pawn to replant the configured `plantDefToGrow`.

## 5.5 Edge Cases
1. **Dynamic change of `CutDelayTicks` in Mod Options**:
   - Because `spawnTick` is stored rather than `deadlineTick`, lowering or
     raising `CutDelayTicks` mid-game immediately applies to all tracked
     blights on the next `MapComponentTick()`.
2. **Toggling facility or zone `OFF` to `ON` with existing blights**:
   - Because `deferredBlights` retains pending blights with their original
     `spawnTick`, toggling a `Zone_Growing` from `OFF` to `ON` (when
     `disabledZoneIds.Remove(zone.ID)` returns `true`) or toggling a spawned
     building's `CompAutoCutBlight` from `OFF` to `ON` immediately calls
     `EvaluateDueBlights(AutoCutBlightMod.Settings.CutDelayTicks,
     includeDeferred: true)`.
   - Any existing blighted plant in that zone/facility whose
     `currentTick - spawnTick >= delayTicks` is marked for cutting right away.
3. **Toggling facility from `ON` to `OFF` before delay expires**:
   - When `delayTicks` elapses, `IsPlantEligible` returns `false`, so no
     `CutPlant` designation is added and the blight moves to `deferredBlights`.
   - Any `CutPlant` designation already placed before toggling `OFF` remains
     until completed or manually canceled by the player.
4. **Plant dies or blight is manually cut before delay expires**:
   - `Thing.DeSpawn` prefix and `IsValidBlightedPlant` prune despawned or
     destroyed `Blight`/`Plant` entries cleanly with no errors.
5. **Zone deletion or cell shrinking**:
   - Harmony **prefix** on `Zone.Deregister()` calls
     `NotifyZoneDeregistered(__instance)` while `__instance.Map` is still
     valid, and `PruneStaleZoneIds()` runs in `FinalizeInit()` and
     `ExposeData()` (`Saving` and `PostLoadInit`) to remove stale zone IDs.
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
- Store disabled zone IDs in `HashSet<int> disabledZoneIds` (protected by
  `zoneLock`), storing only zones explicitly toggled `OFF` since the default
  is `ON`.
  - Keyed by `zone.ID` (`Verse.Zone.ID`, which RimWorld persists via
    `Scribe_Values.Look(ref ID, "ID")`).
  - Advantages:
    - `O(1)` lookup.
    - New zones and pre-mod saves automatically default to `ON` (`true`) with
      zero migration code.
    - No `ILoadReferenceable` dangling-reference warnings if a zone is deleted.
- In `ExposeData()` (under `evalLock`):
  - Before saving (`LoadSaveMode.Saving`), prune stale zone IDs via
    `PruneStaleZoneIds()` and copy `disabledZoneIds` into a local
    `scribeDisabledZoneIds` snapshot before `Scribe_Collections.Look(ref
    scribeDisabledZoneIds, "disabledZoneIds", LookMode.Value)`.
  - On `LoadSaveMode.LoadingVars` and `LoadSaveMode.PostLoadInit`, assign
    `disabledZoneIds` safely under `zoneLock`.
  - Prune `disabledZoneIds` against `map.zoneManager.AllZones` in
    `FinalizeInit()`, on `Saving`, and on `PostLoadInit` so stale IDs never
    accumulate.

## 6.2 Building Toggle State (`CompAutoCutBlight`)
- Store toggle state in `int autoCutEnabled = 1` accessed via `Volatile.Read`
  and `Interlocked.Exchange` / `Volatile.Write`.
- In `CompAutoCutBlight.PostExposeData()`:
  - `base.PostExposeData();`
  - Copy `AutoCutEnabled` into a local `bool enabled`, call
    `Scribe_Values.Look(ref enabled, "autoCutEnabled", true);`, and write back
    via `Volatile.Write(ref autoCutEnabled, enabled ? 1 : 0);`.
- Default value `true` guarantees:
  - Newly constructed facilities default to `ON`.
  - Pre-existing facilities in saves created before installing this mod
    default to `ON`.

## 6.3 Pending and Deferred Blight Timers (`MapComponent_AutoCutBlight`)
- Persist combined `pendingBlights` and `deferredBlights` entries in
  `MapComponent_AutoCutBlight.ExposeData()` using
  `Scribe_Collections.Look(ref scribeBlightTicks, "blightSpawnTicks",
  LookMode.Reference, LookMode.Value, ref tmpBlightKeys,
  ref tmpBlightValues)`.
- On `LoadSaveMode.Saving`:
  - Prune invalid blights from both `pendingBlights` and `deferredBlights` via
    `PruneInvalidBlightsLocked`, merge both trackers into `scribeBlightTicks`
    (`CopyEntriesTo` + `AddEntriesTo`), serialize, and clear
    `scribeBlightTicks`.
- On `LoadSaveMode.PostLoadInit`:
  - Load `scribeBlightTicks` into `pendingBlights.ReplaceAll(...)`, clear
    `deferredBlights`, clear working buffers (`scribeBlightTicks`,
    `tmpBlightKeys`, `tmpBlightValues`), and call `PruneInvalidBlightsLocked`.
- Also prune invalid blights in `FinalizeInit()`.

---

# 7. Localization Specification

Provide keyed XML translation files under `Languages/<Lang>/Keyed/`, loaded
from the mod root via `LoadFolders.xml` (`/` then `1.7` under `<v1.7>`).

Runtime resolution (`AutoCutBlightLocalization`, `KeyedTranslationCatalog`,
and `AutoCutBlightLocalizationLogic`):

- `AutoCutBlightLocalizationKeys` centralizes all 10 translation key
  constants and exposes `AllKeys`.
- `AutoCutBlightLocalization.Initialize(modRootDir)` locates the `Languages`
  directory (checking `modRootDir` first, then walking up to 5 parent
  directories from the assembly path) and configures `KeyedTranslationCatalog`.
- `AutoCutBlightLocalization.Translate(...)` checks
  `activeLanguage.HaveTextForKey(key, allowPlaceholders: false)` on
  `LanguageDatabase.activeLanguage` first; if missing (for unsupported
  languages or partial translations), it falls back via
  `KeyedTranslationCatalog`:
  1. `Languages/<activeLanguageFolder>/Keyed/AutoCutBlight.xml`
  2. `Languages/<legacyLanguageFolder>/Keyed/AutoCutBlight.xml`
  3. `Languages/English/Keyed/AutoCutBlight.xml`
  4. `LanguageDatabase.defaultLanguage`
  5. The raw `key` string itself
- Path segments are validated against empty values, `.` / `..`, and path
  separators (`/`, `\`, `:`) before accessing files; XML parsing uses
  `FrozenDictionary` caching and safe `CultureInfo.InvariantCulture`
  formatting.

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

- Pure C# domain logic (`AutoCutBlight/Core/`):
  - `AutoCutBlightSettingsLogic`: constants (`MinCutDelayTicks = 10`,
    `MaxCutDelayTicks = 180000`, `DefaultCutDelayTicks = 10`,
    `DefaultNotifyOnAutoCut = true`), `ClampCutDelayTicks`, and
    `TicksToHours`.
  - `AutoCutBlightToggleLogic`: `ResolveGroupTargetState` for uniform
    multi-selection toggle resolution.
  - `BlightDelayTracker<TKey>`: thread-safe (`Lock`) tick-bucketed tracker
    (`SortedDictionary<int, HashSet<TKey>>` + `Dictionary<TKey, int>` +
    `minSpawnTick`) providing `O(1)` `HasDue` and `O(K)` `CollectDue`.
  - `AutoCutBlightLocalizationKeys`: constant registry (`AllKeys`) for all 10
    keyed strings.
  - `AutoCutBlightLocalizationLogic`: pure file-path resolution with path
    segment validation, `LanguageData` XML parsing, template fallback, and
    safe formatting.
  - `KeyedTranslationCatalog`: thread-safe immutable-snapshot and
    `ConcurrentDictionary` cache for keyed translation files.
- RimWorld integration layer:
  - `AutoCutBlightMod` & `AutoCutBlightSettings` (`Settings/`)
  - `AutoCutBlightLocalization` (`Localization/`)
  - `CompProperties_AutoCutBlight` & `CompAutoCutBlight` (`Gizmos/`)
  - `Command_AutoCutBlight` (`Gizmos/`, `Command_Toggle` subclass)
  - `MapComponent_AutoCutBlight` (`Map/`, lock order: `evalLock -> zoneLock /
    tracker locks`)
  - `AutoCutBlightStartup` (`Startup/`, `[StaticConstructorOnStartup]` for
    Harmony patching with ID `"HiroakiYamamoto.AutoCutBlight"` and `ThingDef`
    comp injection)
  - Harmony patches (`Patches/AutoCutBlightPatches.cs`):
    - `Zone_Growing.GetGizmos` (postfix to append toggle gizmo)
    - `Zone.Deregister` (prefix to clean up zone toggle state while `Map` is
      still valid)
    - `Blight.SpawnSetup` (postfix to record blight occurrence tick)
    - `Thing.DeSpawn` (prefix filtering `__instance is Blight` to remove
      cleared/destroyed blight while `Map` is still valid)

## 8.2 Verification Plan
1. **Automated Unit Tests (`dotnet test --no-restore -c Debug`)**:
   - `AutoCutBlightSettingsLogicTests`: defaults, delay clamping below `10`,
     within `[10, 180000]`, and above `180000`, and `TicksToHours`
     conversion (including non-positive `ticksPerHour`).
   - `AutoCutBlightToggleLogicTests`: multi-selection target state resolution
     (`all ON -> OFF`, `all OFF -> ON`, `mixed -> ON`, `empty -> ON`).
   - `BlightDelayTrackerTests`: exact tick boundary (`delayTicks - 1` vs
     `delayTicks`), dynamic delay update, multi-bucket `minSpawnTick`
     maintenance, `overwriteExisting: false` baseline preservation,
     `Remove`/`ReplaceAll`/`CopyEntriesTo`/`AddEntriesTo`, and concurrent
     thread-safety.
   - `AutoCutBlightLocalizationLogicTests`: language file resolution, legacy
     folder fallback, missing-file English fallback, invalid path segment
     rejection, invalid XML handling, template fallback and formatting,
     catalog cache invalidation, thread-safe concurrent lookups/root switches,
     and key consistency across the repository's 4 language files.
   - `LocalizationConfigurationTests`: `LoadFolders.xml` `<v1.7>` folder
     order (`/` before `1.7`) and verification that all 4 keyed XML files
     contain every key in `AutoCutBlightLocalizationKeys.AllKeys` with no
     duplicates or empty values.
2. **In-Game Integration Checklist**:
   - Verify Mod Options renders ticks-per-hour text, numeric input field (no
     slider, enforcing `10..180000`), range/hours sub-label, and the
     notification checkbox (default `ON`), and persists all settings across
     restarts.
   - Verify toggle gizmo defaults to `ON` on growing zones, hydroponics
     basins, plant pots, bonsai pots, and mod-added `IPlantToGrowSettable`
     buildings.
   - Verify multi-selecting multiple zones/buildings (including mixed
     selections) toggles all selected items uniformly.
   - Verify blighted plants are designated `CutPlant` (removing any
     `HarvestPlant` designation) after the configured tick delay when `ON`,
     deferred and ignored when `OFF`, immediately evaluated when toggled `ON`,
     and cut/replanted by pawns.
   - Verify the auto-cut notification message appears at designation time
     with `LookTargets` when the Mod Options checkbox is `ON` and is
     suppressed when `OFF`.
   - Verify save/load restores both facility toggle states and pending/deferred
     blight timers, and cleanly loads pre-existing saves without errors.
   - Verify all 4 languages (and English fallback for unsupported languages)
     load cleanly without missing translation keys.
