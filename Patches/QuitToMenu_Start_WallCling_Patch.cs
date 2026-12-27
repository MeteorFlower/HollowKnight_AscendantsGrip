using HarmonyLib;

namespace HK_AscendantsGrip.Patches {
// Release the retained hero state before QuitToMenu destroys the DDOL hero.
[HarmonyPatch(typeof(QuitToMenu), "Start")]
internal static class QuitToMenu_Start_WallCling_Patch {
  private static void Prefix() { Core.WallClingController.Shutdown(); }
}
}
