using System.Collections;
using System.IO;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>Self-check: "Home Range.exe" -capture folder  takes pictures, measures speed, then quits.</summary>
    public class CaptureRun : MonoBehaviour
    {
        RangeApp app; string dir;
        public void Init(RangeApp app, string dir) { this.app = app; this.dir = dir; Directory.CreateDirectory(dir); StartCoroutine(Run()); }
        /// <summary>Text that doesn't fit: wider or taller than its own box, or sticking out of the panel it is in. Every picture a test takes looks for it.</summary>
        public static System.Collections.Generic.List<string> Spills(VisualElement root)
        {
            var o = new System.Collections.Generic.List<string>(); root.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrWhiteSpace(t.text) || t.worldBound.width <= 0 || t.resolvedStyle.opacity == 0 || t.resolvedStyle.visibility == Visibility.Hidden) return; for (VisualElement e = t; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return; for (var e = t.parent; e != null; e = e.parent) if (e is TextField || e is Chart) return;
                bool wrap = t.resolvedStyle.whiteSpace == WhiteSpace.Normal; float w = t.contentRect.width, h = t.contentRect.height; var need = t.MeasureTextSize(t.text, wrap ? w + .5f : 0, wrap ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined); string say = t.text.Length > 50 ? t.text.Substring(0, 50) : t.text;
                if (need.x > w + 1.5f || need.y > h + 2.5f) { o.Add($"'{say}' needs {need.x:0}x{need.y:0} and has {w:0}x{h:0}"); return; }
                bool rolls = false; for (var e = t.parent; e != null && e != root; e = e.parent) { if (e is ScrollView) rolls = true; if (e.resolvedStyle.backgroundColor.a < .05f || e.name == "start" || e.ClassListContains("scrim")) continue; var a = t.worldBound; var b = e.worldBound; if (a.xMin < b.xMin - 1 || a.xMax > b.xMax + 1 || !rolls && (a.yMin < b.yMin - 1 || a.yMax > b.yMax + 1)) { o.Add($"'{say}' sticks out of its panel"); return; } }
                if (!rolls && (t.worldBound.xMin < root.worldBound.xMin - 1 || t.worldBound.xMax > root.worldBound.xMax + 1 || t.worldBound.yMax > root.worldBound.yMax + 1)) o.Add($"'{say}' is off the screen");
            }); return o;
        }
        public IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var ui = app.hud.GetComponent<UIDocument>().rootVisualElement; if (ui.resolvedStyle.display != DisplayStyle.None) foreach (string s in Spills(ui)) Debug.LogError($"[fit] FAIL {n}: {s}"); ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; yield return null; }
        // Presses whatever is really under the middle of the button, so a covered or misplaced button fails.
        /// <summary>A real mouse press and release at a spot inside an element.</summary>
        public void Press(VisualElement e, Vector2 local)
        {
            e.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(e); var panel = e.panel; Vector2 at = e.LocalToWorld(local); if (panel.Pick(at) != e) { Debug.LogError($"[menu] FAIL {e.name} is covered by {panel.Pick(at)}"); return; }
            using (var d = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 })) panel.visualTree.SendEvent(d);
            using (var u = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 })) panel.visualTree.SendEvent(u);
        }
        public void Click(string name)
        {
            var root = app.hud.GetComponent<UIDocument>().rootVisualElement; Button b = null; root.Query<Button>().ForEach(x => { if ((x.text == name || x.name == name) && x.worldBound.width > 0) b = x; });
            if (b == null) { Debug.LogError("[menu] FAIL no button " + name); return; }
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b); Vector2 at = b.worldBound.center; var hit = root.panel.Pick(at); if (hit != b) { Debug.LogError($"[menu] FAIL {name} is covered by {hit}"); return; }
            using (var d = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 })) root.panel.visualTree.SendEvent(d);
            using (var u = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 })) root.panel.visualTree.SendEvent(u);
        }
        static void Check(string what, bool ok) { if (ok) Debug.Log("[menu] ok " + what); else Debug.LogError("[menu] FAIL " + what); }
        IEnumerator MenuTest()
        {
            var o = app.Options; var m = app.hud.Menu; var wait = new WaitForSecondsRealtime(.4f); yield return new WaitForSeconds(2);
            Debug.Log($"[menu] loaded quality {o.quality}, size {o.uiSize}, fps {o.showFps}, lines {o.keepTracers}, camera {o.camera}, level {app.Quality.Level}");
            if (RangeApp.Arg("-menu") == "reload") { yield return Shot("menu-reload"); m.Back(); yield return wait; Click("Exit game"); yield break; }
            app.Play(DemoShots.Make("I7", app.Store.Settings.Conditions, true)); while (app.Ball.Flying) yield return null; app.Play(DemoShots.Make("PW", app.Store.Settings.Conditions)); while (app.Ball.Flying) yield return null;
            Click("Menu"); yield return wait; Check("menu button opens", m.IsOpen); yield return Shot("menu-main");
            Click("Controls"); yield return wait; yield return Shot("menu-controls"); m.Back(); yield return wait; Check("Esc goes back a page", m.IsOpen); Click("Options"); yield return wait; yield return Shot("menu-options");
            for (int i = 0; i < 4; i++) { Click("Graphics/" + AutoQuality.Names[i]); yield return wait; Check("graphics " + AutoQuality.Names[i], QualitySettings.GetQualityLevel() == i && o.quality == i); }
            for (int i = 0; i < 4; i++) { string n = AutoQuality.Reaches[i]; Click("Tree detail distance/" + n); yield return wait; float a = app.Course.Terrain.treeLODBiasMultiplier * QualitySettings.lodBias; Click("Grass distance/" + n); yield return wait; Check($"trees and grass {n}: trees {a:0.0}, grass {app.Course.Terrain.detailObjectDistance} m", o.treeReach == i && o.grassReach == i && app.Quality.TreesNow == i && app.Quality.GrassNow == i && a >= .4f * (1 << i)); }
            yield return Shot("menu-reach"); Click("Tree detail distance/Auto"); yield return wait; Click("Grass distance/Auto"); yield return wait; Check("trees and grass auto", o.treeReach == -1 && o.grassReach == -1 && app.Quality.TreesNow == app.Quality.Level && app.Quality.GrassNow == app.Quality.Level);
            Click("Graphics/Auto"); yield return wait; Check("graphics auto", o.quality == -1); Click("Graphics/Medium"); yield return wait;
            Click("Display/Full screen"); yield return new WaitForSecondsRealtime(1.5f); Check($"full screen {Screen.width}x{Screen.height}", Screen.fullScreen && Screen.width == Screen.mainWindowDisplayInfo.width); yield return Shot("menu-full");
            Click("Display/Window"); yield return new WaitForSecondsRealtime(1.5f); Check($"window {Screen.width}x{Screen.height}", !Screen.fullScreen && Screen.width < Screen.mainWindowDisplayInfo.width);
            Click("Text size/Small"); yield return wait; yield return Shot("menu-small"); Click("Text size/Large"); yield return wait; Check("text size", o.uiSize == 2); yield return Shot("menu-large");
            Click("Earlier shot lines/Hide"); yield return wait; Check("earlier lines gone", FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Length == 1); Click("Frame rate/Hide"); yield return wait;
            m.Back(); yield return wait; Click("AI course builder"); yield return wait; Check("the AI door is shut at first", !Agent.Now.On); Click("AI course builder/On"); yield return wait; Check("the AI door opens", Agent.Now.On && Agent.Now.Error == null); yield return Shot("menu-agent"); Click("Copy the address"); yield return wait; Check("the address is copied", GUIUtility.systemCopyBuffer == Agent.Now.Url); Click("AI course builder/Off"); yield return wait; Check("the AI door shuts", !Agent.Now.On); m.Back(); yield return wait; yield return Shot("menu-mainlarge"); Click("Controls"); yield return wait; yield return Shot("menu-controlslarge"); m.Back(); yield return wait; Click("Main menu"); yield return wait; yield return Shot("menu-firstlarge"); Click("start/courses"); yield return wait; yield return Shot("menu-courseslarge"); var long1 = app.hud.GetComponent<UIDocument>().rootVisualElement.Query<Label>(null, "coursename").First(); if (long1 != null) { long1.text = "The Old Course and Country Club on the Cliffs by the Sea, Championship Links"; yield return wait; yield return Shot("menu-longname"); } Click("start/coast-to-coast"); yield return wait; yield return Shot("menu-teeslarge"); app.hud.Back(); yield return wait; app.hud.Back(); yield return wait; Click("start/range"); yield return wait; m.Open(); yield return wait; Click("Options"); yield return wait; yield return Shot("menu-agentoff");
            Click("Back"); yield return wait; Click("Resume"); yield return wait; Check("resume closes", !m.IsOpen); Click("Landing"); yield return wait; yield return Shot("menu-closed-large");
            Click("Menu"); yield return wait; Click("Clear shots from view"); yield return wait; Check("clear", !m.IsOpen && !app.Ball.HasShot && FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Length == 0); yield return Shot("menu-cleared");
            if (RangeApp.Arg("-menu") == "live") { Click("Menu"); Debug.Log("[menu] waiting for a shot"); float end = Time.time + 40; while (app.Selected == null && Time.time < end) yield return null; Check("a real shot closes the menu and plays", !m.IsOpen && app.Ball.Flying); }
            Click("Menu"); yield return wait; Click("Exit game"); yield return new WaitForSecondsRealtime(3); Debug.LogError("[menu] FAIL still running after Exit");
        }
        static int visit;
        IEnumerator Run()
        {
            if (RangeApp.Arg("-coursetest") != null) { yield return gameObject.AddComponent<CourseTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-match") != null) { yield return gameObject.AddComponent<MatchTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-features") != null) { yield return gameObject.AddComponent<FeatureTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-studiotest") != null) { yield return gameObject.AddComponent<StudioTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-looks") != null) { yield return gameObject.AddComponent<LookTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-sounds") != null) { yield return gameObject.AddComponent<SoundTest>().Run(app, this); yield break; }
            if (RangeApp.Arg("-menu") != null) { yield return MenuTest(); yield break; }
            if (RangeApp.Arg("-live") != null)      // wait for real messages from the shot source, for testing the connection
            {
                app.Source.ShotReceived += s => Debug.Log($"[live] shot {s.Club} {s.Device} {s.Launch.BallSpeedMph} mph, carry {s.Carry}, club speed {s.ClubSpeed}, drawn carry {app.Ball.Landing.z / .9144f:0.0}");
                app.Source.ShotUpdated += (s, again) => Debug.Log($"[live] merged {s.BallFrom} + {s.ClubFrom}, path {s.Path}, carry {s.Carry}");
                app.Source.Changed += () => Debug.Log($"[live] {app.Source.Status}, club {app.Source.Club}");
                yield return new WaitForSeconds(4); app.Source.SelectClub("I7"); float end = Time.time + float.Parse(RangeApp.Arg("-live"));
                while (Time.time < end) { if (app.Selected != null && !app.Ball.Flying) { yield return new WaitForSeconds(.8f); yield return Shot("live"); break; } yield return null; }
                Debug.Log("[capture] done"); Application.Quit(); yield break;
            }
            if (RangeApp.Arg("-switch") != null && visit < 2) { visit++; yield return new WaitForSeconds(3); app.Load(visit == 1 ? RangeApp.Arg("-switch") : app.courseFolder); yield break; }      // to a course and back to the range first
            yield return new WaitForSeconds(3); yield return Shot("1-tee"); { var was = app.Rig.View; app.SetView(CameraRig.Mode.Ball); app.Rig.Snap(); yield return new WaitForSeconds(.4f); yield return Shot("8-ball-tee"); app.SetView(was); app.Rig.Snap(); yield return new WaitForSeconds(.3f); } { float down = app.cam.transform.eulerAngles.x; if (down > 180) down -= 360; if (down > 2 && down < 15) Debug.Log($"[capture] ok the range is seen from the mat, {down:0.0} degrees down"); else Debug.LogError($"[capture] FAIL the view from the mat points {down:0.0} degrees down"); }
            float t = Time.realtimeSinceStartup; int f = Time.frameCount; yield return new WaitForSecondsRealtime(3); Debug.Log($"[capture] tee view {(Time.frameCount - f) / (Time.realtimeSinceStartup - t):0} fps at {Screen.width}x{Screen.height}");
            app.Play(DemoShots.Make("I7", app.Store.Settings.Conditions, true)); yield return new WaitForSeconds(.9f); yield return Shot("2-launch");
            yield return new WaitForSeconds(3f); t = Time.realtimeSinceStartup; f = Time.frameCount; yield return Shot("3-flight");
            while (app.Ball.Flying) yield return null; Debug.Log($"[capture] flight {(Time.frameCount - f) / (Time.realtimeSinceStartup - t):0} fps"); yield return new WaitForSeconds(1); yield return Shot("4-landed");
            app.Rig.View = CameraRig.Mode.Top; app.Rig.Snap(); yield return new WaitForSeconds(.5f); yield return Shot("5-top");
            app.SetView(CameraRig.Mode.Ball); app.Rig.Snap(); yield return new WaitForSeconds(.5f); yield return Shot("8-ball"); app.Play(DemoShots.Make("I7", app.Store.Settings.Conditions, true)); yield return new WaitForSeconds(.6f); yield return Shot("8-ball-air"); while (app.Ball.Flying) yield return null; yield return Shot("8-ball-rest");
            app.Rig.View = CameraRig.Mode.Tee; yield return new WaitForSeconds(3); app.Rig.Snap(); app.Rig.enabled = false;
            app.cam.transform.position = new Vector3(-16, app.Course.HeightAt(-16, 78) + 2.2f, 78); app.cam.transform.LookAt(new Vector3(-6, app.Course.HeightAt(-6, 95) + .5f, 93)); yield return new WaitForSeconds(.5f); yield return Shot("6-green");
            app.cam.transform.position = new Vector3(-62, app.Course.HeightAt(-62, 60) + 1.8f, 60); app.cam.transform.LookAt(new Vector3(-90, 7, 100)); yield return new WaitForSeconds(.5f); yield return Shot("7-trees");
            Click("view/bag"); yield return new WaitForSeconds(.5f); yield return Shot("9-bag"); if (HomeRange.Shots.MyBag.Find("DR")?.Generic == false) { Click("bagcard/DR"); yield return new WaitForSeconds(.5f); yield return Shot("9-bag-open"); } Click("view/analytics"); yield return new WaitForSeconds(.4f); Click("time"); yield return new WaitForSeconds(.3f); Click("time/All time"); yield return new WaitForSeconds(.5f); yield return Shot("9-gapping");
            Debug.Log("[capture] done"); Application.Quit();
        }
    }
}
