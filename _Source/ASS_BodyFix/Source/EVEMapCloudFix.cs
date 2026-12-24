using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // EVE R5's early map-parting implementation has no public configuration
    // switch. Bind only that implementation; EVE is an optional dependency.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class EVEMapCloudFix : MonoBehaviour
    {
        private const string HarmonyId = "AfterSolarSystem.ASS_BodyFix.EVEMapClouds";
        private static bool installed;

        public void Awake()
        {
            if (installed) return;
            Harmony harmony = null;
            try
            {
                if (!Requested()) return;
                Type clouds = AccessTools.TypeByName("Atmosphere.Clouds2D");
                if (clouds == null) return;
                Type volume = AccessTools.TypeByName("Atmosphere.CloudsRaymarchedVolume");
                Type quality = AccessTools.TypeByName("Atmosphere.RaymarchedCloudsQualityManager");
                // Ordinary EVE also has Clouds2D and legacy particle clouds.
                // Require the actual raymarched engine in the same assembly;
                // texture-pack folders do not identify which EVE build is loaded.
                if (volume == null || quality == null || volume.Assembly != clouds.Assembly ||
                    quality.Assembly != clouds.Assembly) return;
                MethodInfo target = AccessTools.Method(clouds, "SetMapViewPartingShaderProperties",
                    new[] { typeof(Material), typeof(int), typeof(Vector3) });
                ParameterInfo[] parameters = target == null ? null : target.GetParameters();
                // Reflection's default binder can widen int to float. Require
                // exact parameter types before binding Harmony's ref int prefix.
                if (target == null || target.IsStatic || target.ReturnType != typeof(void) ||
                    parameters.Length != 3 || parameters[0].ParameterType != typeof(Material) ||
                    parameters[1].ParameterType != typeof(int) || parameters[2].ParameterType != typeof(Vector3))
                {
                    Debug.LogWarning("[ASS_BodyFix] EVE map-parting API differs; compatibility hook skipped. " +
                        "Newer EVE builds may provide the native mapViewCloudFade setting.");
                    return;
                }
                harmony = new Harmony(HarmonyId);
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(EVEMapCloudFix), nameof(BeforePartingProperties)));
                installed = true;
                Debug.Log("[ASS_BodyFix] EVE map cloud parting disabled; cloud and scaled-shadow materials retain full coverage.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchAll(HarmonyId);
                Debug.LogWarning("[ASS_BodyFix] EVE map cloud compatibility hook failed: " + ex);
            }
        }

        internal static bool Requested()
        {
            ConfigNode[] nodes = GameDatabase.Instance == null ? null : GameDatabase.Instance.GetConfigNodes("ASS_BODYFIX_EVE");
            if (nodes == null || nodes.Length == 0) return true;
            if (nodes.Length != 1)
            {
                Debug.LogWarning("[ASS_BodyFix] Multiple ASS_BODYFIX_EVE nodes; map cloud hook skipped.");
                return false;
            }
            string value = nodes[0].GetValue("disableMapCloudParting");
            if (value == null) return true;
            bool disabled;
            if (bool.TryParse(value, out disabled)) return disabled;
            Debug.LogWarning("[ASS_BodyFix] Invalid disableMapCloudParting value; map cloud hook skipped.");
            return false;
        }

        // EVE calls the original helper for both the cloud material and its
        // scaled shadow projector. Keep it running so it writes 0 and clears any
        // previously enabled state. Do not skip cloud rendering or edit textures.
        public static void BeforePartingProperties(ref int __1)
        {
            __1 = 0;
        }
    }
}
