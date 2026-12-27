using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A round on a course: whose turn it is to do what. No drawing in here.</summary>
    public partial class CourseRound
    {
        public class Card { public int Strokes, Putts, Penalties; public bool Done; public int Total => Strokes + Putts + Penalties; }
        class Before { public Vector3 Rest; public string Club; public string ShotId; public Vector3 Ball; public float Heading; public string Lie; public int Strokes, Putts, Penalties; public bool Done, Plugged; public Relief Options; public Vector2? Entry; }
        public readonly CourseFile File; public readonly string Tees; readonly CourseBuilder land; readonly TreeMap trees; readonly Card[] cards; readonly Stack<Before> back = new Stack<Before>();
        public event Action Changed, NewLie;         // NewLie: the ball is somewhere else, or the aim moved
        public bool CountPutts; public float Gimme = 3;         // add putts by distance; closer than this many feet counts as one more putt
        public bool Putting => Lie == "green" && !Score.Done;
        Vector2? target; Vector3 readAt; float readStimp; PuttRead read;
        /// <summary>Where the player aims: the spot they picked, or straight ahead as far as the pin.</summary>
        public Vector3 AimPoint { get { if (target.HasValue) return new Vector3(target.Value.x, 0, target.Value.y); return Ball + Quaternion.Euler(0, Heading, 0) * Vector3.forward * Mathf.Min(230, ToPin * .9144f); } }
        public void AimAt(Vector2 p) { if (Score.Done || Vector2.Distance(p, new Vector2(Ball.x, Ball.z)) < .3f) return; target = p; Heading = Bearing(new Vector2(Ball.x, Ball.z), p); Tell(); }
        public PuttRead Read { get { if (readAt != Ball || readStimp != CourseShot.Stimp) { readAt = Ball; readStimp = CourseShot.Stimp; read = HomeRange.Course.Putting.Read(Ball, land, Pin); } return read; } }
        public string ReadText { get { var r = Read; if (!r.Found) return null; float i = Mathf.Abs(r.AimInches); return $"Read: {(i < 1 ? "aim straight at the hole" : $"aim {(i < 24 ? $"{i:0} in" : $"{i / 12:0.0} ft")} {(r.AimInches > 0 ? "right" : "left")}")}, hit it like {r.PlaysFeet:0} ft"; } }
        /// <summary>Inches right (+) or left (-) of the hole, at the hole.</summary>
        public float AimInches => Mathf.Tan(Mathf.Clamp(AimOff, -80, 80) * Mathf.Deg2Rad) * ToPin * 36;
        public IEnumerable<(Vector3 from, Vector3 rest, string club)> Trail => back.Reverse().Where(b => b.ShotId != null && b.Rest != Vector3.zero).Select(b => (b.Ball, b.Rest, b.Club));
        public int PuttsFrom(float ft) => ft <= 8 ? 1 : ft <= 45 ? 2 : 3;
        public int Index { get; private set; }
        public Vector3 Ball { get; private set; }
        public float Heading { get; private set; }
        public string Lie { get; private set; } = "tee";
        bool plugged; public string LastClub => back.Count > 0 ? back.Peek().Club : null;
        /// <summary>How the ball lies, for a shot in the direction the player faces now.</summary>
        public Lie Ground => HomeRange.Course.Lie.At(Lie, Ball, Heading, land, plugged);
        /// <summary>The lie in words, and what it does to this club.</summary>
        public string LieText(string club) { string w = Ground.Words(club); return LieName(Lie) + (w == null ? "" : ", " + w); }
        public string TollText(string club) { float t = HomeRange.Shots.MyBag.TypeOf(club) == "PT" ? 0 : Ground.Loss(club) * HomeRange.Course.Lie.Strength * 100; return t < 1.5f ? null : $"Takes about {t:0}% off the ball speed with this club"; }
        public string Note { get; private set; }
        public CourseShot Last { get; private set; }
        public string LastId => back.Count > 0 ? back.Peek().ShotId : null;
        public CourseFile.Hole Hole => File.holes[Index];
        public Card Score => cards[Index];
        public Card CardFor(int i) => cards[i];
        public Vector2 Pin => new Vector2(Hole.pin[0], Hole.pin[1]);
        float ToPinFrom(Vector3 p) => Vector2.Distance(new Vector2(p.x, p.z), Pin);
        public float ToPin => Vector2.Distance(new Vector2(Ball.x, Ball.z), Pin) / .9144f;       // yards
        public float Climb => (land.HeightAt(Pin.x, Pin.y) - Ball.y) / .3048f;                     // feet up to the green
        public int Played => cards.Count(c => c.Done);
        public int OverPar => Enumerable.Range(0, cards.Length).Where(i => cards[i].Done).Sum(i => cards[i].Total - File.holes[i].par);
        public bool RoundOver => cards.All(c => c.Done);

        public CourseRound(CourseFile file, CourseBuilder land, string tees, int start, TreeMap trees = null) { File = file; this.land = land; Tees = file.teeSets.Contains(tees) ? tees : file.teeSets[0]; this.trees = trees ?? new TreeMap(file, land); cards = file.holes.Select(_ => new Card()).ToArray(); GoTo(start); }

        public void GoTo(int hole)
        {
            Index = Mathf.Clamp(hole, 0, cards.Length - 1); cards[Index] = new Card(); back.Clear(); Last = null; Note = null; Options = null; entry = null; dry = null; var t = Hole.tees[Tees]; Put(new Vector3(t[0], land.HeightAt(t[0], t[1]) + .05f, t[1]), "tee"); Aim(); Tell();
        }
        public bool Next() { if (RoundOver) return false; int i = Index; do i = (i + 1) % cards.Length; while (cards[i].Done); GoTo(i); return true; }
        void Put(Vector3 p, string lie) { Ball = p; Lie = lie; target = null; plugged = false; }
        void Tell() { NewLie?.Invoke(); Changed?.Invoke(); }

        /// <summary>The flags were put somewhere else.</summary>
        public void PinsMoved() { readAt = Vector3.one * float.MaxValue; target = null; if (!Score.Done) Aim(); Tell(); }
        public static float Bearing(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
        /// <summary>Straight at the pin, or at the corner when the hole bends and the green is out of reach.</summary>
        public void Aim()
        {
            var b = new Vector2(Ball.x, Ball.z); var at = Pin;
            if (ToPin > 230) foreach (var w in Hole.way) { var c = new Vector2(w[0], w[1]); float d = Vector2.Distance(b, c); if (d > 110 && Vector2.Distance(c, Pin) < Vector2.Distance(b, Pin) - 40) { at = c; break; } }
            Heading = Bearing(b, at);
        }
        public void Turn(float degrees) { if (Score.Done) return; Heading += degrees; target = null; Tell(); }
        /// <summary>Degrees right (+) or left (-) of the pin.</summary>
        public float AimOff => Mathf.DeltaAngle(Bearing(new Vector2(Ball.x, Ball.z), Pin), Heading);

        public CourseShot Hit(Shot s, Conditions env)
        {
            if (Score.Done && !Next()) return null;
            bool putt = s.Club == "PT"; back.Push(new Before { Club = s.Club, ShotId = s.Id, Ball = Ball, Heading = Heading, Lie = Lie, Strokes = Score.Strokes, Putts = Score.Putts, Penalties = Score.Penalties, Done = Score.Done, Plugged = plugged, Options = Options, Entry = entry }); Options = null; if (!Wet(Flat(Ball))) dry = (Ball, Lie, Heading);
            int seed = 17; foreach (char c in s.Id) seed = unchecked(seed * 31 + c);
            var lie = Ground; var soft = env; soft.SoftRoll = !putt && HomeRange.Course.Lie.Strength > 0 && (lie.Loss(s.Key) > 0 || lie.Flyer(s.Key)); var (soil, all) = lie.Take(s.Launch, s.Key, seed); Last = putt ? HomeRange.Course.Putting.Roll((float)s.Launch.BallSpeedMph * HomeRange.Course.Putting.Mph, Ball, Heading + (float)s.Launch.DirectionDeg, land, Pin) : CourseShot.Play(all, Air.For(soft, Heading, 1 + ((seed & 255) / 255f - .5f) * .3f), s.Scale, Ball, Heading, land, trees, Pin, seed); Last.FromLie = Lie; if (!putt && HomeRange.Course.Lie.Strength > 0) { var a = BallFlight.Simulate(s.Launch, env, .02); var b = BallFlight.Simulate(soil, soft, .02); var c = BallFlight.Simulate(all, soft, .02); Last.LieLong = (float)((b.Total - a.Total) * s.Scale); Last.SlopeLong = (float)((c.Total - b.Total) * s.Scale); Last.SlopeSide = (float)((c.Offline - b.Offline) * s.Scale); } if (putt && Lie == "green") Score.Putts++; else Score.Strokes++; Changed?.Invoke(); return Last;
        }
        /// <summary>The ball has stopped: work out what comes next.</summary>
        public void Settle()
        {
            if (Last == null) return; bool putt = back.Peek().Club == "PT"; back.Peek().Rest = Last.Rest; string went = putt ? $"{Last.Metres / .3048f:0} ft" : $"{Last.Metres / .9144f:0} yd"; if (Last.HitTree) went += ", hit a tree"; if (Last.HitBuilding) went += ", hit " + (Last.HitWhat ?? "a building"); string wind = null; if (!putt && !Last.HitTree && !Last.HitBuilding) { float a = Last.WindLong, b = Last.WindSide; if (Mathf.Abs(a) >= 3) wind = $"The wind {(a > 0 ? "helped by" : "cost you")} {Mathf.Abs(a):0} yd"; if (Mathf.Abs(b) >= 3) wind = (wind == null ? "The wind" : wind + " and") + $" moved it {Mathf.Abs(b):0} yd {(b > 0 ? "right" : "left")}"; }
            if (Last.Holed) { Score.Done = true; Put(Last.Rest, "green"); Note = $"In the hole from {went}!"; }
            else if (Last.OutOfBounds) WentOut();
            else if (CourseEdge.Hazard(Last.Surface)) InHazard();
            else
            {
                entry = null; Put(Last.Rest, Last.Surface == "green" && !CourseShot.Inside(Hole.green, Last.Rest.x, Last.Rest.z) && ToPinFrom(Last.Rest) > 25 ? "othergreen" : Last.Surface); Note = $"{went}, {LieName(Lie)}";
                float ft = ToPin * 3; string left = ft < 3 ? $"{ft * 12:0} in" : $"{ft:0} ft";
                if (Lie == "green" && CountPutts) { int n = PuttsFrom(ft); Score.Putts += n; Score.Done = true; Note = $"{went}, on the green {left} away: {n} putt{(n > 1 ? "s" : "")}"; }
                else if (Lie == "green" && ft <= Gimme) { Score.Putts++; Score.Done = true; Note = $"{went}, {left} left. That one is given: 1 more putt"; }
                else if (Lie == "green") { Note = putt ? $"Rolled {went}, {left} left" : $"{went}, on the green {left} away"; Aim(); } else { Aim(); if (Hard(Lie)) OnPath(); }
            }
            if (Options == null && !putt && Last.Path.Length > 1 && Lie == "sand" && !Last.HitTree && !Last.HitBuilding) { var v = Last.Path[Last.Landing] - Last.Path[Mathf.Max(0, Last.Landing - 1)]; var l = Last.Path[Last.Landing]; if (land.SurfaceAt(l.x, l.z) == "sand" && Vector3.Angle(v, Vector3.down) < 50 && Vector3.Distance(l, Ball) < 2.5f && Ground.Sit < (Air.Wet ? .15f : .4f)) { plugged = true; if (HomeRange.Course.Lie.Strength > 0) Note += ", buried"; } }
            string lost = null; if (!putt) { float a = Last.LieLong, b = Last.SlopeLong, c = Last.SlopeSide; if (Mathf.Abs(a) >= 2) lost = a < 0 ? $"The {HomeRange.Course.Lie.Name(Last.FromLie)} cost you {-a:0} yd" : $"It came out hot from the {HomeRange.Course.Lie.Name(Last.FromLie)}: {a:0} yd longer"; if (Mathf.Abs(b) >= 3 || Mathf.Abs(c) >= 3) lost = (lost == null ? "" : lost + ". ") + "The slope" + (Mathf.Abs(b) >= 3 ? $" {(b < 0 ? "cost" : "added")} {Mathf.Abs(b):0} yd" : "") + (Mathf.Abs(c) >= 3 ? $"{(Mathf.Abs(b) >= 3 ? " and" : "")} moved it {Mathf.Abs(c):0} yd {(c > 0 ? "right" : "left")}" : ""); } string tail = lost == null ? wind : wind == null ? lost : lost + ". " + wind; if (tail != null) Note = Note.TrimEnd('.') + ". " + tail; if (Options != null) Options.Tail = tail; Tell();
        }
        /// <summary>Stop putting and count the putts this distance usually takes.</summary>
        public void PickUp()
        {
            if (!Putting) return; back.Push(new Before { Ball = Ball, Heading = Heading, Lie = Lie, Strokes = Score.Strokes, Putts = Score.Putts, Penalties = Score.Penalties, Done = false }); int n = PuttsFrom(ToPin * 3); Score.Putts += n; Score.Done = true; Last = null; Note = $"Picked up: {n} more putt{(n > 1 ? "s" : "")}"; Tell();
        }
        /// <summary>For tests: puts the ball down somewhere.</summary>
        public void Drop(float x, float z, bool buried = false) { Options = null; entry = null; var p = new Vector3(x, land.HeightAt(x, z) + .0213f, z); Put(p, land.SurfaceAt(x, z)); plugged = buried; Aim(); Tell(); }
        public bool CanUndo => back.Count > 0;
        public void Undo() { if (back.Count == 0) return; var b = back.Pop(); Score.Strokes = b.Strokes; Score.Putts = b.Putts; Score.Penalties = b.Penalties; Score.Done = b.Done; Heading = b.Heading; Put(b.Ball, b.Lie); plugged = b.Plugged; Options = b.Options; entry = b.Entry; Last = null; Note = "Last shot taken back"; Tell(); }

        // ---- For a round with others ----
        /// <summary>A round in a few numbers: which hole, where the ball lies, and the card (strokes, putts, penalties, done for each hole).</summary>
        public class Saved { public int hole; public float x, y, z, h; public string lie, note; public bool plugged; public int[] cards; }
        public Saved Save() => new Saved { hole = Index, x = Ball.x, y = Ball.y, z = Ball.z, h = Heading, lie = Lie, note = Note, plugged = plugged, cards = cards.SelectMany(c => new[] { c.Strokes, c.Putts, c.Penalties, c.Done ? 1 : 0 }).ToArray() };
        static readonly string[] Lies = { "tee", "fairway", "green", "fringe", "semi", "lawn", "rough", "native", "woodland", "sand", "path", "road", "walk", "rock", "beach", "water", "othergreen" };
        public static bool IsLie(string s) => Lies.Contains(s);
        /// <summary>Can this be a round on this course? It may come from another PC.</summary>
        public bool Fits(Saved s)
        {
            bool F(float v) => !float.IsNaN(v) && Mathf.Abs(v) < 20000; if (s?.cards == null || s.cards.Length != cards.Length * 4 || s.cards.Any(v => v < 0 || v > 200) || s.hole < 0 || s.hole >= cards.Length || !F(s.x) || !F(s.y) || !F(s.z) || !F(s.h) || !Lies.Contains(s.lie)) return false; return true;
        }
        /// <summary>Goes on from a saved round.</summary>
        public bool Load(Saved s)
        {
            if (!Fits(s)) return false;
            Index = s.hole; for (int i = 0; i < cards.Length; i++) { var c = cards[i]; c.Strokes = s.cards[i * 4]; c.Putts = s.cards[i * 4 + 1]; c.Penalties = s.cards[i * 4 + 2]; c.Done = s.cards[i * 4 + 3] != 0; }
            back.Clear(); Last = null; Options = null; entry = null; dry = null; Put(new Vector3(s.x, s.y, s.z), s.lie); plugged = s.plugged; Heading = Mathf.Repeat(s.h, 360); Note = s.note == null ? null : new string(s.note.Where(c => !char.IsControl(c)).Take(300).ToArray()); Tell(); return true;
        }
        /// <summary>A shot of someone at another PC, worked out there.</summary>
        public void Mirror(CourseShot shot, string club, string id) { back.Clear(); back.Push(new Before { Club = club, ShotId = id, Ball = Ball, Heading = Heading, Lie = Lie, Strokes = Score.Strokes, Putts = Score.Putts, Penalties = Score.Penalties }); Options = null; Last = shot; if (club == "PT" && Lie == "green") Score.Putts++; else Score.Strokes++; Changed?.Invoke(); }

        public static string LieName(string s) => s == "native" ? "in the deep rough" : s == "lawn" ? "on a lawn" : s == "semi" ? "first cut" : s == "othergreen" ? "on another hole's green" : s == "sand" ? "in a bunker" : s == "rock" ? "on the rocks" : s == "beach" ? "on the beach" : s == "road" ? "on the road" : s == "walk" ? "on the sidewalk" : s == "path" ? "on the cart path" : s == "woodland" ? "in the woods" : s == "tee" ? "on a tee" : s == "fringe" ? "on the fringe" : s == "green" ? "on the green" : s;
        public static string Vs(int d) => d == 0 ? "even" : d > 0 ? "+" + d : d.ToString();
        public static string Called(int score, int par) { int d = score - par; return score == 1 ? "Hole in one" : d <= -3 ? "Albatross" : d == -2 ? "Eagle" : d == -1 ? "Birdie" : d == 0 ? "Par" : d == 1 ? "Bogey" : d == 2 ? "Double bogey" : $"{d} over par"; }
    }
}
