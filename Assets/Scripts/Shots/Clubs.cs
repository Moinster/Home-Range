using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>The kinds of club there are, with their "good shot" windows. The fifteen in Web have the same codes and numbers as the web app's clubs.js.</summary>
    public class Club
    {
        public string Code, Name, Cat; public double? Smash; public double[] Vla, Spin; public double Loft;      // Loft: a usual one
        public static readonly Club[] All =
        {
            new Club { Code = "DR", Name = "Driver", Cat = "driver", Smash = 1.46, Vla = new[] { 11d, 16d }, Spin = new[] { 2000d, 2900d }, Loft = 10.5 },
            new Club { Code = "W3", Name = "3 Wood", Cat = "wood", Smash = 1.44, Vla = new[] { 10d, 14d }, Spin = new[] { 3000d, 4200d }, Loft = 15 },
            new Club { Code = "W4", Name = "4 Wood", Cat = "wood", Smash = 1.43, Vla = new[] { 10.5d, 14.5d }, Spin = new[] { 3400d, 4600d }, Loft = 16.5 },
            new Club { Code = "W5", Name = "5 Wood", Cat = "wood", Smash = 1.42, Vla = new[] { 11d, 15d }, Spin = new[] { 3800d, 5000d }, Loft = 18 },
            new Club { Code = "W7", Name = "7 Wood", Cat = "wood", Smash = 1.4, Vla = new[] { 12d, 17d }, Spin = new[] { 4200d, 5600d }, Loft = 21 },
            new Club { Code = "W9", Name = "9 Wood", Cat = "wood", Smash = 1.38, Vla = new[] { 13d, 19d }, Spin = new[] { 4600d, 6200d }, Loft = 24 },
            new Club { Code = "H2", Name = "2 Hybrid", Cat = "hybrid", Smash = 1.41, Vla = new[] { 10d, 14d }, Spin = new[] { 3200d, 4500d }, Loft = 17 },
            new Club { Code = "H3", Name = "3 Hybrid", Cat = "hybrid", Smash = 1.4, Vla = new[] { 10d, 15d }, Spin = new[] { 3500d, 4900d }, Loft = 19 },
            new Club { Code = "H4", Name = "4 Hybrid", Cat = "hybrid", Smash = 1.38, Vla = new[] { 11d, 16d }, Spin = new[] { 3800d, 5200d }, Loft = 22 },
            new Club { Code = "H5", Name = "5 Hybrid", Cat = "hybrid", Smash = 1.37, Vla = new[] { 12d, 17d }, Spin = new[] { 4200d, 5600d }, Loft = 25 },
            new Club { Code = "H6", Name = "6 Hybrid", Cat = "hybrid", Smash = 1.36, Vla = new[] { 14d, 19d }, Spin = new[] { 4800d, 6300d }, Loft = 28 },
            new Club { Code = "H7", Name = "7 Hybrid", Cat = "hybrid", Smash = 1.34, Vla = new[] { 16d, 21d }, Spin = new[] { 5600d, 7200d }, Loft = 31 },
            new Club { Code = "I1", Name = "1 Iron", Cat = "iron", Smash = 1.39, Vla = new[] { 8d, 12d }, Spin = new[] { 3200d, 4400d }, Loft = 16 },
            new Club { Code = "I2", Name = "2 Iron", Cat = "iron", Smash = 1.38, Vla = new[] { 9d, 13d }, Spin = new[] { 3500d, 4700d }, Loft = 18 },
            new Club { Code = "I3", Name = "3 Iron", Cat = "iron", Smash = 1.37, Vla = new[] { 10d, 14d }, Spin = new[] { 3800d, 5000d }, Loft = 20 },
            new Club { Code = "I4", Name = "4 Iron", Cat = "iron", Smash = 1.36, Vla = new[] { 11d, 15d }, Spin = new[] { 4200d, 5500d }, Loft = 22 },
            new Club { Code = "I5", Name = "5 Iron", Cat = "iron", Smash = 1.35, Vla = new[] { 12d, 16d }, Spin = new[] { 4800d, 6000d }, Loft = 25 },
            new Club { Code = "I6", Name = "6 Iron", Cat = "iron", Smash = 1.34, Vla = new[] { 14d, 18d }, Spin = new[] { 5400d, 6700d }, Loft = 28 },
            new Club { Code = "I7", Name = "7 Iron", Cat = "iron", Smash = 1.33, Vla = new[] { 16d, 20d }, Spin = new[] { 6200d, 7500d }, Loft = 32 },
            new Club { Code = "I8", Name = "8 Iron", Cat = "iron", Smash = 1.3, Vla = new[] { 18d, 22d }, Spin = new[] { 7000d, 8300d }, Loft = 36.5 },
            new Club { Code = "I9", Name = "9 Iron", Cat = "iron", Smash = 1.28, Vla = new[] { 20d, 25d }, Spin = new[] { 7600d, 9000d }, Loft = 41 },
            new Club { Code = "PW", Name = "Pitching Wedge", Cat = "wedge", Smash = 1.25, Vla = new[] { 23d, 28d }, Spin = new[] { 8300d, 9800d }, Loft = 46 },
            new Club { Code = "UW", Name = "Utility Wedge", Cat = "wedge", Smash = 1.23, Vla = new[] { 24.5d, 29.5d }, Spin = new[] { 8400d, 9900d }, Loft = 48 },
            new Club { Code = "GW", Name = "Gap Wedge", Cat = "wedge", Smash = 1.21, Vla = new[] { 26d, 31d }, Spin = new[] { 8500d, 10000d }, Loft = 50 },
            new Club { Code = "SW", Name = "Sand Wedge", Cat = "wedge", Smash = 1.17, Vla = new[] { 29d, 34d }, Spin = new[] { 8800d, 10300d }, Loft = 56 },
            new Club { Code = "LW", Name = "Lob Wedge", Cat = "wedge", Smash = 1.12, Vla = new[] { 32d, 38d }, Spin = new[] { 9000d, 10500d }, Loft = 60 },
            new Club { Code = "PT", Name = "Putter", Cat = "putter", Smash = null, Vla = null, Spin = null, Loft = 3 },
        };
        /// <summary>The codes the web app knows.</summary>
        public static readonly string[] Web = { "DR", "W3", "W5", "H4", "I4", "I5", "I6", "I7", "I8", "I9", "PW", "GW", "SW", "LW", "PT" };
        static readonly Dictionary<string, Club> byCode = All.ToDictionary(c => c.Code);
        public static bool IsType(string code) => code != null && byCode.ContainsKey(code);
        // From here on a club can be given by its kind ("DR") or as one of the player's own (OwnClub.Id)
        public static Club Get(string club) => MyBag.TypeOf(club) is string t && byCode.TryGetValue(t, out var c) ? c : null;
        /// <summary>"Driver", or "Driver · Ping G430 Max 10K" when the player filled that in.</summary>
        public static string NameOf(string club) { string kind = Get(club)?.Name ?? club ?? "—", make = MyBag.Find(club)?.Make; return string.IsNullOrEmpty(make) ? kind : kind + " · " + make; }
        public static int Order(string club) { string t = MyBag.TypeOf(club); for (int i = 0; i < All.Length; i++) if (All[i].Code == t) return i * 100 + MyBag.Place(club); return 9999; }
        /// <summary>"Dr", "5w", "7i", "PW". A wedge whose loft is known goes by that: "52°".</summary>
        public static string Short(string club)
        {
            string c = MyBag.TypeOf(club); if (c == null) return "?"; if (MyBag.Find(club)?.Loft is double l && (c == "GW" || c == "UW" || c == "SW" || c == "LW")) return OwnClub.Degrees(l); return c == "DR" ? "Dr" : c.Length == 2 && char.IsDigit(c[1]) ? $"{c[1]}{char.ToLower(c[0])}" : c;
        }
        /// <summary>The short name, with what tells it apart when another club in the bag has the same one: "Dr 9°" and "Dr 10.5°".</summary>
        public static string Tag(string club)
        {
            string s = Short(club); var me = MyBag.Find(club); if (me == null) return s; var same = MyBag.All.Where(o => o != me && (o.InBag || !me.InBag) && Short(o.Id) == s).ToList(); if (same.Count == 0) return s;
            if (me.Loft != null && !s.EndsWith("°") && same.All(o => o.Loft != me.Loft)) return $"{s} {OwnClub.Degrees(me.Loft.Value)}"; if (!string.IsNullOrEmpty(me.Model) && same.All(o => o.Model != me.Model)) return s + " " + (me.Model.Length > 9 ? me.Model.Substring(0, 9).Trim() : me.Model); return $"{s} {MyBag.Place(club) + 1}";
        }
        /// <summary>For lists: "Dr  Ping G430 Max 10K, 9°", or the plain name.</summary>
        public static string Line(string club) { var o = MyBag.Find(club); string l = o == null || o.Make == "" ? NameOf(club) : Short(club) + "  " + o.Make; return o?.Loft == null || l.StartsWith(OwnClub.Degrees(o.Loft.Value)) ? l : l + ", " + OwnClub.Degrees(o.Loft.Value); }
        /// <summary>The nearest code that GSPro has, for the launch monitors.</summary>
        public static string ForLaunchMonitor(string type) => type == "UW" ? "GW" : type == "W9" ? "W7" : type;
        public static double LoftOf(string club) => MyBag.Find(club)?.Loft ?? Get(club)?.Loft ?? 32;
    }

    /// <summary>One club the player owns. Every shot remembers which one hit it, so its numbers stay its own, in the bag or not.
    /// Id is the plain code ("DR") for the first club of a kind, which is also what all older shots say.</summary>
    public class OwnClub
    {
        public string Id, Type, Brand = "", Model = ""; public double? Loft; public bool InBag;
        /// <summary>Not a club of the player's: it stands in on the club bar until they add their own of that kind.</summary>
        public bool Generic;
        public string Make => (Brand + " " + Model).Trim();
        public static string Degrees(double l) => l.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "°";
        public OwnClub Copy() => (OwnClub)MemberwiseClone();
        public JObject Json() { var o = new JObject { ["id"] = Id, ["type"] = Type, ["brand"] = Brand, ["model"] = Model, ["inBag"] = InBag, ["own"] = true }; if (Loft != null) o["loft"] = Loft; return o; }
        public static OwnClub Read(JObject o)
        {
            string id = (o["id"] as JValue)?.ToString(), type = (o["type"] as JValue)?.ToString(); if (string.IsNullOrEmpty(id) || !Club.IsType(type)) return null; string T(string k) => (o[k] as JValue)?.Value as string ?? "";
            if (id == type && o["own"] == null && T("brand") + T("model") == "" && ShotMaker.Num(o["loft"]) == null) return null;      // the first version of My bag listed the generic clubs as the player's
            return new OwnClub { Id = id, Type = type, Brand = T("brand"), Model = T("model"), Loft = ShotMaker.Num(o["loft"]), InBag = o["inBag"]?.Type != JTokenType.Boolean || (bool)o["inBag"] };
        }
        /// <summary>The player's clubs with the generic ones around them. A generic club leaves the bar when the player has one of its kind, or all do when only their own should show.</summary>
        public static List<OwnClub> Fill(List<OwnClub> own, IEnumerable<string> generic, bool onlyMine)
        {
            bool hide = onlyMine && own.Any(o => o.InBag); return own.Concat(generic.Where(c => own.All(o => o.Id != c)).Select(c => new OwnClub { Id = c, Type = c, Generic = true, InBag = !hide && own.All(o => o.Type != c) })).ToList();
        }
        /// <summary>The web app's list of clubs in the bag that goes with these.</summary>
        public static string[] Codes(IEnumerable<OwnClub> clubs) { var c = Club.Web.Where(w => clubs.Any(o => o.InBag && o.Type == w)).ToArray(); return c.Length > 0 ? c : new[] { "DR" }; }
    }

    /// <summary>The player's clubs, for everything that has to name or sort one. The shot source fills it from the golf settings and the shots.</summary>
    public static class MyBag
    {
        static List<OwnClub> all = new List<OwnClub>(); static Dictionary<string, OwnClub> byId = new Dictionary<string, OwnClub>(); static readonly Dictionary<string, string> last = new Dictionary<string, string>();
        public static IReadOnlyList<OwnClub> All => all;
        /// <summary>Goes up with every change.</summary>
        public static int Version { get; private set; }
        public static void Use(IEnumerable<OwnClub> clubs, IEnumerable<Shot> shots, bool adding = false)
        {
            var l = clubs.ToList(); var have = new HashSet<string>(l.Select(c => c.Id));
            // Shots with a club that isn't listed keep it, out of the bag, so no numbers ever disappear
            foreach (var s in shots) if (s.Key != null && !have.Contains(s.Key) && Club.IsType(s.Club)) { have.Add(s.Key); l.Add(new OwnClub { Id = s.Key, Type = s.Club, Generic = s.Key == s.Club }); }
            if (!adding) { var used = new HashSet<string>(shots.Select(s => s.Key)); l.RemoveAll(c => c.Generic && !c.InBag && !used.Contains(c.Id)); }
            all = l.OrderBy(c => System.Array.FindIndex(Club.All, k => k.Code == c.Type)).ThenBy(c => c.Loft ?? Club.All.First(k => k.Code == c.Type).Loft).ToList(); byId = all.ToDictionary(c => c.Id); Version++;
        }
        /// <summary>A new shot with a club from somewhere else.</summary>
        public static void Meet(Shot s) { if (s.Key != null && !byId.ContainsKey(s.Key) && Club.IsType(s.Club)) Use(all, new[] { s }, true); }
        public static OwnClub Find(string id) => id != null && byId.TryGetValue(id, out var c) ? c : null;
        public static string TypeOf(string id) => Find(id)?.Type ?? id;
        public static bool InBag(string id) => Find(id)?.InBag ?? false;
        /// <summary>Which one of its kind it is, from 0.</summary>
        public static int Place(string id) { var me = Find(id); return me == null ? 0 : all.Where(c => c.Type == me.Type).TakeWhile(c => c != me).Count(); }
        public static void Picked(string id) => last[TypeOf(id) ?? ""] = id;
        /// <summary>The club of a kind to take when the game picks one: the one used last, else the first in the bag, else just the kind.</summary>
        public static string Any(string type) => last.TryGetValue(type, out var l) && InBag(l) && TypeOf(l) == type ? l : all.FirstOrDefault(c => c.InBag && c.Type == type)?.Id ?? type;
    }
}
