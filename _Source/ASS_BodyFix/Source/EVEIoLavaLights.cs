using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ASSBodyFix
{
    // PlanetCityLight treats an opaque _MainTex pixel as water. Io has no
    // oceans, but its BC1 albedo is opaque everywhere. Only the scaled
    // EVE overlay needs a zero-alpha water mask. Leave the planet, PQS,
    // other CityLights layers and Parallax's emissive map alone.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class EVEIoLavaLoader : MonoBehaviour
    {
        private IEnumerator Start()
        {
            if (!EVEMarsCityLightsLoader.InGame() || GameDatabase.Instance == null) yield break;
            var folder = EVEMarsCityLightsLoader.OverlayFolder(
                GameDatabase.Instance.GetConfigNodes("EVE_CITY_LIGHTS"), "Io", "IoVentMask");
            if (folder == null) yield break;
            bool cityLights = false;
            foreach (var plugin in AssemblyLoader.loadedAssemblies)
            {
                if (plugin.name == "ASSIoGlow") yield break;
                if (plugin.name == "CityLights") cityLights = true;
            }
            if (!cityLights) yield break;
            var mask = GameDatabase.Instance.GetTexture(folder + "IoVentMask", false);
            var clear = GameDatabase.Instance.GetTexture(folder + "IoClearDay", false);
            if (!mask || !clear) yield break;
            for (int i = 0; i < 30 && EVEMarsCityLightsLoader.InGame(); ++i)
            {
                var bodies = FlightGlobals.Bodies;
                if (bodies != null)
                foreach (var body in bodies)
                {
                    if (!body || body.bodyName != "Io" || !body.scaledBody) continue;
                    var target = body.scaledBody;
                    var surface = target.GetComponent<Renderer>();
                    if (!surface) continue;
                    var binding = target.GetComponent<EVEIoLavaLights>();
                    if (!binding) binding = target.AddComponent<EVEIoLavaLights>();
                    binding.Attach(surface, mask, clear);
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }
    }

    public sealed class EVEIoLavaLights : MonoBehaviour
    {
        private static readonly int Main = Shader.PropertyToID("_MainTex");
        private static readonly int Overlay = Shader.PropertyToID("_CityOverlayTex");
        private readonly List<Material> slots = new List<Material>(6);
        private Renderer surface;
        private Texture mask, clear;
        private bool reported;

        internal void Attach(Renderer target, Texture ventMask, Texture noOcean)
        {
            surface = target;
            mask = ventMask;
            clear = noOcean;
        }

        // Re-evaluate the current shared slots after EVE Apply and on-demand
        // load cycles. Do not retain the replaced albedo or clone a material.
        public void OnWillRenderObject()
        {
            if (!isActiveAndEnabled || !EVEMarsCityLightsLoader.InGame() ||
                !surface || !mask || !clear) return;
            surface.GetSharedMaterials(slots);
            foreach (var layer in slots)
            {
                if (!layer || !layer.HasProperty(Overlay) || !layer.HasProperty(Main) ||
                    layer.GetTexture(Overlay) != mask || !layer.shader ||
                    layer.shader.name != "EVE/PlanetCityLight" || layer.GetTexture(Main) == clear) continue;
                var old = layer.GetTexture(Main);
                layer.SetTexture(Main, clear);
                if (!reported)
                {
                    Debug.Log("[ASS_BodyFix] Io EVE lava: using zero-alpha ocean mask (previous " +
                              (old ? old.name + " " + old.width + "px" : "unset") + ").");
                    reported = true;
                }
            }
            slots.Clear();
        }
    }
}
