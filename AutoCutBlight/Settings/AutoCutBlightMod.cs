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

    private readonly Lock uiLock = new();
    private string? cutDelayBuffer;

    /// <summary>
    /// Gets the active settings instance.
    /// </summary>
    public static AutoCutBlightSettings Settings {
      get {
        AutoCutBlightSettings? current = Volatile.Read(ref settings);
        if (current != null) {
          return current;
        }
        AutoCutBlightSettings created = new();
        return Interlocked.CompareExchange(ref settings, created, null)
          ?? created;
      }
    }

    /// <summary>
    /// Initializes the mod and loads persisted settings.
    /// </summary>
    /// <param name="content">RimWorld mod content pack metadata.</param>
    public AutoCutBlightMod(ModContentPack content) : base(content) {
      AutoCutBlightLocalization.Initialize(content?.RootDir);
      AutoCutBlightSettings loaded = GetSettings<AutoCutBlightSettings>();
      loaded.Clamp();
      Volatile.Write(ref settings, loaded);
      lock (uiLock) {
        cutDelayBuffer = loaded.CutDelayTicks.ToString();
      }
    }

    /// <inheritdoc/>
    public override string SettingsCategory() {
      return AutoCutBlightLocalization.Translate(
        AutoCutBlightLocalizationKeys.SettingsTitle
      );
    }

    /// <inheritdoc/>
    public override void WriteSettings() {
      AutoCutBlightSettings current = Settings;
      current.Clamp();
      lock (uiLock) {
        cutDelayBuffer = current.CutDelayTicks.ToString();
      }
      base.WriteSettings();
    }

    /// <inheritdoc/>
    public override void DoSettingsWindowContents(Rect inRect) {
      AutoCutBlightSettings current = Settings;

      lock (uiLock) {
        cutDelayBuffer ??= current.CutDelayTicks.ToString();

        Listing_Standard listing = new();
        listing.Begin(inRect);

        listing.Label(
          AutoCutBlightLocalization.Translate(
            AutoCutBlightLocalizationKeys.TicksPerHourInfo,
            GenDate.TicksPerHour
          )
        );
        listing.Gap(6f);

        listing.Label(
          AutoCutBlightLocalization.Translate(
            AutoCutBlightLocalizationKeys.CutDelayLabel
          ),
          tooltip: AutoCutBlightLocalization.Translate(
            AutoCutBlightLocalizationKeys.CutDelayTooltip
          )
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
        string rangeNote = AutoCutBlightLocalization.Translate(
          AutoCutBlightLocalizationKeys.CutDelayRangeNote
        );
        listing.SubLabel($"{rangeNote} ({hours:0.##} h)", 1f);

        listing.Gap(12f);

        bool notify = current.NotifyOnAutoCut;
        listing.CheckboxLabeled(
          AutoCutBlightLocalization.Translate(
            AutoCutBlightLocalizationKeys.NotifyOnAutoCutLabel
          ),
          ref notify,
          AutoCutBlightLocalization.Translate(
            AutoCutBlightLocalizationKeys.NotifyOnAutoCutTooltip
          )
        );
        current.NotifyOnAutoCut = notify;

        listing.End();
      }
    }
  }
}
