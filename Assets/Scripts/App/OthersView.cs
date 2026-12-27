using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The balls of the other golfers on this hole, with their names, and their shots when everyone plays at once.</summary>
    public class OthersView : MonoBehaviour
    {
        class One { public Transform Ball; public Label Name; public CourseShot Shot; public float Time; public int At; public LineRenderer Line; public float Fades; }
        const float Radius = .02134f; const int Most = 60; RangeApp app; CourseArt art; Camera cam; VisualElement names; readonly Dictionary<Golfer, One> all = new Dictionary<Golfer, One>();
        public void Init(RangeApp app, CourseArt art, Camera cam) { this.app = app; this.art = art; this.cam = cam; names = new VisualElement { pickingMode = PickingMode.Ignore, name = "names" }; Ui.Fill(names); app.Hud.Behind(names); }
        public bool Has(Golfer g) => all.TryGetValue(g, out var o) && o.Shot != null;
        /// <summary>Balls to be seen now, for the tests.</summary>
        public int Showing => all.Values.Count(o => o.Ball.gameObject.activeSelf);
        One Of(Golfer g)
        {
            if (all.TryGetValue(g, out var o)) return o; o = new One(); var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(b.GetComponent<Collider>()); b.name = "Ball of another golfer"; b.transform.SetParent(transform); b.GetComponent<Renderer>().sharedMaterial = art.ball; b.SetActive(false); o.Ball = b.transform;
            o.Name = Ui.Text(names, "", "pill"); o.Name.pickingMode = PickingMode.Ignore; o.Name.style.position = Position.Absolute; o.Name.style.fontSize = 13; o.Name.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100)); o.Name.style.display = DisplayStyle.None; return all[g] = o;
        }
        public void Fly(Golfer g, CourseShot c)
        {
            var o = Of(g); if (o.Line) Destroy(o.Line.gameObject); o.Shot = c; o.Time = 0; o.At = 0; var l = new GameObject("Line of another golfer").AddComponent<LineRenderer>(); l.transform.SetParent(transform); l.sharedMaterial = art.tracer; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.positionCount = 0; o.Line = l;
        }
        /// <summary>This golfer is the one being played now, so the ball is drawn by the game itself.</summary>
        public void Drop(Golfer g) { if (!all.TryGetValue(g, out var o)) return; all.Remove(g); Destroy(o.Ball.gameObject); o.Name.RemoveFromHierarchy(); if (o.Line) Destroy(o.Line.gameObject); }
        public void Clear() { foreach (var g in all.Keys.ToList()) Drop(g); }

        void LateUpdate()
        {
            if (app.Round == null) return; foreach (var g in all.Keys.Where(g => !Match.All.Contains(g)).ToList()) Drop(g); float tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 2 / Screen.height; int shown = 0; var eye = cam.transform.position; int hole = app.Round.Index;
            foreach (var g in Match.All.Where(g => g != Match.Turn && g.Round != null).OrderBy(g => (g.Round.Ball - eye).sqrMagnitude))
            {
                var r = g.Round; bool fresh = r.Score.Total == 0 && r.Lie == "tee", near = r.Index == hole; if (!all.ContainsKey(g) && (g.Away || !near || fresh || r.Score.Done || shown >= Most)) continue; var o = Of(g); Vector3 at = r.Ball; bool air = o.Shot != null;
                if (air)
                {
                    var c = o.Shot; o.Time += Time.deltaTime; int n = c.Path.Length - 1; while (o.At < n && c.Times[o.At + 1] <= o.Time) { o.At++; if (o.At <= c.Landing && o.At % 2 == 0) { o.Line.positionCount++; o.Line.SetPosition(o.Line.positionCount - 1, c.Path[o.At]); } }
                    int k = Mathf.Min(o.At + 1, n); float span = c.Times[k] - c.Times[o.At]; at = Vector3.Lerp(c.Path[o.At], c.Path[k], span > 0 ? (o.Time - c.Times[o.At]) / span : 1); if (o.At >= n) { o.Shot = null; o.Fades = Time.time + 4; if (g.Later != null) { var l = g.Later.Value; g.Later = null; app.Heard(g, l.s, l.did, l.choose); } }
                }
                if (o.Line) { var c = g.Color; c.a = near ? .6f * Mathf.Clamp01(air ? 1 : o.Fades - Time.time) : 0; if (!air && Time.time > o.Fades) { Destroy(o.Line.gameObject); o.Line = null; } else { o.Line.startColor = o.Line.endColor = c; o.Line.widthMultiplier = Mathf.Min(.5f, Vector3.Distance(eye, at) * tan * 2.5f); } }
                bool on = near && !g.Away && (air || !fresh && !r.Score.Done) && shown < Most; if (o.Ball.gameObject.activeSelf != on) o.Ball.gameObject.SetActive(on); var face = cam.WorldToViewportPoint(at); bool say = on && !app.Hud.Busy && face.z > 1 && face.x > .02f && face.x < .98f && face.y > .02f && face.y < .98f && names.panel != null; o.Name.style.display = say ? DisplayStyle.Flex : DisplayStyle.None; if (!on) continue; shown++;
                float pixel = Vector3.Distance(eye, at) * tan; o.Ball.position = at + Vector3.up * (air ? 0 : .002f); o.Ball.localScale = Vector3.one * Mathf.Max(Radius * 2, pixel * 4); if (!say) continue; if (o.Name.text != g.Name) o.Name.text = g.Name; o.Name.style.color = g.Color; var p = RuntimePanelUtils.CameraTransformWorldToPanel(names.panel, at + Vector3.up * pixel * 10, cam); o.Name.style.left = p.x; o.Name.style.top = p.y;
            }
        }
    }
}
