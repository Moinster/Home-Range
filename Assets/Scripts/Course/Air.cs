using HomeRange.Flight;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>The wind on the course right now. The flags, the trees, the grass and the ball all use this one.</summary>
    public static class Air
    {
        /// <summary>Miles an hour, and the compass direction it blows toward.</summary>
        public static float Mph, Toward; public static bool Wet;
        public static Vector2 Way => new Vector2(Mathf.Sin(Toward * Mathf.Deg2Rad), Mathf.Cos(Toward * Mathf.Deg2Rad));
        public static float From => Mathf.Repeat(Toward + 180, 360);
        static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        public static string Compass(float degrees) => Points[Mathf.RoundToInt(Mathf.Repeat(degrees, 360) / 45) % 8];

        /// <summary>The same air, seen by a ball that starts out in this direction. A gust makes each shot a little different.</summary>
        public static Conditions For(Conditions c, float heading, float gust = 1)
        {
            float a = Mathf.DeltaAngle(heading, Toward) * Mathf.Deg2Rad; c.WindDown = Mph * gust * Mathf.Cos(a); c.WindRight = Mph * gust * Mathf.Sin(a); if (Wet) c.Firmness *= .7; return c;
        }
        /// <summary>What the wind does to a shot in this direction, in words.</summary>
        public static string Words(float heading)
        {
            if (Mph < 1) return "Calm"; float a = Mathf.DeltaAngle(heading, Toward), c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad); string side = s > 0 ? "from the left" : "from the right";
            return $"{Mph:0} mph " + (c > .92f ? "with you" : c < -.92f ? "against you" : Mathf.Abs(c) < .38f ? side : (c > 0 ? "with you, " : "against you, ") + side);
        }
        /// <summary>Yards to add to this distance: more against the wind than it gives back when it helps.</summary>
        public static float Plays(float yards, float heading) { float w = -Mph * Mathf.Cos(Mathf.DeltaAngle(heading, Toward) * Mathf.Deg2Rad); return yards * w * (w > 0 ? .0095f : .006f); }
    }
}
