using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Flight;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>What one launch monitor said about one swing.</summary>
    public static class Named
    {
        /// <summary>What the screen calls a launch monitor. Everything that comes in the way GSPro takes it is the "LM connector". The files keep the name "SkyTrak" for it, so older shots and the web app still match.</summary>
        public static string Device(string d) => d?.Replace("SkyTrak", "LM connector");
    }
    public class Reading
    {
        public string Device;
        public LaunchData Launch;
        public double Carry, Total, Offline, ApexFt, Descent;
        public double? ClubSpeed, Smash, Attack, Path, Face, FaceToPath, ImpactH, ImpactV;      // Impact: millimetres from the middle of the face, + toward the toe and up
    }

    /// <summary>One swing, whichever device or protocol it came from. Its own numbers are the merged ones.</summary>
    public class Shot : Reading
    {
        public string Id, Club, BallFrom, ClubFrom;
        public string ClubId;                    // which of the player's own clubs (OwnClub.Id). Null: the first of its kind, as in all older shots
        public string Key => ClubId ?? Club;     // what numbers are grouped by
        public string PlayerId = "local";        // who hit it. A shot fully describes its own flight, so a remote player's swing can be replayed from this object
        public double Scale = 1;                 // matches the drawn flight to the launch monitor's own carry
        public bool IsDemo;
        public long Ts;                          // milliseconds since 1970
        public string SessionId, Ball, Mode = "range", Tag;   // Tag: "SW|9:00" in the wedge matrix
        public bool Excluded;                    // a mishit left out of the statistics
        public double RestDown, RestRight;       // yards from the tee
        public double[] Target;                  // yards down, yards right: the pin it was aimed at in the target game
        public List<Reading> Readings = new List<Reading>();
        public string FallbackFrom; public string[] FallbackFields = new string[0];   // club numbers the club device didn't send

        public DateTime Time => DateTimeOffset.FromUnixTimeMilliseconds(Ts).LocalDateTime;
        public bool IsTest => IsDemo || (Device ?? "").Contains("Test");
        public string Swing => Tag != null && Tag.Contains("|") ? Tag.Split('|')[1] : null;
        public bool SeenBy(string device) => Readings.Count > 0 ? Readings.Any(r => r.Device == device) : Device == device;
        public double? Miss(double[] pin) => pin == null ? (double?)null : Math.Sqrt(Math.Pow(RestDown - pin[0], 2) + Math.Pow(RestRight - pin[1], 2));
    }

    public class Session { public string Id, Name, Note; public long StartedAt; public DateTime Started => DateTimeOffset.FromUnixTimeMilliseconds(StartedAt).LocalDateTime; }

    /// <summary>The golf settings the web app keeps. Change one with IRangeStore.SaveSetting.</summary>
    public class GolfSettings
    {
        readonly JObject j; public GolfSettings(JObject j) { this.j = j ?? new JObject(); }
        public JToken this[string key] => j[key];
        double Num(string k, double d) => (double?)j[k] ?? d; bool Yes(string k) => (bool?)j[k] ?? true; string Text(string k, string d) => (string)j[k] ?? d;
        string[] List(JToken t, params string[] d) => t is JArray a && a.Count > 0 ? a.Select(x => (string)x).ToArray() : d;
        public string Handed => Text("handed", "RH"); public string BallSource => Text("ballSource", "SkyTrak"); public string ClubSource => Text("clubSource", "R10");
        public double AltitudeFt => Num("altitudeFt", 600); public double TemperatureF => Num("temperatureF", 70); public double Firmness => Num("firmness", 1);
        public double FairwayWidth => Num("fairwayWidth", 35); public double PairWindowSec => Num("pairWindowSec", 4); public double R10TeeDistanceFt => Num("r10TeeDistanceFt", 7);
        public bool PairShots => Yes("pairShots"); public bool R10AutoWake => Yes("r10AutoWake"); public bool R10CalibrateTilt => Yes("r10CalibrateTilt"); public bool E6Enabled => Yes("e6Enabled");
        public int E6Port => (int)Num("e6Port", 2483); public int OpenConnectPort => (int)Num("openConnectPort", 921);
        List<OwnClub> clubs; string[] generic; bool? only;
        /// <summary>The generic clubs that stand in for kinds the player has none of, and whether to leave them off the bar.</summary>
        public string[] Generic { get { _ = Clubs; return generic; } }
        public bool OnlyMine => only ??= (bool?)j["onlyMine"] ?? false;
        /// <summary>Every club the player owns, in the bag or not, and the generic ones. The player's are kept under "clubs"; "bag" has the kinds on the bar, for the web app.</summary>
        public IReadOnlyList<OwnClub> Clubs
        {
            get
            {
                if (clubs != null) return clubs; var bag = List(j["bag"], "DR", "W3", "W5", "H4", "I5", "I6", "I7", "I8", "I9", "PW", "GW", "SW", "LW").Where(Club.IsType).Distinct().ToArray();
                var l = (j["clubs"] as JArray)?.OfType<JObject>().Select(OwnClub.Read).Where(c => c != null).GroupBy(c => c.Id).Select(g => g.First()).ToList(); if (l == null || l.Count == 0) { generic = bag; return clubs = OwnClub.Fill(new List<OwnClub>(), bag, false); } generic = List(j["generic"], bag).Where(Club.IsType).Distinct().ToArray(); var all = OwnClub.Fill(l, generic, OnlyMine);
                var now = OwnClub.Codes(all); if (bag.Length > 0 && !bag.Where(c => Club.Web.Contains(c)).OrderBy(c => c).SequenceEqual(now.OrderBy(c => c)))      // the web app or an older game changed its list
                {
                    var g = generic.ToList(); var back = new List<string>(); foreach (var c in Club.Web) { bool want = bag.Contains(c); if (want == now.Contains(c)) continue; if (!want) { g.Remove(c); foreach (var o in l.Where(o => o.Type == c)) o.InBag = false; } else if (l.FirstOrDefault(o => o.Type == c) is OwnClub o) o.InBag = true; else { back.Add(c); if (!g.Contains(c)) g.Add(c); } }
                    generic = g.ToArray(); all = OwnClub.Fill(l, generic, OnlyMine); foreach (var o in all.Where(o => o.Generic && back.Contains(o.Id))) o.InBag = true;
                }
                return clubs = all;
            }
        }
        /// <summary>The ids of the clubs in the bag.</summary>
        public string[] Bag { get { var b = Clubs.Where(c => c.InBag).OrderBy(c => Club.Order(c.Id)).Select(c => c.Id).ToArray(); return b.Length > 0 ? b : new[] { "DR" }; } }
        public string[] Balls => List(j["balls"], "Range ball", "Premium ball");
        /// <summary>The clubs of the wedge matrix, by id. The web app has their kinds under "matrix"; when it changes those, they count.</summary>
        public string[] MatrixClubs
        {
            get
            {
                var kinds = List(j["matrix"]?["clubs"], "PW", "GW", "SW", "LW"); string Kind(string id) => Clubs.FirstOrDefault(c => c.Id == id)?.Type; string Now(string id) => Clubs.FirstOrDefault(c => c.Id == id) is OwnClub o && o.Generic && !o.InBag ? (Clubs.FirstOrDefault(c => !c.Generic && c.InBag && c.Type == id) ?? Clubs.FirstOrDefault(c => !c.Generic && c.Type == id))?.Id ?? id : id; var mine = (j["matrixClubs"] as JArray)?.Select(x => Now((string)x)).Where(id => Kind(id) != null).Distinct().ToArray();
                if (mine != null && mine.Length > 0 && WebKinds(mine.Select(Kind)).OrderBy(c => c).SequenceEqual(kinds.Distinct().OrderBy(c => c))) return mine; return kinds.Select(k => (Clubs.FirstOrDefault(c => c.InBag && c.Type == k) ?? Clubs.FirstOrDefault(c => c.Type == k))?.Id ?? k).Distinct().ToArray();
            }
        }
        public static string[] WebKinds(IEnumerable<string> kinds) { var k = kinds.Where(c => Club.Web.Contains(c)).Distinct().ToArray(); return k.Length > 0 ? k : new[] { "PW" }; }
        public string[] MatrixSwings => List(j["matrix"]?["swings"], "7:30", "9:00", "10:30", "Full");
        public Conditions Conditions => new Conditions { AltitudeFt = AltitudeFt, TemperatureF = TemperatureF, Firmness = Firmness };
    }

    /// <summary>
    /// The only thing the rest of the game knows about launch monitors. A new protocol (a built-in Open Connect
    /// listener, a Bluetooth helper) is one more class that implements this.
    /// All events are raised on Unity's main thread.
    /// </summary>
    public interface IShotSource : IDisposable
    {
        string Status { get; }
        string SetupUrl { get; }                 // page where launch monitors are connected, or null
        bool Connected { get; }
        string Club { get; }                     // the kind of club in hand: "DR"
        string ClubId { get; }                   // which of the player's own
        event Action<Shot> ShotReceived;         // a new swing: play it
        event Action<Shot, bool> ShotUpdated;    // same swing with better numbers (second device paired) or an edit; true = the flight changed, replay it
        event Action Changed;                    // status, club, ball or settings changed
        void SelectClub(string id);
        void Tick();                             // call once per frame
    }

    /// <summary>Everything saved: shots, sessions, settings.</summary>
    public interface IRangeStore
    {
        IReadOnlyList<Shot> Shots { get; }
        IReadOnlyList<Session> Sessions { get; }
        string SessionId { get; }
        GolfSettings Settings { get; }
        string Ball { get; }
        string[] Addresses { get; }              // this PC's network addresses, for the Garmin Golf app
        event Action DataChanged;                // shots or sessions changed
        event Action<string> Failed;             // an edit could not be saved
        void SelectBall(string ball);
        void SetMode(string mode, string tag, double[] target);
        void AddDemo(Shot s);                    // kept in memory only, never saved
        void ClearDemos();
        void NewSession(string name);
        void EditSession(string id, string key, string value);
        void DeleteSession(string id);
        void EditShot(string id, string key, JToken value);
        void DeleteShot(string id);
        void SaveSetting(string key, JToken value);
        void SaveSettings(JObject values);       // several that belong together
        /// <summary>These shots were hit with another of the player's clubs.</summary>
        void PutOnClub(ICollection<string> shotIds, string clubId);
        void SendTestPair();                     // one pretend swing through both launch monitors, saved and marked as a test
        void ExportCsv(string file, Action done);
    }
}
