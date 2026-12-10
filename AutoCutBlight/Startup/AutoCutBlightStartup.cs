using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Performs startup initialization: applies Harmony patches and injects
  /// <see cref="CompProperties_AutoCutBlight"/> into all plant-growing
  /// building definitions.
  /// </summary>
  [StaticConstructorOnStartup]
  public static class AutoCutBlightStartup {
    private const string HarmonyId = "HiroakiYamamoto.AutoCutBlight";

    static AutoCutBlightStartup() {
      Harmony harmony = new(HarmonyId);
      harmony.PatchAll(typeof(AutoCutBlightStartup).Assembly);
      InjectPlantGrowerComps();
    }

    private static void InjectPlantGrowerComps() {
      List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
      for (int i = 0; i < defs.Count; i++) {
        ThingDef def = defs[i];
        if (!IsPlantGrowingBuilding(def)) {
          continue;
        }

        def.comps ??= new List<CompProperties>();
        if (HasAutoCutComp(def.comps)) {
          continue;
        }

        def.comps.Add(new CompProperties_AutoCutBlight());
      }
    }

    private static bool IsPlantGrowingBuilding(ThingDef def) {
      if (def.thingClass == null) {
        return false;
      }
      return typeof(Building).IsAssignableFrom(def.thingClass)
        && typeof(IPlantToGrowSettable).IsAssignableFrom(def.thingClass);
    }

    private static bool HasAutoCutComp(List<CompProperties> comps) {
      for (int i = 0; i < comps.Count; i++) {
        CompProperties? comp = comps[i];
        if (
          comp != null
          && (
            comp is CompProperties_AutoCutBlight
            || comp.compClass == typeof(CompAutoCutBlight)
          )
        ) {
          return true;
        }
      }
      return false;
    }
  }
}
