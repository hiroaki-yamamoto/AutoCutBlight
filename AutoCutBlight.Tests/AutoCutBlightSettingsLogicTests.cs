using AutoCutBlight.Core;
using Xunit;

namespace AutoCutBlight.Tests {
  /// <summary>
  /// Unit tests for <see cref="AutoCutBlightSettingsLogic"/>.
  /// </summary>
  public sealed class AutoCutBlightSettingsLogicTests {
    [Fact]
    public void Defaults_MatchSpecification() {
      Assert.Equal(10, AutoCutBlightSettingsLogic.MinCutDelayTicks);
      Assert.Equal(180000, AutoCutBlightSettingsLogic.MaxCutDelayTicks);
      Assert.Equal(10, AutoCutBlightSettingsLogic.DefaultCutDelayTicks);
      Assert.True(AutoCutBlightSettingsLogic.DefaultNotifyOnAutoCut);
    }

    [Theory]
    [InlineData(-100, 10)]
    [InlineData(0, 10)]
    [InlineData(9, 10)]
    [InlineData(10, 10)]
    [InlineData(2500, 2500)]
    [InlineData(180000, 180000)]
    [InlineData(180001, 180000)]
    [InlineData(999999, 180000)]
    public void ClampCutDelayTicks_EnforcesBounds(int input, int expected) {
      int actual = AutoCutBlightSettingsLogic.ClampCutDelayTicks(input);
      Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(2500, 2500, 1f)]
    [InlineData(5000, 2500, 2f)]
    [InlineData(10, 2500, 0.004f)]
    [InlineData(180000, 2500, 72f)]
    [InlineData(1000, 0, 0f)]
    [InlineData(1000, -10, 0f)]
    public void TicksToHours_ConvertsSafely(
      int ticks,
      int ticksPerHour,
      float expected
    ) {
      float actual = AutoCutBlightSettingsLogic.TicksToHours(
        ticks,
        ticksPerHour
      );
      Assert.Equal(expected, actual, 4);
    }
  }
}
