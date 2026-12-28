using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ASSBodyFix
{
    // EVE copies the first scaled material's _MainTex only when Apply is pressed
    // or the layer is first created. Kopernicus can replace it on any later load.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class EVEMarsCityLightsLoader : MonoBehaviour
    {
        internal static bool InGame()
        {
            var scene = HighLogic.LoadedScene;
            return scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT ||
                   scene == GameScenes.SPACECENTER;
        }

        // Read the current ASS body folder from the EVE node. KSP texture URLs
        // are extensionless. Accept only the expected ASS mask on this body.
        internal static string OverlayFolder(ConfigNode[] configs, string body, string mask)
        {
            const string root = "AfterSolarSystem/Textures/_EVE/";
            if (configs == null) return null;
            string suffix = "/" + mask;
            foreach (var cfg in configs)
            {
                foreach (var obj in cfg.GetNodes("OBJECT"))
                {
                    if (obj.GetValue("body") != body) continue;
                    var tex = obj.GetNode("cityLightsMaterial")?.GetNode("_CityOverlayTex");
                    var url = tex?.GetValue("value");
                    if (url == null || !url.StartsWith(root, StringComparison.Ordinal) ||
                        !url.EndsWith(suffix, StringComparison.Ordinal) || url.Contains("/../")) continue;
                    return url.Substring(0, url.Length - mask.Length);
                }
            }
            return null;
        }

        internal static bool Configured(ConfigNode[] configs)
        {
            return OverlayFolder(configs, "Mars", "MarsCityMask") != null;
        }

        private static bool CityLightsLoaded()
        {
            foreach (var plugin in AssemblyLoader.loadedAssemblies)
                if (plugin.name == "CityLights") return true;
            return false;
        }

        public IEnumerator Start()
        {
            if (!InGame() || !CityLightsLoaded() || GameDatabase.Instance == null ||
                !Configured(GameDatabase.Instance.GetConfigNodes("EVE_CITY_LIGHTS"))) yield break;

            // The same scaled model normally survives scene changes. A new
            // scene can also supply a new model, so check the actual instance.
            for (int attempt = 0; attempt < 30 && InGame(); ++attempt)
            {
                var bodies = FlightGlobals.Bodies;
                if (bodies != null)
                {
                    foreach (var body in bodies)
                    {
                        if (!body || body.bodyName != "Mars" || !body.scaledBody) continue;
                        var target = body.scaledBody;
                        var surface = target.GetComponent<Renderer>();
                        if (!surface) continue;
                        var binding = target.GetComponent<EVEMarsCityLights>();
                        if (!binding) binding = target.AddComponent<EVEMarsCityLights>();
                        binding.Attach(body, surface);
                        yield break;
                    }
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }
    }

    public sealed class EVEMarsCityLights : MonoBehaviour
    {
        private const string Tag = "[ASS_BodyFix] Mars city lights: ";
        private readonly List<Material> slots = new List<Material>(6);
        private CelestialBody owner;
        private Renderer surface;
        private Shader cityShader;
        private int mainTex;
        private int cityMask;
        private bool reported;

        internal void Attach(CelestialBody body, Renderer target)
        {
            owner = body;
            surface = target;
            mainTex = Shader.PropertyToID("_MainTex");
            cityMask = Shader.PropertyToID("_CityOverlayTex");
        }

        // Only called for a camera rendering this scaled body. No global
        // camera events, material instantiation, texture loads or PQS changes.
        public void OnWillRenderObject()
        {
            if (!EVEMarsCityLightsLoader.InGame() || !owner || !surface ||
                owner.scaledBody != gameObject) return;
            try
            {
                var primary = surface.sharedMaterial;
                if (!primary || !primary.HasProperty(mainTex) || primary.HasProperty(cityMask)) return;
                var live = primary.GetTexture(mainTex);
                // Ignore missing, placeholder and released textures during the load.
                if (!live || live.width < 128 || live.height < 64) return;
                var rt = live as RenderTexture;
                if (rt != null && !rt.IsCreated()) return;

                // Read current slots even after an EVE GUI rebuild. Holding an
                // old material or texture here would defeat on-demand unloading.
                surface.GetSharedMaterials(slots);
                for (int i = 1; i < slots.Count; ++i)
                {
                    var city = slots[i];
                    if (!city || !city.HasProperty(cityMask) || !city.HasProperty(mainTex)) continue;
                    var shader = city.shader;
                    if (!shader) continue;
                    if (shader != cityShader)
                    {
                        if (shader.name != "EVE/PlanetCityLight") continue;
                        cityShader = shader;
                    }
                    if (city.GetTexture(mainTex) == live) continue;
                    city.SetTexture(mainTex, live);
                    if (!reported)
                    {
                        reported = true;
                        Debug.Log(Tag + "rebound scaled _MainTex " + live.width + "x" + live.height +
                                  " in " + HighLogic.LoadedScene);
                    }
                }
            }
            catch (Exception ex)
            {
                enabled = false;
                Debug.LogWarning(Tag + "scaled texture synchronization disabled. " + ex);
            }
            finally { slots.Clear(); }
        }
    }
}
