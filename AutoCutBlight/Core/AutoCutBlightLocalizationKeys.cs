namespace AutoCutBlight.Core {
  /// <summary>
  /// Central registry of keyed translation identifiers used by AutoCutBlight.
  /// </summary>
  public static class AutoCutBlightLocalizationKeys {
    /// <summary>Mod settings category title key.</summary>
    public const string SettingsTitle = "AutoCutBlight.SettingsTitle";

    /// <summary>Cut delay numeric input label key.</summary>
    public const string CutDelayLabel = "AutoCutBlight.CutDelayLabel";

    /// <summary>Cut delay numeric input tooltip key.</summary>
    public const string CutDelayTooltip = "AutoCutBlight.CutDelayTooltip";

    /// <summary>Ticks-per-hour informational note key.</summary>
    public const string TicksPerHourInfo = "AutoCutBlight.TicksPerHourInfo";

    /// <summary>Cut delay range and default sub-label key.</summary>
    public const string CutDelayRangeNote = "AutoCutBlight.CutDelayRangeNote";

    /// <summary>Auto-cut notification checkbox label key.</summary>
    public const string NotifyOnAutoCutLabel =
      "AutoCutBlight.NotifyOnAutoCutLabel";

    /// <summary>Auto-cut notification checkbox tooltip key.</summary>
    public const string NotifyOnAutoCutTooltip =
      "AutoCutBlight.NotifyOnAutoCutTooltip";

    /// <summary>In-game auto-cut notification message key.</summary>
    public const string AutoCutMessage = "AutoCutBlight.AutoCutMessage";

    /// <summary>Toggle command gizmo label key.</summary>
    public const string GizmoLabel = "AutoCutBlight.GizmoLabel";

    /// <summary>Toggle command gizmo description key.</summary>
    public const string GizmoDesc = "AutoCutBlight.GizmoDesc";

    /// <summary>
    /// All keyed translation identifiers required across language files.
    /// </summary>
    public static readonly IReadOnlyList<string> AllKeys = [
      SettingsTitle,
      CutDelayLabel,
      CutDelayTooltip,
      TicksPerHourInfo,
      CutDelayRangeNote,
      NotifyOnAutoCutLabel,
      NotifyOnAutoCutTooltip,
      AutoCutMessage,
      GizmoLabel,
      GizmoDesc
    ];
  }
}
