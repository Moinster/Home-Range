using HomeRange.Course;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomeRange.App
{
    /// <summary>Time of day, sky, rain and wind: what the player picked, turned into light and air.</summary>
    public class Weather : MonoBehaviour
    {
        public static readonly string[] Times = { "Sunrise", "Morning", "Afternoon", "Sunset" }, Skies = { "Sunny", "Cloudy", "Overcast", "Rain", "Mist" }, Winds = { "Calm", "Light", "Breezy", "Strong" };
        public static readonly string[] Froms = { "Any direction", "North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest" };
        static readonly float[] Speed = { 0, 6, 12, 20 };
        public static readonly string[] Suns = { "Stands still", "Real time", "Faster" }, Amounts = { "None", "A few", "Some", "Many" }; static readonly float[] Pace = { 0, 1, 4 };        // how many times faster than a real day
        class Hour { public float At, Az, El, Sun, Day, Glow, Mist, Dew; public Vector3 Zenith, Horizon, Light; }
        // The day from first light to last. At is the hour of the clock; Starts are the four hours a player can pick
        static readonly Hour[] Day =
        {
            new Hour { At = 6.1f, Az = 71, El = 5, Sun = 2.9f, Day = .85f, Zenith = new Vector3(.12f, .20f, .42f), Horizon = new Vector3(.92f, .55f, .36f), Light = new Vector3(1, .52f, .25f), Glow = .95f, Mist = 1, Dew = 1 },
            new Hour { At = 7, Az = 80, El = 12, Sun = 3.4f, Day = .95f, Zenith = new Vector3(.13f, .24f, .48f), Horizon = new Vector3(.88f, .60f, .42f), Light = new Vector3(1, .62f, .34f), Glow = .8f, Mist = 1, Dew = 1 },
            new Hour { At = 9.3f, Az = 110, El = 31, Sun = 2.15f, Day = .95f, Zenith = new Vector3(.075f, .22f, .58f), Horizon = new Vector3(.62f, .74f, .86f), Light = new Vector3(1, .88f, .70f), Glow = .25f, Mist = .4f, Dew = .8f },
            new Hour { At = 12.6f, Az = 176, El = 62, Sun = 2.2f, Day = 1, Zenith = new Vector3(.055f, .19f, .60f), Horizon = new Vector3(.57f, .72f, .89f), Light = new Vector3(1, .92f, .77f), Glow = .08f, Mist = 0, Dew = .6f },
            new Hour { At = 14.8f, Az = 228.2f, El = 50.8f, Sun = 2.3f, Day = 1, Zenith = new Vector3(.058f, .195f, .60f), Horizon = new Vector3(.58f, .72f, .88f), Light = new Vector3(1, .90f, .73f), Glow = .1f, Mist = 0, Dew = .55f },
            new Hour { At = 17, Az = 260, El = 29, Sun = 2.5f, Day = .97f, Zenith = new Vector3(.065f, .195f, .56f), Horizon = new Vector3(.63f, .70f, .82f), Light = new Vector3(1, .82f, .60f), Glow = .3f, Mist = 0, Dew = .55f },
            new Hour { At = 18.8f, Az = 280, El = 11, Sun = 3.4f, Day = .88f, Zenith = new Vector3(.11f, .17f, .40f), Horizon = new Vector3(.95f, .46f, .24f), Light = new Vector3(1, .47f, .20f), Glow = 1, Mist = .2f, Dew = .6f },
            new Hour { At = 19.5f, Az = 287, El = 5.5f, Sun = 3, Day = .8f, Zenith = new Vector3(.10f, .14f, .34f), Horizon = new Vector3(.92f, .38f, .20f), Light = new Vector3(1, .38f, .15f), Glow = 1, Mist = .35f, Dew = .7f },
        };
        static readonly int[] Starts = { 1, 2, 4, 6 }; const float Last = 19.5f;
        static Vector3 Way(Hour h) => Quaternion.Euler(-h.El, h.Az, 0) * Vector3.forward;
        /// <summary>The light at any hour, between the ones above.</summary>
        static Hour Mix(float at, out Vector3 toSun)
        {
            int i = 0; while (i < Day.Length - 2 && at > Day[i + 1].At) i++; Hour a = Day[i], b = Day[i + 1]; float t = Mathf.Clamp01((at - a.At) / (b.At - a.At)); float L(float x, float y) => Mathf.Lerp(x, y, t); Vector3 M(Vector3 x, Vector3 y) => Vector3.Lerp(x, y, t);
            // Along a smooth arc, without a bend at the hours it was drawn from
            Vector3 p0 = Way(Day[Mathf.Max(0, i - 1)]), p1 = Way(a), p2 = Way(b), p3 = Way(Day[Mathf.Min(Day.Length - 1, i + 2)]); float w = b.At - a.At, before = i > 0 ? b.At - Day[i - 1].At : w, after = i < Day.Length - 2 ? Day[i + 2].At - a.At : w; Vector3 m1 = (p2 - p0) / before * w, m2 = (p3 - p1) / after * w; float t2 = t * t, t3 = t2 * t;
            toSun = (p1 * (2 * t3 - 3 * t2 + 1) + m1 * (t3 - 2 * t2 + t) + p2 * (3 * t2 - 2 * t3) + m2 * (t3 - t2)).normalized;
            return new Hour { At = at, El = Mathf.Asin(toSun.y) * Mathf.Rad2Deg, Sun = L(a.Sun, b.Sun), Day = L(a.Day, b.Day), Glow = L(a.Glow, b.Glow), Mist = L(a.Mist, b.Mist), Dew = L(a.Dew, b.Dew), Zenith = M(a.Zenith, b.Zenith), Horizon = M(a.Horizon, b.Horizon), Light = M(a.Light, b.Light) };
        }
        //                                 cover, sun, grey, shadow, fog
        static readonly float[][] Kinds = { new[] { .36f, 1, 0, .92f, .0009f }, new[] { .74f, .8f, .2f, .9f, .0011f }, new[] { 1.15f, .16f, .92f, .45f, .0017f }, new[] { 1.2f, .08f, 1, .3f, .0034f }, new[] { .9f, .32f, .8f, .45f, .0085f } };
        // How dark the shadows of clouds are, and how much mist can stay, in each weather and wind
        static readonly float[] Shade = { .8f, .68f, 0, 0, 0 }, Keeps = { 1, 1, .6f, .25f, 1 }, Blows = { 1, .85f, .45f, .15f };
        // On a sunny day the player picks how many clouds there are. In the sky over a course: none, about 8%, 20% and 45%
        static readonly float[] Sunny = { -1, .36f, .425f, .5f }; static float Cover(Options o) => o.sky == 0 ? Sunny[o.clouds] : Kinds[o.sky][0];
        RangeApp app; Material sky, photo, rainMat; GameObject rain; Mesh drops; float photoSun, photoShadow, photoFog, baseMph, baseToward; Color photoColor, skyA, equatorA, groundA, fogA; Quaternion photoTurn;
        Clouds clouds; Texture2D mistMap; bool real; int startTime = -1, startPace = -1; float nextLook, nextFace, nextGlow; Vector3 toSun, windowsAt; Hour now;
        /// <summary>The hour of the clock on the course, and whether mist and rays are drawn on this PC.</summary>
        public float Clock { get; private set; } public Vector3 ToSun => toSun; public bool Misty => app.Options.mist >= 0 ? app.Options.mist == 1 : app.Quality.Level > 0; public float MistNow { get; private set; }

        public void Init(RangeApp app)
        {
            this.app = app; var s = app.sun; photo = RenderSettings.skybox; photoSun = s.intensity; photoColor = s.color; photoShadow = s.shadowStrength; photoTurn = s.transform.rotation; photoFog = RenderSettings.fogDensity; fogA = RenderSettings.fogColor; skyA = RenderSettings.ambientSkyColor; equatorA = RenderSettings.ambientEquatorColor; groundA = RenderSettings.ambientGroundColor;
            sky = new Material(app.art.sky); clouds = new Clouds(sky, app.art.clouds); mistMap = Mist.Make(app.Course); Shader.SetGlobalTexture("_MLand", mistMap); if (!Online.IsGuest) Match.Wind = Random.Range(0, 360f); Apply();
        }
        void OnDestroy() { clouds?.Free(); AirLight.On = false; foreach (var t in boxes) if (t) { t.Release(); Destroy(t); } if (eye) Destroy(eye.gameObject); if (mistMap) Destroy(mistMap); Destroy(sky); if (rainMat) Destroy(rainMat); if (drops) Destroy(drops); }

        /// <summary>The player, or the host, picked something: everything changes at once.</summary>
        public void Apply()
        {
            var o = app.Options; if (startTime != o.time || startPace != o.sunMoves) { startTime = o.time; startPace = o.sunMoves; if (!Online.IsGuest) Match.SkyAge = 0; }
            real = o.sunMoves == 0 && o.time == 2 && o.sky == 0 && o.clouds == 3;       // a sunny afternoon with many clouds that stands still has a photographed sky
            Air.Wet = o.sky == 3; baseMph = app.Round == null ? 0 : Speed[o.wind]; baseToward = o.windFrom == 0 ? Match.Wind : (o.windFrom - 1) * 45 + 180; Breeze(); Look(); Rain(o.sky == 3); if (real) clouds.Off(); else Drift(true); DynamicGI.UpdateEnvironment(); Mirror(); nextGlow = Time.unscaledTime + 45; windowsAt = toSun; if (app.Windows) app.Windows.Again(); app.PuttOptions();
        }
        /// <summary>Another graphics level, or mist switched on or off.</summary>
        public void Again() => Look();
        static float ClockAt(int time, int pace) { float from = Day[Starts[time]].At, left = Last - from; return from + left * (1 - Mathf.Exp(-(float)(Match.SkyAge / 3600) * Pace[pace] / left)); }       // slower and slower toward evening: it never gets dark
        void Drift(bool all = false)
        {
            // Everything follows from the age of the sky and the round's own number, never from the frames of this PC
            var o = app.Options; float age = (float)Match.SkyAge, toward = baseToward * Mathf.Deg2Rad; var w = new Vector2(Mathf.Sin(toward), Mathf.Cos(toward)) * (.004f + Speed[o.wind] * .0011f); clouds.Draw(app.cam.transform.position, new Vector2(Match.Wind * .371f, Match.Wind * .113f) - w * age, age * .0025f, Shade[o.sky], toSun, Cover(o), app.Quality.Level, all);
        }
        /// <summary>The light and the air for this moment.</summary>
        void Look()
        {
            var o = app.Options; Clock = ClockAt(o.time, o.sunMoves); var h = now = Mix(Clock, out toSun); var k = Kinds[o.sky]; var sun = app.sun; if (real) toSun = -(photoTurn * Vector3.forward); Color C(Vector3 v) => new Color(v.x, v.y, v.z).gamma; float thick; Color above;
            if (real) { RenderSettings.skybox = photo; sun.transform.rotation = photoTurn; sun.color = photoColor; sun.intensity = photoSun; sun.shadowStrength = photoShadow; RenderSettings.fogColor = fogA; thick = photoFog; above = skyA; RenderSettings.ambientEquatorColor = equatorA; RenderSettings.ambientGroundColor = groundA; }
            else
            {
                float grey = k[2], day = h.Day * (o.sky == 3 ? .8f : 1); var cloud = Vector3.Lerp(new Vector3(.50f, .54f, .60f), h.Horizon * .75f, .3f) * day; var zen = Vector3.Lerp(h.Zenith, cloud * .85f, grey); var hor = Vector3.Lerp(h.Horizon, cloud * 1.15f, grey);
                sky.SetVector("_Zenith", zen); sky.SetVector("_Horizon", hor); var glow = h.Light * 1.25f; sky.SetVector("_Glow", new Vector4(glow.x, glow.y, glow.z, h.Glow * (1 - grey))); sky.SetVector("_SunDir", toSun); sky.SetVector("_SunCol", new Vector4(h.Light.x, h.Light.y, h.Light.z, Mathf.Clamp01(1 - grey * 1.1f)));
                var lit = Vector3.Lerp(Vector3.Lerp(Vector3.one, h.Light, .55f) * (.55f + .6f * h.Day), cloud * 1.25f, grey); var dark = Vector3.Lerp(Vector3.Lerp(h.Zenith, new Vector3(.42f, .46f, .54f), .6f) * (.22f + .38f * h.Day), cloud * .68f, grey); sky.SetVector("_CloudLit", lit); sky.SetVector("_CloudDark", dark); if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;
                sun.transform.rotation = Quaternion.LookRotation(-toSun); sun.color = C(Vector3.Lerp(h.Light, new Vector3(.86f, .92f, 1), grey * .8f)); sun.intensity = h.Sun * k[1]; sun.shadowStrength = k[3]; RenderSettings.fogColor = C(Vector3.Lerp(hor, zen, .12f)); thick = k[4];
                var up = Vector3.Lerp(zen, hor, .45f) * 1.05f + Vector3.one * .06f * h.Day; above = C(up * (1 + grey * .35f)); RenderSettings.ambientEquatorColor = C(Vector3.Lerp(up, hor, .3f) * .72f); RenderSettings.ambientGroundColor = C(Vector3.Scale(up, new Vector3(.14f, .17f, .08f)) * 1.1f);
            }
            RenderSettings.ambientSkyColor = above; if (app.Rig.View != CameraRig.Mode.Free) RenderSettings.fogDensity = thick; app.Rig.Haze = thick; app.Quality.LowSun(real ? 0 : Mathf.InverseLerp(20, 14, h.El)); Shader.SetGlobalFloat("_GDew", o.sky == 3 ? 1 : h.Dew); nextLook = Time.unscaledTime + 1;
            // Mist, and sunlit air: always a little of it on Ultra, much more when the sun is low and the air is damp
            bool ultra = app.Quality.Level == AutoQuality.Ultra; float mist = real || !Misty ? 0 : Mathf.Max(h.Mist, o.sky == 4 ? .75f : 0) * Keeps[o.sky] * Blows[o.wind], low = real || !Misty ? 0 : Mathf.InverseLerp(38, 14, h.El) * (1 - k[2]); MistNow = mist; float air = Misty && (ultra || low > .02f || mist > .02f) ? .0010f * Mathf.Sqrt(thick / .0011f) * (ultra ? 1 : Mathf.Max(low, mist)) * (1 + 1.5f * low) : 0;
            AirLight.On = air > 0 || mist > .02f; var amb = above.linear * .72f; Shader.SetGlobalVector("_MSky", new Vector4(amb.r, amb.g, amb.b)); Shader.SetGlobalVector("_MAir", new Vector4(air, mist > .02f ? .016f * mist : 0, 2.3f, app.Quality.Level switch { 3 => 40, 2 => 28, _ => 18 }));
        }
        void Update()
        {
            float t = Time.unscaledTime; if (!real) { if (app.Options.sunMoves > 0) { Clock = ClockAt(app.Options.time, app.Options.sunMoves); Mix(Clock, out toSun); app.sun.transform.rotation = Quaternion.LookRotation(-toSun); sky.SetVector("_SunDir", toSun); } Drift(); }
            float age = (float)Match.SkyAge; var w = Air.Way * (.25f + Speed[app.Options.wind] * .447f * .25f) * age; Shader.SetGlobalVector("_MGo", new Vector4(-w.x, -w.y, age * .12f));
            if (t > nextLook) Look(); if (real) return; if (t > nextFace) { nextFace = t + (app.Quality.Level == 0 ? .25f : .05f); Face(); }
            if (app.Options.sunMoves == 0 || app.Ball.Flying) return; if (t > nextGlow) { nextGlow = t + 45; DynamicGI.UpdateEnvironment(); } if (app.Windows && Vector3.Angle(windowsAt, toSun) > 6) { windowsAt = toSun; app.Windows.Again(); }
        }
        readonly RenderTexture[] boxes = new RenderTexture[2]; Camera eye; int face;
        /// <summary>A picture of the sky all around, for the water to mirror: all of it at once, or one of its six sides at a time while the old one still shows.</summary>
        void Mirror() { Ready(); if (!eye.RenderToCubemap(boxes[0])) Debug.LogError("[water] no picture of the sky"); face = 0; Swap(); }
        void Face() { Ready(); eye.RenderToCubemap(boxes[0], 1 << face); if (++face == 6) { face = 0; Swap(); } }
        void Swap() { boxes[0].GenerateMips(); Shader.SetGlobalTexture("_WSky", boxes[0]); (boxes[0], boxes[1]) = (boxes[1], boxes[0]); }
        void Ready()
        {
            for (int i = 0; i < 2; i++) if (!boxes[i]) { boxes[i] = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear }; boxes[i].Create(); }
            if (!eye) { eye = new GameObject("Sky camera").AddComponent<Camera>(); eye.enabled = false; eye.cullingMask = 0; eye.clearFlags = CameraClearFlags.Skybox; eye.nearClipPlane = .1f; eye.farClipPlane = 10; eye.allowMSAA = false; } eye.transform.position = app.cam.transform.position;
        }
        /// <summary>The wind turns and changes a little from hole to hole.</summary>
        public void Breeze()
        {
            float any = Match.Wind; int i = app.Round?.Index ?? 0; float a = Mathf.Sin(i * 2.4f + any), b = Mathf.Sin(i * 1.7f + any * 1.3f); Air.Mph = Mathf.Round(baseMph * (1 + .2f * a)); Air.Toward = Mathf.Repeat(baseToward + (app.Options.windFrom == 0 ? 25 : 10) * b, 360);
            float show = app.Round == null ? 5 : Air.Mph; var w = Air.Way; Shader.SetGlobalVector("_GWind", new Vector4(w.x, w.y, Mathf.Clamp01(show / 22), Air.Wet ? 1 : 0)); FlagWave.Mph = show; app.Course?.Map?.Swell();
        }
        void Rain(bool on)
        {
            if (on && !rain)
            {
                const int N = 5200; var r = new System.Random(3); var v = new Vector3[N * 4]; var uv = new Vector2[N * 4]; var t = new int[N * 6]; for (int i = 0; i < N; i++) { var p = new Vector3((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble()); for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; uv[i * 4 + k] = new Vector2(k % 2 * 2 - 1, k / 2); } int q = i * 4; new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 }.CopyTo(t, i * 6); }
                drops = new Mesh { vertices = v, uv = uv, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 9000) }; rainMat = new Material(app.art.rain); rain = new GameObject("Rain", typeof(MeshFilter), typeof(MeshRenderer)); rain.GetComponent<MeshFilter>().sharedMesh = drops; var m = rain.GetComponent<MeshRenderer>(); m.sharedMaterial = rainMat; m.shadowCastingMode = ShadowCastingMode.Off; m.receiveShadows = false;
            }
            if (!rain) return; rain.SetActive(on); if (on) { var w = Air.Way * Speed[app.Options.wind] * .447f * .7f; rainMat.SetVector("_Fall", new Vector4(w.x, -9.5f, w.y, 0)); float d = now.Day; rainMat.SetVector("_Drop", new Vector4(.62f * d, .67f * d, .74f * d, .34f)); }
        }
    }
}
