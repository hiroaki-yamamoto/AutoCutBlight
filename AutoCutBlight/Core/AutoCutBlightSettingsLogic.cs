using System;

namespace AutoCutBlight.Core {
  /// <summary>
  /// Provides pure validation and conversion helpers for mod settings.
  /// </summary>
  public static class AutoCutBlightSettingsLogic {
    /// <summary>
    /// Minimum allowed delay in game ticks before marking blight.
    /// </summary>
    public const int MinCutDelayTicks = 10;

    /// <summary>
    /// Maximum allowed delay in game ticks before marking blight.
    /// </summary>
    public const int MaxCutDelayTicks = 180000;

    /// <summary>
    /// Default delay in game ticks before marking blight.
    /// </summary>
    public const int DefaultCutDelayTicks = 10;

    /// <summary>
    /// Default setting for showing auto-cut notification messages.
    /// </summary>
    public const bool DefaultNotifyOnAutoCut = true;

    /// <summary>
    /// Clamps a cut delay value to the valid range
    /// [<see cref="MinCutDelayTicks"/>, <see cref="MaxCutDelayTicks"/>].
    /// </summary>
    /// <param name="value">Raw delay value in ticks.</param>
    /// <returns>The clamped delay value in ticks.</returns>
    public static int ClampCutDelayTicks(int value) {
      return Math.Clamp(value, MinCutDelayTicks, MaxCutDelayTicks);
    }

    /// <summary>
    /// Converts a tick duration into in-game hours.
    /// </summary>
    /// <param name="ticks">Duration in game ticks.</param>
    /// <param name="ticksPerHour">Number of ticks per in-game hour.</param>
    /// <returns>
    /// Equivalent in-game hours, or <c>0f</c> if
    /// <paramref name="ticksPerHour"/> is not positive.
    /// </returns>
    public static float TicksToHours(int ticks, int ticksPerHour) {
      if (ticksPerHour <= 0) {
        return 0f;
      }
      return (float)ticks / ticksPerHour;
    }
  }
}
