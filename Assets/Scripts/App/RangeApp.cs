using System.Collections.Generic;
using System.IO;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>Starts everything: loads the course, listens for shots, plays them.</summary>
    public partial class RangeApp : MonoBehaviour
    {
        public CourseArt art;
        public Camera cam;
        public Light sun;
        public Hud hud;
        public string courseFolder = "home-range";

        public CourseBuilder Course { get; private set; }
        public IShotSource Source { get; private set; }
        public BallView Ball { get; private set; }
        public CameraRig Rig { get; private set; }
        public AutoQuality Quality { get; private set; }
        public Options Options { get; private set; }
        public bool FullScreen { get; private set; }
        public IRangeStore Store { get; private set; }
        public Practice Practice { get; private set; }
        public Hud Hud => hud;
        public Shot Selected { get; private set; }           // the shot shown on the right
        public string Playing { get; private set; }          // the shot last sent through the air
        ShotMarks marks; Transform pin, longest; string longestId; long clearedAt; float nextPin; string dressed = "range"; double[] dressedPin; double dressedWidth; bool flew;

        // ---- Range or course ----
        public const string Range = "home-range"; static string wanted, wantedTees, wantedPins, wantedMatch; static int wantedHole; static bool chosen;
        public WaterMirror Mirror { get; private set; }
        public WindowLight Windows { get; private set; }
        public Weather Sky { get; private set; }
        public Sounds Sound { get; private set; }
        public Companion Phone { get; private set; } Transform[] flags; bool cleared; GameObject slopes; int slopesFor = -1; string clubBefore = "DR";
        PinBook pinBook; bool pinsWait; public string PinSet { get; private set; }
        public CourseRound Round { get; private set; }       // null on the range
        Transform teeMarks; LineRenderer aim; bool settling; float nextHole;
        /// <summary>Opens the range or a course by starting the scene again with it.</summary>
        public void Load(string folder, string tees = null, int hole = 0, string pins = null)
        {
            if (Leaving) return; if (Online.IsGuest) { hud.Ask("Leave the online game?", $"You are in {Online.Now.Name}. The others play on without you.", "Leave the game", _ => { Online.Stop(); Load(folder, tees, hole, pins); }); return; }
            if (Online.IsHost && folder == Range) { if (Online.Now.PCs > 0) { hud.Ask("Close the online game?", "The range is not part of it, so the game closes for everyone who joined.", "Close the game", _ => { Online.Stop(); Load(folder); }); return; } Online.Stop(); } if (Online.IsHost) Online.Now.Moving(); Open(folder, tees, hole, pins, null);
        }
        /// <summary>match: the round of a game online that this belongs to.</summary>
        public void Open(string folder, string tees, int hole, string pins, string match) { wanted = folder; wantedTees = tees; wantedPins = pins; wantedHole = hole; wantedMatch = match; chosen = Leaving = true; StartCoroutine(Reload()); }
        System.Collections.IEnumerator Reload() { hud.Loading(); yield return null; yield return null; UnityEngine.SceneManagement.SceneManager.LoadScene(0); }

        void Awake()
        {
            Options = Options.Load(); if (Match.House != null) { Match.Mine = House.Of(Options, null); Match.House.Put(Options); } Options.Refused = () => { hud.Say("The host sets this"); hud.Refresh(); }; FullScreen = Screen.fullScreen;
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Quality = gameObject.AddComponent<AutoQuality>(); Quality.Coast = Arg("-coast") != null ? int.Parse(Arg("-coast")) : Options.coast; Quality.Trees = Arg("-trees") != null ? int.Parse(Arg("-trees")) : Options.treeReach; Quality.Grass = Arg("-grass") != null ? int.Parse(Arg("-grass")) : Options.grassReach; Quality.Mirror = Arg("-mirror") != null ? int.Parse(Arg("-mirror")) : Options.mirror; Quality.Init(Options.quality);
            string dir = Arg("-course") ?? Path.Combine(Application.streamingAssetsPath, "Courses", wanted ?? courseFolder);
            PinBook.Dir = Options.Folder == null ? null : Path.Combine(Options.Folder, "pins"); var land = CourseFile.Load(dir); if (land.Playable) { pinBook = PinBook.For(land); if (Match.Pins != null && Match.Pins.Length == land.holes.Length) { PinSet = Match.PinName; PutPins(land, Match.Pins); } else { PinSet = pinBook.Get(wantedPins ?? Options.pins).name; PutPins(land, pinBook.Get(PinSet).pins); } }
            Course = new CourseBuilder(land, art, Options.GrassFor(land.Folder));
            Course.Build();
            Quality.Map = Course.Map; Quality.Land = Course; Course.Fill(Quality.Level == AutoQuality.Ultra); Quality.Apply(Course.Terrain);
            Ball = new GameObject("Ball").AddComponent<BallView>(); Ball.Init(Course, art, cam); Ball.KeepTracers = Options.keepTracers;
            Rig = cam.gameObject.AddComponent<CameraRig>(); Rig.View = (CameraRig.Mode)Options.camera; Rig.Init(Ball, Course);
            if (Course.Info.Playable) { Match.Turn = null; Match.Seated = Seated; Match.Begin(Options, Course.Info, Course, wantedTees, wantedHole, wantedMatch); wantedMatch = null; Round = Match.Turn.Round; aim = new GameObject("Aim").AddComponent<LineRenderer>(); aim.sharedMaterial = art.tracer; aim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; aim.positionCount = 2; aim.startColor = new Color(1, 1, 1, .75f); aim.endColor = new Color(1, 1, 1, 0); Flags(); Stand(); Rig.Snap(); } else Match.End();
            marks = new GameObject("Shot marks").AddComponent<ShotMarks>(); marks.Init(Course, art.tracer);
            Connect(); Practice = new Practice(Source, Store, Options);
            Source.ShotReceived += s => { hud.ShowRange(); EndFree(); Hit(s); };      // a real swing is always shown
            Source.ShotUpdated += (s, replay) => { Practice.Correct(s); if (Round != null && replay && Match.Here.FirstOrDefault(g => g.Round?.LastId == s.Id) is Golfer who && MyTurn()) { if (who != Match.Turn) { if (!Match.Decides || Ball.Flying) return; TurnTo(who); } passAt = nextHole = 0; Round.Undo(); Hit(s); } else if (Selected?.Id == s.Id) { Selected = s; if (replay && Playing == s.Id) Fly(s); } };
            Source.Changed += () => { if (Round == null && Source.Connected && Source.Club == "PT" && !MyBag.InBag(Source.ClubId)) { Source.SelectClub(clubBefore); return; } Dress(); hud.Refresh(); };
            Store.DataChanged += () => { if (Selected != null && !Selected.IsDemo && Selected.PlayerId == "local") Selected = Store.Shots.FirstOrDefault(s => s.Id == Selected.Id); Mark(); hud.Refresh(); };
            Store.Failed += hud.Say; Practice.Changed += () => { Dress(); Mark(); hud.Refresh(); };
            Equip();
            new GameObject("Impacts").AddComponent<Impacts>().Init(this); Sound = new GameObject("Sounds").AddComponent<Sounds>(); Sound.Init(this); LieOptions(); RuleOptions(); hud.Init(this); Others = new GameObject("Others").AddComponent<OthersView>(); Others.Init(this, art, cam); Sky = gameObject.AddComponent<Weather>(); Sky.Init(this); new GameObject("Grass").AddComponent<GrassField>().Init(Course, art.grass, cam); Mirror = gameObject.AddComponent<WaterMirror>(); Mirror.Init(this, cam); Windows = gameObject.AddComponent<WindowLight>(); Windows.Init(this); Phone = gameObject.AddComponent<Companion>(); Phone.Init(this); Agent.Begin(this); houseText = Match.House == null ? null : Match.House.Text + Match.Wind; if (Round != null) Online.Now?.Opened(this); if (!chosen && Arg("-capture") == null && Arg("-course") == null) hud.Start.Open();
            if (Arg("-capture") != null) gameObject.AddComponent<CaptureRun>().Init(this, Arg("-capture"));
        }

        bool PutPins(CourseFile f, float[][] pins) { bool moved = false; for (int i = 0; i < f.holes.Length; i++) { var p = pins[i]; if (f.holes[i].pin[0] != p[0] || f.holes[i].pin[1] != p[1]) moved = true; f.holes[i].pin = (float[])p.Clone(); } return moved; }
        void Flags() { if (flags != null) foreach (var f in flags) Destroy(f.gameObject); flags = Round.File.holes.Select(h => Course.MakePin(h.pin[0], h.pin[1])).ToArray(); }
        /// <summary>Plays the rest of the round to another pin set. A ball in the air finishes first.</summary>
        public void UsePins(string name)
        {
            if (Online.IsGuest) { hud.Say("The host sets the pins"); return; } PinSet = pinBook.Get(name).name; Options.pins = PinSet; Options.Save(); pinsWait = Ball.Flying || settling; if (pinsWait) return;
            if (PutPins(Round.File, pinBook.Get(PinSet).pins)) Repinned(); else Phone.CourseChanged(); hud.Refresh();
        }

        /// <summary>Moves the ball, the camera and the aim line to where the next shot is played from.</summary>
        void Stand()
        {
            Ball.SetLie(Round.Ball + (Round.Lie == "tee" && Round.Score.Total == 0 ? Vector3.up * .0214f : Vector3.zero), Round.Heading); Rig.Origin = Round.Ball; Rig.Heading = Round.Heading; Rig.Goal = new Vector3(Round.Pin.x, Course.HeightAt(Round.Pin.x, Round.Pin.y), Round.Pin.y);
            if (teeMarks) Destroy(teeMarks.gameObject); teeMarks = null; var t = Round.Hole.tees[Round.Tees]; var tint = new Dictionary<string, Color> { ["Blue"] = new Color(.1f, .25f, .8f), ["White"] = Color.white, ["Silver"] = new Color(.6f, .62f, .65f), ["Red"] = new Color(.8f, .08f, .08f), ["Black"] = new Color(.06f, .06f, .06f), ["Green"] = new Color(.1f, .45f, .15f), ["Back"] = new Color(.1f, .25f, .8f), ["Middle"] = Color.white, ["Tees"] = Color.white, ["Front"] = new Color(.8f, .08f, .08f) }; var way = Round.Hole.way.Length > 0 ? Round.Hole.way[0] : Round.Hole.pin;
            teeMarks = Course.MakeTeeMarkers(t[0], t[1], CourseRound.Bearing(new Vector2(t[0], t[1]), new Vector2(way[0], way[1])), tint.TryGetValue(Round.Tees, out var c) ? c : Color.yellow, Round.Tees);
            bool putt = Round.Putting && !Round.CountPutts; Rig.Putting = putt; cleared = !putt; if (Match.Ours) PuttClub(putt); for (int i = 0; i < flags.Length; i++) foreach (Transform k in flags[i]) if (!k.name.StartsWith("Cup")) k.gameObject.SetActive(!(i == Round.Index && (putt && Round.ToPin < 9 || Rig.Sunk)));      // close up the flag is taken out
            Slopes(putt);
            if (putt)
            {
                const int N = 24; aim.positionCount = N; aim.widthMultiplier = .014f; float far = Round.ToPin * .9144f; for (int i = 0; i < N; i++) { var q = Round.Ball + Quaternion.Euler(0, Round.Heading, 0) * Vector3.forward * far * i / (N - 1); q.y = Course.HeightAt(q.x, q.z) + .035f; aim.SetPosition(i, q); }
                aim.endColor = new Color(1, 1, 1, .75f); return;
            }
            aim.positionCount = 2; aim.endColor = new Color(1, 1, 1, 0); float d = Mathf.Min(230, Vector3.ProjectOnPlane(Round.AimPoint - Round.Ball, Vector3.up).magnitude); var at = Round.Ball + Quaternion.Euler(0, Round.Heading, 0) * Vector3.forward * d; at.y = Course.HeightAt(at.x, at.z); aim.SetPosition(0, at); aim.SetPosition(1, at + Vector3.up * Mathf.Max(5, d * .06f)); aim.widthMultiplier = Mathf.Max(.05f, d * .0022f);
        }
        /// <summary>The putter comes out on the green and goes away after it. The web app passes this on, so SkyTrak can change to putting too.</summary>
        void PuttClub(bool putt)
        {
            if (Source == null) return; if (putt && Source.Club != "PT") { clubBefore = Source.ClubId; Source.SelectClub(MyBag.Any("PT")); } else if (!putt && Source.Club == "PT" && Round.Lie != "fringe") Source.SelectClub(Round.Lie == "tee" ? MyBag.Any("DR") : clubBefore);
        }
        void Slopes(bool putt)
        {
            bool show = putt && Options.greenHelp > 0; if (slopes && (slopesFor != Round.Index || !show)) { Destroy(slopes.GetComponent<MeshFilter>().sharedMesh); Destroy(slopes); slopes = null; } if (show && !slopes) { slopes = Putting.Arrows(Round.Hole.green, Course, art.tracer, Round.Pin); slopesFor = Round.Index; }
        }
        /// <summary>Another grass for the open course; null lets its region decide.</summary>
        public void PickGrass(string id) { var f = Round.File; Options.SetGrass(f.Folder, id); Options.Save(); Course.Map.Sow(HomeRange.Course.Grasses.For(f, id), id == null); }
        public void LieOptions() { Lie.Strength = Options.lies / 2f; Lie.LeftHanded = Handed == "LH"; }
        public void RuleOptions() { Rules.Bounds = Options.outOfBounds; Rules.DropForTwo = Options.dropForTwo; Rules.Count = Options.countPenalties; Rules.After = (Rules.Then)Options.afterPenalty; }
        public void PickDrop(string id) { if (!Ball.Flying && MyTurn()) { Ball.Clear(); Round.Pick(id); if (passAt > 0) passAt = Time.time + 6; } }
        public void GoBack(float metres) { if (!Ball.Flying && MyTurn()) { Ball.Clear(); Round.GoBack(metres); if (passAt > 0) passAt = Time.time + 6; } }
        public void Unplayable() { if (!Ball.Flying && MyTurn(true)) Round.Unplayable(); }
        public void PuttOptions() { CourseShot.Stimp = Options.greenSpeed - (Air.Wet ? 1 : 0); CourseShot.Firm = new[] { .6f, 1, 1.4f, 1.8f }[Options.firm]; if (Round == null) return; foreach (var g in Match.All) if (g.Round != null) { g.Round.CountPutts = Options.countPutts; g.Round.Gimme = Options.gimme; } Stand(); if (hud.Menu != null) hud.Refresh(); }
        /// <summary>Turns the aim: one degree, or half a cup on the green.</summary>
        public void Nudge(float by) { if (MyTurn()) Round.Turn(by * (Round.Putting && !Round.CountPutts ? Mathf.Clamp(Mathf.Atan(.054f / Mathf.Max(.3f, Round.ToPin * .9144f)) * Mathf.Rad2Deg, .1f, 3) : 1)); }
        public void UseRead() { if (MyTurn() && Round.Putting && Round.Read.Found) Round.Turn(Mathf.DeltaAngle(Round.Heading, Round.Heading - Round.AimOff + Round.Read.Degrees)); }
        public void PickUp() { if (Ball.Flying || !Round.Putting || !MyTurn(true)) return; Round.PickUp(); Played("pick", 2.5f); }
        /// <summary>Everyone who plays along is in the hole.</summary>
        public bool HoleDone => Match.Alone ? Round.Score.Done : Match.Next() == null;
        void Settle() { if (!settling) return; settling = false; Round.Settle(); Played("shot", 3.5f); }
        public bool NextHole()
        {
            if (!Match.Alone)
            {
                if (!Match.Decides) { hud.Say("The host goes on to the next hole"); return false; } nextHole = passAt = 0; int h = Match.NextHole(); if (h >= 0) { WalkTo(h); return true; } Match.Over = true; Online.Now?.TurnChanged(); hud.Go("scorecard"); return false;
            }
            nextHole = passAt = 0; Rig.Sunk = false; if (Round.Next()) { Match.Hole = Round.Index; Ball.Clear(); Rig.Snap(); return true; } hud.Go("scorecard"); return false;
        }
        public void GoToHole(int i) { if (!Match.Alone) { if (!Match.Decides) { hud.Say("The host picks the hole"); return; } WalkTo(i); hud.Go("course"); return; } nextHole = passAt = 0; settling = Rig.Sunk = false; Ball.Clear(); Round.GoTo(i); Match.Hole = i; hud.Go("course"); Rig.Snap(); }
        public void TakeBack() { if (!Match.Ours) { MyTurn(true); return; } settling = Rig.Sunk = hostWait = false; nextHole = passAt = 0; Match.Over = false; Ball.Clear(); Round.Undo(); Match.Turn.Did = "undo"; Match.Turn.Dirty = true; }
        public bool CanReplay => Ball.HasShot && !Ball.Flying;
        /// <summary>The last shot again, from where it was hit.</summary>
        public void ReplayLast() { if (!CanReplay) return; if (nextHole > 0) nextHole = Time.time + 14; if (passAt > 0) passAt = Time.time + 14; Ball.Again(); flew = true; hud.Refresh(); }

        void Fly(Shot s) { Playing = s.Id; flew = true; Ball.Play(s, Store.Settings.Conditions); }
        void Hit(Shot s)
        {
            if (Round == null) { HitRange(s); return; } LieOptions(); RuleOptions();
            Settle(); if (!Match.Alone && Match.Decides && (passAt > 0 || Round.Score.Done)) { Pass(); if (Match.Next() == null && !NextHole()) return; LieOptions(); }
            if (!MyTurn(true)) { Selected = s; hud.Refresh(); return; } if (Round.Score.Done && !NextHole()) return; nextHole = passAt = 0; Selected = s; Playing = s.Id; var env = Match.Air(Store.Settings.Conditions); env.Firmness = 1; var c = Round.Hit(s, env); if (c == null) return; var who = Match.Turn; Online.Now?.Hit(who, s, c); settling = flew = true; Rig.Sunk = c.Holed; Ball.Play(c.Path, c.Times, c.Landing, BallView.ClubColor(s.Key), s.Launch); hud.Refresh();
            if (!s.IsDemo && Match.Here.Count() > 1 && s.Excluded != (who != Match.Owner)) { Store.EditShot(s.Id, "player", who == Match.Owner ? null : who.Name); Store.EditShot(s.Id, "excluded", who != Match.Owner); }      // the next one stepped up before the last ball had stopped
        }
        void HitRange(Shot s) { Selected = s; Fly(s); Practice.Hit(s); if (Practice.Mode == "target" && !Practice.Over) nextPin = float.MaxValue; Mark(); hud.Refresh(); }
        public void Replay(Shot s) { Selected = s; if (Round != null) { if (s.Id == Playing) ReplayLast(); hud.Refresh(); return; } Fly(s); Mark(); hud.Refresh(); }
        public void Play(Shot demo)
        {
            demo.SessionId = Store.SessionId; demo.Ball = Store.Ball; demo.Mode = Practice.Mode; demo.Tag = Practice.Tag; if (Practice.Mode == "target" && !Practice.Over) demo.Target = Practice.Pin;
            Store.AddDemo(demo); Hit(demo);
        }
        public void Demo() { if (!MyTurn(true)) return; if (Round != null && Source.Club == "PT") Play(DemoPutt(1)); else DemoSwing(); }
        /// <summary>A made-up putt at the hole: about the right pace, not always the right line.</summary>
        public Shot DemoPutt(float wild)
        {
            float G() => (Random.value + Random.value + Random.value - 1.5f) * 1.2f * wild; var r = Round.Read; float v = r.Found ? r.Speed : Putting.SpeedFor(Round.ToPin * 3 + 1);
            return new Shot { Id = System.Guid.NewGuid().ToString(), Club = "PT", ClubId = Source.Club == "PT" && Source.ClubId != "PT" ? Source.ClubId : null, Device = "Demo", IsDemo = true, Ts = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Launch = new LaunchData { BallSpeedMph = v * (1 + G() * .08f) / Putting.Mph, LaunchDeg = 2, DirectionDeg = G() * 1.2f } };
        }
        void DemoSwing() => Play(DemoShots.Make(Source.ClubId, Store.Settings.Conditions, false, Practice.Tag?.Split('|')[1]));

        /// <summary>Makes the ground match the practice mode.</summary>
        public void Dress()
        {
            if (Round != null) return;
            var mode = Practice.Mode == "driving" || Practice.Mode == "target" ? Practice.Mode : "range"; double w = Store.Settings.FairwayWidth; const float yd = .9144f;
            if (mode == dressed && (mode != "driving" || w == dressedWidth) && (mode != "target" || Practice.Pin == dressedPin)) return; dressed = mode; dressedWidth = w; dressedPin = Practice.Pin;
            if (pin) Destroy(pin.gameObject); Vector2? at = null;
            if (mode == "target") { at = new Vector2((float)Practice.Pin[1], (float)Practice.Pin[0]) * yd; pin = Course.MakePin(at.Value.x, at.Value.y); }
            Course.Dress(mode, (float)w * yd, at);
        }
        /// <summary>Dots where the session's shots stopped, and the longest drive's board.</summary>
        void Mark()
        {
            if (Round != null) return; bool drive = Practice.Mode == "driving"; marks.Show(Options.showMarks ? Practice.Session.Where(s => !s.Excluded && s.Ts > clearedAt && (!drive || s.Club == "DR") && !(Ball.Flying && s.Id == Playing)) : Enumerable.Empty<Shot>(), Selected?.Id);
            var far = drive ? Practice.Longest : null; if (Ball.Flying && far?.Id == Playing) return; string id = far == null ? null : far.Id + far.Total; if (id == longestId) return; longestId = id; if (longest) Destroy(longest.gameObject);
            if (far != null) longest = Course.MakeSign(((float)far.RestRight + 3) * .9144f, (float)far.RestDown * .9144f, (int)System.Math.Round(far.Total, System.MidpointRounding.AwayFromZero));
        }
        public void ClearShots() { clearedAt = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); Selected = null; Playing = null; flew = false; if (Round == null) Ball.Clear(); else Ball.ClearTracers(false); Store.ClearDemos(); Mark(); hud.Refresh(); }        // only this screen: saved shots stay saved
        public void SetView(CameraRig.Mode m) { bool free = m == CameraRig.Mode.Free; if (free && Rig.View != m) hud.FlyHelp(); Rig.View = m; if (!free) { Options.camera = (int)m; Options.Save(); } hud.Refresh(); }      // the game never opens in the free camera
        /// <summary>Back from the free camera to the view from before.</summary>
        public void EndFree() { if (Rig.View == CameraRig.Mode.Free) SetView((CameraRig.Mode)Options.camera); }
        public void SetQuality(int level) { Quality.Set(level); Options.quality = level; Options.Save(); hud.Menu.Refresh(); }
        public void SetFullScreen(bool full)
        {
            FullScreen = full; var d = Screen.mainWindowDisplayInfo;
            if (full) Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); else Screen.SetResolution(d.width * 4 / 5, d.height * 4 / 5, FullScreenMode.Windowed);
            hud.Menu.Refresh();
        }
        public void OptionsChanged() { Options.Save(); Ball.KeepTracers = Options.keepTracers; if (!Options.keepTracers) Ball.ClearTracers(true); Mark(); hud.ApplyOptions(); }
        public void ExportCsv()
        {
            if (!Source.Connected) { hud.Say("Start the Home Range app first (start.bat)"); return; }
            string f = Path.Combine(Arg("-export") ?? Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "Home Range"), $"golf-shots {System.DateTime.Now:yyyy-MM-dd HHmm}.csv"); Store.ExportCsv(f, () => hud.Say("Saved to " + f));
        }
        // ---- Launch monitors ----
        /// <summary>The game's own link to the launch monitors. Null while the web app (start.bat) runs on this PC and does that work, or in a test that uses one.</summary>
        public OwnSource Own { get; private set; }
        float webGone; bool webCame; static string WebPort => Arg("-webport") ?? "3000"; static string Keep => Arg("-keep") ?? Application.persistentDataPath;      // both only for tests
        void Connect()
        {
            string from = Arg("-source"); bool test = Arg("-capture") != null;
            if (from != null || Arg("-data") == null && (test || !OwnSource.IsOpen && OwnSource.WebAppRunning("127.0.0.1:" + WebPort))) { var web = new HomeRangeSource(from ?? "127.0.0.1:" + WebPort); Source = web; Store = web; return; }
            bool first = !OwnSource.IsOpen; int? Port(string a) => int.TryParse(Arg(a), out int p) ? p : (int?)null; var o = Options;
            Own = OwnSource.Open(() =>
            {
                string keep = test ? null : Path.Combine(Keep, "shots-backup");
                return new OwnSetup { Folder = Arg("-data") ?? History(keep), Backups = keep, Log = test ? Path.Combine(Arg("-capture"), "connections.log") : Path.Combine(Keep, "connections.log"), R10 = Path.Combine(Application.streamingAssetsPath, "R10", "HomeRangeR10.exe"), R10Arguments = Port("-fakeR10") is int f ? "-fake " + f : null, OpenConnectPort = Port("-shotport"), GolfAppPort = Port("-golfport"), GuardPort = test ? 0 : int.Parse(WebPort), AutoR10 = () => o.autoR10 && (!test || Port("-fakeR10") != null) };
            }); Source = Own; Store = Own;
            Own.ConnectorSeen += exe =>
            {
                string n = Path.GetFileNameWithoutExtension(exe), low = n.ToLowerInvariant(); if (exe == Options.connector || !new[] { "rela", "pgsim", "skytrak", "opensky", "connect" }.Any(low.Contains)) return;
                Options.connector = exe; Options.Save(); if (Options.startConnector) hud.Say($"From now on Home Range starts {n} for you. Golf settings has a switch for that."); hud.Refresh();
            };
            if (!first) return; Application.quitting += OwnSource.Shut; if (!test && o.startConnector && !string.IsNullOrEmpty(o.connector)) StartConnector();
        }
        public void StartConnector() { string bad = Connector.Start(Options.connector); Own.Log($"starting {Options.connector}: {bad ?? "ok"}"); if (bad != null) hud.Say($"{Path.GetFileNameWithoutExtension(Options.connector)} didn't start: {bad}"); }
        /// <summary>Where the shots are kept: the folder the player chose, the web app's own folder beside the game, or a new one that starts with the newest copy there is.</summary>
        string History(string backups)
        {
            if (!string.IsNullOrEmpty(Options.history) && Directory.Exists(Options.history)) return Options.history;
            try { var at = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath))).Parent; for (int up = 0; up < 2 && at != null; up++, at = at.Parent) foreach (var d in new[] { at }.Concat(at.GetDirectories())) if (File.Exists(Path.Combine(d.FullName, "server", "openconnect.js")) && Directory.Exists(Path.Combine(d.FullName, "data"))) return Path.Combine(d.FullName, "data"); } catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) { Debug.LogWarning("[link] looking for the shot history: " + e.Message); }
            string own = Path.Combine(Keep, "shots");
            if (!File.Exists(Path.Combine(own, "shots.jsonl")) && Directory.Exists(backups)) { var last = Directory.GetDirectories(backups).OrderByDescending(d => d).FirstOrDefault(); if (last != null) try { Directory.CreateDirectory(own); foreach (var f in new[] { "shots.jsonl", "sessions.json", "settings.json" }) if (File.Exists(Path.Combine(last, f))) File.Copy(Path.Combine(last, f), Path.Combine(own, f)); } catch (IOException e) { Debug.LogWarning("[link] " + e.Message); } }
            return own;
        }
        /// <summary>Another folder with a shot history. Everything opens again with it.</summary>
        public void UseHistory(string folder) { if (Round != null) { hud.Say("Go back to the range first"); hud.Refresh(); return; } Options.history = folder; Options.Save(); OwnSource.Shut(); Load(Range); }
        /// <summary>When start.bat is closed while the game runs, the game takes over.</summary>
        void WatchWeb()
        {
            if (Own != null || Arg("-source") != null || Arg("-capture") != null) return; if (Source.Connected) { webCame = true; webGone = 0; return; }
            if (!webCame) return; if (webGone == 0) { webGone = Time.unscaledTime; if (Round != null) hud.Say("start.bat was closed. After this round, open the range and the game takes over."); } if (Round == null && Time.unscaledTime - webGone > 4 && (!hud.Busy || hud.Start.IsOpen && !hud.Menu.IsOpen) && !Ball.Flying) { webCame = false; Load(Range); }
        }

        public void Exit() { Debug.Log("[app] exit"); Application.Quit(); }

        void Update()
        {
            Source.Tick(); Online.Tick(this); if (Leaving) return; WatchWeb(); if (marks && marks.gameObject.activeSelf == Ball.Close) marks.gameObject.SetActive(!Ball.Close); if (Course.Edge?.Stakes) { bool on = Options.stakes && Options.outOfBounds; if (Course.Edge.Stakes.activeSelf != on) Course.Edge.Stakes.SetActive(on); on &= Rig.View == CameraRig.Mode.Top; if (Course.Edge.Line.activeSelf != on) Course.Edge.Line.SetActive(on); }
            if (flew && !Ball.Flying) { flew = false; if (Round != null) { Settle(); Landed(); } Mark(); hud.Refresh(); if (nextPin == float.MaxValue) nextPin = Time.time + 3; }
            if (pinsWait && !Ball.Flying && !settling) { if (Match.Pins != null) UseHostPins(); else UsePins(PinSet); }
            if (passAt > 0 && Time.time > passAt && !Ball.Flying && !settling) Pass();
            if (nextPin > 0 && nextPin < float.MaxValue && Time.time > nextPin && !Ball.Flying) { nextPin = 0; Practice.NextPin(); }
            if (nextHole > 0 && Time.time > nextHole && (!hud.Busy || Online.IsHost && !Match.Alone) && !Ball.Flying) NextHole();
            if (Round != null && !cleared && !Ball.Flying && Time.time - Ball.FinishedAt > 3) { cleared = true; Ball.ClearTracers(false); }
            if (aim) aim.enabled = !Ball.Flying && Time.time - Ball.FinishedAt > 3 && !Round.Score.Done;
            bool free = Rig.View == CameraRig.Mode.Free; if (Input.GetKeyDown(KeyCode.Escape)) { if (free && !hud.Busy) { EndFree(); return; } hud.Back(); }
            Rig.Locked = hud.Busy;
            if (Input.GetKeyDown(KeyCode.F11)) SetFullScreen(!FullScreen);
            if (hud.Busy) return;
            if (!free && Input.GetKeyDown(KeyCode.Space)) Demo(); if (Input.GetKeyDown(KeyCode.R)) ReplayLast(); if (Input.GetKeyDown(KeyCode.M)) { Options.sound = !Options.sound; Options.Save(); hud.Say(Options.sound ? "Sound on" : "Sound off"); }
            if (Round != null && !free)      // flying uses the arrows too
            {
                float turn = Input.GetKey(KeyCode.LeftShift) ? 5 : 1; if (Input.GetKeyDown(KeyCode.LeftArrow)) Nudge(-turn); if (Input.GetKeyDown(KeyCode.RightArrow)) Nudge(turn);
                if (Input.GetKeyDown(KeyCode.U) && Round.CanUndo) TakeBack(); if (Input.GetKeyDown(KeyCode.N) && HoleDone) NextHole();
            }
            for (int i = 0; i < 5; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SetView((CameraRig.Mode)i);
            if (Input.GetKeyDown(KeyCode.Alpha6)) { if (free) EndFree(); else SetView(CameraRig.Mode.Free); }
            for (int i = 0; i < 4; i++) if (Input.GetKeyDown(KeyCode.F1 + i)) SetQuality(i);
        }
        void OnDestroy() => Source?.Dispose();

        public static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    }
}
