using AutoCutBlight.Core;
using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Tracks per-map blight occurrence ticks, growing zone toggle states, and
  /// triggers automatic <see cref="DesignationDefOf.CutPlant"/> designations.
  /// </summary>
  public sealed class MapComponent_AutoCutBlight : MapComponent {
    // Lock acquisition order: evalLock -> zoneLock / tracker locks.
    private readonly Lock evalLock = new();
    private readonly Lock zoneLock = new();
    private readonly BlightDelayTracker<Blight> pendingBlights = new();
    private readonly BlightDelayTracker<Blight> deferredBlights = new();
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
      if (zone == null) {
        return false;
      }
      lock (zoneLock) {
        return !disabledZoneIds.Contains(zone.ID);
      }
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

      bool becameEnabled = false;
      lock (zoneLock) {
        if (enabled) {
          becameEnabled = disabledZoneIds.Remove(zone.ID);
        } else {
          disabledZoneIds.Add(zone.ID);
        }
      }

      if (becameEnabled) {
        EvaluateDueBlights(
          AutoCutBlightMod.Settings.CutDelayTicks,
          includeDeferred: true
        );
      }
    }

    /// <summary>
    /// Removes persisted toggle state when a zone is deregistered.
    /// </summary>
    /// <param name="zone">Deregistered zone.</param>
    public void NotifyZoneDeregistered(Zone? zone) {
      if (zone == null) {
        return;
      }
      lock (zoneLock) {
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

      if (!respawningAfterLoad) {
        deferredBlights.Remove(blight);
        pendingBlights.Record(blight, currentTick, overwriteExisting: true);
        return;
      }

      if (!deferredBlights.TryGetSpawnTick(blight, out _)) {
        pendingBlights.Record(blight, currentTick, overwriteExisting: false);
      }
    }

    /// <summary>
    /// Removes a despawned blight from pending and deferred tracking.
    /// </summary>
    /// <param name="blight">Despawned blight instance.</param>
    public void NotifyBlightDespawned(Blight? blight) {
      if (blight == null) {
        return;
      }
      pendingBlights.Remove(blight);
      deferredBlights.Remove(blight);
    }

    /// <inheritdoc/>
    public override void FinalizeInit() {
      base.FinalizeInit();
      lock (evalLock) {
        PruneStaleZoneIds();
        PruneInvalidBlightsLocked(pendingBlights);
        PruneInvalidBlightsLocked(deferredBlights);
      }
    }

    /// <inheritdoc/>
    public override void ExposeData() {
      base.ExposeData();

      lock (evalLock) {
        HashSet<int>? scribeDisabledZoneIds = null;

        if (Scribe.mode == LoadSaveMode.Saving) {
          PruneStaleZoneIds();
          PruneInvalidBlightsLocked(pendingBlights);
          PruneInvalidBlightsLocked(deferredBlights);

          lock (zoneLock) {
            scribeDisabledZoneIds = new HashSet<int>(disabledZoneIds);
          }

          scribeBlightTicks ??= new Dictionary<Blight, int>();
          pendingBlights.CopyEntriesTo(scribeBlightTicks);
          deferredBlights.AddEntriesTo(scribeBlightTicks);
        } else if (Scribe.mode != LoadSaveMode.LoadingVars) {
          lock (zoneLock) {
            scribeDisabledZoneIds = disabledZoneIds;
          }
        }

        Scribe_Collections.Look(
          ref scribeDisabledZoneIds,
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

        if (Scribe.mode == LoadSaveMode.LoadingVars) {
          lock (zoneLock) {
            disabledZoneIds = scribeDisabledZoneIds ?? new HashSet<int>();
          }
        } else if (Scribe.mode == LoadSaveMode.PostLoadInit) {
          lock (zoneLock) {
            disabledZoneIds ??= new HashSet<int>();
          }

          if (scribeBlightTicks != null) {
            pendingBlights.ReplaceAll(scribeBlightTicks);
            scribeBlightTicks.Clear();
          } else {
            pendingBlights.Clear();
          }
          deferredBlights.Clear();
          tmpBlightKeys?.Clear();
          tmpBlightValues?.Clear();
          PruneStaleZoneIds();
          PruneInvalidBlightsLocked(pendingBlights);
        } else if (Scribe.mode == LoadSaveMode.Saving) {
          scribeBlightTicks?.Clear();
        }
      }
    }

    /// <inheritdoc/>
    public override void MapComponentTick() {
      int currentTick = GenTicks.TicksGame;
      int delayTicks = AutoCutBlightMod.Settings.CutDelayTicks;
      bool includeDeferred =
        (currentTick % GenTicks.TickRareInterval) == 0
        && deferredBlights.Count > 0;

      if (
        !pendingBlights.HasDue(currentTick, delayTicks)
        && !includeDeferred
      ) {
        return;
      }

      EvaluateDueBlights(delayTicks, includeDeferred);
    }

    /// <summary>
    /// Evaluates tracked blights against <paramref name="delayTicks"/> and
    /// designates eligible blighted plants for cutting.
    /// </summary>
    /// <param name="delayTicks">Configured cut delay in game ticks.</param>
    /// <param name="includeDeferred">
    /// Whether to also re-evaluate previously ineligible due blights.
    /// </param>
    public void EvaluateDueBlights(
      int delayTicks,
      bool includeDeferred = true
    ) {
      int currentTick = GenTicks.TicksGame;
      bool hasPendingDue = pendingBlights.HasDue(currentTick, delayTicks);
      bool hasDeferredDue =
        includeDeferred && deferredBlights.HasDue(currentTick, delayTicks);
      if (!hasPendingDue && !hasDeferredDue) {
        return;
      }

      lock (evalLock) {
        scratchMarkedPlants.Clear();

        if (
          includeDeferred
          && deferredBlights.HasDue(currentTick, delayTicks)
        ) {
          ProcessTrackerLocked(
            deferredBlights,
            currentTick,
            delayTicks,
            deferWhenIneligible: false
          );
        }

        if (pendingBlights.HasDue(currentTick, delayTicks)) {
          ProcessTrackerLocked(
            pendingBlights,
            currentTick,
            delayTicks,
            deferWhenIneligible: true
          );
        }

        if (
          scratchMarkedPlants.Count > 0
          && AutoCutBlightMod.Settings.NotifyOnAutoCut
        ) {
          Messages.Message(
            AutoCutBlightLocalization.Translate(
              AutoCutBlightLocalizationKeys.AutoCutMessage,
              scratchMarkedPlants.Count
            ),
            new LookTargets(scratchMarkedPlants),
            MessageTypeDefOf.NeutralEvent
          );
        }

        scratchMarkedPlants.Clear();
        scratchDueBlights.Clear();
      }
    }

    private void ProcessTrackerLocked(
      BlightDelayTracker<Blight> tracker,
      int currentTick,
      int delayTicks,
      bool deferWhenIneligible
    ) {
      tracker.CollectDue(currentTick, delayTicks, scratchDueBlights);
      for (int i = 0; i < scratchDueBlights.Count; i++) {
        Blight blight = scratchDueBlights[i];
        Plant? plant = blight.Plant;
        if (!IsValidBlightedPlant(blight, plant)) {
          tracker.Remove(blight);
          continue;
        }

        if (!IsPlantEligible(plant!)) {
          if (
            deferWhenIneligible
            && tracker.TryRemove(blight, out int spawnTick)
          ) {
            deferredBlights.Record(
              blight,
              spawnTick,
              overwriteExisting: false
            );
          }
          continue;
        }

        if (
          map.designationManager.DesignationOn(
            plant,
            DesignationDefOf.CutPlant
          ) != null
        ) {
          tracker.Remove(blight);
          continue;
        }

        map.designationManager.TryRemoveDesignationOn(
          plant,
          DesignationDefOf.HarvestPlant
        );
        map.designationManager.AddDesignation(
          new Designation(plant, DesignationDefOf.CutPlant)
        );
        tracker.Remove(blight);
        scratchMarkedPlants.Add(plant!);
      }
    }

    private bool IsPlantEligible(Plant plant) {
      IntVec3 cell = plant.Position;
      Zone? zone = map.zoneManager?.ZoneAt(cell);
      if (zone is Zone_Growing growingZone && IsAutoCutEnabled(growingZone)) {
        return true;
      }

      List<Thing>? things = map.thingGrid?.ThingsListAtFast(cell);
      if (things == null) {
        return false;
      }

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

    private void PruneInvalidBlightsLocked(
      BlightDelayTracker<Blight> tracker
    ) {
      if (tracker.Count == 0) {
        return;
      }
      tracker.CopyKeysTo(scratchKeys);
      for (int i = 0; i < scratchKeys.Count; i++) {
        Blight blight = scratchKeys[i];
        if (!IsValidBlightedPlant(blight, blight?.Plant)) {
          tracker.Remove(blight!);
        }
      }
      scratchKeys.Clear();
    }

    private void PruneStaleZoneIds() {
      if (map.zoneManager == null) {
        return;
      }

      lock (zoneLock) {
        if (disabledZoneIds.Count == 0) {
          return;
        }

        List<Zone> zones = map.zoneManager.AllZones;
        HashSet<int> activeZoneIds = new(zones.Count);
        for (int i = 0; i < zones.Count; i++) {
          activeZoneIds.Add(zones[i].ID);
        }
        disabledZoneIds.IntersectWith(activeZoneIds);
      }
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
