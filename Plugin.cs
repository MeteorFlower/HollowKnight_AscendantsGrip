using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HK_AscendantsGrip.Core;

namespace HK_AscendantsGrip {
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin {
  internal const string PluginGuid = "local.hk.ascendantsgrip";
  internal const string PluginName = "Ascendant's Grip";
  internal const string PluginVersion = "1.0.0";

  internal static ManualLogSource Log;

  private Harmony _harmony;

  private void Awake() {
    Log = Logger;
    _harmony = new Harmony(PluginGuid);
    _harmony.PatchAll();
    Log.LogInfo("Ascendant's Grip loaded.");
  }

  private void OnDestroy() {
    try {
      WallClingController.Shutdown();
    } finally {
      try {
        _harmony?.UnpatchSelf();
      } finally {
        _harmony = null;
        WallClingSound.Shutdown();
      }
    }
  }
}
}
