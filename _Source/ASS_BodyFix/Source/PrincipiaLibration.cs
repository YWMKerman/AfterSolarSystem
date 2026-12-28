// Optional visual/terrain correction for the ASS six-body preset, KSP 1.12.
// Does not change the native ephemeris, reference frame, gravity coefficients or vessel state.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    internal static class LibrationMath
    {
        const double ToDeg = 180.0 / Math.PI;

        // Rotate the local X/Y pair only. The native spin pole, nodal precession and
        // latitude libration are left alone. No state is carried over a UT jump.
        internal static bool TryFrame(ref Planetarium.CelestialFrame frame, Vector3d r, Vector3d v,
                                      double mu, double stiffness, out double correction)
        {
            correction = 0;
            double rr = Vector3d.Dot(r, r);
            if (!(rr > 1e10 && rr < 1e22 && mu > 0 && mu < 1e22 &&
                  stiffness >= 0 && stiffness < .25)) return false;
            Vector3d h = Vector3d.Cross(r, v);
            double hh = Vector3d.Dot(h, h);
            double normal = Vector3d.Dot(h, frame.Z);
            if (!(normal * normal > .75 * hh && hh > 1.0)) return false;
            double d = Math.Sqrt(rr);
            double x = -Vector3d.Dot(r, frame.X) / d;
            double y = -Vector3d.Dot(r, frame.Y) / d;
            if (!(x*x + y*y > .75 && x*x+y*y < 1.000001)) return false;
            // Eccentricity components e cos(f) and e sin(f). No division by e.
            double ec = hh / (mu*d) - 1.0;
            double es = Vector3d.Dot(r, v) * Math.Sqrt(hh) / (mu*d);
            double ee = ec*ec + es*es;
            if (!(ee < .0025)) return false;
            // Exact f-M in a Kepler orbit. Use the vector difference near e=0.
            double root = Math.Sqrt(1-ee);
            double beta = es / (1.0 + root + ec);
            double optical = 2.0*Math.Atan(beta) + es*root / (1+ec);
            // Linear forced libration near the 1:1 resonance, K = 3(B-A)/C.
            // The small periodic component adds to optical libration. No secular torque.
            double target = (normal < 0 ? -optical : optical) / (1.0-stiffness);
            double turn = Math.Atan2(y,x) - target;
            if (turn > Math.PI) turn -= 2*Math.PI;
            if (turn < -Math.PI) turn += 2*Math.PI;
            if (!(Math.Abs(turn) <= Math.PI)) return false;
            double c = Math.Cos(turn), s = Math.Sin(turn);
            Vector3d oldX=frame.X, oldY=frame.Y;
            frame.X = c*oldX + s*oldY;
            frame.Y = c*oldY - s*oldX;
            correction = turn * ToDeg;
            return true;
        }
    }

    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class PrincipiaLibration : MonoBehaviour
    {
        const string Owner = "AfterSolarSystem.PrincipiaLibration";
        const string Config = "ASS_PRINCIPIA_LIBRATION";
        static Entry[] entries;
        static bool failed;
        static List<CelestialBody> bound;
        static int count;

        sealed class Entry
        {
            internal string name, parent;
            internal double stiffness;
            internal CelestialBody body;
        }

        static bool Allowed(string moon, string parent)
        {
            if (parent=="Neptune") return moon=="Triton";
            return parent=="Saturn" && (moon=="_Mimas" || moon=="Enceladus" ||
                    moon=="Tethys" || moon=="Dione" || moon=="Rhea");
        }

        static Entry[] Read(ConfigNode[] nodes)
        {
            if (nodes==null || nodes.Length!=1) return null;
            bool enabled;
            if (!bool.TryParse(nodes[0].GetValue("enabled"), out enabled) || !enabled) return null;
            var found = new List<Entry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ConfigNode node in nodes[0].GetNodes("Body"))
            {
                string moon=node.GetValue("name"), parent=node.GetValue("parent");
                double k;
                if (!Allowed(moon,parent) || !seen.Add(moon) ||
                    !double.TryParse(node.GetValue("stiffness"),NumberStyles.Float,CultureInfo.InvariantCulture,out k)
                    || !(k>=0 && k<.25)) return null;
                found.Add(new Entry{name=moon,parent=parent,stiffness=k});
            }
            return found.Count==0 ? null : found.ToArray();
        }

        private void Start()
        {
            Harmony harmony=null;
            try
            {
                entries=Read(GameDatabase.Instance.GetConfigNodes(Config));
                if (entries==null) return;
                const string typeName="principia.ksp_plugin_adapter.PrincipiaPluginAdapter";
                Type adapter=null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    adapter=a.GetType(typeName,false);
                    if (adapter!=null) break;
                }
                if (adapter==null) return;
                const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
                var target=adapter.GetMethod("SetBodyFrames",flags,null,Type.EmptyTypes,null);
                var ptr=adapter.GetField("plugin_",flags);
                if (target==null || target.ReturnType!=typeof(void) || ptr==null || ptr.FieldType!=typeof(IntPtr))
                {
                    Debug.LogWarning("[ASS Libration] Unsupported Principia adapter. Keeping native orientation.");
                    return;
                }
                harmony=new Harmony(Owner);
                harmony.Patch(target,postfix:new HarmonyMethod(typeof(PrincipiaLibration),nameof(AfterFrames)));
                Debug.Log("[ASS Libration] Experimental surface frames enabled. Native gravity and predictions use mean rotation.");
            }
            catch (Exception ex)
            {
                failed=true;
                if (harmony!=null) harmony.UnpatchAll(Owner);
                Debug.LogWarning("[ASS Libration] Installation skipped: "+ex);
            }
        }

        static void Bind(List<CelestialBody> bodies)
        {
            bound=bodies; count=bodies.Count;
            foreach(var e in entries)
            {
                e.body=null;
                foreach(var body in bodies)
                    if(body!=null && body.bodyName==e.name){e.body=body;break;}
            }
        }

        // Principia sets orbit.pos and orbit.vel for the current UT, then installs a
        // Z-up BodyFrame and the corresponding xzy world rotation. Do this last.
        static void AfterFrames(IntPtr ___plugin_)
        {
            if (failed || ___plugin_==IntPtr.Zero || entries==null) return;
            try
            {
                var bodies=FlightGlobals.Bodies;
                if (bodies==null || bodies.Count==0) return;
                if (!ReferenceEquals(bodies,bound) || bodies.Count!=count) Bind(bodies);
                foreach(var e in entries)
                {
                    var b=e.body;
                    if (b==null || b.bodyTransform==null) continue;
                    var orbit=b.orbit;
                    if (orbit==null || orbit.referenceBody==null || orbit.referenceBody.bodyName!=e.parent) continue;
                    var frame=b.BodyFrame;
                    double delta;
                    if (!LibrationMath.TryFrame(ref frame,orbit.pos,orbit.vel,orbit.referenceBody.gravParameter,
                                                e.stiffness,out delta) || Math.Abs(delta)<1e-10) continue;
                    var rotation=frame.Rotation.swizzle;
                    b.bodyTransform.rotation=rotation;
                    b.rotation=rotation;
                    b.BodyFrame=frame;
                }
            }
            catch(Exception ex)
            {
                failed=true;
                Debug.LogWarning("[ASS Libration] Falling back to native orientation: "+ex);
            }
        }
    }
}
