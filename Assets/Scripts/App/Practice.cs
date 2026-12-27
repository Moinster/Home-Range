using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Shots;

namespace HomeRange.App
{
    /// <summary>What is being practised: open range, wedge matrix, driving or the target game. No drawing in here.</summary>
    public class Practice
    {
        public class Try { public string ShotId; public double Dist, Miss; public int Points; }
        public static readonly string[] Ranges = { "40-100", "60-160", "100-200", "150-250" };
        readonly IShotSource source; readonly IRangeStore store; readonly Options options; readonly Random rng = new Random();
        public event Action Changed;                 // mode, cell, pin or score changed
        public string Mode { get; private set; } = "range";
        public string Tag { get; private set; }
        public double[] Pin { get; private set; }
        public readonly List<Try> Round = new List<Try>();
        public int Band { get; private set; } = 1;
        public bool NewBest { get; private set; }
        public bool Over => Round.Count >= 10;
        public int Score => Round.Sum(r => r.Points);
        public int Best => options.targetBest[Band];

        public Practice(IShotSource source, IRangeStore store, Options options) { this.source = source; this.store = store; this.options = options; source.Changed += Follow; Tell(); }
        /// <summary>When another club gets in hand some other way, the matrix square is let go.</summary>
        void Follow() { if (Mode == "matrix" && Tag != null && Tag.Split('|')[0] != source.ClubId) { Tag = null; Tell(); } }
        void Tell() { store.SetMode(Mode, Tag, Mode == "target" ? Pin : null); Changed?.Invoke(); }

        public void SetMode(string mode)
        {
            if (mode == Mode) return; Mode = mode; Tag = null;
            if (mode == "driving") source.SelectClub(MyBag.Any("DR"));
            if (mode == "matrix") { PickCell(store.Settings.MatrixClubs[0], store.Settings.MatrixSwings.Last()); return; }
            if (mode == "target" && Pin == null) Pin = RandomPin();
            Tell();
        }
        public void PickCell(string club, string swing) { Tag = club + "|" + swing; source.SelectClub(club); Tell(); }
        /// <summary>Choosing a club in the bar. In the matrix this moves to that club's row, so shots are never filed under the wrong club.</summary>
        public void SelectClub(string code)
        {
            if (Mode == "matrix") { if (store.Settings.MatrixClubs.Contains(code)) { PickCell(code, Tag?.Split('|')[1] ?? store.Settings.MatrixSwings.Last()); return; } Tag = null; source.SelectClub(code); Tell(); return; }
            source.SelectClub(code);
        }

        double[] RandomPin() { var r = Ranges[Band].Split('-').Select(int.Parse).ToArray(); return new double[] { Math.Round(r[0] + rng.NextDouble() * (r[1] - r[0])), Math.Round((rng.NextDouble() - .5) * 30) }; }
        public void NextPin() { if (Mode != "target" || Over) return; Pin = RandomPin(); Tell(); }
        public void NewRound(int band) { Band = band; Round.Clear(); NewBest = false; Pin = RandomPin(); Tell(); }
        public static int Points(double miss, double dist) => Math.Max(0, (int)Math.Floor(100 - miss / dist * 100 * 8 + .5));

        public void Hit(Shot s)
        {
            if (Mode != "target" || Over || Pin == null) return;
            var t = new Try { ShotId = s.Id, Dist = Pin[0], Miss = s.Miss(Pin).Value }; t.Points = Points(t.Miss, t.Dist); Round.Add(t); Finish(); Changed?.Invoke();
        }
        /// <summary>The second launch monitor can change the ball data of a swing already scored.</summary>
        public void Correct(Shot s)
        {
            var t = Round.Find(x => x.ShotId == s.Id); if (t == null || s.Target == null) return;
            t.Miss = s.Miss(s.Target).Value; t.Points = Points(t.Miss, t.Dist); Finish(); Changed?.Invoke();
        }
        void Finish() { if (!Over || Round.Any(r => r.ShotId == null)) return; if (Score > options.targetBest[Band] && !UsedDemo) { options.targetBest[Band] = Score; NewBest = true; options.Save(); } }
        bool UsedDemo => Round.Any(r => store.Shots.Any(s => s.Id == r.ShotId && s.IsDemo));

        // ---- Numbers for the panels ----
        public bool Current(Shot s) => s.IsDemo || s.SessionId == store.SessionId;
        public IEnumerable<Shot> Session => store.Shots.Where(Current);
        /// <summary>Demo shots only count while there is nothing real to average, so they never colour your own numbers.</summary>
        public static List<Shot> Real(IEnumerable<Shot> shots) { var l = shots.ToList(); return l.Any(s => !s.IsDemo) ? l.Where(s => !s.IsDemo).ToList() : l; }
        public List<Shot> Drives => Real(Session.Where(s => s.Club == "DR" && !s.Excluded && (source.Club != "DR" || s.Key == source.ClubId)));
        public Shot Longest => Drives.OrderByDescending(s => s.Total).FirstOrDefault();
        public List<Shot> Cell(string tag, bool sessionOnly) => Real(store.Shots.Where(s => !s.Excluded && s.Mode == "matrix" && s.Tag == tag && (!sessionOnly || Current(s))));
    }
}
