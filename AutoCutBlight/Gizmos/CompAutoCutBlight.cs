using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Stores per-building blight auto-cut toggle state and exposes the command
  /// palette button for plant-growing facilities.
  /// </summary>
  public sealed class CompAutoCutBlight : ThingComp {
    private int autoCutEnabled = 1;

    /// <summary>
    /// Gets whether automatic blight cutting is enabled for this building.
    /// </summary>
    public bool AutoCutEnabled => Volatile.Read(ref autoCutEnabled) != 0;

    /// <summary>
    /// Sets whether automatic blight cutting is enabled and evaluates due
    /// blights immediately when toggled on.
    /// </summary>
    /// <param name="enabled">New toggle state.</param>
    public void SetAutoCutEnabled(bool enabled) {
      bool wasEnabled =
        Interlocked.Exchange(ref autoCutEnabled, enabled ? 1 : 0) != 0;
      if (enabled && !wasEnabled && parent != null && parent.Spawned) {
        MapComponent_AutoCutBlight.GetForMap(parent.Map)
          ?.EvaluateDueBlights(
            AutoCutBlightMod.Settings.CutDelayTicks,
            includeDeferred: true
          );
      }
    }

    /// <inheritdoc/>
    public override void PostExposeData() {
      base.PostExposeData();
      bool enabled = AutoCutEnabled;
      Scribe_Values.Look(ref enabled, "autoCutEnabled", true);
      Volatile.Write(ref autoCutEnabled, enabled ? 1 : 0);
    }

    /// <inheritdoc/>
    public override IEnumerable<Gizmo> CompGetGizmosExtra() {
      foreach (Gizmo gizmo in base.CompGetGizmosExtra()) {
        yield return gizmo;
      }

      if (parent is IPlantToGrowSettable) {
        yield return new Command_AutoCutBlight(
          () => AutoCutEnabled,
          SetAutoCutEnabled
        );
      }
    }
  }
}
