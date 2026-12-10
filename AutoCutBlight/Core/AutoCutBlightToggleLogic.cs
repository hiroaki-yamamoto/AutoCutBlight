using System;
using System.Collections.Generic;

namespace AutoCutBlight.Core {
  /// <summary>
  /// Resolves uniform target toggle states for multi-selected facilities.
  /// </summary>
  public static class AutoCutBlightToggleLogic {
    /// <summary>
    /// Determines the uniform target state when toggling a grouped command.
    /// Returns <c>false</c> only when at least one facility is selected and
    /// all selected facilities are currently enabled; otherwise returns
    /// <c>true</c>.
    /// </summary>
    /// <param name="selectedStates">
    /// Current enabled states of all selected facilities.
    /// </param>
    /// <returns>Uniform target state to apply across the group.</returns>
    public static bool ResolveGroupTargetState(
      IEnumerable<bool> selectedStates
    ) {
      ArgumentNullException.ThrowIfNull(selectedStates);
      bool hasAny = false;
      foreach (bool isEnabled in selectedStates) {
        hasAny = true;
        if (!isEnabled) {
          return true;
        }
      }
      return !hasAny;
    }
  }
}
