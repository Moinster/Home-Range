using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HomeRange.Course;
using HomeRange.Making;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>Make a course: find it, check its holes and scorecard, and build it. Courses land in the player's own folder.</summary>
    public class Studio
    {
        enum Step { Own, Find, Check, Work, Done }
        readonly RangeApp app; readonly VisualElement root; VisualElement scrim; Label status; Step step; string query = "", error, folder, says; List<Fetch.Found> found; CourseMaker maker; MapData map; Draft draft; List<string> problems; Coroutine job; bool busy, bare; string osm;
        public Studio(RangeApp app, VisualElement root) { this.app = app; this.root = root; }
        public bool IsOpen => scrim != null; public bool Busy => busy; public Draft Draft => draft; public CourseMaker Maker => maker; public string Error => error; public string Folder => folder;
        public static string Home => Path.Combine(Options.Folder ?? Application.temporaryCachePath, "courses");
        /// <summary>The shared pieces that every course can take from lie beside the courses.</summary>
        public static string Shelf => RangeApp.Arg("-library") ?? Path.Combine(Options.Folder ?? Application.temporaryCachePath, "library");
        public static bool Mine(string folder) => folder != null && Path.IsPathRooted(folder) && File.Exists(Path.Combine(folder, "draft.json"));

        public void Open() { step = Step.Find; error = null; found = null; Draw(); }
        /// <summary>Change a course that was made here before.</summary>
        public void Edit(string folder) { this.folder = folder; map = null; draft = Draft.Load(folder); osm = draft.osm; error = null; try { Read(draft.lat, draft.lon, draft.loop); step = Step.Check; } catch (Exception e) { error = e.Message; step = Step.Find; } Draw(); }
        public void Close() { if (scrim == null) return; if (job != null) app.StopCoroutine(job); job = null; busy = false; scrim.RemoveFromHierarchy(); scrim = null; map = null; maker = null; app.Hud.Start.Courses(); }
        public void Back() { if (step == Step.Work && maker != null && busy) { app.Hud.Say("Building can't be stopped half way. It takes less than a minute."); return; } if (step == Step.Own || step == Step.Check || step == Step.Work) { if (job != null) app.StopCoroutine(job); job = null; busy = false; error = null; step = Step.Find; Draw(); } else Close(); }

        void Read(double lat, double lon, string loop) { if (Mine(folder) && Layout.Load(folder) != null) { map = draft.scratch ? null : map ?? MapData.Read(File.ReadAllText(Path.Combine(folder, "source", "map.osm"))); maker = CourseMaker.Open(folder, draft, map); Fetch.AddTown(maker, folder); problems = maker.Problems; return; } map = map ?? MapData.Read(File.ReadAllText(Path.Combine(folder, "source", "map.osm"))); maker = new CourseMaker(map, lat, lon, osm, loop); Fetch.AddTown(maker, folder); problems = maker.Problems; }
        void Run(IEnumerator e) { if (job != null) app.StopCoroutine(job); job = app.StartCoroutine(e); }

        // ---- 1. Find ----
        public void Search(string text) { query = text?.Trim() ?? ""; if (query.Length < 3 || busy) return; Run(Searching()); }
        IEnumerator Searching() { busy = true; error = null; found = null; says = "Searching"; Draw(); var f = new Fetch(); yield return f.Search(query, r => found = r); busy = false; error = f.Error; if (error == null && found.Count == 0) error = "No golf course with that name on the map. Try its full name and the town, such as: Bethpage Black, Farmingdale."; Draw(); }
        public static string FolderFor(Fetch.Found f, string home) { string slug = new string((f.Name == "" ? "New course" : f.Name).ToLowerInvariant().Select(c => c < 128 && char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-'); while (slug.Contains("--")) slug = slug.Replace("--", "-"); return Path.Combine(home, "my-" + (slug == "" ? "course" : slug.Substring(0, Mathf.Min(40, slug.Length))) + "-" + f.Osm.Split('/')[1]); }
        void Take(Fetch.Found f) => Run(Taking(f));
        IEnumerator Taking(Fetch.Found f)
        {
            string name = f.Name == "" ? "New course" : f.Name; folder = FolderFor(f, Home);
            if (Mine(folder)) { map = null; Edit(folder); yield break; } busy = true; error = null; says = "Getting the map"; step = Step.Find; Draw(); var get = new Fetch { Say = s => Tell(s) }; map = null; maker = null; if (!File.Exists(Path.Combine(folder, "source", "map.osm"))) yield return get.Map(f, folder); busy = false; error = get.Error; if (error == null) Start(f.Lat, f.Lon, f.Osm, name, f.Place); else Draw();
        }
        /// <summary>From a map that is already in the folder to the page where it is checked.</summary>
        public void Start(double lat, double lon, string osm, string name, string place, string at = null)
        {
            if (at != null) { folder = at; map = null; } this.osm = osm; error = null; try { Read(lat, lon, null); draft = maker.Suggest(name, place, osm); step = Step.Check; } catch (Exception e) { error = e.Message; step = Step.Find; string bad = Path.Combine(folder, "source", "map.osm"); if (at == null && File.Exists(bad)) File.Delete(bad); } Draw();
        }

        // ---- 3. Build ----
        public void Make() { var bad = Agent.Busy ? "An AI agent is building a course right now. Please wait until it is done." : Wrong(draft); if (bad != null) { error = bad; Draw(); return; } Run(Making()); }
        public static string Wrong(Draft draft)
        {
            if (string.IsNullOrWhiteSpace(draft.name)) return "Give the course a name."; foreach (var h in draft.holes) { if (h.par < 3 || h.par > 6) return $"Hole {h.number}: the par has to be 3 to 6."; foreach (var t in draft.tees) if (!h.yards.TryGetValue(t, out int y) || y < 40 || y > 800) return $"Hole {h.number}: the {t} yardage has to be 40 to 800."; } return null;
        }
        IEnumerator Making()
        {
            busy = true; error = null; step = Step.Work; says = "Getting ground height and photo"; Draw(); var make = maker; var d = draft; string dir = folder; maker = null; var get = new Fetch { Say = Tell, Host = app }; if (!d.scratch) yield return get.Land(make.Origin, make.Size, dir); maker = make; if (get.Error != null) { busy = false; error = get.Error; step = Step.Check; Draw(); yield break; }
            Sheet photo = null; Tell("Reading the photo"); yield return null; try { photo = d.scratch ? null : Fetch.ReadPhoto(dir); } catch (Exception e) { error = e.Message; } if (error != null) { busy = false; step = Step.Check; Draw(); yield break; }
            string bad = null; yield return Build(dir, d, make, photo, Tell, e => bad = e); busy = false; if (bad != null) { error = bad; step = Step.Check; Draw(); yield break; }
            app.Hud.Start.Reload(); step = Step.Done; bare = get.NoBuildings; Draw();
        }
        /// <summary>Makes the files, with everything it needs already in the source folder. Built beside the old ones, so a failure never leaves half a course.</summary>
        public static IEnumerator Build(string dir, Draft d, CourseMaker make, Sheet photo, Action<string> tell, Action<string> failed, bool undo = false)
        {
            string next = Path.Combine(dir, "next"), stuck = null; try { if (Directory.Exists(next)) Directory.Delete(next, true); } catch (Exception e) { stuck = "The folder of this course is in use by another program: " + e.Message; } if (stuck != null) { if (undo) Layout.Undo(dir); failed(stuck); yield break; } string progress = null; make.Say = s => progress = s; var c = System.Globalization.CultureInfo.InvariantCulture; var t = Task.Run(() => { System.Threading.Thread.CurrentThread.CurrentCulture = c; if (make.Buildings == 0) Fetch.AddTown(make, dir); Fetch.AddRoads(make, dir); make.Apply(d.edits); var g = d.scratch ? null : Fetch.ReadGround(dir); if (!d.scratch) { make.Above = Fetch.ReadAbove(dir); make.Credit = Fetch.CreditOf(dir); } make.Make(d, g, photo, next, make.Planned ? Layout.Relief(dir) : null); }); while (!t.IsCompleted) { if (progress != null) tell(progress); yield return null; }
            if (t.IsFaulted) { var e = t.Exception.GetBaseException(); Debug.LogWarning("[studio] " + e); string gf = Path.Combine(dir, "source", "ground.tif"); if (e.Message.StartsWith("The height") && File.Exists(gf)) File.Delete(gf); if (undo) Layout.Undo(dir); failed(e.Message); yield break; }
            string trouble = null; try { float Mid(string at) { var s = Layout.Shaped(at); return s == null ? 0 : s[s.Length / 2]; } float raised = Models.Of(dir) == null ? 0 : Mid(next) - Mid(dir); File.Delete(Path.Combine(dir, Layout.ShapedFile)); foreach (var f in Directory.GetFiles(next)) { string to = Path.Combine(dir, Path.GetFileName(f)); if (File.Exists(to)) File.Delete(to); File.Move(f, to); } Directory.Delete(next, true); File.WriteAllText(Path.Combine(dir, "built.json"), "[" + string.Join(",", d.edits.Select(e => e.id)) + "]"); File.Delete(Path.Combine(dir, "changed")); Models.Settle(dir, raised); Layout.Done(dir); } catch (IOException e) { trouble = "The new course files could not be put in place: " + e.Message; } if (trouble != null) { if (undo) Layout.Undo(dir); failed(trouble); yield break; }
            PinBook.Forget(dir); Debug.Log($"[studio] made {d.name}: {d.holes.Count} holes, {make.Found} trees seen, {make.Size:0} m, {d.edits.Count} edits, {make.Buildings} buildings ({make.Blocked} in the way of play), {make.RoadCount} roads, {make.BridgeCount} path bridges");
        }
        /// <summary>Builds a course again after a designer's file was taken over. When that fails, the course goes back to how it was.</summary>
        public static IEnumerator Remake(RangeApp app, string dir, Action<string> tell, Action<string, CourseMaker> done)
        {
            Draft d = null; CourseMaker make = null; Sheet photo = null; string bad = null; try { d = Draft.Load(dir); make = CourseMaker.Open(dir, d, d.scratch ? null : MapData.Read(File.ReadAllText(Path.Combine(dir, "source", "map.osm")))); Fetch.AddTown(make, dir); } catch (Exception e) { bad = e.Message; }
            if (bad == null && !d.scratch) { var get = new Fetch { Say = tell, Host = app }; yield return get.Land(make.Origin, make.Size, dir); bad = get.Error; if (bad == null) { tell("Reading the photo"); yield return null; try { photo = Fetch.ReadPhoto(dir); } catch (Exception e) { bad = e.Message; } } }
            if (bad != null) Layout.Undo(dir); else yield return Build(dir, d, make, photo, tell, e => bad = e, true); done(bad, make);
        }
        void Tell(string s) { says = s; if (status != null) status.text = s + "…"; }

        // ---- Pages ----
        void Draw()
        {
            scrim?.RemoveFromHierarchy(); scrim = Ui.Box(root, "scrim"); scrim.name = "studio"; Ui.Fill(scrim); scrim.style.alignItems = Align.Center; scrim.style.justifyContent = Justify.Center; status = null; var c = Ui.Box(scrim, "card");
            if (step == Step.Own) OwnPage(c); else if (step == Step.Find) FindPage(c); else if (step == Step.Check) CheckPage(c); else if (step == Step.Work) { Ui.Text(c, "Building " + draft.name, "menutitle"); status = Ui.Text(c, says + "…", "para"); Ui.Text(c, draft.scratch ? "This takes less than a minute." : "This can take a few minutes the first time, while the ground height and photo come in.", "note"); }
            else { Ui.Text(c, draft.name + " is ready", "menutitle"); Ui.Text(c, $"{draft.holes.Count} holes, par {draft.holes.Sum(h => h.par)}, {(draft.scratch ? "ready to play" : $"with {maker.Found} trees and bushes found")}{(maker.Buildings > 0 ? $" and {maker.Buildings - maker.Blocked} buildings" : "")}.{(bare ? " The map servers were too busy to send all buildings and roads. Build it again later to add them." : "")} You can change its scorecard later from the page where you choose tees.", "para"); var r = Ui.Row(c, null, Justify.FlexEnd); r.style.marginTop = 18; Ui.Btn(r, "Back to the courses", false, Close, "plain"); Ui.Btn(r, "Choose tees", false, () => { string f = folder; Close(); app.Hud.Start.Choose(f); }, "accent", "playit"); }
        }
        void FindPage(VisualElement c)
        {
            c.style.width = 680; Ui.Text(c, "Add a course", "menutitle"); Ui.Text(c, "Type the course's name and town. The app builds it from public maps, ground heights and aerial photos. It works for the United States and Scotland.", "note"); var r = Ui.Row(c); var f = Ui.Field(r, "findname", query, v => { }); f.isDelayed = false; f.style.flexGrow = 1; f.RegisterValueChangedCallback(e => query = e.newValue); f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { string q = query; f.schedule.Execute(() => Search(q)); } }, TrickleDown.TrickleDown); Ui.Btn(r, "Search", false, () => Search(query), "accent", "findgo").SetEnabled(!busy);
            if (busy) status = Ui.Text(c, says + "…", "para"); if (error != null) Ui.Text(c, error, "para").style.color = Ui.Warn;
            if (found != null) { var list = new ScrollView(); list.style.maxHeight = 420; list.style.marginTop = 8; c.Add(list); foreach (var x in found) { var q = x; var row = Ui.Row(list, "optrow", Justify.SpaceBetween); var t = Ui.Box(row); t.style.flexShrink = 1; Ui.Text(t, q.Name == "" ? "Unnamed course" : q.Name, "optlabel"); Ui.Text(t, q.Place + (!Fetch.Covers(q) ? "  ·  there is no ground height for this country yet" : ""), "note"); Ui.Btn(row, "Choose", false, () => Take(q), "plain", "take/" + q.Osm).SetEnabled(!busy && Fetch.Covers(q)); } }
            var own = Ui.Row(c, "optrow", Justify.SpaceBetween); own.style.marginTop = 14; var words = Ui.Box(own); words.style.flexShrink = 1; words.style.marginRight = 14; Ui.Text(words, "Build your own from scratch", "optlabel"); Ui.Text(words, "Start with plain holes on flat land, then shape them in Blender or Unity.", "note"); Ui.Btn(own, "Start", false, () => { error = null; step = Step.Own; Draw(); }, "plain", "startown").SetEnabled(!busy);
            Ui.Text(c, "Search and map data © OpenStreetMap contributors. Ground height and photos: US Geological Survey. In Scotland, ground height: © Crown copyright Scottish Government, Open Government Licence v3.0. What you type here is sent to OpenStreetMap to find the course.", "note"); var e2 = Ui.Row(c, null, Justify.FlexEnd); e2.style.marginTop = 10; Ui.Btn(e2, "Back", false, Close, "plain", "studioback");
        }
        string ownName = "", ownPlace = ""; int ownHoles = 9; bool ownBig;
        /// <summary>A course that is on no map: plain holes to start with.</summary>
        void OwnPage(VisualElement c)
        {
            c.style.width = 680; Ui.Text(c, "Build your own course", "menutitle"); Ui.Text(c, "You get flat land with simple holes that can be played right away. Then change it in Blender or Unity: move and reshape the holes, shape the ground, and add bunkers, water, trees and buildings.", "para");
            void Line(string label, string id, string v, Action<string> set) { var r = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r, label, "optlabel"); var f = Ui.Field(r, id, v, _ => { }, 340); f.isDelayed = false; f.RegisterValueChangedCallback(e => set(e.newValue)); } Line("Name", "ownname", ownName, v => ownName = v); Line("Place, if you like", "ownplace", ownPlace, v => ownPlace = v);
            int[] n = { 1, 3, 9, 18 }; var r1 = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r1, "Holes to start with", "optlabel"); Ui.Choice(r1, "ownholes", n.Select(x => x.ToString()).ToArray(), Array.IndexOf(n, ownHoles), i => { ownHoles = n[i]; Draw(); }); var r2 = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r2, "Land", "optlabel"); Ui.Choice(r2, "ownland", new[] { "1 km wide", "2 km wide" }, ownBig ? 1 : 0, i => { ownBig = i == 1; Draw(); });
            Ui.Text(c, "Holes can be added and taken away later. The size of the land can't be changed.", "note"); if (error != null) Ui.Text(c, error, "para").style.color = Ui.Warn; var e2 = Ui.Row(c, null, Justify.FlexEnd); e2.style.marginTop = 10; Ui.Btn(e2, "Back", false, Back, "plain"); Ui.Btn(e2, "Make the course", false, () => { try { folder = Exchange.Fresh(Home, ownName, ownPlace, ownHoles, ownBig ? 2048 : 1024); ownName = ownPlace = ""; } catch (Exception x) { error = x.Message; Draw(); return; } Edit(folder); if (error == null) Make(); }, "accent", "makeown");
        }
        void CheckPage(VisualElement c)
        {
            c.style.width = 1220; c.style.maxHeight = Length.Percent(94); c.style.flexDirection = FlexDirection.Row; var left = Ui.Box(c); left.style.width = 470; left.style.flexShrink = 0; const float W = 470, Tall = 520;
            Ui.Text(left, "Check the course", "menutitle").style.marginBottom = 10; var edge = maker.Edge; float x0 = edge.Min(p => p.x), x1 = edge.Max(p => p.x), y0 = edge.Min(p => p.y), y1 = edge.Max(p => p.y), k = Mathf.Min((W - 24) / (x1 - x0), (Tall - 24) / (y1 - y0)), H = (y1 - y0) * k + 24; Vector2 To(Vector2 p) => new Vector2(W / 2 + (p.x - (x0 + x1) / 2) * k, H / 2 - (p.y - (y0 + y1) / 2) * k); var pic = new Chart(W, H); left.Add(pic); pic.Path(new Color(.2f, .32f, .18f), 0, edge.Select(To).ToArray(), true);
            var tint = new Dictionary<string, Color> { ["sea"] = new Color(.3f, .48f, .66f), ["wood"] = new Color(.14f, .25f, .13f), ["lawn"] = new Color(.36f, .54f, .27f), ["stream"] = new Color(.35f, .55f, .72f), ["path"] = new Color(.6f, .6f, .58f), ["water"] = new Color(.35f, .55f, .72f), ["beach"] = new Color(.88f, .8f, .6f), ["rock"] = new Color(.55f, .52f, .47f), ["building"] = new Color(.8f, .77f, .72f), ["pier"] = new Color(.6f, .48f, .36f), ["native"] = new Color(.6f, .55f, .32f), ["fairway"] = new Color(.42f, .64f, .3f), ["tee"] = new Color(.5f, .72f, .4f), ["green"] = new Color(.7f, .92f, .52f), ["bunker"] = new Color(.92f, .85f, .65f) }; var names = new List<(string, Vector2)>(); foreach (var (kind, line, n) in maker.Sketch()) { var p = line.Select(To).ToArray(); if (kind == "hole") { pic.Path(new Color(1, 1, 1, .75f), 1.5f, p); names.Add((n.ToString(), p[0])); } else if (kind == "coast") pic.Path(new Color(.4f, .7f, .9f), 2, p); else pic.Path(tint[kind], 0, p, true); } foreach (var (t, p) in names) { pic.Dot(new Color(.05f, .1f, .07f, .9f), p.x, p.y, 9); pic.Say(t, p.x, p.y); }
            var notes = new ScrollView(); notes.style.flexShrink = 1; notes.style.maxHeight = 150; left.Add(notes); if (problems.Count == 0) Ui.Text(notes, draft.scratch ? "Every hole can be played." : "The map has everything this course needs.", "note"); foreach (string s in problems) Ui.Text(notes, s, "note").style.color = Ui.Warn;

            var s2 = Ui.Box(c); s2.style.flexGrow = 1; s2.style.flexBasis = 0; s2.style.marginLeft = 26; void Line(string label, string id, string v, Action<string> set) { var r = Ui.Row(s2, "optrow", Justify.SpaceBetween); Ui.Text(r, label, "optlabel"); Ui.Field(r, id, v, set, 380); } Line("Name", "cname", draft.name, v => draft.name = v.Trim()); Line("Place", "cplace", draft.place, v => draft.place = v.Trim());
            if (maker.Loops.Count > 1 && !maker.Planned) { var r = Ui.Row(s2, "optrow", Justify.SpaceBetween); Ui.Text(r, "Which course here", "optlabel"); Ui.Pick(r, "loop", maker.Loops, maker.Loops.IndexOf(maker.Loop), i => { string n = draft.name, pl = draft.place, l = maker.Loops[i]; try { Read(draft.lat, draft.lon, l); draft = maker.Suggest(n, pl, osm); } catch (Exception e) { error = e.Message; } Draw(); }); }
            Ui.Text(s2, draft.scratch ? "This is a course of your own. Its shapes, tees and pins come from Blender or Unity: choose Design on the page with the courses." : draft.mapped ? "This scorecard was on the map. Each tee is put where its yardage fits best." : draft.typed ? "These yardages come from you. Each tee is put where its yardage fits best." : "These yardages were measured on the map. Type the numbers from the real scorecard if you have it.", "note");
            var head = Ui.Row(s2); void Cell(VisualElement r, string t, float w) { var l = Ui.Text(r, t, "th"); l.style.width = w; l.style.marginRight = 6; } Cell(head, "Hole", 40); Cell(head, "Par", 58); Cell(head, "Handicap", 66); for (int i = 0; i < draft.tees.Count; i++) { int n = i; Ui.Field(head, "teename/" + i, draft.tees[i], v => Rename(n, v), 92); }
            var rows = new ScrollView(); rows.style.flexShrink = 1; rows.style.flexGrow = 1; s2.Add(rows); foreach (var h in draft.holes) { var q = h; var r = Ui.Row(rows); r.name = "hole/" + h.number; Cell(r, h.number.ToString(), 40); Num(r, "par/" + h.number, h.par, 58, v => q.par = v); Num(r, "hcp/" + h.number, h.handicap, 66, v => q.handicap = v); foreach (string t in draft.tees) { string z = t; Num(r, $"yd/{h.number}/{t}", h.yards.TryGetValue(t, out int y) ? y : 0, 92, v => { q.yards[z] = v; draft.typed = true; }); } }
            Ui.Text(s2, $"Par {draft.holes.Sum(h => h.par)}   ·   " + string.Join("   ·   ", draft.tees.Select(t => $"{t} {draft.holes.Sum(h => h.yards.TryGetValue(t, out int y) ? y : 0):#,0} yd")), "para"); var b = Ui.Row(s2); Ui.Btn(b, "Add tees", false, AddTees, "plain", "addtees").SetEnabled(draft.tees.Count < 5); Ui.Btn(b, "Remove last tees", false, () => { string t = draft.tees[draft.tees.Count - 1]; draft.tees.Remove(t); foreach (var h in draft.holes) h.yards.Remove(t); Draw(); }, "plain", "droptees").SetEnabled(draft.tees.Count > 1); Ui.Btn(b, "Use measured yardages", false, () => { var d = maker.Suggest(draft.name, draft.place, osm); foreach (var h in d.holes) { var o = draft.holes.FirstOrDefault(x => x.number == h.number); if (o != null) { h.par = o.par; h.handicap = o.handicap; } } d.edits = draft.edits; d.last = draft.last; draft = d; Draw(); }, "plain", "measured").SetEnabled(draft.typed);
            if (draft.edits.Count > 0) Ui.Text(s2, $"{draft.edits.Count} change{(draft.edits.Count > 1 ? "s" : "")} made by an AI agent will be built in.", "note"); foreach (var v in s2.Children()) if (v != rows) v.style.flexShrink = 0; if (error != null) Ui.Text(s2, error, "para").style.color = Ui.Warn; var end = Ui.Row(s2, null, Justify.FlexEnd); end.style.marginTop = 10; end.style.flexShrink = 0; Ui.Btn(end, "Back", false, Back, "plain"); Ui.Btn(end, "Build the course", false, () => app.StartCoroutine(Soon()), "accent", "buildit");
        }
        IEnumerator Soon() { yield return null; Make(); }         // a number that is still being typed lands first
        void Num(VisualElement r, string id, int v, float w, Action<int> set) { TextField f = null; f = Ui.Field(r, id, v == 0 ? "" : v.ToString(), t => { if (int.TryParse(t.Trim(), out int n) && n >= 0 && n < 1000) set(n); else if (t.Trim() == "") set(0); else f.SetValueWithoutNotify(v == 0 ? "" : v.ToString()); }, w); }
        void Rename(int i, string v) { v = v.Trim(); string was = draft.tees[i]; if (v == "" || v.Length > 14 || draft.tees.Contains(v)) { Draw(); return; } draft.tees[i] = v; foreach (var h in draft.holes) if (h.yards.TryGetValue(was, out int y)) { h.yards.Remove(was); h.yards[v] = y; } Draw(); }
        void AddTees() { string n = "Tees"; for (int i = draft.tees.Count + 1; draft.tees.Contains(n); i++) n = "Tees " + i; string from = draft.tees[draft.tees.Count - 1]; foreach (var h in draft.holes) h.yards[n] = h.yards.TryGetValue(from, out int y) ? y : 0; draft.tees.Add(n); draft.typed = true; Draw(); }
    }
}
