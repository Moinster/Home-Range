using System.Linq;
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The Esc menu: resume, options, controls, exit. The range keeps listening for shots while it is open.</summary>
    public class Menu
    {
        enum Page { Main, Options, Weather, Putting, Turf, Lies, Rules, Phone, Agent, Controls, Sound }
        readonly RangeApp app; readonly VisualElement scrim, card; Page page;
        public bool IsOpen { get; private set; }

        public Menu(RangeApp app, VisualElement root)
        {
            this.app = app; scrim = Ui.Box(root, "scrim"); scrim.style.position = Position.Absolute; scrim.style.left = scrim.style.right = scrim.style.top = scrim.style.bottom = 0;
            scrim.style.alignItems = Align.Center; scrim.style.justifyContent = Justify.Center; scrim.style.display = DisplayStyle.None; card = Ui.Box(scrim, "card"); card.style.maxHeight = Length.Percent(96);
        }
        public void Open() { IsOpen = true; page = Page.Main; scrim.style.display = DisplayStyle.Flex; Refresh(); }
        public void Close() { IsOpen = false; scrim.style.display = DisplayStyle.None; }
        /// <summary>Esc: open, one page back, or close.</summary>
        public void Back() { if (!IsOpen) Open(); else if (page != Page.Main) Go(Page.Main); else Close(); }
        void Go(Page p) { page = p; Refresh(); }

        public void Refresh()
        {
            if (!IsOpen) return; card.Clear(); var o = app.Options;
            Ui.Text(card, page == Page.Main ? (app.Round != null ? app.Round.File.name : "Home Range") : (page == Page.Phone ? "Phone companion" : page == Page.Agent ? "AI course builder" : page == Page.Turf ? "Greens and grass" : page == Page.Lies ? "Rough, sand and slopes" : page == Page.Rules ? "Penalties and drops" : page == Page.Weather ? "Weather and time of day" : page.ToString()), "menutitle");
            if (page == Page.Main)
            {
                Item("Main menu", () => { Close(); app.Hud.Start.Open(); }); if (app.Round != null || Online.Now != null) Item("Players and online", () => { Close(); app.Hud.Lobby.Players(); }); Item("Options", () => Go(Page.Options)); Item("Sound", () => Go(Page.Sound)); Item("Weather and time of day", () => Go(Page.Weather)); if (app.Round != null) { Item("Putting", () => Go(Page.Putting)); Item("Greens and grass", () => Go(Page.Turf)); Item("Rough, sand and slopes", () => Go(Page.Lies)); Item("Penalties and drops", () => Go(Page.Rules)); Item("Pin positions", () => { Close(); app.Hud.Pins.Open(app.Round.File, app.PinSet, app.Round.Index, app.UsePins); }); } Item("Phone companion", () => Go(Page.Phone)); Item("AI course builder", () => Go(Page.Agent)); Item("Controls", () => Go(Page.Controls));
                Item("Clear shots from view", () => { app.ClearShots(); Close(); });
                var devices = Item("Launch monitors", () => { if (app.Own != null) { Close(); app.Hud.Go("settings"); } else Application.OpenURL(app.Source.SetupUrl); }); devices.SetEnabled(app.Own != null || app.Source.Connected && app.Source.SetupUrl != null);
                // Two beside each other, so Resume and Exit stay on the screen with large text too
                var grid = Ui.Row(card, null, Justify.SpaceBetween); grid.style.flexWrap = Wrap.Wrap; foreach (var b in card.Query<Button>().ToList()) { grid.Add(b); b.style.width = Length.Percent(49); b.style.marginLeft = b.style.marginRight = 0; }
                Ui.Text(card, app.Source.Status, "note");
                Item("Resume", Close, "resume"); Item("Exit game", app.Exit, "exit");
                return;
            }
            if (page == Page.Putting)
            {
                Choice("On the green", new[] { "I putt", "Count for me" }, o.countPutts ? 1 : 0, i => { o.countPutts = i == 1; Putts(); });
                Speed();
                var gim = new[] { 0, 3, 5, 8 }; Choice("Given putts, inside", new[] { "None", "3 ft", "5 ft", "8 ft" }, Array.IndexOf(gim, o.gimme), i => { o.gimme = gim[i]; Putts(); });
                Choice("Help on the green", new[] { "None", "Slopes", "Slopes and read" }, o.greenHelp, i => { o.greenHelp = i; Putts(); });
                Ui.Text(card, "The putter is picked for you on the green. Launch monitors can miss very slow putts: use given putts, or Pick up on the left of the screen.", "note");
            }
            else if (page == Page.Turf)
            {
                Speed(); Choice("Fairway firmness", new[] { "Soft", "Normal", "Firm", "Very firm" }, o.firm, i => { o.firm = i; Putts(); });
                Ui.Text(card, HomeRange.Course.Air.Wet ? $"It is raining: the greens roll at {o.greenSpeed - 1} instead of {o.greenSpeed}, and every ball runs less after it lands." : "Most courses keep their greens between 9 and 11, and tournaments around 12 or 13. Firm fairways let the ball bounce and run further. Rain slows both.", "note");
                var f = app.Round.File; string pick = o.GrassFor(f.Folder); var usual = HomeRange.Course.Grasses.For(f, null); var all = HomeRange.Course.Grasses.All; var names = new[] { "Automatic" }.Concat(all.Select(g => g.Name)).ToArray();
                Choice("Grass on this course", names, pick == null ? 0 : 1 + Array.FindIndex(all, g => g.Id == pick), i => app.PickGrass(i == 0 ? null : all[i - 1].Id), true);
                Ui.Text(card, (pick == null ? (app.Course.Map.OwnTurf ? "Made by the course's designer. " : f.grass != null ? "Chosen by the course's designer. " : "Chosen for where the course is. ") : "") + (app.Course.Map.OwnTurf ? "" : app.Course.Map.Grass.About) + (pick != null ? $" Automatic would be {usual.Name}." : "") + " This changes how the course looks, not how it plays.", "note");
            }
            else if (page == Page.Lies)
            {
                Choice("How much they change a shot", new[] { "Off", "Mild", "Realistic" }, o.lies, i => { o.lies = i; o.Save(); app.LieOptions(); app.Hud.Refresh(); Refresh(); });
                Ui.Text(card, "Rough and sand take speed and spin off the ball, more with long clubs than with wedges. Slopes change its height and direction. You always swing off a mat, so this is added after the launch monitor has read your shot. Your measured numbers stay as they are.", "note");
            }
            else if (page == Page.Rules)
            {
                void Set() { o.Save(); app.RuleOptions(); app.Phone.CourseChanged(); app.Hud.Refresh(); Refresh(); }
                Choice("Out of bounds", new[] { "On", "Off" }, o.outOfBounds ? 0 : 1, i => { o.outOfBounds = i == 0; Set(); });
                if (o.outOfBounds) { Choice("Two-stroke drop instead of a rehit", new[] { "Allowed", "Not allowed" }, o.dropForTwo ? 0 : 1, i => { o.dropForTwo = i == 0; Set(); }); Choice("White boundary stakes", new[] { "Show", "Hide" }, o.stakes ? 0 : 1, i => { o.stakes = i == 0; Set(); }); }
                Choice("After a penalty", new[] { "Let me choose", "Drop", "Hit again" }, o.afterPenalty, i => { o.afterPenalty = i; Set(); });
                Choice("Penalty strokes", new[] { "Count", "Don't count" }, o.countPenalties ? 0 : 1, i => { o.countPenalties = i == 0; Set(); });
                string from = app.Round?.File.boundaryFrom; Ui.Text(card, "Out of bounds costs one stroke and you hit again. The two-stroke drop is an optional local rule in the Rules of Golf. Water, rocks and beaches are red penalty areas: one stroke, with a choice of drops.", "note");
                Ui.Text(card, from == "holes" ? "The map has no outline for this course, so its boundary is a guess, drawn around the holes." : from == "own" ? "The boundary of your own design runs along the edge of its land." : "The boundary is the course's outline on the map. The real white stakes may stand somewhere else.", "note");
            }
            else if (page == Page.Weather)
            {
                StartScreen.WeatherRows(card, app, () => { app.Hud.Refresh(); Refresh(); }, app.Round != null);
                Ui.Text(card, app.Round != null ? "Rain makes the fairways softer and the greens a little slower. The wind changes slightly from hole to hole." : "There is no wind on the range, so your numbers stay comparable.", "note");
            }
            else if (page == Page.Phone)
            {
                var ph = app.Phone; Choice("Phone companion", new[] { "On", "Off" }, ph.On ? 0 : 1, i => ph.Set(i == 0));
                if (ph.Error != null) Ui.Text(card, ph.Error, "note");
                else if (!ph.On) Ui.Text(card, "See the hole from above on your phone, get distances, pick your club and set your aim. When you turn it on, Windows may ask to let Home Range use your network: allow it for private networks.", "note");
                else
                {
                    string url = ph.Url; if (qr == null || qrFor != url) { if (qr) UnityEngine.Object.Destroy(qr); qr = QrCode.Picture(url); qrFor = url; }
                    var box = Ui.Box(card); box.name = "qr"; box.style.width = box.style.height = 236; box.style.alignSelf = Align.Center; box.style.marginTop = 12; box.style.backgroundImage = new StyleBackground(qr);
                    Ui.Text(card, url, "para").style.alignSelf = Align.Center; Ui.Text(card, ph.PhoneConnected ? "A phone is connected." : "Scan this with your phone's camera. The phone has to be on the same Wi-Fi as this PC.", "note");
                }
            }
            else if (page == Page.Sound)
            {
                Volume("All sound", Sounds.Group.Ball, () => o.sound, v => o.sound = v, () => o.volAll, v => o.volAll = v); if (o.sound)
                {
                    Volume("Club", Sounds.Group.Club, null, null, () => o.volClub, v => o.volClub = v); Volume("Ball", Sounds.Group.Ball, null, null, () => o.volBall, v => o.volBall = v);
                    Volume("Nature", Sounds.Group.Nature, () => o.natureSounds, v => o.natureSounds = v, () => o.volNature, v => o.volNature = v); Volume("Crowd", Sounds.Group.Crowd, () => o.crowdSounds, v => o.crowdSounds = v, () => o.volCrowd, v => o.volCrowd = v); Volume("Chimes", Sounds.Group.Chimes, () => o.chimeSounds, v => o.chimeSounds = v, () => o.volChimes, v => o.volChimes = v);
                }
                if (!app.Sound.Any) Ui.Text(card, "This copy of the game was built without its sound files, so it stays silent.", "note");
                Ui.Text(card, "Club has its own volume because your real club already makes a sound. Turn it to 0 to hear only the ball. Nature is wind, water, rain and birds. The crowd is on holes with stands. Chimes ring for a birdie or better and for a personal best.", "note");
            }
            else if (page == Page.Agent)
            {
                var a = Agent.Now; Choice("AI course builder", new[] { "On", "Off" }, a.On ? 0 : 1, i => { a.Set(i == 0); Refresh(); }); if (a.Error != null) Ui.Text(card, a.Error, "note");
                Ui.Text(card, "Lets an AI agent on this PC, such as Claude Code, add courses and change the ones you added: bunkers, greens, tees, water, trees and the shape of the ground. Every change can be taken back. Only programs on this PC can connect.", "note");
                if (a.On) { Ui.Text(card, "Its address is below. Copy it, paste it to Claude Code, and ask it to connect to this MCP server. Or use one of the other two buttons to set it up yourself.", "note"); var t = Ui.Text(card, a.Url, "para"); t.style.whiteSpace = WhiteSpace.Normal; void Copy(string label, string what, string id) => Item(label, () => { GUIUtility.systemCopyBuffer = what; app.Hud.Say("Copied"); }, id); Copy("Copy the address", a.Url, "copyagent"); Copy("Copy the terminal command", a.Command, "copycommand"); Copy("Copy the text for .mcp.json", a.Setup, "copysetup"); Ui.Text(card, a.Seen ? "An agent has connected." : "No agent has connected yet. Keep the app open while it works.", "note"); }
            }
            else if (page == Page.Options)
            {
                Choice("Graphics", new[] { "Auto", "Low", "Medium", "High", "Ultra" }, o.quality + 1, i => app.SetQuality(i - 1));
                if (o.quality < 0) Ui.Text(card, $"Auto is using {AutoQuality.Names[app.Quality.Level]} on this PC", "note");
                if (app.Quality.Level == AutoQuality.Ultra) Ui.Text(card, "Ultra adds finer light, fuller trees, more grass and plants in the woods. It needs a strong graphics card. If the picture isn't smooth, go back to High.", "note");
                Choice("Mirror in the water", new[] { "Auto", "On", "Off" }, o.mirror < 0 ? 0 : o.mirror == 1 ? 1 : 2, i => { o.mirror = i == 0 ? -1 : i == 1 ? 1 : 0; app.Quality.Mirror = o.mirror; o.Save(); Refresh(); });
                Ui.Text(card, $"Ponds and the sea mirror everything around them, even what is off the screen. The course is drawn twice for it, so it needs a faster PC. Auto turns it on only with Ultra{(o.mirror < 0 ? $", so it is {(app.Quality.MirrorNow ? "on" : "off")} now" : "")}.", "note");
                Choice("Morning mist and sun rays", new[] { "Auto", "On", "Off" }, o.mist < 0 ? 0 : o.mist == 1 ? 1 : 2, i => { o.mist = i == 0 ? -1 : i == 1 ? 1 : 0; o.Save(); app.Sky.Again(); Refresh(); });
                Ui.Text(card, $"Mist over water and in hollows early in the day, and sunlight that shows between the trees. {(o.mist < 0 ? app.Sky.Misty ? "Auto has it on now." : "Auto leaves it out on Low." : "Turn it off if the picture isn't smooth in the morning.")}", "note");
                string[] reach = new[] { "Auto" }.Concat(AutoQuality.Reaches).ToArray(); Choice("Tree detail distance", reach, o.treeReach + 1, i => { o.treeReach = i - 1; app.Quality.Trees = o.treeReach; o.Save(); Refresh(); }); Choice("Grass distance", reach, o.grassReach + 1, i => { o.grassReach = i - 1; app.Quality.Grass = o.grassReach; o.Save(); Refresh(); });
                Ui.Text(card, $"How far away trees keep their full shape and grass stands up. Farther looks better and needs a faster PC.{(o.treeReach < 0 || o.grassReach < 0 ? $" Auto is using {AutoQuality.Reaches[app.Quality.TreesNow]} for trees and {AutoQuality.Reaches[app.Quality.GrassNow]} for grass." : "")}", "note");
                if (app.Course.Map?.Water?.Coast != null) { Choice("Waves and spray on the coast", new[] { "Auto", "Off", "Simple", "Full" }, o.coast + 1, i => { o.coast = i - 1; app.Quality.Coast = o.coast; o.Save(); Refresh(); }); Ui.Text(card, "Full adds rolling breakers and spray near you. Pick Simple if the picture isn't smooth by the sea.", "note"); }
                Choice("Display", new[] { "Full screen", "Window" }, app.FullScreen ? 0 : 1, i => app.SetFullScreen(i == 0));
                Choice("Text size", new[] { "Small", "Normal", "Large" }, o.uiSize, i => { o.uiSize = i; app.OptionsChanged(); });
                Choice("Earlier shot lines", new[] { "Show", "Hide" }, o.keepTracers ? 0 : 1, i => { o.keepTracers = i == 0; app.OptionsChanged(); });
                Choice("Dots where shots stopped", new[] { "Show", "Hide" }, o.showMarks ? 0 : 1, i => { o.showMarks = i == 0; app.OptionsChanged(); });
                Choice("Frame rate", new[] { "Show", "Hide" }, o.showFps ? 0 : 1, i => { o.showFps = i == 0; app.OptionsChanged(); });
                Ui.Text(card, "Clubs, golf balls, weather and launch monitor choices are on the Golf settings tab.", "note");
            }
            else foreach (var (k, what) in new[] { ("Esc", "Menu"), ("Space", "Demo shot"), ("R", "Replay the last shot"), ("M", "Sound on or off"), ("Left and right arrows", "Course: turn your aim"), ("U", "Course: take back the last shot"), ("N", "Course: next hole"), ("1 to 5", "Follow, tee, landing, top, ball view"), ("6", "Free camera: mouse and W A S D to fly, Esc to go back"), ("Right mouse drag", "Look around"), ("Wheel", "Zoom"), ("Wheel click", "Reset the view"), ("F1 to F4", "Low, medium, high, ultra graphics"), ("F11", "Full screen or window") })
                { var r = Line(); Ui.Text(r, what, "optlabel"); Ui.Text(r, k, "v"); }
            // A page that is taller than the screen rolls, with its title and Back always in sight
            var view = new ScrollView(); view.style.flexShrink = 1; var inside = card.Children().Skip(1).ToList(); card.Add(view); foreach (var e in inside) view.Add(e); Item("Back", () => Go(Page.Main)).style.marginTop = 10;
        }

        Texture2D qr; string qrFor;
        void Speed() { var speeds = new[] { 7, 8, 9, 10, 11, 12, 13, 14 }; Choice("Green speed (stimp)", Array.ConvertAll(speeds, x => x.ToString()), Array.IndexOf(speeds, app.Options.greenSpeed), i => { app.Options.greenSpeed = speeds[i]; Putts(); }); }
        void Putts() { app.Options.Save(); app.PuttOptions(); }
        /// <summary>A row with a volume bar, and a switch where there is one. Letting go plays an example.</summary>
        void Volume(string label, Sounds.Group g, Func<bool> on, Action<bool> turn, Func<int> get, Action<int> set)
        {
            var r = Line(); var o = app.Options; Ui.Text(r, label, "optlabel"); var side = Ui.Row(r); if (on == null || on()) Ui.Slider(side, "volume/" + label, get(), set, () => { o.Save(); app.Sound.Example(g); });
            if (on != null) { var sw = Ui.Row(side); sw.style.marginLeft = 12; foreach (bool b in new[] { true, false }) { bool v = b; Ui.Btn(sw, v ? "On" : "Off", on() == v, () => { turn(v); o.Save(); Refresh(); }).name = label + "/" + (v ? "On" : "Off"); } } else { var gap = Ui.Box(side); gap.style.width = 108; }
        }
        VisualElement Line() { var r = Ui.Box(card, "optrow"); r.style.flexDirection = FlexDirection.Row; r.style.justifyContent = Justify.SpaceBetween; r.style.alignItems = Align.Center; return r; }
        Button Item(string text, Action a, string extra = null) { var b = Ui.Btn(card, text, false, a, "item"); if (extra != null) b.AddToClassList(extra); return b; }
        void Choice(string label, string[] names, int on, Action<int> pick, bool below = false)
        {
            var r = Line(); Ui.Text(r, label, "optlabel"); var g = new VisualElement(); g.style.flexDirection = FlexDirection.Row; if (below) { r.style.flexDirection = FlexDirection.Column; r.style.alignItems = Align.FlexStart; g.style.flexWrap = Wrap.Wrap; } r.Add(g);
            for (int i = 0; i < names.Length; i++) { int n = i; Ui.Btn(g, names[i], i == on, () => { pick(n); Refresh(); }).name = label + "/" + names[i]; }
        }
    }
}
