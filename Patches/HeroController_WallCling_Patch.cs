using HarmonyLib;

namespace HK_AscendantsGrip.Patches {
// HeroController.Update and FixedUpdate are private, so the patch targets them
// by name.
[HarmonyPatch(typeof(HeroController), "Update")]
internal static class HeroController_Update_WallCling_Patch {
  private static void Postfix(HeroController __instance) {
    Core.WallClingController.Update(__instance);
  }
}

[HarmonyPatch(typeof(HeroController), "FixedUpdate")]
internal static class HeroController_FixedUpdate_WallCling_Patch {
  private static void Postfix(HeroController __instance) {
    Core.WallClingController.FixedUpdate(__instance);
  }
}

[HarmonyPatch(typeof(HeroController), nameof(HeroController.AffectedByGravity))]
internal static class HeroController_AffectedByGravity_WallCling_Patch {
  private static void Prefix(HeroController __instance) {
    Core.WallClingController.OnAffectedByGravity(__instance);
  }
}
}
