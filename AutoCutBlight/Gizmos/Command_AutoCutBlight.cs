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

    private const string CutAllBlightTexPath = "UI/Commands/CutAllBlight";
    private const string CutPlantsTexPath = "UI/Designators/CutPlants";

    private const int TargetStateUnset = -1;
    private const int TargetStateFalse = 0;
    private const int TargetStateTrue = 1;

    private static readonly Lock IconLock = new();
    private static Texture2D? cachedIcon;
    private static bool iconResolved;

    private readonly Action<bool> setState;
    private int resolvedTargetState = TargetStateUnset;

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
        AutoCutBlightLocalizationKeys.GizmoLabel
      );
      defaultDesc = AutoCutBlightLocalization.Translate(
        AutoCutBlightLocalizationKeys.GizmoDesc
      );
      icon = GetCutAllBlightIcon();
      activateIfAmbiguous = true;
      groupKey = ToggleGroupKey;
      isActive = getState;
      toggleAction = () => {
        int rawTarget = Volatile.Read(ref resolvedTargetState);
        bool target = rawTarget == TargetStateUnset
          ? !getState()
          : rawTarget == TargetStateTrue;
        setState(target);
      };
    }

    /// <inheritdoc/>
    public override void ProcessInput(Event ev) {
      bool target = AutoCutBlightToggleLogic.ResolveGroupTargetState(
        EnumerateSelectedStates()
      );
      Volatile.Write(
        ref resolvedTargetState,
        target ? TargetStateTrue : TargetStateFalse
      );
      base.ProcessInput(ev);
    }

    /// <inheritdoc/>
    public override bool InheritInteractionsFrom(Gizmo other) {
      if (other is Command_AutoCutBlight otherCmd) {
        int rawTarget = Volatile.Read(ref otherCmd.resolvedTargetState);
        if (rawTarget != TargetStateUnset) {
          bool targetState = rawTarget == TargetStateTrue;
          bool changed = isActive() != targetState;
          Volatile.Write(ref resolvedTargetState, rawTarget);
          if (changed) {
            setState(targetState);
          }
          return changed;
        }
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
      if (Volatile.Read(ref iconResolved)) {
        return Volatile.Read(ref cachedIcon);
      }

      lock (IconLock) {
        if (iconResolved) {
          return cachedIcon;
        }

        Texture2D? resolved =
          ContentFinder<Texture2D>.Get(
            CutAllBlightTexPath,
            reportFailure: false
          )
          ?? ContentFinder<Texture2D>.Get(
            CutPlantsTexPath,
            reportFailure: false
          )
          ?? BaseContent.BadTex;

        Volatile.Write(ref cachedIcon, resolved);
        Volatile.Write(ref iconResolved, true);
        return resolved;
      }
    }
  }
}
