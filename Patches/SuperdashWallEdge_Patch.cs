using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;

namespace HK_AscendantsGrip.Patches {
internal static class SuperdashWallChargeCheck {
  internal static bool ShouldRunOriginal(BoolTest action) {
    if (action == null || action.Fsm == null || action.State == null) {
      return true;
    }
    if (action.Fsm.Name != "Superdash" || action.State.Name != "Wall Charge") {
      return true;
    }
    FsmBool variable = action.boolVariable;
    return variable == null || variable.Name != "SD Check Bot";
  }
}

[HarmonyPatch(typeof(BoolTest), nameof(BoolTest.OnEnter))]
internal static class BoolTest_OnEnter_SuperdashWallEdge_Patch {
  private static bool Prefix(BoolTest __instance) {
    return SuperdashWallChargeCheck.ShouldRunOriginal(__instance);
  }
}

[HarmonyPatch(typeof(BoolTest), nameof(BoolTest.OnUpdate))]
internal static class BoolTest_OnUpdate_SuperdashWallEdge_Patch {
  private static bool Prefix(BoolTest __instance) {
    return SuperdashWallChargeCheck.ShouldRunOriginal(__instance);
  }
}
}
