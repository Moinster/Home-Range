using System.Collections.Generic;
using HomeRange.Flight;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>What the ground under the ball does to a shot. The player always swings off a mat, so this comes on top of what the launch monitor measured;
    /// the measured numbers themselves are never changed. The sizes follow what golf simulators commonly use: about 8% of the speed from rough and 15 to 25% from deep rough and sand.</summary>
    public struct Lie
    {
        /// <summary>0 off, .5 mild, 1 realistic; which way the player faces; both set from the options.</summary>
        public static float Strength = 1; public static bool LeftHanded;
        public string Surface; public float Sit;        // 0 = right down in it, 1 = up on top
        public bool Plugged; public float Up, Side;     // degrees: uphill along the shot; ground rising to the right of it

        public static Lie At(string surface, Vector3 p, float heading, CourseBuilder land, bool plugged)
        {
            if (surface == "beach") surface = "sand"; var l = new Lie { Surface = surface, Plugged = plugged && surface == "sand", Sit = Mathf.Repeat(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.547f, 1) }; if (surface == "tee") return l;
            const float d = .7f; var f = Quaternion.Euler(0, heading, 0) * Vector3.forward * d; var r = new Vector3(f.z, 0, -f.x); float H(Vector3 q) => land.HeightAt(p.x + q.x, p.z + q.z); float A(Vector3 q) => Mathf.Clamp(Mathf.Atan((H(q) - H(-q)) / (2 * d)) * Mathf.Rad2Deg, -15, 15);
            l.Up = A(f); l.Side = A(r); if (Mathf.Abs(l.Up) < 1.5f) l.Up = 0; if (Mathf.Abs(l.Side) < 1.5f) l.Side = 0; return l;
        }
        static float Loft(string club) => (float)HomeRange.Shots.Club.LoftOf(club);      // the loft the player filled in, or a usual one
        bool Down => Sit < .2f && (Surface == "rough" || Surface == "native"); bool Grass => Surface == "rough" || Surface == "semi";
        /// <summary>The ball sits up in light grass: grass between club and ball takes the spin off, and it flies further than planned.</summary>
        public bool Flyer(string club) => Grass && Sit > .74f && !Air.Wet && Loft(club) >= 25 && Loft(club) <= 50;

        /// <summary>The share of the ball's speed this lie takes, at full strength.</summary>
        public float Loss(string club)
        {
            float loft = Loft(club), lng = Mathf.Clamp01((50 - loft) / 30); if (Flyer(club)) return 0; float s = Surface == "semi" ? .02f + .02f * lng : Surface == "lawn" ? .015f : Surface == "rough" ? .04f + .06f * lng : Surface == "native" ? .12f + .2f * lng : Surface == "woodland" ? .07f + .09f * lng : Surface == "sand" ? Mathf.Lerp(.08f + .08f * lng, .25f, (loft - 44) / 10) : 0;
            if (Down) s *= 1.5f; if (Air.Wet) s *= Surface == "sand" ? .85f : 1.25f; if (Plugged) s += .22f; return Mathf.Min(s, .6f);
        }
        /// <summary>The shot as it leaves this lie: first the ground alone, then with the slope as well.</summary>
        public (LaunchData ground, LaunchData all) Take(LaunchData m, string club, int seed)
        {
            float k = Strength, loft = Loft(club); var g = m; if (k <= 0 || HomeRange.Shots.MyBag.TypeOf(club) == "PT") return (m, m); var rng = new System.Random(seed ^ 0x5bd1); bool flyer = Flyer(club); g.BallSpeedMph *= 1 - Loss(club) * k;
            float spin = flyer ? .4f : Surface == "semi" ? .1f : Surface == "lawn" ? .05f : Surface == "rough" ? .22f : Surface == "native" ? .42f : Surface == "woodland" ? .15f : Surface == "sand" ? Plugged ? .55f : .12f : 0; if (Air.Wet && Surface != "sand" && Surface != "tee") spin = Mathf.Min(.6f, spin + .08f); g.SpinRpm *= 1 - spin * k;
            float up = flyer ? .06f : Surface == "native" ? -.14f : Plugged ? -.32f : 0; if (Down) up -= .08f; g.LaunchDeg *= 1 + up * k; float wild = Surface == "native" ? 2.5f : Surface == "rough" ? .8f : Surface == "woodland" ? 1 : 0; g.DirectionDeg += (rng.NextDouble() - rng.NextDouble()) * wild * k;
            var a = g; a.LaunchDeg += .7f * Up * k; if (m.LaunchDeg > 3) a.LaunchDeg = System.Math.Max(a.LaunchDeg, System.Math.Min(g.LaunchDeg, Up + 2));
            // On a side slope the loft points the face up the hill's fall line: ball above the feet goes left for a right-hander. Either way it goes downhill, whoever swings
            a.DirectionDeg -= Side * Mathf.Tan(loft * Mathf.Deg2Rad) * .6f * k; a.SpinAxisDeg -= Side * .5f * k; return (g, a);
        }
        /// <summary>What a player sees looking down at the ball, or null when there is nothing to say.</summary>
        public string Words(string club)
        {
            if (Strength <= 0) return null; var o = new List<string>(); if (Plugged) o.Add("buried"); else if (Down) o.Add("sitting down"); else if (Flyer(club)) o.Add("sitting up, may fly");
            if (Mathf.Abs(Side) >= 2) o.Add($"ball {(Side > 0 != LeftHanded ? "above" : "below")} your feet {Mathf.Abs(Side):0}°"); if (Mathf.Abs(Up) >= 2) o.Add($"{(Up > 0 ? "uphill" : "downhill")} {Mathf.Abs(Up):0}°"); return o.Count == 0 ? null : string.Join(", ", o);
        }
        public static string Name(string s) => s == "native" ? "deep rough" : s == "semi" ? "first cut" : s == "sand" ? "sand" : s == "woodland" ? "woods" : s;
    }
}
