using System;
using System.IO;
using System.Linq;
using HomeRange.Course;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>Move the flags: one green from above, played from the bottom of the picture. Saves as you go.</summary>
    public class PinEditor
    {
        const float W = 620, H = 640;
        readonly RangeApp app; readonly VisualElement root; VisualElement scrim, box; Chart flag; Label where, slope; CourseFile file; PinBook book; PinSet set; int hole; Action<string> done; Texture2D map; bool dragging; float k; Vector2 mid, up, right;
        public PinEditor(RangeApp app, VisualElement root) { this.app = app; this.root = root; }
        public bool IsOpen => scrim != null;
        public void Open(CourseFile file, string name, int hole, Action<string> done)
        {
            Close(); this.file = file; this.done = done; this.hole = hole; book = PinBook.For(file); set = book.Get(name); string f = Path.Combine(file.Folder, "map.jpg"); if (file.picture != null && File.Exists(f)) { map = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp }; map.LoadImage(File.ReadAllBytes(f), true); } Draw();
        }
        public void Close() { if (scrim == null) return; scrim.RemoveFromHierarchy(); scrim = null; dragging = false; if (map) UnityEngine.Object.Destroy(map); map = null; var d = done; done = null; d?.Invoke(set.name); }

        public Vector2 ToBox(Vector2 p) { var d = p - mid; return new Vector2(W / 2 + Vector2.Dot(d, right) * k, H / 2 - Vector2.Dot(d, up) * k); }
        Vector2 ToGround(Vector2 q) => mid + right * ((q.x - W / 2) / k) + up * ((H / 2 - q.y) / k);
        public VisualElement Box => box;
        public PinSet Set => set;

        void Draw()
        {
            scrim?.RemoveFromHierarchy(); scrim = Ui.Box(root, "scrim"); scrim.name = "pins"; Ui.Fill(scrim); scrim.style.alignItems = Align.Center; scrim.style.justifyContent = Justify.Center; var c = Ui.Box(scrim, "card"); c.style.width = 1080; c.style.flexDirection = FlexDirection.Row; var h = file.holes[hole];
            up = PinBook.Approach(h); right = new Vector2(up.y, -up.x); var a = h.green.Select(p => Vector2.Dot(new Vector2(p[0], p[1]), right)).ToArray(); var b = h.green.Select(p => Vector2.Dot(new Vector2(p[0], p[1]), up)).ToArray(); mid = right * (a.Min() + a.Max()) / 2 + up * (b.Min() + b.Max()) / 2; k = Mathf.Min((W - 90) / (a.Max() - a.Min()), (H - 90) / (b.Max() - b.Min()));

            box = Ui.Box(c); box.name = "pinmap"; box.style.width = W; box.style.height = H; box.style.flexShrink = 0; box.style.overflow = Overflow.Hidden; box.style.backgroundColor = new Color(.22f, .33f, .18f); box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 12;
            if (map)
            {
                var pic = file.picture; var im = Ui.Box(box); im.pickingMode = PickingMode.Ignore; var at = ToBox(new Vector2(pic[0], pic[3])); im.style.position = Position.Absolute; im.style.left = at.x; im.style.top = at.y; im.style.width = (pic[2] - pic[0]) * k; im.style.height = (pic[3] - pic[1]) * k;
                im.style.transformOrigin = new TransformOrigin(0, 0); im.style.rotate = new Rotate(Angle.Degrees(Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg)); im.style.backgroundImage = new StyleBackground(map);
            }
            var g = Layer(); g.Path(new Color(1, 1, 1, .8f), 1.5f, h.green.Concat(new[] { h.green[0] }).Select(p => ToBox(new Vector2(p[0], p[1]))).ToArray());
            float x0 = h.green.Min(p => p[0]), x1 = h.green.Max(p => p[0]), z0 = h.green.Min(p => p[1]), z1 = h.green.Max(p => p[1]); const float gap = 1.5f;
            for (float z = z0; z <= z1; z += gap) for (float x = x0; x <= x1; x += gap) if (CourseShot.Inside(h.green, x, z))
            {
                var s = book.Slope(x, z); float m = s.magnitude; if (m < .2f) continue; var o = new Vector2(x, z); s /= m; float len = Mathf.Lerp(.3f, 1.2f, m / 5); var p = ToBox(o - s * len / 2); var q = ToBox(o + s * len / 2); var d = (q - p).normalized; var n = new Vector2(-d.y, d.x); var col = Ink(m);
                g.Line(col, p.x, p.y, q.x, q.y, 2); g.Path(col, 0, new[] { q + d * 2, q - d * 5 + n * 3.5f, q - d * 5 - n * 3.5f }, true);
            }
            g.Say("Played from this side", W / 2, H - 16); flag = Layer(); box.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; dragging = true; box.CapturePointer(e.pointerId); Move(e.localPosition); }); box.RegisterCallback<PointerMoveEvent>(e => { if (dragging) Move(e.localPosition); }); box.RegisterCallback<PointerUpEvent>(e => { if (!dragging) return; dragging = false; box.ReleasePointer(e.pointerId); book.Save(); }); box.RegisterCallback<PointerCaptureOutEvent>(e => { if (dragging) { dragging = false; book.Save(); } });

            var s2 = Ui.Box(c); s2.style.flexGrow = 1; s2.style.flexBasis = 0; s2.style.marginLeft = 26; Ui.Text(s2, "Pin positions", "menutitle"); var names = book.All.Select(x => x.name).ToList(); bool own = book.IsMine(set);
            var r = Ui.Row(s2, "optrow", Justify.SpaceBetween); Ui.Text(r, "Pin set", "optlabel"); Ui.Pick(r, "pinset", names, names.IndexOf(set.name), i => { set = book.Get(names[i]); Draw(); });
            var r2 = Ui.Row(s2); r2.style.marginTop = 6; Ui.Btn(r2, "New set", false, () => app.Hud.Ask("New pin set", $"It starts as a copy of {set.name}.", "Create", v => { if (scrim == null) return; set = book.Copy(set, string.IsNullOrWhiteSpace(v) ? "My pins" : v); Draw(); }, "My pins"), "plain", "newset").style.marginLeft = 0;
            Ui.Btn(r2, "Rename", false, () => { var x = set; app.Hud.Ask("Rename pin set", null, "Rename", v => { book.Rename(x, v); if (scrim != null) Draw(); }, x.name); }, "plain", "renameset").SetEnabled(own);
            Ui.Btn(r2, "Delete set", false, () => { var x = set; app.Hud.Ask($"Delete {x.name}?", "Its pin positions can't be brought back.", "Delete set", _ => { book.Delete(x); set = book.Get(null); if (scrim != null) Draw(); }, null, true); }, "plain", "deleteset").SetEnabled(own);
            Ui.Text(s2, own ? "Click the green or drag the flag. Every change is saved." : $"{set.name} comes with the course and stays as it is. Move a flag and you get your own copy.", "note");
            Ui.Text(s2, "Hole", "optlabel").style.marginTop = 10; for (int row = 0; row * 6 < file.holes.Length; row++) { var hr = Ui.Row(s2); for (int i = row * 6; i < Mathf.Min(file.holes.Length, row * 6 + 6); i++) { int n = i; var hb = Ui.Btn(hr, file.holes[i].number.ToString(), i == hole, () => { hole = n; Draw(); }, "holebtn", "pinhole/" + (i + 1)); hb.style.width = 52; hb.style.unityTextAlign = TextAnchor.MiddleCenter; } }
            Ui.Text(s2, $"Hole {h.number}  ·  par {h.par}", "h2"); where = Ui.Text(s2, "", "para"); slope = Ui.Text(s2, "", "para"); var std = Ui.Btn(s2, "Put this flag back to standard", false, () => { Put(new Vector2(book.Get("Standard").pins[hole][0], book.Get("Standard").pins[hole][1])); book.Save(); }, "plain", "pinreset"); std.style.alignSelf = Align.FlexStart; std.style.marginLeft = 0; std.style.marginTop = 8;
            var gap2 = Ui.Box(s2); gap2.style.flexGrow = 1; var end = Ui.Row(s2, null, Justify.FlexEnd); Ui.Btn(end, "Use these pins", false, Close, "accent", "pinsdone"); Flag();
        }
        Chart Layer() { var c = new Chart(W, H) { pickingMode = PickingMode.Ignore }; c.style.position = Position.Absolute; c.style.left = c.style.top = 0; box.Add(c); return c; }
        static Color Ink(float percent) { var c = Putting.Steep(percent); c.r *= .8f; c.g *= .8f; c.b *= .5f; if (percent < 1.5f) c = new Color(.1f, .4f, .2f); c.a = .85f; return c; }

        void Move(Vector2 q) => Put(book.Nearest(hole, ToGround(q)));
        void Put(Vector2 p)
        {
            var now = set.pins[hole]; if (now[0] == p.x && now[1] == p.y) return; bool own = book.IsMine(set);
            if (!own) set = book.Copy(set, "My pins");
            set.pins[hole] = new[] { p.x, p.y }; if (own) Flag(); else { bool d = dragging; Draw(); dragging = d; if (d) box.CapturePointer(PointerId.mousePointerId); app.Hud.Say($"Saved as your own set: {set.name}"); }
        }
        void Flag()
        {
            var pin = new Vector2(set.pins[hole][0], set.pins[hole][1]); var q = ToBox(pin); var old = flag; flag = Layer(); old?.RemoveFromHierarchy(); flag.Dot(new Color(1, 1, 1, .9f), q.x, q.y, 7); flag.Dot(new Color(.05f, .05f, .05f), q.x, q.y, 5); flag.Line(new Color(0, 0, 0, .5f), q.x + 1, q.y, q.x + 1, q.y - 46, 4); flag.Line(Color.white, q.x, q.y, q.x, q.y - 46, 2.5f); flag.Path(new Color(.88f, .15f, .13f), 0, new[] { q + new Vector2(0, -46), q + new Vector2(26, -37), q + new Vector2(0, -28) }, true);
            var h = file.holes[hole]; string Yd(float m) => $"{m / .9144f:0} yd"; float l = PinBook.Reach(h, pin, -right), r = PinBook.Reach(h, pin, right), s = book.Slope(pin.x, pin.y).magnitude; where.text = $"{Yd(PinBook.Reach(h, pin, -up))} from the front, {Yd(Mathf.Min(l, r))} from the {(l < r ? "left" : "right")}";
            slope.text = $"Slope at the cup: {s:0.0}%, " + (s < 2 ? "gentle" : s < 3.5f ? "some break" : "steep, putts may run away"); slope.style.color = s < 2 ? Ui.Good : s < 3.5f ? Ui.Ink : Ui.Warn;
        }
    }
}
