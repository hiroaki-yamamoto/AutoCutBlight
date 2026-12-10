using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Harmony patches integrating AutoCutBlight with RimWorld zones and
  /// blight lifecycle events.
  /// </summary>
  internal static class AutoCutBlightPatches {
    [HarmonyPatch(typeof(Zone_Growing), nameof(Zone_Growing.GetGizmos))]
    internal static class ZoneGrowingGetGizmosPatch {
      [HarmonyPostfix]
      private static IEnumerable<Gizmo> Postfix(
        IEnumerable<Gizmo> __result,
        Zone_Growing __instance
      ) {
        foreach (Gizmo gizmo in __result) {
          yield return gizmo;
        }

        MapComponent_AutoCutBlight? mapComp =
          MapComponent_AutoCutBlight.GetForMap(__instance.Map);
        if (mapComp != null) {
          yield return new Command_AutoCutBlight(
            () => mapComp.IsAutoCutEnabled(__instance),
            enabled => mapComp.SetAutoCutEnabled(__instance, enabled)
          );
        }
      }
    }

    [HarmonyPatch(typeof(Zone), nameof(Zone.Deregister))]
    internal static class ZoneDeregisterPatch {
      [HarmonyPrefix]
      private static void Prefix(Zone __instance) {
        MapComponent_AutoCutBlight.GetForMap(__instance.Map)
          ?.NotifyZoneDeregistered(__instance);
      }
    }

    [HarmonyPatch(typeof(Blight), nameof(Blight.SpawnSetup))]
    internal static class BlightSpawnSetupPatch {
      [HarmonyPostfix]
      private static void Postfix(
        Blight __instance,
        Map map,
        bool respawningAfterLoad
      ) {
        MapComponent_AutoCutBlight.GetForMap(map)?.NotifyBlightSpawned(
          __instance,
          GenTicks.TicksGame,
          respawningAfterLoad
        );
      }
    }

    // Blight inherits Thing.DeSpawn without overriding it, so patch
    // Thing.DeSpawn in Prefix while blight.Map is still valid.
    [HarmonyPatch(typeof(Thing), nameof(Thing.DeSpawn))]
    internal static class BlightDeSpawnPatch {
      [HarmonyPrefix]
      private static void Prefix(Thing __instance) {
        if (__instance is Blight blight) {
          MapComponent_AutoCutBlight.GetForMap(blight.Map)
            ?.NotifyBlightDespawned(blight);
        }
      }
    }
  }
}
