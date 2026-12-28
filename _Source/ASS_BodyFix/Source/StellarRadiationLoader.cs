using System;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class StellarRadiationLoader : MonoBehaviour
    {
        private const string HarmonyId = "AfterSolarSystem.ASS_BodyFix.StellarRadiation";
        private static bool installed;

        public void Awake()
        {
            if (installed) return;
            Harmony harmony = null;
            try
            {
                ConfigNode[] nodes = GameDatabase.Instance == null ? null :
                    GameDatabase.Instance.GetConfigNodes("ASS_BODYFIX_STELLAR_RADIATION");
                if (!StellarLuminosityModel.Configure(nodes)) return;
                harmony = new Harmony(HarmonyId);
                StellarFluxDistancePatch.Install(harmony);
                StellarLuminosityModel.Install(harmony);
                installed = true;
                Debug.Log("[ASS_BodyFix] Stellar radiation installed: centre-distance attenuation, " +
                    "photosphere boundary, and configured effective-temperature luminosities.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchAll(HarmonyId);
                Debug.LogError("[ASS_BodyFix] Stellar radiation compatibility check failed; " +
                    "all hooks for this feature were removed. " + ex);
            }
        }
    }
}
