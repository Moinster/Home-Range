using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>Someone in the round: at this PC, or at another one.</summary>
    public class Golfer
    {
        public string Id = Net.Wire.Secret(12), Name = "Player 1", Tees, Hand;      // Hand: RH or LH; null = as in the golf settings
        public bool Here = true;                 // swings at this PC
        public bool Away;                        // left, or lost the connection: no turns until they are back
        public bool Coming;                      // on the way: their PC is still opening the course
        public string LinkId, Key = Net.Wire.Secret();      // at the host: the line they come in on, and the secret that proves it is them after a lost connection
        public string Asked;                     // the name they typed; the host adds a number when someone else has it
        public CourseRound Round; public CourseRound.Saved Keep;          // Keep: where they were, for a round that opens again
        public string Club, ClubBefore;          // the club they had in hand
        public bool Dirty; public string Did; public float Sent;          // something to tell the others
        public (CourseRound.Saved s, string did, bool choose)? Later;                  // news about them that waits until their ball has stopped
        public Color Color => Ui.Palette[Mathf.Max(0, Match.All.IndexOf(this)) % Ui.Palette.Length];
        public static string Clean(string n) { n = new string((n ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c)).ToArray()).Trim(); if (n.Length > 20) n = n.Substring(0, 20).Trim(); return n.Length == 0 ? "Player" : n; }
    }

    /// <summary>What has to be the same for everyone. Online the host's choices count, and each player's own come back afterwards.</summary>
    public class House
    {
        public int gimme, greenSpeed, firm, lies, time, sky, wind, windFrom, sunMoves, clouds = 1; public bool countPutts, outOfBounds, dropForTwo, countPenalties; public double altitude = 600, temperature = 70;
        public static House Of(Options o, GolfSettings g) => new House { gimme = o.gimme, greenSpeed = o.greenSpeed, firm = o.firm, lies = o.lies, time = o.time, sky = o.sky, wind = o.wind, windFrom = o.windFrom, sunMoves = o.sunMoves, clouds = o.clouds, countPutts = o.countPutts, outOfBounds = o.outOfBounds, dropForTwo = o.dropForTwo, countPenalties = o.countPenalties, altitude = g?.AltitudeFt ?? 600, temperature = g?.TemperatureF ?? 70 };
        public void Put(Options o) { o.gimme = gimme; o.greenSpeed = greenSpeed; o.firm = firm; o.lies = lies; o.time = time; o.sky = sky; o.wind = wind; o.windFrom = windFrom; o.sunMoves = sunMoves; o.clouds = clouds; o.countPutts = countPutts; o.outOfBounds = outOfBounds; o.dropForTwo = dropForTwo; o.countPenalties = countPenalties; }
        public bool In(Options o) { var x = Of(o, null); x.altitude = altitude; x.temperature = temperature; return x.Text == Text; }
        public string Text => JsonUtility.ToJson(this);
        public House Clamp() { gimme = Mathf.Clamp(gimme, 0, 10); greenSpeed = Mathf.Clamp(greenSpeed, 7, 14); firm = Mathf.Clamp(firm, 0, 3); lies = Mathf.Clamp(lies, 0, 2); time = Mathf.Clamp(time, 0, 3); sky = Mathf.Clamp(sky, 0, 4); wind = Mathf.Clamp(wind, 0, 3); windFrom = Mathf.Clamp(windFrom, 0, 8); sunMoves = Mathf.Clamp(sunMoves, 0, 2); clouds = Mathf.Clamp(clouds, 0, 3); double N(double v, double a, double b, double d) => double.IsNaN(v) ? d : Math.Max(a, Math.Min(b, v)); altitude = N(altitude, -1500, 15000, 600); temperature = N(temperature, -40, 140, 70); return this; }
    }

    /// <summary>Who plays, whose turn it is and on which hole. It outlives the course, because opening one starts the scene again.
    /// The same rules serve a round at one PC and one over the internet; there the host decides whose turn it is.</summary>
    public static class Match
    {
        public static readonly List<Golfer> All = new List<Golfer>(); static readonly List<Golfer> order = new List<Golfer>();
        public static Golfer Turn; public static int Hole; public static bool Over; public static string Id; public static float Wind;
        /// <summary>When the sky of this round began, on this PC's clock. The sun and the clouds follow from it, so everyone sees the same ones.</summary>
        public static double SkyFrom; public static double SkyAge { get => Time.realtimeSinceStartupAsDouble - SkyFrom; set => SkyFrom = Time.realtimeSinceStartupAsDouble - value; }
        /// <summary>Online: everyone plays at once, instead of one after the other.</summary>
        public static bool Together; public static readonly HashSet<int> Played = new HashSet<int>();
        /// <summary>As a guest: the host's rules and flags, and this player's own rules for later.</summary>
        public static House House, Mine; public static float[][] Pins; public static string PinName;

        public static IEnumerable<Golfer> Here => All.Where(g => g.Here);
        /// <summary>Those who take turns with each other.</summary>
        public static List<Golfer> Group => All.Where(g => !g.Away && g.Round != null && (g.Here || !Together && Online.Now != null)).ToList();
        /// <summary>This PC says whose turn it is.</summary>
        public static bool Decides => Together || !Online.IsGuest;
        /// <summary>The golfer whose turn it is stands at this PC.</summary>
        public static bool Ours => Turn == null || Turn.Here;
        public static bool Several => All.Count > 1;
        /// <summary>Nobody to take turns with right now.</summary>
        public static bool Alone => Group.Count < 2;
        /// <summary>The one whose swings count in the statistics of this PC.</summary>
        public static Golfer Owner => Here.FirstOrDefault();
        /// <summary>How often everyone went to another hole, so that a PC can tell it missed one.</summary>
        public static int Walks;
        public static IEnumerable<string> Order => order.Select(g => g.Id);
        public static void SetOrder(List<string> ids) { var l = order.OrderBy(g => { int i = ids.IndexOf(g.Id); return i < 0 ? 99999 : i; }).ToList(); order.Clear(); order.AddRange(l); }
        /// <summary>Back on the range: the people at this PC stay, their round doesn't.</summary>
        public static void End() { All.RemoveAll(g => !g.Here); order.Clear(); Turn = null; Seated = null; Id = null; trees = null; file = null; land = null; foreach (var g in All) { g.Round = null; g.Keep = null; g.Later = null; } }

        /// <summary>The people at this PC, before a round: always at least one.</summary>
        public static void Ready(Options o) { if (!Here.Any()) All.Insert(0, new Golfer { Name = Golfer.Clean(string.IsNullOrWhiteSpace(o.playerName) ? "Player 1" : o.playerName) }); }
        public static Golfer Add() { int n = Here.Count() + 1; while (All.Any(g => g.Name == "Player " + n)) n++; var x = new Golfer { Name = "Player " + n }; All.Add(x); return x; }

        /// <summary>A course opened: everyone at this PC starts on it. As a guest, the others come in as soon as the host tells about them.</summary>
        public static void Begin(Options o, CourseFile f, CourseBuilder land, string tees, int hole, string id)
        {
            All.RemoveAll(g => !g.Here && (g.LinkId == null || !Online.IsHost)); Ready(o); order.Clear(); Played.Clear(); Over = false; Id = id ?? Net.Wire.Secret(16); if (tees != null) Here.First().Tees = tees; trees = new TreeMap(f, land); file = f; Match.land = land; start = Hole = Mathf.Clamp(hole, 0, f.holes.Length - 1);
            if (!Online.IsGuest) Walks = 0; foreach (var g in All) { g.Round = null; g.Later = null; if (!g.Here) { g.Away = g.Coming = true; g.Keep = null; continue; } g.Away = false; g.Club = g.ClubBefore = null; g.Dirty = false; g.Did = null; Seat(g, tees); } Turn = Here.First();
        }
        static TreeMap trees; static CourseFile file; static CourseBuilder land; static int start; public static Action<Golfer> Seated;
        /// <summary>Gives a golfer a card and a ball.</summary>
        public static void Seat(Golfer g, string tees = null)
        {
            g.Round = new CourseRound(file, land, g.Tees != null && file.teeSets.Contains(g.Tees) ? g.Tees : tees ?? All.FirstOrDefault(x => x.Here && x.Round != null)?.Round.Tees, Online.Now != null && Together ? start : Hole, trees); g.Tees = g.Round.Tees; if (g.Keep != null) g.Round.Load(g.Keep); g.Keep = null; if (!order.Contains(g)) order.Add(g); Seated?.Invoke(g);
        }
        /// <summary>One player went ahead alone; now that there are more, they go on from that hole.</summary>
        public static void Follow() { if (Turn?.Round == null) return; Hole = Turn.Round.Index; Played.Clear(); for (int i = 0; i < file.holes.Length; i++) if (i != Hole && Turn.Round.CardFor(i).Done) Played.Add(i); }
        public static void Remove(Golfer g) { All.Remove(g); order.Remove(g); }

        /// <summary>First everyone tees off, the best score of the last hole first. Then it is whoever lies farthest from the hole. Null when all are done.</summary>
        public static Golfer Next()
        {
            var l = Group.Where(g => g.Round.Index == Hole && !g.Round.Score.Done).OrderBy(g => order.IndexOf(g)).ToList(); return l.FirstOrDefault(g => g.Round.Score.Total == 0 && g.Round.Lie == "tee") ?? l.OrderByDescending(g => g.Round.ToPin).FirstOrDefault();
        }
        /// <summary>The next hole that wasn't played yet, or -1.</summary>
        public static int NextHole() { Played.Add(Hole); int n = file.holes.Length; for (int i = 1; i < n; i++) if (!Played.Contains((Hole + i) % n)) return (Hole + i) % n; return -1; }
        /// <summary>Every other hole has been played.</summary>
        public static bool LastHole => file != null && Enumerable.Range(0, file.holes.Length).All(i => i == Hole || Played.Contains(i));
        /// <summary>Everyone walks to this hole.</summary>
        public static void Walk(int hole)
        {
            var now = order.Select((g, i) => (g, i, s: g.Round != null && g.Round.Index == Hole && g.Round.Score.Done ? g.Round.Score.Total : 99)).OrderBy(x => x.s).ThenBy(x => x.i).Select(x => x.g).ToList(); order.Clear(); order.AddRange(now); Hole = hole; Played.Remove(hole); Over = false; Walks++; foreach (var g in Group) { g.Later = null; g.Round.GoTo(hole); }
        }
        /// <summary>The conditions a shot is played in: this PC's, or the host's.</summary>
        public static Conditions Air(Conditions c) { if (House != null) { c.AltitudeFt = House.altitude; c.TemperatureF = House.temperature; } return c; }
        /// <summary>Where a golfer is, in a few words.</summary>
        public static string Where(Golfer g)
        {
            var r = g.Round; if (g.Coming || r == null) return "joining"; if (g.Away) return "left"; if (r.RoundOver) return "finished"; if (Together && !g.Here || r.Index != Hole && Group.Count > 1) { if (Turn?.Round != null && r.Index != Turn.Round.Index) return "hole " + r.Hole.number; } if (r.Score.Done) return "in the hole"; if (r.Score.Total == 0) return "on the tee"; return r.Putting ? $"{r.ToPin * 3:0} ft, {r.Score.Total + 1} next" : $"{r.ToPin:0} yd, {r.Score.Total + 1} next";
        }
    }
}
