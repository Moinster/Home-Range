using HomeRange.Course;
using UnityEngine;

namespace HomeRange.App
{
    public class CameraRig : MonoBehaviour
    {
        public enum Mode { Follow, Tee, Landing, Top, Ball, Free }
        public Mode View = Mode.Follow;
        public bool Locked;      // the menu is open: leave the mouse to it
        BallView ball; CourseBuilder course; Vector3 pos, look, velP, velL, chase; float yaw, pitch, zoom = 1;
        /// <summary>Where the player stands, which way they face (degrees from +Z), and on a course the pin they play to.</summary>
        public Vector3 Origin; public float Heading; public Vector3? Goal; Quaternion Turn => Quaternion.Euler(0, Heading, 0);
        public bool Putting, Sunk; static readonly Vector3 PuttPos = new Vector3(0, 1.45f, -3.7f);
        static readonly Vector3 TeePos = new Vector3(0, 1.75f, -4.2f), TeeLook = new Vector3(0, -5.6f, 60);

        public void Init(BallView ball, CourseBuilder course) { this.ball = ball; this.course = course; pos = TeePos; look = TeeLook; Snap(); }
        public void Snap() { if (View == Mode.Free) return; Target(out pos, out look); velP = velL = Vector3.zero; Place(); }

        (Vector3, Vector3?, float) liftFor; float lift, dip = TeeLook.y;      // the range matches liftFor from the start, so this must already be right
        /// <summary>How far the view behind the ball has to rise so that the edge of a high tee doesn't hide a pin far below. 0 on every other hole.</summary>
        public float Lift
        {
            get
            {
                if (liftFor == (Origin, Goal, Heading)) return lift; liftFor = (Origin, Goal, Heading); lift = 0; dip = TeeLook.y; if (!Goal.HasValue) return 0; var g = Goal.Value; var a = Origin + Turn * TeePos; var flat = Vector3.ProjectOnPlane(g - a, Vector3.up); float far = flat.magnitude; if (far < 30 || Origin.y - g.y < far * .05f) return 0;
                bool Clear(float up) { var q = a + Vector3.up * up; for (float t = 1; t < 26; t++) { var s = Vector3.Lerp(q, g, t / far); if (s.y < course.HeightAt(s.x, s.z) + .5f) return false; } return true; }
                while (lift < 6 && !Clear(lift)) lift += .25f; float down = Mathf.Atan2(a.y + lift - g.y, far) * Mathf.Rad2Deg - 9, now = Mathf.Atan2(TeePos.y - TeeLook.y, TeeLook.z - TeePos.z) * Mathf.Rad2Deg; dip = TeePos.y + lift - Mathf.Tan(Mathf.Max(now, down) * Mathf.Deg2Rad) * (TeeLook.z - TeePos.z); return lift;      // look down far enough to keep the pin above the clubs
            }
        }
        void Target(out Vector3 p, out Vector3 l)
        {
            p = Origin + Turn * TeePos + Vector3.up * Lift; l = Origin + Turn * new Vector3(0, dip, TeeLook.z); bool live = ball.Flying || Time.time - ball.FinishedAt < 3f; Vector3 b = ball.Position;
            ball.Close = View == Mode.Ball; if (ball.Close)
            {
                // Close behind the ball, wherever it goes: near enough for its dimples
                b = ball.Current; bool moving = ball.HasShot && (ball.Position - b).sqrMagnitude < 1e-6f; var d = moving ? ball.Way : Turn * Vector3.forward; if (moving && !ball.Flying && chase != Vector3.zero) d = chase; chase = !moving || chase == Vector3.zero || Vector3.Dot(chase, d) < -.9f ? d : Vector3.Slerp(chase, d, 1 - Mathf.Exp(-5 * Time.deltaTime)).normalized; p = b - chase * .27f + Vector3.up * .135f; l = b + Vector3.up * .012f; return;
            }
            if (Sunk && View != Mode.Top && ball.HasShot && (!ball.Flying || Vector3.Distance(b, ball.Rest) < .5f))
            {
                // In the hole: stand over the cup
                var way = Vector3.ProjectOnPlane(ball.Rest - ball.From, Vector3.up); way = way.magnitude > .1f ? way.normalized : Turn * Vector3.forward; l = ball.Rest; l.y = course.HeightAt(l.x, l.z); p = l - way * .42f + Vector3.up * .8f; return;
            }
            if (Putting && View != Mode.Top)
            {
                // Low behind the ball, looking at the hole; it walks along while the ball rolls
                Vector3 a = live ? ball.From : Origin, g = Goal ?? a + Turn * Vector3.forward * 5; float far = Vector3.ProjectOnPlane(g - a, Vector3.up).magnitude, gone = live ? Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude : 0; var to = far > .2f ? Vector3.ProjectOnPlane(g - a, Vector3.up).normalized : Turn * Vector3.forward; var turn = Quaternion.LookRotation(to);
                p = a + turn * PuttPos + to * gone * .7f; p.y = course.HeightAt(p.x, p.z) + PuttPos.y; l = a + to * Mathf.Max(gone, Mathf.Min(far, 9) * .55f); l.y = course.HeightAt(l.x, l.z); return;
            }
            if (View == Mode.Follow && live)
            {
                var dir = Vector3.ProjectOnPlane(ball.Rest - ball.From, Vector3.up).normalized; if (dir == Vector3.zero) dir = Turn * Vector3.forward; float gone = Vector3.ProjectOnPlane(b - ball.From, Vector3.up).magnitude, up = b.y - course.HeightAt(b.x, b.z);
                float back = Mathf.Lerp(6, 22, Mathf.Clamp01(gone / 60));
                p = b - dir * back + Vector3.up * Mathf.Lerp(1.5f, 5f, Mathf.Clamp01(gone / 60)); l = b + dir * 25 + Vector3.down * Mathf.Clamp(up * .25f, 0, 6);
            }
            else if (View == Mode.Landing && ball.HasShot) { p = ball.Landing + Quaternion.LookRotation(Vector3.ProjectOnPlane(ball.Rest - ball.From, Vector3.up) + Turn * Vector3.forward * .01f) * new Vector3(9, 4.5f, 22); l = ball.Flying ? b : ball.Rest; }
            else if (View == Mode.Top && Goal.HasValue)
            {
                Vector3 a = live ? ball.From : Origin, g = Goal.Value; var to = Vector3.ProjectOnPlane(g - a, Vector3.up); float far = Mathf.Max(60, to.magnitude); l = (a + g) / 2; p = l + Vector3.up * far * .95f - to.normalized * far * .12f;
            }
            else if (View == Mode.Top) { var c = ball.HasShot ? ball.Rest * .55f : new Vector3(0, 0, 130); p = new Vector3(c.x, Mathf.Max(130, (ball.HasShot ? ball.Rest.z : 200) * .75f), c.z - 25); l = c; }
        }

