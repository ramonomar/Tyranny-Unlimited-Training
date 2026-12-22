using System;
using BepInEx;
using HarmonyLib;

namespace UnlimitedTraining
{
    [BepInPlugin(PluginId, "Unlimited Training", "1.0.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string PluginId = "tyranny.unlimitedtraining";

        private void Awake()
        {
            var harmony = new Harmony(PluginId);
            try
            {
                harmony.PatchAll(typeof(TrainingPatches));
                Logger.LogInfo("Unlimited skill training is active. Costs and trainer limits are unchanged.");
            }
            catch (Exception error)
            {
                Logger.LogError("Failed to apply Unlimited Training. Reverting its patches.\n" + error);
                harmony.UnpatchSelf();
            }
        }
    }
}
