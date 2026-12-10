using AutoCutBlight.Core;
using Xunit;

namespace AutoCutBlight.Tests {
  /// <summary>
  /// Unit tests for <see cref="AutoCutBlightToggleLogic"/>.
  /// </summary>
  public sealed class AutoCutBlightToggleLogicTests {
    [Fact]
    public void ResolveGroupTargetState_AllEnabled_ReturnsFalse() {
      bool target = AutoCutBlightToggleLogic.ResolveGroupTargetState(
        new[] { true, true, true }
      );
      Assert.False(target);
    }

    [Fact]
    public void ResolveGroupTargetState_AllDisabled_ReturnsTrue() {
      bool target = AutoCutBlightToggleLogic.ResolveGroupTargetState(
        new[] { false, false }
      );
      Assert.True(target);
    }

    [Fact]
    public void ResolveGroupTargetState_MixedStates_ReturnsTrue() {
      Assert.True(
        AutoCutBlightToggleLogic.ResolveGroupTargetState(
          new[] { true, false, true }
        )
      );
      Assert.True(
        AutoCutBlightToggleLogic.ResolveGroupTargetState(
          new[] { false, true }
        )
      );
    }

    [Fact]
    public void ResolveGroupTargetState_Empty_ReturnsTrue() {
      bool target = AutoCutBlightToggleLogic.ResolveGroupTargetState(
        System.Array.Empty<bool>()
      );
      Assert.True(target);
    }
  }
}