        void LateUpdate()
        {
            if (View == Mode.Free) { Fly(); return; } if (flying) Land();
            if (!Locked) Mouse(); RenderSettings.fog = !(View == Mode.Top && Goal.HasValue);      // haze hides the hole from high up
            Target(out var p, out var l); float s = ball.Flying ? .22f : .7f;
            if (View == Mode.Ball) { pos = p; look = l; velP = velL = Vector3.zero; Place(); return; }
            pos = Vector3.SmoothDamp(pos, p, ref velP, s); look = Vector3.SmoothDamp(look, l, ref velL, s * .8f); Place();
        }
        // ---- Free camera: the mouse looks around, W A S D fly ----
        /// <summary>What the pilot's hands do. Move: right, up, forward, each -1 to 1. Turn: degrees right and down. Wheel: clicks.</summary>
        public struct Hands { public Vector3 Move; public Vector2 Turn; public float Wheel; public bool Fast; }
        /// <summary>Tests fly with this, and leave the PC's mouse alone.</summary>
        public System.Func<Hands> Pilot;
        public const float Slowest = 2, Fastest = 100, Ceiling = 300;
        /// <summary>The weather's haze near the ground. It thins as the free camera climbs, so the course stays in sight.</summary>
        public float Haze;
        /// <summary>Metres a second. Shift goes four times as fast.</summary>
        public float Speed { get; private set; } = 14;
        public event System.Action SpeedChanged;
        bool flying, held; int skip; float turn, tilt; Vector3 at, drift;
        void Fly()
        {
            if (!flying) { flying = true; ball.Close = false; at = transform.position; drift = Vector3.zero; var e = transform.eulerAngles; turn = e.y; tilt = Mathf.Clamp(Mathf.DeltaAngle(0, e.x), -89, 89); }
            RenderSettings.fog = true; Hold(!Locked && Application.isFocused); var h = Locked ? default : Pilot != null ? Pilot() : held ? Read() : default; float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            turn = Mathf.Repeat(turn + h.Turn.x, 360); tilt = Mathf.Clamp(tilt + h.Turn.y, -89, 89); var face = Quaternion.Euler(tilt, turn, 0);
            if (h.Wheel != 0) { Speed = Mathf.Clamp(Speed * Mathf.Pow(1.2f, h.Wheel), Slowest, Fastest); SpeedChanged?.Invoke(); }
            var want = Vector3.ClampMagnitude(face * new Vector3(h.Move.x, 0, h.Move.z) + Vector3.up * h.Move.y, 1) * Speed * (h.Fast ? 4 : 1); drift = Vector3.Lerp(drift, want, 1 - Mathf.Exp(-7 * dt)); at += drift * dt;
            // Stay over the course's own land, above the ground and the water
            var c = course.Info; at.x = Mathf.Clamp(at.x, 2 - c.tee[0], c.size - c.tee[0] - 2); at.z = Mathf.Clamp(at.z, 2 - c.tee[1], c.size - c.tee[1] - 2); float ground = course.HeightAt(at.x, at.z); at.y = Mathf.Clamp(at.y, ground + .4f, ground + Ceiling); if (Haze > 0) RenderSettings.fogDensity = Haze / (1 + Mathf.Max(0, at.y - ground - 30) / 100);
            transform.SetPositionAndRotation(at, face);
        }
        Hands Read()
        {
            float Two(bool minus, bool plus) => (plus ? 1 : 0) - (minus ? 1 : 0); bool K(KeyCode k) => Input.GetKey(k); var h = new Hands { Fast = K(KeyCode.LeftShift) || K(KeyCode.RightShift), Wheel = Input.mouseScrollDelta.y };
            h.Move = new Vector3(Two(K(KeyCode.A) || K(KeyCode.LeftArrow), K(KeyCode.D) || K(KeyCode.RightArrow)), Two(K(KeyCode.Q) || K(KeyCode.LeftControl), K(KeyCode.E) || K(KeyCode.Space)), Two(K(KeyCode.S) || K(KeyCode.DownArrow), K(KeyCode.W) || K(KeyCode.UpArrow)));
            if (skip > 0) skip--; else h.Turn = new Vector2(Input.GetAxis("Mouse X"), -Input.GetAxis("Mouse Y")) * 1.5f; return h;      // the pointer jumps to the middle when it is taken: not a turn
        }
        /// <summary>Takes the mouse pointer for looking around, or gives it back.</summary>
        void Hold(bool on) { if (on == held || Pilot != null) return; held = on; skip = 3; if (RangeApp.Arg("-capture") != null) return; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }
        void Land() { flying = false; if (Haze > 0) RenderSettings.fogDensity = Haze; Hold(false); Snap(); }
        void OnDisable() => Hold(false);

        void Mouse()
        {
            if (Input.GetMouseButton(1)) { yaw += Input.GetAxis("Mouse X") * 2.5f; pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2, -25, 60); }
            zoom = Mathf.Clamp(zoom * (1 - Input.mouseScrollDelta.y * .08f), .3f, 3); if (Input.GetMouseButtonDown(2)) { yaw = pitch = 0; zoom = 1; }
        }
        void Place()
        {
            var off = Quaternion.AngleAxis(yaw, Vector3.up) * (pos - look); var side = Vector3.Cross(Vector3.up, off).normalized;
            var p = look + Quaternion.AngleAxis(pitch, side) * off * 1f; if (zoom != 1) p = Vector3.LerpUnclamped(p, look, (1 - zoom) * .5f);
            p.y = Mathf.Max(p.y, course.HeightAt(p.x, p.z) + (View == Mode.Ball ? .05f : .5f)); transform.position = p; transform.LookAt(look);
        }
    }
}
