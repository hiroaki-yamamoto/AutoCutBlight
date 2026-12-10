using System.Collections.Generic;
using AutoCutBlight.Core;
using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Tracks per-map blight occurrence ticks, growing zone toggle states, and
  /// triggers automatic <see cref="DesignationDefOf.CutPlant"/> designations.
  /// </summary>
  public sealed class MapComponent_AutoCutBlight : MapComponent {
    private readonly BlightDelayTracker<Blight> blightTracker = new();
    private readonly List<Blight> scratchKeys = new();
    private readonly List<Blight> scratchDueBlights = new();
    private readonly List<Thing> scratchMarkedPlants = new();

    private HashSet<int> disabledZoneIds = new();
    private Dictionary<Blight, int>? scribeBlightTicks;
    private List<Blight>? tmpBlightKeys;
    private List<int>? tmpBlightValues;

    /// <summary>
    /// Initializes the map component for <paramref name="map"/>.
    /// </summary>
    /// <param name="map">Owning RimWorld map.</param>
    public MapComponent_AutoCutBlight(Map map) : base(map) {
    }

    /// <summary>
    /// Returns the <see cref="MapComponent_AutoCutBlight"/> attached to
    /// <paramref name="map"/>, or <c>null</c> if unavailable.
    /// </summary>
    /// <param name="map">Target map.</param>
    /// <returns>The map component instance, or <c>null</c>.</returns>
    public static MapComponent_AutoCutBlight? GetForMap(Map? map) {
      return map?.GetComponent<MapComponent_AutoCutBlight>();
    }

    /// <summary>
    /// Returns whether automatic blight cutting is enabled for
    /// <paramref name="zone"/>. Defaults to <c>true</c>.
    /// </summary>
    /// <param name="zone">Growing zone to query.</param>
    /// <returns><c>true</c> if auto-cutting is enabled.</returns>
    public bool IsAutoCutEnabled(Zone_Growing? zone) {
      return zone != null && !disabledZoneIds.Contains(zone.ID);
    }

    /// <summary>
    /// Sets whether automatic blight cutting is enabled for
    /// <paramref name="zone"/> and evaluates due blights immediately when
    /// enabled.
    /// </summary>
    /// <param name="zone">Growing zone to update.</param>
    /// <param name="enabled">New toggle state.</param>
    public void SetAutoCutEnabled(Zone_Growing? zone, bool enabled) {
      if (zone == null) {
        return;
      }
      if (enabled) {
        disabledZoneIds.Remove(zone.ID);
        EvaluateDueBlights(AutoCutBlightMod.Settings.CutDelayTicks);
      } else {
        disabledZoneIds.Add(zone.ID);
      }
    }

    /// <summary>
    /// Removes persisted toggle state when a zone is deregistered.
    /// </summary>
    /// <param name="zone">Deregistered zone.</param>
    public void NotifyZoneDeregistered(Zone? zone) {
      if (zone != null) {
        disabledZoneIds.Remove(zone.ID);
      }
    }

    /// <summary>
    /// Records the spawn tick of a blight on this map.
    /// </summary>
    /// <param name="blight">Spawned blight instance.</param>
    /// <param name="currentTick">Current game tick.</param>
    /// <param name="respawningAfterLoad">
    /// Whether this spawn occurred while loading an existing save.
    /// </param>
    public void NotifyBlightSpawned(
      Blight? blight,
      int currentTick,
      bool respawningAfterLoad
    ) {
      if (blight == null) {
        return;
      }
      blightTracker.Record(
        blight,
        currentTick,
        overwriteExisting: !respawningAfterLoad
      );
    }

    /// <summary>
    /// Removes a despawned blight from pending tracking.
    /// </summary>
    /// <param name="blight">Despawned blight instance.</param>
    public void NotifyBlightDespawned(Blight? blight) {
      if (blight != null) {
        blightTracker.Remove(blight);
      }
    }

    /// <inheritdoc/>
    public override void FinalizeInit() {
      base.FinalizeInit();
      PruneStaleZoneIds();
      PruneInvalidBlights();
    }

    /// <inheritdoc/>
    public override void ExposeData() {
      base.ExposeData();

      if (Scribe.mode == LoadSaveMode.Saving) {
        PruneStaleZoneIds();
        PruneInvalidBlights();
        scribeBlightTicks ??= new Dictionary<Blight, int>();
        blightTracker.CopyEntriesTo(scribeBlightTicks);
      }

      Scribe_Collections.Look(
        ref disabledZoneIds,
        "disabledZoneIds",
        LookMode.Value
      );
      Scribe_Collections.Look(
        ref scribeBlightTicks,
        "blightSpawnTicks",
        LookMode.Reference,
        LookMode.Value,
        ref tmpBlightKeys,
        ref tmpBlightValues
      );

      disabledZoneIds ??= new HashSet<int>();

      if (Scribe.mode == LoadSaveMode.PostLoadInit) {
        if (scribeBlightTicks != null) {
          blightTracker.ReplaceAll(scribeBlightTicks);
          scribeBlightTicks.Clear();
        } else {
          blightTracker.Clear();
        }
        tmpBlightKeys?.Clear();
        tmpBlightValues?.Clear();
        PruneStaleZoneIds();
        PruneInvalidBlights();
      } else if (Scribe.mode == LoadSaveMode.Saving) {
        scribeBlightTicks?.Clear();
      }
    }

    /// <inheritdoc/>
    public override void MapComponentTick() {
      if (blightTracker.Count == 0) {
        return;
      }
      EvaluateDueBlights(AutoCutBlightMod.Settings.CutDelayTicks);
    }

    /// <summary>
    /// Evaluates tracked blights against <paramref name="delayTicks"/> and
    /// designates eligible blighted plants for cutting.
    /// </summary>
    /// <param name="delayTicks">Configured cut delay in game ticks.</param>
    public void EvaluateDueBlights(int delayTicks) {
      if (blightTracker.Count == 0) {
        return;
      }

      PruneInvalidBlights();
      if (blightTracker.Count == 0) {
        return;
      }

      int currentTick = GenTicks.TicksGame;
      blightTracker.CollectDue(currentTick, delayTicks, scratchDueBlights);
      if (scratchDueBlights.Count == 0) {
        return;
      }

      scratchMarkedPlants.Clear();
      for (int i = 0; i < scratchDueBlights.Count; i++) {
        Blight blight = scratchDueBlights[i];
        Plant? plant = blight.Plant;
        if (!IsValidBlightedPlant(blight, plant)) {
          blightTracker.Remove(blight);
          continue;
        }
        if (!IsPlantEligible(plant!)) {
          continue;
        }

        if (
          map.designationManager.DesignationOn(
            plant,
            DesignationDefOf.CutPlant
          ) != null
        ) {
          blightTracker.Remove(blight);
          continue;
        }

        map.designationManager.TryRemoveDesignationOn(
          plant,
          DesignationDefOf.HarvestPlant
        );
        map.designationManager.AddDesignation(
          new Designation(plant, DesignationDefOf.CutPlant)
        );
        blightTracker.Remove(blight);
        scratchMarkedPlants.Add(plant!);
      }

      if (
        scratchMarkedPlants.Count > 0
        && AutoCutBlightMod.Settings.NotifyOnAutoCut
      ) {
        Messages.Message(
          AutoCutBlightLocalization.Translate(
            "AutoCutBlight.AutoCutMessage",
            scratchMarkedPlants.Count
          ),
          new LookTargets(scratchMarkedPlants),
          MessageTypeDefOf.NeutralEvent
        );
      }

      scratchMarkedPlants.Clear();
      scratchDueBlights.Clear();
    }

    private bool IsPlantEligible(Plant plant) {
      IntVec3 cell = plant.Position;
      Zone? zone = map.zoneManager.ZoneAt(cell);
      if (zone is Zone_Growing growingZone && IsAutoCutEnabled(growingZone)) {
        return true;
      }

      List<Thing> things = map.thingGrid.ThingsListAtFast(cell);
      for (int i = 0; i < things.Count; i++) {
        if (
          things[i] is Building building
          && building is IPlantToGrowSettable
        ) {
          CompAutoCutBlight? comp = building.GetComp<CompAutoCutBlight>();
          if (comp != null && comp.AutoCutEnabled) {
            return true;
          }
        }
      }

      return false;
    }

    private void PruneInvalidBlights() {
      blightTracker.CopyKeysTo(scratchKeys);
      for (int i = 0; i < scratchKeys.Count; i++) {
        Blight blight = scratchKeys[i];
        if (!IsValidBlightedPlant(blight, blight?.Plant)) {
          blightTracker.Remove(blight!);
        }
      }
      scratchKeys.Clear();
    }

    private void PruneStaleZoneIds() {
      if (disabledZoneIds.Count == 0 || map.zoneManager == null) {
        return;
      }

      List<Zone> zones = map.zoneManager.AllZones;
      HashSet<int> activeZoneIds = new(zones.Count);
      for (int i = 0; i < zones.Count; i++) {
        activeZoneIds.Add(zones[i].ID);
      }
      disabledZoneIds.IntersectWith(activeZoneIds);
    }

    private static bool IsValidBlightedPlant(Blight? blight, Plant? plant) {
      if (blight == null || blight.Destroyed || !blight.Spawned) {
        return false;
      }
      return plant != null
        && !plant.Destroyed
        && plant.Spawned
        && plant.Blighted;
    }
  }
}
