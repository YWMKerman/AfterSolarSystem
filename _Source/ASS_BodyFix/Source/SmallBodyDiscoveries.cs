using System;
using System.Collections.Generic;
using System.Globalization;
using SentinelMission;
using UnityEngine;
using Random = System.Random;

namespace ASSBodyFix
{
    [KSPScenario(ScenarioCreationOptions.AddToAllGames,
        GameScenes.FLIGHT, GameScenes.SPACECENTER, GameScenes.TRACKSTATION)]
    public sealed class SmallBodyDiscoveries : ScenarioModule
    {
        private const string Tag = "[ASS_BodyFix] Discoveries: ";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private readonly HashSet<Guid> discoveries = new HashSet<Guid>();
        private DiscoveryPlan plan;
        private double nextUT, nextCheck;
        private int seed, warmup;
        private float pollAfter;
        private static int sentinelHolders;
        private static float previousChance;

        public override void OnAwake()
        {
            base.OnAwake();
            try
            {
                var configs = GameDatabase.Instance.GetConfigNodes("ASS_DISCOVERY_SCHEDULE");
                if (configs.Length == 0) return;
                plan = new DiscoveryPlan(configs[0]);
                // SENTINEL has an independent flyby spawner, even without the stock scenario.
                if (sentinelHolders++ == 0)
                {
                    previousChance = SentinelUtilities.SpawnChance;
                    SentinelUtilities.SpawnChance = -1f;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(Tag + ex);
            }
        }

        public void OnDestroy()
        {
            if (plan != null && --sentinelHolders == 0 && SentinelUtilities.SpawnChance == -1f)
                SentinelUtilities.SpawnChance = previousChance;
        }

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            // The flight state and UT may still belong to the previous scene here.
            if (!double.TryParse(node.GetValue("nextUT"), NumberStyles.Float, Inv, out nextUT)
                || !(nextUT > 0) || double.IsInfinity(nextUT)) nextUT = 0;
            int.TryParse(node.GetValue("seed"), NumberStyles.Integer, Inv, out seed);
            discoveries.Clear();
            foreach (string s in node.GetValues("objectId"))
            {
                Guid id;
                if (Guid.TryParse(s, out id) && id != Guid.Empty) discoveries.Add(id);
            }
            nextCheck = 0;
            pollAfter = 0;
            warmup = 4;
        }

        public override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            node.SetValue("nextUT", nextUT.ToString("R", Inv), true);
            node.SetValue("seed", seed.ToString(Inv), true);
            node.RemoveValues("objectId");
            foreach (Guid id in discoveries) node.AddValue("objectId", id.ToString("N"));
        }

        public void Update()
        {
            if (plan == null) return;
            // Let KSP restore flight state and CA finish its startup cleanup.
            if (warmup > 0) { --warmup; return; }
            if (Time.realtimeSinceStartup < pollAfter) return;
            pollAfter = Time.realtimeSinceStartup + 0.5f;
            if (HighLogic.CurrentGame == null || Planetarium.fetch == null ||
                FlightGlobals.fetch == null || FlightGlobals.Vessels == null
                || (HighLogic.LoadedSceneIsFlight && !FlightGlobals.ready)) return;

            double now = Planetarium.GetUniversalTime();
            if (now < nextCheck && now < nextUT) return;
            nextCheck = now + DiscoveryPlan.Day;
            try
            {
                if (nextUT == 0)
                {
                    var initial = new Random(Guid.NewGuid().GetHashCode());
                    seed = initial.Next();
                    nextUT = plan.NextUT(now, initial);
                    Debug.Log(Tag + "first scheduled UT " + nextUT.ToString("R", Inv));
                }
                if (discoveries.Count != 0) ExpireUntracked(now);
                if (now < nextUT || !GameVariables.Instance.UnlockedSpaceObjectDiscovery(
                    ScenarioUpgradeableFacilities.GetFacilityLevel(SpaceCenterFacility.TrackingStation))) return;

                CelestialBody sun = FlightGlobals.GetBodyByName("Sun");
                if (sun == null) return;
                Random rng = new Random(seed);
                var orbitData = plan.Draw(rng);
                CometOrbitType comet = null;
                if (orbitData.Comet)
                {
                    if (CometManager.Instance == null) return;
                    comet = CometManager.GetCometOrbitType("short");
                    if (comet == null) throw new InvalidOperationException("Missing stock short comet type");
                }
                var orbit = new Orbit(orbitData.Inclination, orbitData.E, orbitData.A,
                    orbitData.Node, orbitData.Argument, orbitData.MeanAnomaly, now, sun);
                orbit.Init();
                orbit.UpdateFromUT(now);
                // KSP uses the same seed as a uint flight ID and a signed comet seed.
                uint id = ShipConstruction.GetUniqueFlightID(HighLogic.CurrentGame.flightState);
                if (id == 0 || id > int.MaxValue) return;

                // Advance before the KSP spawn events. Never replay a backlog after a time jump.
                seed = rng.Next();
                nextUT = plan.NextUT(now, rng);
                double life = plan.Lifetime;
                ProtoVessel pv;
                if (comet != null)
                {
                    var size = comet.GetRandomObjClass();
                    var def = CometManager.GenerateDefinition(comet, size, (int)id);
                    pv = DiscoverableObjectsUtil.SpawnComet("UnknownComet", orbit, def, id, size,
                        life, life, false, 0f);
                }
                else
                {
                    pv = DiscoverableObjectsUtil.SpawnAsteroid(DiscoverableObjectsUtil.GenerateAsteroidName(),
                        orbit, id, (UntrackedObjectClass)rng.Next(5), life, life);
                }
                if (pv == null || pv.vesselRef == null || pv.vesselRef.id == Guid.Empty)
                {
                    Debug.LogError(Tag + "KSP returned no vessel for " + orbitData.BandName);
                    return;
                }
                discoveries.Add(pv.vesselRef.id);
                Debug.Log(Tag + orbitData.BandName + " at UT " + now.ToString("R", Inv)
                          + ", next UT " + nextUT.ToString("R", Inv));
            }
            catch (Exception ex)
            {
                pollAfter = Time.realtimeSinceStartup + 30f;
                Debug.LogError(Tag + ex);
            }
        }

        private void ExpireUntracked(double now)
        {
            // Use KSP's own signal clock. Untracking an object resets that clock.
            var vessels = FlightGlobals.Vessels;
            var keep = new HashSet<Guid>();
            for (int j = vessels.Count - 1; j >= 0; --j)
            {
                Vessel v = vessels[j];
                if (v == null || !discoveries.Contains(v.id) || v.vesselType != VesselType.SpaceObject)
                    continue;
                if (v.loaded || v == FlightGlobals.ActiveVessel || v.Landed || v.Splashed ||
                    v.DiscoveryInfo == null || v.DiscoveryInfo.HaveKnowledgeAbout(DiscoveryLevels.StateVectors) ||
                    !(v.DiscoveryInfo.GetSignalLife(now) <= 0))
                {
                    keep.Add(v.id);
                    continue;
                }
                GameEvents.OnDiscoverableObjectExpired.Fire(v);
                v.Die();
            }
            discoveries.IntersectWith(keep);
        }
    }
}
