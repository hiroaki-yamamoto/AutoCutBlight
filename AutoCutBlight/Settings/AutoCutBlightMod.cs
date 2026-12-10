using AutoCutBlight.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// RimWorld mod entry point managing settings UI and persistence.
  /// </summary>
  public sealed class AutoCutBlightMod : Mod {
    private static AutoCutBlightSettings? settings;
    private string? cutDelayBuffer;

    /// <summary>
    /// Gets the active settings instance.
    /// </summary>
    public static AutoCutBlightSettings Settings =>
      settings ??= new AutoCutBlightSettings();

    /// <summary>
    /// Initializes the mod and loads persisted settings.
    /// </summary>
    /// <param name="content">RimWorld mod content pack metadata.</param>
    public AutoCutBlightMod(ModContentPack content) : base(content) {
      settings = GetSettings<AutoCutBlightSettings>();
      settings.Clamp();
      cutDelayBuffer = settings.CutDelayTicks.ToString();
    }

    /// <inheritdoc/>
    public override string SettingsCategory() {
      return "AutoCutBlight.SettingsTitle".Translate();
    }

    /// <inheritdoc/>
    public override void WriteSettings() {
      Settings.Clamp();
      cutDelayBuffer = Settings.CutDelayTicks.ToString();
      base.WriteSettings();
    }

    /// <inheritdoc/>
    public override void DoSettingsWindowContents(Rect inRect) {
      AutoCutBlightSettings current = Settings;
      cutDelayBuffer ??= current.CutDelayTicks.ToString();

      Listing_Standard listing = new();
      listing.Begin(inRect);

      listing.Label(
        "AutoCutBlight.TicksPerHourInfo".Translate(GenDate.TicksPerHour)
      );
      listing.Gap(6f);

      listing.Label(
        "AutoCutBlight.CutDelayLabel".Translate(),
        tooltip: "AutoCutBlight.CutDelayTooltip".Translate()
      );

      int delayTicks = current.CutDelayTicks;
      listing.TextFieldNumeric(
        ref delayTicks,
        ref cutDelayBuffer,
        AutoCutBlightSettingsLogic.MinCutDelayTicks,
        AutoCutBlightSettingsLogic.MaxCutDelayTicks
      );
      current.CutDelayTicks = delayTicks;

      float hours = AutoCutBlightSettingsLogic.TicksToHours(
        current.CutDelayTicks,
        GenDate.TicksPerHour
      );
      listing.SubLabel(
        $"{"AutoCutBlight.CutDelayRangeNote".Translate()} ({hours:0.##} h)",
        1f
      );

      listing.Gap(12f);

      bool notify = current.NotifyOnAutoCut;
      listing.CheckboxLabeled(
        "AutoCutBlight.NotifyOnAutoCutLabel".Translate(),
        ref notify,
        "AutoCutBlight.NotifyOnAutoCutTooltip".Translate()
      );
      current.NotifyOnAutoCut = notify;

      listing.End();
    }
  }
}
