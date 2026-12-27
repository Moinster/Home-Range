using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>Draws the ball, its flight and the tracers.</summary>
    public class BallView : MonoBehaviour
    {
        const float Yd = .9144f, Radius = .02134f;
        public static readonly Dictionary<string, string> Colors = new Dictionary<string, string> { ["DR"] = "#ff6b6b", ["W3"] = "#ff9f5a", ["W5"] = "#ffb86b", ["H4"] = "#f5c451", ["I4"] = "#e5e56b", ["I5"] = "#c3e86b", ["I6"] = "#8fe36b", ["I7"] = "#5fd38d", ["I8"] = "#4fd1c5", ["I9"] = "#4fb3e8", ["PW"] = "#6c8cff", ["GW"] = "#9a7cff", ["SW"] = "#c77cff", ["LW"] = "#ff7ce0",
            ["W4"] = "#ffab60", ["W7"] = "#ffc68a", ["W9"] = "#ffd5a8", ["H2"] = "#e8a23c", ["H3"] = "#eeb346", ["H5"] = "#f9d56e", ["H6"] = "#fbe08c", ["H7"] = "#fdeaac", ["I1"] = "#d9c24a", ["I2"] = "#dfd052", ["I3"] = "#e3dc5c", ["UW"] = "#8386ff" };
        /// <summary>Every kind has its colour; a second club of a kind gets a paler one next to it.</summary>
        public static Color ClubColor(string club)
        {
            string t = MyBag.TypeOf(club); if (t == null || !Colors.TryGetValue(t, out var h) || !ColorUtility.TryParseHtmlString(h, out var c)) return Color.white; int n = club == t ? 0 : MyBag.All.Where(o => o.Type == t && o.Id != t).TakeWhile(o => o.Id != club).Count() + (MyBag.Find(t) != null ? 1 : 0); if (n == 0) return c;
            Color.RGBToHSV(c, out float hue, out float sat, out float val); return Color.HSVToRGB(Mathf.Repeat(hue - .09f * n, 1), sat * .65f, Mathf.Min(1, val + .1f));
        }

        class Tracer { public LineRenderer Line; public List<Vector3> Points = new List<Vector3>(); public float Alpha = 1; public Color Color; }
        CourseBuilder course; CourseArt art; Camera cam; Transform ball, teeBall; readonly List<Tracer> tracers = new List<Tracer>();
        float[] times; int landing; Color shade; Vector3[] path; int index; float time; Tracer active; Mesh plain; readonly Dictionary<Transform, (MeshFilter shape, Renderer look)> parts = new Dictionary<Transform, (MeshFilter shape, Renderer look)>(); Vector3 spinAxis; float spinRate;

        /// <summary>Struck: a shot starts (true = shown again). Passed: the ball reached this point of its path.</summary>
        public event System.Action<bool> Struck; public event System.Action<int> Passed;
        public bool Flying { get; private set; }
        /// <summary>The camera is right behind the ball: shot lines would only be in the way.</summary>
        public bool Close;
        public float FinishedAt { get; private set; } = -99;
        public bool HasShot => path != null;
        /// <summary>The way of the ball now in the air: its points, when it gets to each (seconds), and which one is the landing.</summary>
        public Vector3[] Path => path; public float[] Times => times; public int LandsAt => landing; public int Index => index;
        public Vector3 Position => ball.position;
        /// <summary>The ball to look at: the one in play until the next one lies ready.</summary>
        public Vector3 Current => teeBall.gameObject.activeSelf ? teeBall.position : ball.position;
        /// <summary>Which way the ball in play is going, level with the ground.</summary>
        public Vector3 Way { get { if (path == null) return Vector3.forward; int a = Mathf.Clamp(index - 1, 0, path.Length - 1), b = Mathf.Min(index + 3, path.Length - 1); var d = Vector3.ProjectOnPlane(path[b] - path[a], Vector3.up); if (d.sqrMagnitude < 1e-4f) d = Vector3.ProjectOnPlane(Rest - From, Vector3.up); return d.sqrMagnitude < 1e-6f ? Vector3.forward : d.normalized; } }
        public Vector3 Landing { get; private set; }
        public Vector3 Rest { get; private set; }
        public Vector3 From { get; private set; }      // where the shot in the air was hit from
        public bool KeepTracers = true;

        public void Init(CourseBuilder course, CourseArt art, Camera cam)
        {
            this.course = course; this.art = art; this.cam = cam;
            ball = MakeBall("Flying ball"); teeBall = MakeBall("Tee ball"); ball.gameObject.SetActive(false);
            SetLie(new Vector3(0, course.HeightAt(0, 0) + CourseBuilder.MatTop + Radius, 0));
        }
        Transform MakeBall(string n) { var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>()); g.name = n; g.transform.SetParent(transform); var f = g.GetComponent<MeshFilter>(); plain = f.sharedMesh; var r = g.GetComponent<Renderer>(); r.sharedMaterial = art.ball; parts[g.transform] = (f, r); return g.transform; }

        public void Play(Shot s, Conditions env)
        {
            var flight = BallFlight.Simulate(s.Launch, env, .02);
            var path = new Vector3[flight.Points.Count]; float k = (float)s.Scale * Yd, tee = teeBall.position.y;
            for (int i = 0; i < path.Length; i++)
            {
                var p = flight.Points[i]; float x = (float)p.Right * k, z = (float)p.Down * k, ground = course.HeightAt(x, z) + Radius;
                float lift = Mathf.Lerp(tee, course.HeightAt(0, 0), Mathf.Clamp01(z / 15));
                path[i] = new Vector3(x, Mathf.Max(ground, i <= flight.LandingIndex ? lift + (float)p.Up * Yd : ground + (float)p.Up * Yd), z);
            }
            // Meet the ground smoothly where it is higher or lower than the tee
            float gap = course.HeightAt(path[flight.LandingIndex].x, path[flight.LandingIndex].z) - course.HeightAt(0, 0);
            for (int i = 0; i <= flight.LandingIndex; i++) { float u = i / (float)flight.LandingIndex; path[i].y += gap * u * u * (path[i].z > 15 ? 1 : path[i].z / 15); path[i].y = Mathf.Max(path[i].y, course.HeightAt(path[i].x, path[i].z) - .2f); }
            Play(path, flight.Points.ConvertAll(p => (float)p.T).ToArray(), flight.LandingIndex, ClubColor(s.Key), s.Launch);
        }
        /// <summary>The last shot once more.</summary>
        public void Again() { if (path != null) Play(path, times, landing, shade, spun, true); }
        /// <summary>Puts the waiting ball somewhere else, its name toward a player who aims this way.</summary>
        public void SetLie(Vector3 p, float heading = 0) { teeBall.position = p; teeBall.rotation = Quaternion.Euler(0, heading, 0) * Quaternion.Euler(22, 0, 0); }
        LaunchData spun;
        public void Play(Vector3[] path, float[] times, int landing, Color colour, LaunchData launch, bool again = false)
        {
            spun = launch; if (!again || !ball.gameObject.activeSelf) ball.rotation = teeBall.rotation;
            this.path = path; this.times = times; this.landing = landing; shade = colour; From = path[0];
            Landing = path[landing]; Rest = path[path.Length - 1];

            if (again && active != null) { tracers.Remove(active); Destroy(active.Line.gameObject); } else foreach (var t in tracers) t.Alpha *= KeepTracers ? .45f : 0;
            tracers.RemoveAll(t => { if (t.Alpha > .08f) return false; Destroy(t.Line.gameObject); return true; });
            var line = new GameObject("Tracer").AddComponent<LineRenderer>(); line.transform.SetParent(transform);
            line.sharedMaterial = art.tracer; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.numCornerVertices = 2; line.numCapVertices = 2;
            active = new Tracer { Line = line, Color = colour }; active.Points.Add(path[0]); tracers.Add(active);
            index = 0; time = 0; Flying = true; ball.gameObject.SetActive(true); teeBall.gameObject.SetActive(false); ball.position = path[0]; Struck?.Invoke(again);
            var way = Way; spinAxis = Quaternion.AngleAxis(-(float)launch.SpinAxisDeg, way) * -Vector3.Cross(Vector3.up, way); spinRate = Mathf.Min(8, (float)launch.SpinRpm / 1500) * 360;      // turns slower than a real ball, so that the eye can follow it
        }

        /// <summary>Back to an empty range with a ball on the tee.</summary>
        public void Clear() { Flying = false; ClearTracers(false); path = null; FinishedAt = -99; ball.gameObject.SetActive(false); teeBall.gameObject.SetActive(true); }
        public void ClearTracers(bool keepLatest) { tracers.RemoveAll(t => { if ((keepLatest || Flying) && t == active) return false; Destroy(t.Line.gameObject); return true; }); if (!tracers.Contains(active)) active = null; }

        void Update()
        {
            if (Flying)
            {
                time += Time.deltaTime;
                while (index < path.Length - 1 && times[index + 1] <= time) { index++; if (index <= landing && index % 2 == 0) active.Points.Add(path[index]); Passed?.Invoke(index); }
                int j = Mathf.Min(index + 1, path.Length - 1); float span = times[j] - times[index]; var was = ball.position;
                ball.position = Vector3.Lerp(path[index], path[j], span > 0 ? (time - times[index]) / span : 1); Turn(was);
                if (index >= path.Length - 1) { Flying = false; FinishedAt = Time.time; }
            }
            if (!Flying && !teeBall.gameObject.activeSelf && Time.time - FinishedAt > 3.5f) { teeBall.gameObject.SetActive(true); ball.gameObject.SetActive(false); }
        }

        /// <summary>Backspin in the air; on the ground it rolls the way it goes.</summary>
        void Turn(Vector3 was)
        {
            var p = ball.position; var gone = Vector3.ProjectOnPlane(p - was, Vector3.up); bool down = (index >= landing || spinRate < 100) && p.y - course.HeightAt(p.x, p.z) < Radius * 2.5f;
            if (!down) { ball.rotation = Quaternion.AngleAxis(spinRate * Time.deltaTime, spinAxis) * ball.rotation; return; } if (gone.sqrMagnitude < 1e-10f) return;
            ball.rotation = Quaternion.AngleAxis(Mathf.Min(50, gone.magnitude / Radius * Mathf.Rad2Deg), Vector3.Cross(Vector3.up, gone.normalized)) * ball.rotation;
        }
        /// <summary>Dimples and print when the ball is big enough on screen to see them, a plain ball further away.</summary>
        void Dress(Transform b, float pixels)
        {
            var (shape, look) = parts[b]; int n = art.ballMeshes == null || art.ballMeshes.Length < 2 || pixels < 22 ? 2 : pixels < 90 ? 1 : 0; var m = n == 2 ? plain : art.ballMeshes[n]; if (shape.sharedMesh == m) return; shape.sharedMesh = m; look.sharedMaterial = n == 2 ? art.ball : art.ballClose;
        }

        void LateUpdate()
        {
            // Real size up close; far away it is drawn larger so it never drops below about 3 pixels.
            float tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 2 / Screen.height;
            foreach (var b in new[] { ball, teeBall }) { float pixel = Vector3.Distance(cam.transform.position, b.position) * tan, wide = Mathf.Max(Radius * 2, pixel * 4.5f); b.localScale = Vector3.one * wide; Dress(b, wide / pixel); }
            foreach (var t in tracers)
            {
                bool live = t == active && Flying && index <= landing; int n = t.Points.Count + (live ? 1 : 0);
                t.Line.enabled = !Close; if (n < 2 || Close) continue;
                t.Line.positionCount = n; for (int i = 0; i < t.Points.Count; i++) t.Line.SetPosition(i, t.Points[i]); if (live) t.Line.SetPosition(n - 1, ball.position);
                const int K = 12; var w = new Keyframe[K]; float len = 0;  // constant on-screen width
                var at = new float[n]; for (int i = 1; i < n; i++) { len += Vector3.Distance(t.Line.GetPosition(i - 1), t.Line.GetPosition(i)); at[i] = len; }
                for (int i = 0; i < K; i++) { int q = Mathf.RoundToInt(i / (K - 1f) * (n - 1)); w[i] = new Keyframe(len > 0 ? at[q] / len : i / (K - 1f), Mathf.Min(.5f, Vector3.Distance(cam.transform.position, t.Line.GetPosition(q)) * tan * 3.2f)); }
                for (int i = 0; i < K; i++) { if (i > 0) w[i].inTangent = Slope(w[i - 1], w[i]); if (i < K - 1) w[i].outTangent = Slope(w[i], w[i + 1]); }
                t.Line.widthCurve = new AnimationCurve(w);
                var c = t.Color; c.a = t.Alpha * .9f; t.Line.startColor = t.Line.endColor = c;
            }
        }
        static float Slope(Keyframe a, Keyframe b) => b.time - a.time > 1e-5f ? (b.value - a.value) / (b.time - a.time) : 0;
    }
}
