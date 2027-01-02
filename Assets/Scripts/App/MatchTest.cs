using System;
using System.Collections;
using System.IO;
using System.Linq;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>Self-check of rounds with several players. -match local: turns at one PC. -match host, guest, pair: copies of the game that play with each other (tools/matchtest.sh starts them).</summary>
    public class MatchTest : MonoBehaviour
    {
        static int stage; static float began; RangeApp app; CaptureRun run; string role;
        static readonly (string club, float yd)[] Bag = { ("DR", 235), ("W3", 215), ("H4", 190), ("I5", 172), ("I6", 162), ("I7", 151), ("I8", 141), ("I9", 129), ("PW", 116), ("GW", 101), ("SW", 87), ("LW", 74) };
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        static void Check(string what, bool ok) { if (ok) Debug.Log("[match] ok " + what); else Debug.LogError("[match] FAIL " + what); }
        IEnumerator Until(Func<bool> yes, float most, string what) { float end = Time.realtimeSinceStartup + most; while (!yes() && Time.realtimeSinceStartup < end) yield return null; Check(what, yes()); }
        void Type(string field, string text) { var f = app.Hud.GetComponent<UIDocument>().rootVisualElement.Q<TextField>(field); if (f == null) { Check("there is a field " + field, false); return; } f.value = text; }
        VisualElement Find(string name) => app.Hud.GetComponent<UIDocument>().rootVisualElement.Q(name);
        /// <summary>When the sky of this round began, on the clock of the PC: matchtest.sh sees whether everyone has the same.</summary>
        void Sky() => Debug.Log(System.FormattableString.Invariant($"[sky] began {(System.DateTime.UtcNow - System.DateTime.UnixEpoch).TotalSeconds - Match.SkyAge:0.0} clock {app.Sky.Clock:0.000} wind {Match.Wind:0.0}"));
        static string Cards() => string.Join("; ", Match.All.Where(g => g.Round != null).OrderBy(g => g.Name).Select(g => g.Name + " " + string.Join(",", Enumerable.Range(0, g.Round.File.holes.Length).Select(i => g.Round.CardFor(i).Done ? g.Round.CardFor(i).Total.ToString() : "-"))));
        static string State() => $"hole {Match.Hole}, turn {Match.Turn?.Name}, decides {Match.Decides}, over {Match.Over}, " + string.Join("; ", Match.All.Select(g => $"{g.Name} here {g.Here} away {g.Away} hole {g.Round?.Index} total {g.Round?.Score.Total} done {g.Round?.Score.Done} pin {g.Round?.ToPin:0.0}"));

        void Swing()
        {
            var r = app.Round; if (r.Putting) { app.UseRead(); app.Play(app.DemoPutt(1)); return; } float d = r.ToPin; var c = Bag.OrderBy(b => Mathf.Abs(b.yd - d)).First(); if (r.Lie != "tee" && c.club == "DR") c = Bag[1]; var s = DemoShots.Make(c.club, app.Store.Settings.Conditions); if (d < 68) { var l = s.Launch; l.BallSpeedMph *= Mathf.Pow(Mathf.Max(d, 4) / 74, .62f); s.Launch = l; } app.Play(s);
        }
        /// <summary>Plays whenever it is the turn of someone at this PC, until something happens.</summary>
        IEnumerator Play(Func<bool> until, float most, string what)
        {
            float end = Time.realtimeSinceStartup + most; Time.timeScale = 20; int bad = 0; while (!until() && Time.realtimeSinceStartup < end)
            {
                yield return null; if (until()) break; var r = app.Round; if (r == null || app.Leaving || app.Hud.Lobby.Joining || !app.MyTurn() || app.Ball.Flying || !app.Settled || app.Passing || r.Score.Done) continue; var g = Match.Turn;
                if (Match.Decides && !Match.Alone && Match.Next() != g && bad++ < 3) Check($"{g.Name} is the right one to play ({State()})", false); if (r.Score.Total > 11) { while (!r.Score.Done && r.Putting) { app.PickUp(); yield return null; } if (!r.Score.Done) { var p = r.Pin; r.Load(Near(r)); } } if (!r.Score.Done && !app.Passing && app.MyTurn()) Swing(); yield return null;
            }
            Time.timeScale = 1; if (!until()) Debug.Log("[match] stuck: " + State()); Check(what, until());
        }
        /// <summary>Someone who can't get there is put beside the hole, so that a test never hangs on one hole.</summary>
        static CourseRound.Saved Near(CourseRound r) { var s = r.Save(); s.x = r.Pin.x + .4f; s.z = r.Pin.y; s.lie = "green"; return s; }
        IEnumerator Fly() { yield return null; Time.timeScale = 12; while (app.Ball.Flying) yield return null; yield return null; yield return null; Time.timeScale = 1; }

        public IEnumerator Run(RangeApp app, CaptureRun run)
        {
            this.app = app; this.run = run; role = RangeApp.Arg("-match"); stage++; if (stage == 1) { began = Time.realtimeSinceStartup; Application.logMessageReceived += (m, _, t) => { if (t == LogType.Exception) Application.Quit(1); }; } yield return Wait(1.5f);
            if (role == "local") yield return Local(); else if (role == "host") yield return Host(); else yield return Guest(); if (!app.Leaving) { Debug.Log($"[match] done after {Time.realtimeSinceStartup - began:0} s"); Application.Quit(); }
        }
        // ---------------- One PC ----------------
        IEnumerator Local()
        {
            if (stage == 1)
            {
                app.Hud.Start.Open(); yield return Wait(.4f); yield return run.Shot("m-start"); run.Click("start/courses"); yield return Wait(.3f); run.Click("start/woodward-oaks"); yield return Wait(.4f); Find("setup").Q<ScrollView>(); var sv = (ScrollView)Find("setup"); sv.scrollOffset = new Vector2(0, 9999); yield return Wait(.3f);
                for (int i = 0; i < 4; i++) { run.Click("addplayer"); yield return Wait(.3f); ((ScrollView)Find("setup")).scrollOffset = new Vector2(0, 9999); yield return Wait(.2f); } Check("five players", Match.Here.Count() == 5); Type("player/0/name", "Alex"); Type("player/1/name", "Kim"); Type("player/2/name", "Sam W. from next door"); run.Click("player/1/hand"); yield return Wait(.3f); run.Click("player/1/hand/Left-handed"); yield return Wait(.4f); run.Click("player/2/tees"); yield return Wait(.3f); run.Click("player/2/tees/Forward"); yield return Wait(.4f); yield return run.Shot("m-setup");
                Check("names stay while the page changes", Match.Here.Select(g => g.Name).Take(3).SequenceEqual(new[] { "Alex", "Kim", "Sam W. from next doo" })); run.Click("teeoff"); yield break;
            }
            var a = Match.All; Check("everyone is on the first tee", a.Count == 5 && a.All(g => g.Round != null && g.Round.Index == 0 && g.Round.Score.Total == 0) && app.Round == a[0].Round && Match.Turn == a[0]); Check("own tees", a[2].Round.Tees == "Forward" && a[0].Round.Tees != "Forward"); yield return run.Shot("m-first");
            // A swing from the launch monitor counts for whoever's turn it is
            int shots = app.Store.Shots.Count; app.Store.SendTestPair(); yield return Until(() => app.Ball.Flying, 6, "the first player's swing flies"); Check("the first player's swing is in the statistics", !app.Selected.Excluded); Check("it counts for the first player only", a[0].Round.Score.Strokes == 1 && a.Skip(1).All(g => g.Round.Score.Strokes == 0)); yield return Wait(2.5f); yield return Fly(); Check("the turn is still with the one who played while the ball is looked at", Match.Turn == a[0]); yield return Until(() => Match.Turn == a[1], 8, "then the next one steps up"); Check("left-handed player", app.Handed == "LH" && HomeRange.Course.Lie.LeftHanded); yield return Wait(.4f); yield return run.Shot("m-second");
            app.Store.SendTestPair(); yield return Until(() => app.Ball.Flying, 6, "the second player's swing flies"); yield return Wait(2.5f); yield return Fly(); { var s = app.Store.Shots.LastOrDefault(); Check("the second player's swing stays out of the statistics", s != null && s.Excluded && app.Store.Shots.Count == shots + 2); }
            app.TakeBack(); yield return null; Check("a swing can be taken back before the turn passes", Match.Turn == a[1] && a[1].Round.Score.Strokes == 0); yield return Wait(5); Check("and the turn stays then", Match.Turn == a[1]); Swing(); yield return Fly(); Check("second player on the course", a[1].Round.Score.Strokes == 1); var before = a[2].Round.Score.Strokes; yield return Wait(1.4f); app.Play(DemoShots.Make("I7", app.Store.Settings.Conditions)); yield return null; Check("a quick swing belongs to the next player", Match.Turn == a[2] && a[2].Round.Score.Strokes == 1); yield return Fly();
            yield return Play(() => Match.Next() != null && a.All(g => g.Round.Score.Total > 0), 60, "everyone has teed off"); yield return Until(() => !app.Passing, 10, "and someone is next"); Check("the one farthest from the hole plays", Match.Turn == a.Where(g => !g.Round.Score.Done).OrderByDescending(g => g.Round.ToPin).First()); yield return Wait(1); Check($"the other balls are on the course ({app.Others.Showing})", app.Others.Showing >= 1); yield return run.Shot("m-others");
            yield return Play(() => Match.Hole == 1, 200, "the first hole ends when all are in"); Check("everyone walks on together", a.All(g => g.Round.Index == 1 && g.Round.CardFor(0).Done)); { int best = a.Min(g => g.Round.CardFor(0).Total); Check("the best score has the honour", Match.Turn.Round.CardFor(0).Total == best); }
            yield return Wait(.5f); yield return run.Shot("m-hole2"); app.AddPlayer(); yield return Wait(.3f); Check("a sixth player joins on this hole", a.Count == 6 && a[5].Round.Index == 1 && a[5].Round.CardFor(0).Total == 0); yield return Play(() => Match.Hole == 2, 250, "the second hole ends"); app.Hud.Go("scorecard"); yield return Wait(.5f); yield return run.Shot("m-card"); app.Hud.Go("course"); yield return Wait(.3f);
            var gone = Match.Turn; app.RemovePlayer(gone); yield return Wait(.3f); Check("someone leaves and the round goes on", a.Count == 5 && !a.Contains(gone) && a.Contains(Match.Turn) && app.Round == Match.Turn.Round); app.GiveTurn(a[3]); yield return null; Check("give someone the turn", Match.Turn == a[3]); app.Hud.Lobby.Players(); yield return Wait(.4f); yield return run.Shot("m-players"); run.Click("playersdone"); yield return Wait(.3f);
            for (int i = 0; i < 25; i++) app.AddPlayer(); yield return Wait(.5f); Check("thirty players", a.Count == 30); yield return run.Shot("m-thirty"); app.GiveTurn(Match.Next()); yield return Play(() => a.All(g => g.Round.Score.Total > 0), 200, "thirty players tee off"); app.Hud.Go("scorecard"); yield return Wait(.5f); yield return run.Shot("m-thirtycard"); app.Hud.Go("course"); yield return Wait(.2f);
            yield return Fly(); yield return Until(() => app.Settled, 10, "the last ball is at rest"); for (int i = 0; i < 40 && a.Count > 1; i++) app.RemovePlayer(a[a.Count - 1]); yield return Wait(.3f); Check("alone again", Match.Alone && app.Round == a[0].Round); app.GoToHole(17); yield return Wait(.3f); Check("alone you go where you like", app.Round.Index == 17 && Match.Hole == 17); Swing(); yield return Fly(); Check("and play as before", app.Round.Score.Strokes == 1 && !app.Passing);
        }
        // ---------------- Several PCs ----------------
        static int People => int.Parse(RangeApp.Arg("-people") ?? "4"); static bool Share => RangeApp.Arg("-share") != "0"; static bool Together => RangeApp.Arg("-together") == "1";
        IEnumerator Host()
        {
            if (stage == 1)
            {
                app.Hud.Start.Open(); yield return Wait(.4f); run.Click("start/courses"); yield return Wait(.3f); run.Click("start/" + Directory.GetDirectories(Studio.Home).First()); yield return Wait(.4f); app.Options.hostPort = int.Parse(RangeApp.Arg("-port")); app.Options.hostShare = Share; app.Options.hostTogether = Together; app.Options.wind = 2; app.Options.clouds = 3; app.Options.greenSpeed = 12; if (RangeApp.Arg("-router") != null) app.Options.hostRouter = true;
                ((ScrollView)Find("setup")).scrollOffset = new Vector2(0, 9999); yield return Wait(.2f); run.Click("online/Host a game"); yield return Wait(.4f); Type("player/0/name", "Alex"); Type("hostname", "Saturday game"); Type("hostpassword", "fairway"); ((ScrollView)Find("setup")).scrollOffset = new Vector2(0, 9999); yield return Wait(.3f); yield return run.Shot("m-hostsetup"); run.Click("teeoff"); yield return null; Check("hosting " + Online.Error, Online.IsHost); yield break;
            }
            if (stage == 2)
            {
                if (RangeApp.Arg("-router") != null) { yield return Until(() => Online.Now.RouterSays != null, 20, "the router answers: " + Online.Now.RouterSays); Check("the port is open in the router: " + Online.Now.RouterSays + " " + Online.Now.Outside, Online.Now.RouterSays == "" && Online.Now.Outside != null); }
                app.Hud.Lobby.Players(); yield return Wait(.5f); yield return run.Shot("m-hosting"); app.Hud.Lobby.Close(); yield return Until(() => Match.All.Count == People && Match.All.All(g => !g.Away), 150, $"{People} players from all PCs are here"); Check("names are told apart", Match.All.Select(g => g.Name).Distinct().Count() == People);
                if (Together) { yield return Play(() => app.Round.Played >= 2, 200, "two holes at my own pace"); yield return Until(() => Match.All.All(g => g.Round.Played >= 2), 200, "the others too"); yield return Wait(1); Debug.Log("[cards] " + Cards()); Sky(); app.Hud.Go("scorecard"); yield return Wait(.5f); yield return run.Shot("m-togethercard"); Online.Stop(); yield return Wait(1); yield break; }
                yield return Play(() => Match.Hole == 1, 300, "the first hole with everyone"); yield return Wait(2); Debug.Log("[cards] " + Cards()); Sky(); Check("everyone has a score", Match.All.All(g => g.Round.CardFor(0).Done)); yield return run.Shot("m-hosthole2"); if (RangeApp.Arg("-restart") != null) { yield return Until(() => Match.All.Any(g => g.Away), 60, "someone's game is shut down"); yield return Until(() => Match.All.Count == People && Match.All.All(g => !g.Away), 60, "and they come back"); }
                app.UsePins("Back"); app.Options.sky = 2; app.Options.Save(); app.Sky.Apply(); yield return Wait(2.5f); yield return Play(() => Match.Hole == 2, 400, "the second hole with everyone"); yield return Wait(2); Debug.Log("[cards] " + Cards()); Sky(); app.Hud.Go("scorecard"); yield return Wait(.5f); yield return run.Shot("m-hostcard"); app.Hud.Go("course"); yield return Wait(5);
                Check("everyone is still here: " + State(), Match.All.Count == People && Match.All.All(g => !g.Away)); app.Load("woodward-oaks", "Middle", 3); yield break;
            }
            yield return Until(() => Match.All.Count == People && Match.All.All(g => !g.Away), 90, "everyone comes along to the next course"); yield return Play(() => Match.Hole == 4, 300, "a hole on the next course"); yield return Wait(2); Debug.Log("[cards] " + Cards()); Sky(); Online.Stop(); yield return Wait(.5f); Check("after hosting the host plays on alone", Online.Now == null && Match.Turn.Here && Match.Alone); Swing(); yield return Fly(); Check("and can still play", app.Round.Score.Strokes == 1);
        }
        static bool cut;
        IEnumerator Guest()
        {
            string port = RangeApp.Arg("-port"); bool pair = role == "pair"; if (stage == 1)
            {
                app.Hud.Start.Open(); yield return Wait(.4f); run.Click("start/join"); yield return Wait(.4f); if (pair) { run.Click("addplayer"); yield return Wait(.3f); Type("player/1/name", "Kim"); } Type("player/0/name", "Alex"); bool again = RangeApp.Arg("-again") != null;
                yield return Until(() => Find("join/" + port) != null, 60, "the game shows up in the list"); yield return Wait(.3f); yield return run.Shot("m-join"); if (!again) { Type("joinpassword", "wrong"); yield return Wait(.2f); run.Click("join/" + port); yield return Until(() => Online.Now?.State == "password", 15, "a wrong password is refused"); yield return Wait(.5f); yield return run.Shot("m-password"); }
                Type("joinpassword", "fairway"); Type("joinaddress", "127.0.0.1:" + port); yield return Wait(.2f); run.Click("joingo"); yield return Until(() => Online.Now?.State == "room" && Online.Now.Course != null && !Online.Now.Looking, 60, "in the room: " + Online.Error); yield return Wait(.5f); yield return run.Shot("m-room");
                if (Online.Now.Folder == null && Share) { Check("the course can be downloaded", Online.Now.CanFetch); run.Click("roomfetch"); yield return Wait(.2f); yield return run.Shot("m-fetching"); yield return Until(() => Online.Now.Folder != null, 60, "the course arrives from the host"); }
                else if (!Share) { Check("no download when the host says no", !Online.Now.CanFetch && Find("nocourse") != null && Find("roomfetch") == null); Online.Now.Fetch(); yield return Until(() => Online.Now.FetchSays != null, 15, "the host refuses it too: " + Online.Now.FetchSays); Copy(RangeApp.Arg("-elsewhere"), Path.Combine(Studio.Home, "from-elsewhere")); yield return Wait(.5f); run.Click("roomlook"); yield return Until(() => Online.Now.Folder != null, 15, "the same course from elsewhere is found"); }
                yield return Wait(.5f); yield return run.Shot("m-ready"); run.Click("roomplay"); yield break;
            }
            if (stage == 2)
            {
                yield return Until(() => Online.Now?.State == "playing" && Match.All.Count(g => !g.Away) >= 2, 60, "on the course with the others"); Check("the host's rules", app.Options.wind == 2 && app.Options.clouds == 3 && app.Options.greenSpeed == 12); float w = Match.Wind; if (RangeApp.Arg("-again") != null) Check("back with the old card: " + Cards(), Match.Here.First().Round.Played > 0);
                app.Options.greenSpeed = 9; app.Options.Save(); Check("a guest can't change the rules", app.Options.greenSpeed == 12);
                if (Together) { yield return Play(() => app.Round.Played >= 2 && Match.Here.All(g => g.Round.Played >= 2), 250, "two holes at my own pace"); yield return Until(() => Match.All.All(g => g.Round?.Played >= 2), 200, "the others too"); yield return Wait(.5f); Debug.Log("[cards] " + Cards()); Sky(); yield return Until(() => Online.Now == null, 60, "the host closes the game"); yield break; }
                if (RangeApp.Arg("-again") == null) { yield return Play(() => Match.Hole == 1, 300, "the first hole with everyone"); yield return Wait(1.5f); Debug.Log("[cards] " + Cards()); Sky(); yield return run.Shot("m-guesthole2"); }
                if (!pair && !cut && RangeApp.Arg("-again") == null) { cut = true; Online.Now.Cut(); yield return Until(() => Online.Now?.State == "lost", 5, "the connection breaks"); yield return Until(() => Online.Now?.State == "playing", 30, "and comes back by itself"); }
                yield return Play(() => Match.Hole == 2, 400, "the second hole with everyone"); Check("the host's pins and weather", app.PinSet == "Back" && app.Options.sky == 2); yield return Wait(1.5f); Debug.Log("[cards] " + Cards()); Sky();
                yield return Until(() => app.Hud.Lobby.Joining && Online.Now?.Folder != null, 60, "the host's next course is offered"); yield return Wait(.5f); run.Click("roomplay"); yield break;
            }
            yield return Until(() => Online.Now?.State == "playing", 60, "on the next course"); Check("the host's course and hole", app.Round.File.name.Contains("Woodward") && Match.Hole == 3); yield return Play(() => Match.Hole == 4, 300, "a hole on the next course"); yield return Wait(1.5f); Debug.Log("[cards] " + Cards()); Sky();
            yield return Until(() => Online.Now == null, 60, "the host closes the game"); yield return Wait(.5f); Check("everyone here can play on: " + State(), Match.Ours && Match.Decides && app.Options.greenSpeed != 12); yield return run.Shot("m-after"); yield return Until(() => !app.Passing, 10, "someone is next"); int n = Match.Turn.Round.Score.Strokes; var who = Match.Turn; Swing(); yield return Fly(); Check("and does", who.Round.Score.Strokes + who.Round.Score.Putts > n);
        }
        static void Copy(string from, string to) { Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) { string t = Path.Combine(to, f.Substring(from.Length).TrimStart('\\', '/')); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t, true); } }
    }
}
