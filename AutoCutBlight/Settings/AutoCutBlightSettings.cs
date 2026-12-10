using AutoCutBlight.Core;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Persistent mod settings for AutoCutBlight.
  /// </summary>
  public sealed class AutoCutBlightSettings : ModSettings {
    private int cutDelayTicks =
      AutoCutBlightSettingsLogic.DefaultCutDelayTicks;

    private bool notifyOnAutoCut =
      AutoCutBlightSettingsLogic.DefaultNotifyOnAutoCut;

    /// <summary>
    /// Gets or sets the delay in game ticks from blight occurrence until a
    /// blighted plant is marked for cutting. Values are clamped to
    /// [<see cref="AutoCutBlightSettingsLogic.MinCutDelayTicks"/>,
    /// <see cref="AutoCutBlightSettingsLogic.MaxCutDelayTicks"/>].
    /// </summary>
    public int CutDelayTicks {
      get => Volatile.Read(ref cutDelayTicks);
      set => Volatile.Write(
        ref cutDelayTicks,
        AutoCutBlightSettingsLogic.ClampCutDelayTicks(value)
      );
    }

    /// <summary>
    /// Gets or sets whether an in-game notification message is shown when
    /// blighted plants are automatically designated for cutting.
    /// </summary>
    public bool NotifyOnAutoCut {
      get => Volatile.Read(ref notifyOnAutoCut);
      set => Volatile.Write(ref notifyOnAutoCut, value);
    }

    /// <summary>
    /// Clamps stored settings values to their valid bounds.
    /// </summary>
    public void Clamp() {
      CutDelayTicks = CutDelayTicks;
    }

    /// <inheritdoc/>
    public override void ExposeData() {
      base.ExposeData();

      int delay = CutDelayTicks;
      bool notify = NotifyOnAutoCut;

      Scribe_Values.Look(
        ref delay,
        "cutDelayTicks",
        AutoCutBlightSettingsLogic.DefaultCutDelayTicks
      );
      Scribe_Values.Look(
        ref notify,
        "notifyOnAutoCut",
        AutoCutBlightSettingsLogic.DefaultNotifyOnAutoCut
      );

      CutDelayTicks = delay;
      NotifyOnAutoCut = notify;
    }
  }
}
