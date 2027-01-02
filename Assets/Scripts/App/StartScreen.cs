using System.Collections.Generic;
using System.IO;
using System.Linq;
using HomeRange.Course;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The first thing you see: the range or a course.</summary>
    public class StartScreen
    {
        readonly RangeApp app; readonly VisualElement root; VisualElement scrim; List<(string folder, CourseFile file)> courses; CourseFile picked; string folder, tees, pins; int hole; bool list; string shop, told; bool busy, host; string shelf; readonly List<Texture2D> shown = new List<Texture2D>();
        public StartScreen(RangeApp app, VisualElement root) { this.app = app; this.root = root; }
        public bool IsOpen => scrim != null;
        /// <summary>The page with all courses.</summary>
        public void Courses() { shop = null; picked = null; list = true; Draw(); }
        /// <summary>The courses on disk have changed: show the same page with what is there now.</summary>
        public void Again() { Reload(); if (!IsOpen) return; picked = null; Draw(); }
        public void Open() { shop = null; picked = null; list = false; Draw(); Debug.Log("[app] start screen with " + courses.Count + " course(s)"); }
        public void Close() { scrim?.RemoveFromHierarchy(); scrim = null; foreach (var t in shown) Object.Destroy(t); shown.Clear(); }
        public void Reload() => courses = null;
        /// <summary>Straight to the page with the tees of one course.</summary>
        public void Choose(string f) { var c = courses.FirstOrDefault(x => x.folder == f); if (c.file != null) { Pick(c.folder, c.file); } }
        void Pick(string f, CourseFile c) { picked = c; folder = f; tees = app.Options.tees != null && c.teeSets.Contains(app.Options.tees) ? app.Options.tees : c.teeSets[Mathf.Min(1, c.teeSets.Length - 1)]; hole = 0; host = Online.IsHost; pins = PinBook.For(c).Get(app.Options.pins).name; Draw(); }
        static List<(string, CourseFile)> Find()
        {
            var o = new List<(string, CourseFile)>(); foreach (var (root, own) in new[] { (Path.Combine(Application.streamingAssetsPath, "Courses"), false), (Studio.Home, true) }) if (Directory.Exists(root)) foreach (var d in Directory.GetDirectories(root)) if (File.Exists(Path.Combine(d, "course.json"))) try { var c = CourseFile.Load(d); if (c.Playable) o.Add((own ? d : Path.GetFileName(d), c)); } catch (System.Exception e) { Debug.LogWarning($"[app] can't read the course in {d}: {e.Message}"); } return o;
        }
        /// <summary>Esc: back to the first page. The first page itself only closes by choosing.</summary>
        public void Back() { if (shop != null) { if (busy) return; if (shelf != null) { shelf = null; told = null; } else shop = null; Draw(); } else if (picked != null) { picked = null; list = true; Draw(); } else if (list) { list = false; Draw(); } }

        /// <summary>A course that came from another player.</summary>
        static string From(string f) => Path.IsPathRooted(f) ? Net.CoursePack.From(f) : null;
        void Draw()
        {
            app.Hud.Lobby.Commit(); var roll = scrim?.Q<ScrollView>("setup")?.scrollOffset ?? scrim?.Q<ScrollView>("shelf")?.scrollOffset ?? Vector2.zero; Close(); scrim = Ui.Box(root, "scrim"); scrim.name = "start"; Ui.Fill(scrim); scrim.style.backgroundColor = new Color(.03f, .055f, .04f, .88f); scrim.style.alignItems = Align.Center; scrim.style.justifyContent = Justify.Center;
            if (courses == null) courses = Find(); if (shop != null && shelf != null) { Shelf(roll); return; } if (shop != null) { Shop(); return; } if (picked != null) { Setup(roll); return; } if (list) { CoursePage(); return; }
            Ui.Text(scrim, "Home Range", "starttitle"); Ui.Text(scrim, "What would you like to play?", "startsub"); var row = Ui.Row(scrim, null, Justify.Center); row.style.alignItems = Align.Stretch; row.style.flexWrap = Wrap.Wrap; row.style.maxWidth = 1320;
            Tile(row, "start/range", "Driving range", "Free practice, wedge matrix, driving and the target game", () => { if (app.Round == null) { Close(); app.Hud.Refresh(); } else app.Load(RangeApp.Range); });
            int n = courses.Count(x => !Gone(x.folder)); Tile(row, "start/courses", "Courses", n == 0 ? "Add a real course and play it" : $"Play {(n == 1 ? "a course" : $"one of {n} courses")}, or add your own", Courses); Tile(row, "start/join", "Join a game", "Play a round with others, straight from PC to PC", () => { Close(); app.Hud.Lobby.Join(); });
            var foot = Ui.Row(scrim); foot.style.marginTop = 26; if (app.Round != null) Ui.Btn(foot, "Back to the course", false, () => { Close(); app.Hud.Refresh(); }, "plain"); Ui.Btn(foot, "Exit game", false, app.Exit, "danger");
        }
        /// <summary>To Blender and back: the page for a designer's own models.</summary>
        public bool Working => busy;
        void Shop()
        {
            string f = shop, desk = Models.Desk(f, RangeApp.Arg("-exchange")); var q = courses.First(x => x.folder == f).file; var note = Models.Of(f); var card = Ui.Box(scrim, "card"); card.style.width = 760; card.style.maxHeight = Length.Percent(94); Ui.Text(card, "Design it yourself", "menutitle"); var c = new ScrollView(); c.style.flexShrink = 1; card.Add(c); Ui.Text(c, q.name + (note == null || note.pieces == 0 && note.hidden.Count == 0 ? "" : $"  ·  {note.pieces} model{(note.pieces == 1 ? "" : "s")} from {note.file}" + (note.hidden.Count > 0 ? $", {note.hidden.Count} building{(note.hidden.Count == 1 ? "" : "s")} taken away" : "")), "note");
            async void Do(System.Func<string> work) { if (busy) return; if (Agent.Busy) { app.Hud.Say("An AI agent is building a course right now. Please wait until it is done."); return; } busy = true; told = "One moment..."; Draw(); try { told = await System.Threading.Tasks.Task.Run(work); } catch (System.Exception e) { told = e.Message; } busy = false; if (shop == f) { Draw(); } }
            string Bring(string from)
            {
                var r = Making.Exchange.Import(f, from); var say = new List<string>(r.Changes.Select(x => x + ".")); if (r.Models != null) say.Add($"{r.Models.pieces} model{(r.Models.pieces == 1 ? " is" : "s are")} on the course now."); say.AddRange(r.Notes); string all = string.Join("\n", say); if (!r.Rebuild) return all + "\nPlay it to see them."; Remade = all; return "The course is being built again…";
            }
            async void Take(string from)
            {
                if (busy) return; if (Agent.Busy) { app.Hud.Say("An AI agent is building a course right now. Please wait until it is done."); return; } busy = true; told = "Reading the file…"; Draw(); try { Remade = null; told = await System.Threading.Tasks.Task.Run(() => Bring(from)); } catch (System.Exception e) { told = e.Message; Remade = null; } if (Remade == null) { busy = false; if (shop == f) Draw(); return; } Draw();
                app.StartCoroutine(Studio.Remake(app, f, s => { told = "Building the course: " + s + "…"; var l = scrim?.Q<Label>("shoptold"); if (l != null) l.text = told; }, (bad, m) => { busy = false; told = bad != null ? "The course could not be built, so it is as it was before. " + bad : Remade + "\nThe course is ready. Play it to see the changes."; Reload(); if (shop == f && IsOpen) Draw(); }));
            }
            Ui.Text(c, "1.  Export the course and open the file in Blender with File, Import, glTF 2.0. For Unity, get the kit and read the text file in the folder.", "para"); var r1 = Ui.Row(c); r1.style.marginBottom = 10; Ui.Btn(r1, "Export the course", false, () => Do(() => { Making.Exchange.Export(f, Path.Combine(desk, Models.FileName)); return "Saved as " + Path.Combine(desk, Models.FileName); }), "accent", "exportcourse").style.marginLeft = 0; Ui.Btn(r1, "Get the Unity kit", false, () => Do(() => "Saved as " + Kit(Path.Combine(desk, "Unity kit"))), "plain", "unitykit"); if (Directory.Exists(desk)) Ui.Btn(r1, "Show the folder", false, () => Application.OpenURL("file:///" + desk.Replace('\\', '/')), "plain");
            Ui.Text(c, "2.  Change the course. Move, reshape, copy or delete the bunkers, greens, fairways, tees and paths. Sculpt the ground, move pins, and add models of your own. The text file next to the course lists what each name means.", "para"); Ui.Text(c, "3.  Export everything as glTF Binary (.glb) into the same folder, then import it here. The course is built again from it.", "para");
            var files = Directory.Exists(desk) ? new DirectoryInfo(desk).GetFiles("*.glb").Where(x => x.Name != Models.FileName).OrderByDescending(x => x.LastWriteTime).Take(12).ToList() : new List<FileInfo>(); foreach (var x in files) { var file = x; var r = Ui.Row(c, "optrow", Justify.SpaceBetween); var t = Ui.Text(r, $"{x.Name}   ({x.LastWriteTime:MMM d, h:mm tt})", "optlabel"); t.style.flexShrink = 1; Ui.Btn(r, "Import", false, () => Take(file.FullName), "accent", "import/" + x.Name); }
            if (files.Count == 0) Ui.Text(c, "There is no changed file in the folder yet.", "note");
            Ui.Text(c, "Flags, turf and sand of your own: put your pictures in the look folder of this course. A text file there lists the names and settings. Trees and objects can come from Blender or go in that folder too, or from the library that all courses share.", "para").style.marginTop = 10; var r3 = Ui.Row(c); Ui.Btn(r3, "Add from the library", false, () => { if (busy) return; told = null; shelf = "trees"; Draw(); }, "accent", "library").style.marginLeft = 0; Ui.Btn(r3, "Open the look folder", false, () => { try { string l = Own.Start(f); if (RangeApp.Arg("-capture") == null) Application.OpenURL("file:///" + l.Replace('\\', '/')); told = "The look folder is " + l; } catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) { told = e.Message; } Draw(); }, "plain", "lookfolder"); Ui.Btn(r3, "Check the look", false, () => Do(() => { var o = Own.Read(f); return o == null ? "This course has no look folder yet." : o.Problems.Count > 0 ? string.Join("\n", o.Problems) : "The look folder is in order: " + o.Summary + "."; }), "plain", "checklook"); if (told != null) { var t = Ui.Text(c, told, "para"); t.name = "shoptold"; t.style.color = Ui.Warn; }
            var foot = Ui.Row(card, null, Justify.SpaceBetween); foot.style.marginTop = 16; foot.style.flexShrink = 0; var left = Ui.Row(foot); Ui.Btn(left, "Look again", false, () => { told = null; Draw(); }, "plain", "shopagain").style.marginLeft = 0; if (note != null) Ui.Btn(left, "Take the models off", false, () => Do(() => { Models.Remove(f); return "The models are off the course. Your files are still in the folder."; }), "plain", "modelsoff"); if (File.Exists(Path.Combine(f, "layout.json")) && File.Exists(Path.Combine(f, "source", "map.osm"))) Ui.Btn(left, "Undo all shaping", false, () => app.Hud.Ask("Undo all shaping", "The course goes back to how it is on the map. The shapes, pins and ground you imported are taken off. Your files stay in the folder.", "Undo it all", _ => { if (busy || Agent.Busy) return; busy = true; told = "Building the course…"; Making.Layout.Keep(f); Making.Layout.Drop(f); Draw(); app.StartCoroutine(Studio.Remake(app, f, s => { }, (bad, m) => { busy = false; told = bad ?? "The course is as it is on the map again."; Reload(); if (shop == f && IsOpen) Draw(); })); }), "plain", "unshape"); Ui.Btn(foot, "Back", false, Back, "plain", "shopback");
        }
        string Remade;
        /// <summary>The shared library: pieces that every course can take a copy of.</summary>
        void Shelf(Vector2 roll)
        {
            string f = shop; var lib = new Library(Studio.Shelf); var all = lib.All(); var card = Ui.Box(scrim, "card"); card.style.width = 1010; card.style.maxHeight = Length.Percent(94); Ui.Text(card, "Library", "menutitle"); List<Library.Copy> mine; List<(Library.Copy copy, Library.Piece piece, bool own)> newer; string bad = null; try { mine = Library.Of(f); newer = lib.Newer(f); } catch (System.Exception e) { mine = new List<Library.Copy>(); newer = new List<(Library.Copy, Library.Piece, bool)>(); bad = e.Message; }
            Ui.Text(card, $"For {courses.First(x => x.folder == f).file.name}. The course gets its own copy, so it never changes by itself.", "note");
            void Do(System.Func<string> work) { if (busy) return; if (Agent.Busy) { app.Hud.Say("An AI agent is building a course right now. Please wait until it is done."); return; } try { told = work(); } catch (System.Exception e) { told = e.Message; } Draw(); }
            var groups = all.Select(p => p.group).Distinct().ToList(); if (groups.Count > 0 && !groups.Contains(shelf)) shelf = groups[0]; var tabs = Ui.Row(card); tabs.style.flexWrap = Wrap.Wrap; tabs.style.flexShrink = 0; tabs.style.marginBottom = 8; foreach (var x in groups) { string g = x; Ui.Btn(tabs, char.ToUpper(g[0]) + g.Substring(1).Replace('-', ' '), g == shelf, () => { shelf = g; told = null; Draw(); var s = scrim.Q<ScrollView>("shelf"); if (s != null) s.schedule.Execute(() => s.scrollOffset = Vector2.zero); }, null, "shelf/" + g); }
            var c = new ScrollView { name = "shelf" }; c.style.flexShrink = 1; card.Add(c); if (all.Count == 0) Ui.Text(c, "The library is empty. Open its folder to put pieces in it; a text file there says how.", "para"); var wall = Ui.Row(c); wall.style.flexWrap = Wrap.Wrap; wall.style.alignItems = Align.Stretch;
            foreach (var x in all.Where(p => p.group == shelf))
            {
                var p = x; var had = mine.FirstOrDefault(m => m.piece == p.Id); var b = Ui.Box(wall); b.name = "piece/" + p.Id; b.style.width = 225; b.style.marginRight = b.style.marginBottom = 10; b.style.backgroundColor = new Color(1, 1, 1, .05f); b.style.paddingBottom = 8; var im = Ui.Box(b); im.style.height = 169; im.style.flexShrink = 0; if (p.Picture != null) { var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = p.Id }; shown.Add(t); if (t.LoadImage(File.ReadAllBytes(p.Picture), true)) im.style.backgroundImage = new StyleBackground(t); }
                var w = Ui.Box(b); w.style.paddingLeft = w.style.paddingRight = 8; w.style.paddingTop = 6; w.style.flexGrow = 1; Ui.Text(w, p.title, "optlabel").style.whiteSpace = WhiteSpace.Normal; var small = Ui.Text(w, p.ground != null ? string.Join(", ", p.ground.Keys) : $"{p.wide:0.#} x {p.deep:0.#} m, {p.tall:0.#} m tall", "note"); small.style.marginBottom = 2; if (had != null) { int n = Library.Stands(f, had); var woods = Library.For(f, had); string s = had.use != null ? "In use" : woods.Count > 0 ? $"Replaces the {string.Join(", ", woods).Replace('_', ' ')} trees" + (n > 0 ? $", and stands in {n} place{(n == 1 ? "" : "s")}" : "") : n > 0 ? $"Stands in {n} place{(n == 1 ? "" : "s")}" : "Added, not placed yet"; Ui.Text(w, s + (had.light ? " (light)" : ""), "coursetag"); }
                var r = Ui.Row(b); r.style.flexWrap = Wrap.Wrap; r.style.paddingLeft = 4; r.style.flexShrink = 0;
                if (had != null) Ui.Btn(r, "Take out", false, () => { int n = Library.Stands(f, had); if (had.use == null && n > 0 && !busy) app.Hud.Ask("Take it out", $"{p.title} stands in {n} place{(n == 1 ? "" : "s")} on this course. Those are gone when you take it out.", "Take it out", _ => Do(() => { Library.TakeOut(f, p.Id); return p.title + " is off the course."; })); else Do(() => { Library.TakeOut(f, p.Id); return p.title + " is off the course."; }); }, "plain", "takeout/" + p.Id);
                else { string Added(Library.Copy q) => q.use != null ? $"{p.title} is on the course. Play it to see it." : $"{p.title} is added{(q.light ? " as its light copy" : "")}, but stands nowhere yet. Export the course: in Blender it waits south of the land, ready to copy. Or tell your AI agent where it should stand."; Ui.Btn(r, "Add", false, () => Do(() => Added(lib.Use(f, p.Id, p.Heavy ? false : (bool?)null))), "accent", "add/" + p.Id); if (p.Light) Ui.Btn(r, "Add light", false, () => Do(() => Added(lib.Use(f, p.Id, true))), "plain", "light/" + p.Id); }
                if (p.group == "trees") { var kinds = Own.Woods.ToList(); Ui.Pick(r, "stand/" + p.Id, kinds.Select(k => k.Replace('_', ' ')).ToList(), -1, i => Do(() => { lib.Use(f, p.Id, null, null, kinds[i]); return $"{p.title} stands in for the {kinds[i].Replace('_', ' ')} trees of this course now. Play it to see them."; }), "Replace trees: "); }
            }
            var say = new List<string>(); if (bad != null) say.Add(bad); if (told != null) say.Add(told); say.AddRange(lib.Problems); if (say.Count > 0) { var t = Ui.Text(card, string.Join("\n", say), "para"); t.name = "shoptold"; t.style.color = Ui.Warn; t.style.marginTop = 8; }
            var foot = Ui.Row(card, null, Justify.SpaceBetween); foot.style.marginTop = 12; foot.style.flexShrink = 0; var left = Ui.Row(foot); Ui.Btn(left, "Open the library folder", false, () => Do(() => { string h = lib.Start(); if (RangeApp.Arg("-capture") == null) Application.OpenURL("file:///" + h.Replace('\\', '/')); return "The library is in " + h; }), "plain", "libraryfolder").style.marginLeft = 0; int k = newer.Count(n => !n.own); if (k > 0) Ui.Btn(left, $"Update {k} piece{(k == 1 ? "" : "s")}", false, () => app.Hud.Ask("Update pieces", $"The library has newer versions of {string.Join(", ", newer.Where(n => !n.own).Select(n => n.piece.title))}. This course will look different. The places stay.", "Update", _ => Do(() => string.Join("\n", lib.Renew(f)) + ".")), "accent", "renew"); Ui.Btn(foot, "Back", false, Back, "plain", "shelfback"); c.schedule.Execute(() => c.scrollOffset = roll);
        }
        /// <summary>Lays the package for a designer's own Unity project ready.</summary>
        static string Kit(string to) { string from = Path.Combine(Application.streamingAssetsPath, "UnityKit"); foreach (var x in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) { if (x.EndsWith(".meta")) continue; string at = Path.Combine(to, x.Substring(from.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(at)); File.Copy(x, at, true); } return to; }
        bool Gone(string f) => !Path.IsPathRooted(f) && System.Array.IndexOf(app.Options.removed, f) >= 0;
        void CoursePage()
        {
            var c = Ui.Box(scrim, "card"); c.style.width = 820; c.style.maxHeight = Length.Percent(94); Ui.Text(c, "Courses", "menutitle"); var rows = new ScrollView(); rows.style.flexShrink = 1; c.Add(rows); int shown = 0;
            foreach (var (f, file) in courses)
            {
                if (Gone(f)) continue; shown++; string id = f; var q = file; bool own = Studio.Mine(f); string from = From(f); int edits = own ? Making.Draft.Load(f)?.edits.Count ?? 0 : 0;
                var r = Ui.Row(rows, "optrow", Justify.SpaceBetween); r.name = "course/" + f; var t = Ui.Box(r); t.style.flexShrink = 1; t.style.flexGrow = 1; t.style.flexBasis = 0; t.style.marginRight = 14; Ui.Text(t, q.name, "coursename"); Ui.Text(t, $"{q.place}  ·  {q.holes.Length} holes, par {q.Par}", "courseplace"); Ui.Text(t, own ? (File.Exists(Path.Combine(f, "source", "map.osm")) ? "Added by you" : "Your own design") + (edits > 0 ? $", with {edits} change{(edits == 1 ? "" : "s")} by an AI agent" : "") : from != null ? "Downloaded from " + new string(from.Where(ch => !char.IsControl(ch)).Take(40).ToArray()) : Path.IsPathRooted(f) ? "In your courses folder" : "Comes with the app", "coursetag");
                var b = Ui.Row(r); b.style.flexShrink = 0; if (own) Ui.Btn(b, "Change", false, () => { Close(); app.Hud.Studio.Edit(id); }, "plain", "change/" + f); if (own) Ui.Btn(b, "Design", false, () => { told = null; shelf = null; shop = id; Draw(); }, "plain", "models/" + f); Ui.Btn(b, Path.IsPathRooted(f) ? "Delete" : "Remove", false, () => Drop(id, q.name, edits), "plain", "drop/" + f); Ui.Btn(b, "Play", false, () => Pick(id, q), "accent", "start/" + f);
            }
            if (shown == 0) Ui.Text(rows, "There are no courses here yet.", "para"); int gone = courses.Count(x => Gone(x.folder));
            var foot = Ui.Row(c, null, Justify.SpaceBetween); foot.style.marginTop = 18; foot.style.flexShrink = 0; var left = Ui.Row(foot); Ui.Btn(left, "Add a course", false, () => { Close(); app.Hud.Studio.Open(); }, "accent", "start/add").style.marginLeft = 0; if (gone > 0) Ui.Btn(left, $"Bring back removed courses ({gone})", false, () => { app.Options.removed = new string[0]; app.Options.Save(); Draw(); }, "plain", "bringback"); Ui.Btn(foot, "Back", false, Back, "plain", "coursesback");
        }
        /// <summary>A course the player made is deleted for good. One that comes with the app only leaves the list.</summary>
        void Drop(string f, string name, int edits)
        {
            if (!Path.IsPathRooted(f)) { app.Options.removed = app.Options.removed.Append(f).ToArray(); app.Options.Save(); app.Hud.Say(name + " is off the list. You can bring it back at the bottom of this page."); picked = null; list = true; Draw(); return; }
            app.Hud.Ask($"Delete {name}?", "The course" + (edits > 0 ? $", with {edits} change{(edits == 1 ? "" : "s")} by an AI agent," : "") + " is deleted from this PC. This can't be undone. " + (Studio.Mine(f) ? "You can add the course again later, but without its changes." : "To play it again you need its files again.") + "", "Delete course", _ =>
            {
                if (Agent.Busy) { app.Hud.Say("An AI agent is building a course right now. Please wait until it is done."); return; }
                try { Directory.Delete(f, true); } catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) { app.Hud.Say("Some files of this course are in use, so it could not be deleted completely."); Debug.LogWarning("[app] delete: " + e.Message); }
                PinBook.Forget(f); picked = null; list = true; Again(); if (app.Round != null && app.Round.File.Folder != null && Path.GetFullPath(app.Round.File.Folder) == Path.GetFullPath(f)) app.Load(RangeApp.Range);
            }, null, true);
        }
        static void Tile(VisualElement p, string id, string title, string text, System.Action go) { var b = Ui.Btn(p, "", false, go, "tile", id); Ui.Text(b, title, "tiletitle").pickingMode = PickingMode.Ignore; Ui.Text(b, text, "tiletext").pickingMode = PickingMode.Ignore; }
        /// <summary>Time of day, sky and wind: the same choices here and in the menu.</summary>
        public static void WeatherRows(VisualElement c, RangeApp app, System.Action done, bool wind)
        {
            var o = app.Options; void Set(System.Action a) { a(); o.Save(); app.Sky.Apply(); done(); }
            VisualElement Line(string text) { var r = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r, text, "optlabel"); return r; }
            Ui.Choice(Line("Time of day"), "time", Weather.Times, o.time, i => Set(() => o.time = i)); Ui.Choice(Line("Weather"), "sky", Weather.Skies, o.sky, i => Set(() => o.sky = i)); if (o.sky == 0) Ui.Choice(Line("Clouds"), "clouds", Weather.Amounts, o.clouds, i => Set(() => o.clouds = i)); Ui.Choice(Line("The sun"), "sun", Weather.Suns, o.sunMoves, i => Set(() => o.sunMoves = i)); if (!wind) return;
            Ui.Choice(Line("Wind"), "wind", Weather.Winds, o.wind, i => Set(() => o.wind = i)); if (o.wind > 0) Ui.Pick(Line("Wind from"), "windfrom", Weather.Froms.ToList(), o.windFrom, i => Set(() => o.windFrom = i));
        }
        void Setup(Vector2 roll)
        {
            var card = Ui.Box(scrim, "card"); card.style.width = 640; card.style.maxHeight = Length.Percent(96); Ui.Text(card, picked.name, "menutitle"); var c = new ScrollView { name = "setup" }; c.style.flexShrink = 1; card.Add(c); c.schedule.Execute(() => c.scrollOffset = roll); Ui.Text(c, $"{picked.place}  ·  par {picked.Par}", "note"); Ui.Text(c, "Tees", "optlabel"); var g = Ui.Choice(c, "tees", picked.teeSets.Select(t => $"{t}  {picked.holes.Sum(h => h.card[t]):#,0} yd").ToArray(), System.Array.IndexOf(picked.teeSets, tees), i => { tees = picked.teeSets[i]; Draw(); }); g.style.flexWrap = Wrap.Wrap; g.style.maxWidth = Length.Percent(100); g.style.marginTop = 6;
            var h2 = Ui.Row(c, "optrow", Justify.SpaceBetween); h2.style.marginTop = 14; Ui.Text(h2, "Start on hole", "optlabel"); Ui.Pick(h2, "hole", picked.holes.Select(h => $"{h.number}   par {h.par}, {h.card[tees]} yd").ToList(), hole, i => { hole = i; Draw(); });
            var hp = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(hp, "Pins", "optlabel"); var pr = Ui.Row(hp); var sets = PinBook.For(picked).All.Select(x => x.name).ToList(); Ui.Pick(pr, "pinset", sets, sets.IndexOf(pins), i => { pins = sets[i]; Draw(); }); Ui.Btn(pr, "Edit pins", false, () => app.Hud.Pins.Open(picked, pins, hole, n => { pins = n; if (IsOpen) Draw(); }), "plain", "editpins");
            WeatherRows(c, app, Draw, true);
            var h3 = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(h3, "On the green", "optlabel"); Ui.Choice(h3, "putts", new[] { "I putt", "Count for me" }, app.Options.countPutts ? 1 : 0, i => { app.Options.countPutts = i == 1; app.Options.Save(); Draw(); }); Ui.Text(c, app.Options.countPutts ? "Putts are added by distance: 1 inside 8 feet, 2 up to 45 feet, then 3." : "Putt with your launch monitor. Green speed and given putts are under Menu, Putting.", "note");
            Ui.Text(c, "Players at this PC", "optlabel").style.marginTop = 14; app.Hud.Lobby.PlayerRows(c, picked.teeSets, false, Draw);
            if (!Online.IsGuest) { var h4 = Ui.Row(c, "optrow", Justify.SpaceBetween); h4.style.marginTop = 10; Ui.Text(h4, "Online", "optlabel"); Ui.Choice(h4, "online", new[] { "This PC only", "Host a game" }, host ? 1 : 0, i => { host = i == 1; Draw(); }); if (host && !Online.IsHost) app.Hud.Lobby.HostRows(c, Draw); else if (host) Ui.Text(c, $"You are hosting {Online.Now.Name}. Everyone who joined comes along to this course.", "note"); } Ui.Text(c, picked.credit, "note");
            var r = Ui.Row(card, null, Justify.FlexEnd); r.style.marginTop = 16; r.style.flexShrink = 0; if (Studio.Mine(folder)) { string f = folder; Ui.Btn(r, "Change course", false, () => { Close(); app.Hud.Studio.Edit(f); }, "plain", "changecourse"); } Ui.Btn(r, "Back", false, Back, "plain"); Ui.Btn(r, "Tee off", false, TeeOff, "accent", "teeoff");
        }
        void TeeOff()
        {
            { app.Hud.Lobby.Commit(); if (host && Online.Now == null) { string bad = app.Hud.Lobby.Host(); if (bad != null) { app.Hud.Say(bad); return; } } else if (!host && Online.IsHost) Online.Stop(); app.Options.tees = tees; app.Options.pins = pins; app.Options.Save(); app.Load(folder, tees, hole, pins); }
        }
    }
}
