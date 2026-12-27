using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>Small building blocks shared by every screen.</summary>
    public static class Ui
    {
        public static readonly Color Ink = new Color(.94f, .95f, .93f), Dim = new Color(.94f, .95f, .93f, .62f), Line = new Color(1, 1, 1, .1f), Good = new Color(.45f, .85f, .5f), Warn = new Color(1, .74f, .36f);
        public static readonly Color[] Palette = new[] { "#5fd38d", "#6cb8ff", "#f5c451", "#ff6b6b", "#c77cff", "#4fd1c5", "#ff9f5a", "#ff7ce0" }.Select(h => { ColorUtility.TryParseHtmlString(h, out var c); return c; }).ToArray();

        public static VisualElement Box(VisualElement p, string cls = null) { var e = new VisualElement(); if (cls != null) e.AddToClassList(cls); p.Add(e); return e; }
        public static VisualElement Row(VisualElement p, string cls = null, Justify justify = Justify.FlexStart) { var e = Box(p, cls); e.style.flexDirection = FlexDirection.Row; e.style.alignItems = Align.Center; e.style.justifyContent = justify; return e; }
        // Names and notes are typed by people, so rich text stays off
        public static Label Text(VisualElement p, string t, string cls = null) { var l = new Label(t) { enableRichText = false }; if (cls != null) l.AddToClassList(cls); p.Add(l); return l; }
        public static Button Btn(VisualElement p, string t, bool on, Action a, string extra = null, string name = null) { var b = new Button(a) { text = t, focusable = false, enableRichText = false }; b.AddToClassList("btn"); if (on) b.AddToClassList("on"); if (extra != null) b.AddToClassList(extra); if (name != null) b.name = name; p.Add(b); return b; }
        public static VisualElement Swatch(VisualElement p, Color c) { var s = Box(p, "swatch"); s.style.backgroundColor = c; return s; }
        public static void Fill(VisualElement e, float top = 0) { e.style.position = Position.Absolute; e.style.left = e.style.right = e.style.bottom = 0; e.style.top = top; }

        /// <summary>A row of buttons where one is on.</summary>
        public static VisualElement Choice(VisualElement p, string id, string[] names, int on, Action<int> pick)
        { var g = Row(p, "seg"); for (int i = 0; i < names.Length; i++) { int n = i; Btn(g, names[i], i == on, () => pick(n), "small", id + "/" + names[i]); } return g; }

        /// <summary>A volume bar from 0 to 100: click or drag. set runs all the way, done when it is let go.</summary>
        public static VisualElement Slider(VisualElement p, string id, int value, Action<int> set, Action done)
        {
            var bar = Row(p); bar.name = id; bar.style.width = 150; bar.style.height = 26; bar.style.flexShrink = 0; var rail = Box(bar); rail.style.height = 6; rail.style.flexGrow = 1; rail.style.backgroundColor = new Color(1, 1, 1, .18f); Round(rail, 3); var full = Box(rail); full.style.height = 6; full.style.backgroundColor = Good; Round(full, 3); var knob = Box(bar); knob.style.position = Position.Absolute; knob.style.width = knob.style.height = 16; knob.style.top = 5; knob.style.backgroundColor = Ink; Round(knob, 8); foreach (var e in new[] { rail, full, knob }) e.pickingMode = PickingMode.Ignore;
            var say = Text(p, "", "v"); say.style.width = 34; say.style.unityTextAlign = TextAnchor.MiddleRight; void Show(int v) { full.style.width = Length.Percent(v); knob.style.left = v / 100f * 134; say.text = v.ToString(); } Show(value);
            bool held = false; void Move(Vector2 at) { int v = Mathf.RoundToInt(Mathf.Clamp01((at.x - 8) / 134) * 20) * 5; if (v == value) return; value = v; Show(v); set(v); }
            bar.RegisterCallback<PointerDownEvent>(e => { held = true; bar.CapturePointer(e.pointerId); Move(e.localPosition); e.StopPropagation(); }); bar.RegisterCallback<PointerMoveEvent>(e => { if (held) Move(e.localPosition); }); bar.RegisterCallback<PointerUpEvent>(e => { if (!held) return; held = false; bar.ReleasePointer(e.pointerId); done(); }); return bar;
        }
        static void Round(VisualElement e, float r) { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; }

        /// <summary>A button that opens a list to pick from.</summary>
        public static Button Pick(VisualElement p, string id, IList<string> names, int on, Action<int> pick, string prefix = "")
        {
            Button b = null; b = Btn(p, prefix + (on >= 0 && on < names.Count ? names[on] : "Choose") + "  ▾", false, () => OpenList(b, id, names, on, pick), "pick", id); return b;
        }
        static void OpenList(Button from, string id, IList<string> names, int on, Action<int> pick)
        {
            var root = from.panel.visualTree.Q("hudroot"); var cover = Box(root); Fill(cover); cover.name = "list"; var list = new ScrollView(); list.AddToClassList("list"); cover.Add(list);
            cover.RegisterCallback<PointerDownEvent>(e => { if (e.target == cover) cover.RemoveFromHierarchy(); });
            for (int i = 0; i < names.Count; i++) { int n = i; Btn(list, names[i], i == on, () => { cover.RemoveFromHierarchy(); pick(n); }, "listitem", id + "/" + names[i]); }
            var r = root.WorldToLocal(from.worldBound); float h = root.layout.height, below = h - r.yMax - 12, above = r.yMin - 12, need = names.Count * 36 + 12; bool up = below < need && above > below;
            list.style.position = Position.Absolute; list.style.left = Mathf.Min(r.xMin, root.layout.width - 260); list.style.minWidth = Mathf.Max(r.width, 160); list.style.maxHeight = Mathf.Max(80, up ? above : below); if (up) list.style.bottom = h - r.yMin + 4; else list.style.top = r.yMax + 4;
        }
        public static bool CloseList(VisualElement root) { var l = root.Q("list"); if (l == null) return false; l.RemoveFromHierarchy(); return true; }

        /// <summary>A text box that reports once, when you press Enter or click away.</summary>
        public static TextField Field(VisualElement p, string id, string value, Action<string> done, float width = 0, bool lines = false)
        {
            var f = new TextField { value = value ?? "", isDelayed = !lines, multiline = lines, name = id }; f.AddToClassList("field"); if (width > 0) f.style.width = width; p.Add(f); string last = f.value;
            void Commit() { if (f.value == last) return; last = f.value; done(f.value); }
            f.RegisterValueChangedCallback(e => { if (!lines) Commit(); }); f.RegisterCallback<FocusOutEvent>(e => Commit()); return f;
        }

        public static void Table(VisualElement p, float[] w, string[] head, IEnumerable<object[]> rows, Action<int> click = null, Func<int, string> cls = null)
        {
            void Cell(VisualElement r, object o, int i, bool h)
            {
                VisualElement c; if (o is VisualElement v) { c = Box(r); c.Add(v); if (i > 0) c.style.alignItems = Align.FlexEnd; } else if (o is ValueTuple<string, Color> tint) { var l = Text(r, tint.Item1, "td"); l.style.color = tint.Item2; c = l; } else c = Text(r, o as string ?? "", h ? "th" : "td");
                c.style.width = w[i]; c.style.flexShrink = 0; if (i > 0) c.style.unityTextAlign = TextAnchor.MiddleRight;
            }
            var t = Box(p, "table"); if (head != null) { var hr = Row(t, "thead"); for (int i = 0; i < head.Length; i++) Cell(hr, head[i], i, true); }
            int n = 0; foreach (var row in rows) { int k = n++; var r = Row(t, "tr"); if (cls?.Invoke(k) is string c) r.AddToClassList(c); r.name = "row" + k; for (int i = 0; i < row.Length; i++) Cell(r, row[i], i, false); if (click != null) { r.AddToClassList("clickable"); r.RegisterCallback<ClickEvent>(e => click(k)); } }
        }
        public static VisualElement Named(Color c, string text, string small = null) { var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; Swatch(r, c); Text(r, text, "td"); if (small != null) Text(r, small, "dimsmall"); return r; }
    }

    /// <summary>A drawing area in fixed units, for the charts.</summary>
    public class Chart : VisualElement
    {
        readonly List<Action<Painter2D>> marks = new List<Action<Painter2D>>();
        public Chart(float w, float h) { style.width = w; style.height = h; generateVisualContent += c => { foreach (var m in marks) m(c.painter2D); }; }
        public void Path(Color c, float width, IList<Vector2> pts, bool fill = false) => marks.Add(p => { if (pts.Count < 2) return; p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]); if (fill) { p.ClosePath(); p.fillColor = c; p.Fill(); } else { p.strokeColor = c; p.lineWidth = width; p.lineJoin = LineJoin.Round; p.Stroke(); } });
        public void Line(Color c, float x0, float y0, float x1, float y1, float width = 1) => Path(c, width, new[] { new Vector2(x0, y0), new Vector2(x1, y1) });
        public void Rect(Color c, float x, float y, float w, float h) { if (w > 0) Path(c, 0, new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, true); }
        public void Dot(Color c, float x, float y, float r) => marks.Add(p => { p.BeginPath(); p.Arc(new Vector2(x, y), r, 0, 360); p.fillColor = c; p.Fill(); });
        public void Oval(Color c, float x, float y, float rx, float ry) { var v = Enumerable.Range(0, 49).Select(i => new Vector2(x + rx * Mathf.Cos(i * Mathf.PI / 24), y + ry * Mathf.Sin(i * Mathf.PI / 24))).ToArray(); var f = c; f.a = .14f; Path(f, 0, v, true); f.a = .75f; Path(f, 1.5f, v); }
        /// <summary>align: -1 starts at x, 0 is centred on it, 1 ends at it</summary>
        public void Say(string t, float x, float y, int align = 0, string cls = "axis") { var l = Ui.Text(this, t, cls); l.style.position = Position.Absolute; l.style.left = x; l.style.top = y; l.style.translate = new Translate(Length.Percent(align < 0 ? 0 : align == 0 ? -50 : -100), Length.Percent(-50)); }
    }
}
