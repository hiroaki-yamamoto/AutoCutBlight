using System;
using System.Collections.Generic;
using System.Reflection;
using AutoCutBlight.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Multi-selectable toggle gizmo controlling automatic blight cutting on
  /// growing zones and plant-growing facilities.
  /// </summary>
  public sealed class Command_AutoCutBlight : Command_Toggle {
    /// <summary>
    /// Deterministic group key shared by all auto-cut blight toggle gizmos.
    /// </summary>
    public const int ToggleGroupKey = 0x41434254;

    private static Texture2D? cachedIcon;
    private static bool iconResolved;

    private readonly Action<bool> setState;
    private bool? resolvedTargetState;

    /// <summary>
    /// Creates a new toggle gizmo bound to a specific zone or facility.
    /// </summary>
    /// <param name="getState">
    /// Callback returning the current enabled state.
    /// </param>
    /// <param name="setState">Callback updating the enabled state.</param>
    public Command_AutoCutBlight(
      Func<bool> getState,
      Action<bool> setState
    ) {
      ArgumentNullException.ThrowIfNull(getState);
      ArgumentNullException.ThrowIfNull(setState);

      this.setState = setState;
      defaultLabel = AutoCutBlightLocalization.Translate(
        "AutoCutBlight.GizmoLabel"
      );
      defaultDesc = AutoCutBlightLocalization.Translate(
        "AutoCutBlight.GizmoDesc"
      );
      icon = GetCutAllBlightIcon();
      activateIfAmbiguous = true;
      groupKey = ToggleGroupKey;
      isActive = getState;
      toggleAction = () => setState(resolvedTargetState ?? !getState());
    }

    /// <inheritdoc/>
    public override void ProcessInput(Event ev) {
      resolvedTargetState = AutoCutBlightToggleLogic.ResolveGroupTargetState(
        EnumerateSelectedStates()
      );
      base.ProcessInput(ev);
    }

    /// <inheritdoc/>
    public override bool InheritInteractionsFrom(Gizmo other) {
      if (
        other is Command_AutoCutBlight otherCmd
        && otherCmd.resolvedTargetState.HasValue
      ) {
        bool targetState = otherCmd.resolvedTargetState.Value;
        bool changed = isActive() != targetState;
        resolvedTargetState = targetState;
        if (changed) {
          setState(targetState);
        }
        return changed;
      }
      return base.InheritInteractionsFrom(other);
    }

    private IEnumerable<bool> EnumerateSelectedStates() {
      List<object>? selected = Find.Selector?.SelectedObjects;
      if (selected == null || selected.Count == 0) {
        yield return isActive();
        yield break;
      }

      bool yieldedAny = false;
      for (int i = 0; i < selected.Count; i++) {
        object obj = selected[i];
        if (obj is Zone_Growing growingZone) {
          MapComponent_AutoCutBlight? mapComp =
            MapComponent_AutoCutBlight.GetForMap(growingZone.Map);
          yield return mapComp?.IsAutoCutEnabled(growingZone) ?? true;
          yieldedAny = true;
        } else if (obj is ThingWithComps thing) {
          CompAutoCutBlight? comp = thing.GetComp<CompAutoCutBlight>();
          if (comp != null) {
            yield return comp.AutoCutEnabled;
            yieldedAny = true;
          }
        }
      }

      if (!yieldedAny) {
        yield return isActive();
      }
    }

    private static Texture2D? GetCutAllBlightIcon() {
      if (iconResolved) {
        return cachedIcon;
      }
      iconResolved = true;

      // Plant.CutAllBlightTex is private in RimWorld 1.7, so read it once
      // via reflection on the Unity main thread with a safe fallback.
      FieldInfo? field = typeof(Plant).GetField(
        "CutAllBlightTex",
        BindingFlags.NonPublic | BindingFlags.Static
      );
      cachedIcon = field?.GetValue(null) as Texture2D;
      cachedIcon ??= BaseContent.BadTex;
      return cachedIcon;
    }
  }
}
