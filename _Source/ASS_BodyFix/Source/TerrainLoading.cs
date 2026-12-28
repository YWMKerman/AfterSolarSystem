using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace ASSBodyFix
{
    // Independent of the two recovery observers. Only the two CPU maps used by
    // Mars PQS are selected. The ScaledVersion textures have a separate lifecycle.
    internal static class TerrainLoading
    {
        const string Log = "[ASS_BodyFix] Terrain ";
        const string Body = "Mars";
        const string Height = "AfterSolarSystem/Textures/PluginData/04_MarsSystem/00_Mars/Mars_Height.dds";
        const string Colour = "AfterSolarSystem/Textures/PluginData/04_MarsSystem/00_Mars/Mars_Color.dds";

        internal static bool Enabled(string key, bool defaultValue)
        {
            var db = GameDatabase.Instance;
            var nodes = db == null ? null : db.GetConfigNodes("AfterSolarSystemSettings");
            if (nodes == null || nodes.Length != 1 || nodes[0] == null) return false;
            string value = nodes[0].GetValue(key);
            bool enabled;
            return value == null ? defaultValue : bool.TryParse(value, out enabled) && enabled;
        }

        internal static void OnMainMenu()
        {
            try
            {
                bool resident = Enabled("MarsResidentPQS", false);
                Debug.Log(Log + "MarsResidentPQS=" + resident + " KSCTerrainRecovery=" +
                    Enabled("KSCTerrainRecovery", true) + " FlightTerrainRecovery=" +
                    Enabled("FlightTerrainRecovery", true));
                if (!resident) return;
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var storage = assembly.GetType("Kopernicus.OnDemand.OnDemandStorage", false);
                    if (storage == null) continue;
                    KeepMarsLoaded(storage);
                    return;
                }
                Debug.LogWarning(Log + "Kopernicus map storage unavailable");
            }
            catch (Exception ex)
            {
                Debug.LogWarning(Log + "Mars residency not confirmed: " + ex);
            }
        }

        // Kopernicus 1.12.1-256: GetMaps is internal. OnSetup keeps the returned
        // list for the sphere, and RemoveMap unregisters without unloading data.
        // Resolve the optional API at runtime, before touching either registration.
        internal static void KeepMarsLoaded(Type storage)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type map = storage.Assembly.GetType("Kopernicus.OnDemand.MapSODemand", true);
            Type loadable = storage.Assembly.GetType("Kopernicus.OnDemand.ILoadOnDemand", true);
            var get = storage.GetMethod("GetMaps", flags, null, new[] { typeof(string) }, null);
            var parameters = new[] { typeof(string), loadable };
            var remove = storage.GetMethod("RemoveMap", flags, null, parameters, null);
            var add = storage.GetMethod("AddMap", flags, null, parameters, null);
            var load = loadable.GetMethod("Load", Type.EmptyTypes);
            var path = loadable.GetProperty("Path");
            var loaded = map.GetProperty("IsLoaded");
            if (get == null || remove == null || add == null || load == null || path == null ||
                loaded == null || loaded.PropertyType != typeof(bool))
                throw new MissingMemberException("Unsupported Kopernicus OnDemand API");

            object[] key = { Body };
            var maps = (IList)get.Invoke(null, key);
            object height = null, colour = null;
            foreach (object candidate in maps)
            {
                if (!map.IsInstanceOfType(candidate)) continue;
                string file = (string)path.GetValue(candidate, null);
                if (file == Height && height == null) height = candidate;
                else if (file == Colour && colour == null) colour = candidate;
                else if (file == Height || file == Colour)
                    throw new InvalidOperationException("Duplicate Mars PQS map " + file);
            }
            if (height == null || colour == null)
            {
                Debug.LogWarning(Log + "Mars PQS map pair not registered. Leaving existing map policy in place.");
                return;
            }

            // Reuse Kopernicus' own CPU textures, including its L16 decoder.
            // Do not detach either map unless both have successfully loaded.
            object[] pair = { height, colour };
            foreach (object item in pair)
                if (!(bool)loaded.GetValue(item, null)) load.Invoke(item, null);
            foreach (object item in pair)
                if (!(bool)loaded.GetValue(item, null) || !maps.Contains(item))
                    throw new InvalidOperationException("Mars PQS maps unavailable during preload");

            try
            {
                foreach (object item in pair) remove.Invoke(null, new[] { Body, item });
                var remaining = (IList)get.Invoke(null, key);
                foreach (object item in pair)
                    if (maps.Contains(item) || remaining.Contains(item) || !(bool)loaded.GetValue(item, null))
                        throw new InvalidOperationException("Mars PQS residency check failed");
            }
            catch
            {
                foreach (object item in pair)
                    if (!((IList)get.Invoke(null, key)).Contains(item)) add.Invoke(null, new[] { Body, item });
                throw;
            }

            Debug.Log(Log + "Mars PQS resident=2 height=Mars_Height.dds colour=Mars_Color.dds");
        }
    }
}
