using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Stores per-building blight auto-cut toggle state and exposes the command
  /// palette button for plant-growing facilities.
  /// </summary>
  public sealed class CompAutoCutBlight : ThingComp {
    private bool autoCutEnabled = true;

    /// <summary>
    /// Gets whether automatic blight cutting is enabled for this building.
    /// </summary>
    public bool AutoCutEnabled => autoCutEnabled;

    /// <summary>
    /// Sets whether automatic blight cutting is enabled and evaluates due
    /// blights immediately when toggled on.
    /// </summary>
    /// <param name="enabled">New toggle state.</param>
    public void SetAutoCutEnabled(bool enabled) {
      autoCutEnabled = enabled;
      if (enabled && parent != null && parent.Spawned) {
        MapComponent_AutoCutBlight.GetForMap(parent.Map)
          ?.EvaluateDueBlights(AutoCutBlightMod.Settings.CutDelayTicks);
      }
    }

    /// <inheritdoc/>
    public override void PostExposeData() {
      base.PostExposeData();
      Scribe_Values.Look(ref autoCutEnabled, "autoCutEnabled", true);
    }

    /// <inheritdoc/>
    public override IEnumerable<Gizmo> CompGetGizmosExtra() {
      foreach (Gizmo gizmo in base.CompGetGizmosExtra()) {
        yield return gizmo;
      }

      if (parent is IPlantToGrowSettable) {
        yield return new Command_AutoCutBlight(
          () => autoCutEnabled,
          SetAutoCutEnabled
        );
      }
    }
  }
}
