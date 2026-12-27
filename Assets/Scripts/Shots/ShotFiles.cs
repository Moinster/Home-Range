using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>
    /// Shots, sessions and golf settings on disk: the same three files, in the same shape, as the web app's data folder, so either program can be used.
    /// The folder may sit in OneDrive and be used from two PCs. So before every change the files are read again if anything else touched them, the change
    /// is made to what is there now, and a change that can't be saved yet waits and is tried again. Nothing is ever written over files that couldn't be read.
    /// </summary>
    public class ShotFiles
    {
        public const string Defaults = "{\"handed\":\"RH\",\"altitudeFt\":600,\"temperatureF\":70,\"firmness\":1,\"bag\":[\"DR\",\"W3\",\"W5\",\"H4\",\"I5\",\"I6\",\"I7\",\"I8\",\"I9\",\"PW\",\"GW\",\"SW\",\"LW\"],\"matrix\":{\"clubs\":[\"PW\",\"GW\",\"SW\",\"LW\"],\"swings\":[\"7:30\",\"9:00\",\"10:30\",\"Full\"]},\"balls\":[\"Range ball\",\"Premium ball\"],\"pairShots\":true,\"pairWindowSec\":4,\"ballSource\":\"SkyTrak\",\"clubSource\":\"R10\",\"r10TeeDistanceFt\":7,\"r10AutoWake\":true,\"r10CalibrateTilt\":true,\"e6Enabled\":true,\"e6Port\":2483,\"fairwayWidth\":35,\"openConnectPort\":921,\"webPort\":3000}";
        public readonly string Folder; readonly Action<string> log; readonly string shotsFile, sessionsFile, settingsFile;
        public List<JObject> Shots { get; private set; } = new List<JObject>(); public List<JObject> Sessions { get; private set; } = new List<JObject>(); public JObject Settings { get; private set; } = JObject.Parse(Defaults);
        List<string> unread = new List<string>();                     // lines that aren't shots: kept as they are
        string seen; readonly List<Func<bool>> waiting = new List<Func<bool>>(); DateTime again; bool told;
        /// <summary>Everything was read again because something else changed the files.</summary>
        public Action Reloaded = () => { };
        public int Waiting => waiting.Count;

        public ShotFiles(string folder, Action<string> log)
        {
            Folder = folder; this.log = log; shotsFile = Path.Combine(folder, "shots.jsonl"); sessionsFile = Path.Combine(folder, "sessions.json"); settingsFile = Path.Combine(folder, "settings.json");
            try { Directory.CreateDirectory(folder); Read(); } catch (Exception e) when (Disk(e)) { log("can't read the shot files yet: " + e.Message); }
        }
        static bool Disk(Exception e) => e is IOException || e is UnauthorizedAccessException;

        string Stamp() => string.Join("|", new[] { shotsFile, sessionsFile, settingsFile }.Select(f => { var i = new FileInfo(f); return i.Exists ? i.Length + ":" + i.LastWriteTimeUtc.Ticks : "-"; }));
        static string Text(string f) { if (!File.Exists(f)) return null; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
        static JToken Parse(string t) { using (var r = new JsonTextReader(new StringReader(t)) { DateParseHandling = DateParseHandling.None }) return JToken.ReadFrom(r); }
        T Json<T>(string file, string text) where T : JToken
        {
            if (string.IsNullOrWhiteSpace(text)) return null; try { if (Parse(text) is T t) return t; } catch (JsonException) { }
            string keep = file + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"); File.Copy(file, keep, true); log($"{Path.GetFileName(file)} is damaged; a copy is kept as {Path.GetFileName(keep)}"); return null;
        }
        void Read()
        {
            string stamp = Stamp(), a = Text(shotsFile), b = Text(sessionsFile), c = Text(settingsFile); var shots = new List<JObject>(); var bad = new List<string>();
            foreach (var line in (a ?? "").Split('\n')) { if (string.IsNullOrWhiteSpace(line)) continue; JObject o = null; try { o = Parse(line) as JObject; } catch (JsonException) { } if (o != null && o["id"] != null && o["data"] is JObject && o["result"] is JObject) shots.Add(o); else bad.Add(line.TrimEnd('\r')); }
            var set = JObject.Parse(Defaults); if (Json<JObject>(settingsFile, c) is JObject mine) foreach (var p in mine.Properties()) set[p.Name] = p.Value;
            Sessions = (Json<JArray>(sessionsFile, b) ?? new JArray()).OfType<JObject>().ToList(); Shots = shots; unread = bad; Settings = set; seen = stamp;
        }

        // ---- Changes. Each one can safely be made twice, because it may be tried again after half of it was saved ----
        void Do(string what, Action change, Action save)
        {
            bool Try()
            {
                try { if (seen == null || Stamp() != seen) { Read(); foreach (var w in made) w(); Reloaded(); } change(); save(); seen = Stamp(); return true; }
                catch (Exception e) when (Disk(e)) { if (!told) { told = true; log($"{what} can't be saved yet: {e.Message}"); } return false; }
            }
            if (waiting.Count == 0 && Try()) return;
            change(); made.Add(change); waiting.Add(Try); again = DateTime.UtcNow.AddSeconds(2);        // shown now, saved later
        }
        readonly List<Action> made = new List<Action>();      // changes shown but not saved yet
        /// <summary>Call often. Saves what had to wait.</summary>
        public void Tick()
        {
            if (waiting.Count == 0 || DateTime.UtcNow < again) return; again = DateTime.UtcNow.AddSeconds(2);
            while (waiting.Count > 0) { if (!waiting[0]()) return; waiting.RemoveAt(0); made.RemoveAt(0); } if (told) { told = false; log("the waiting changes are saved"); }
        }

        static void Write(string file, string text)
        {
            string t = file + ".tmp"; File.WriteAllText(t, text, new UTF8Encoding(false)); if (!File.Exists(file)) { File.Move(t, file); return; }
            try { File.Replace(t, file, null); } catch (Exception e) when (e is PlatformNotSupportedException || e is NotImplementedException) { File.Copy(t, file, true); File.Delete(t); }
        }
        void WriteShots() { var b = new StringBuilder(); foreach (var s in Shots) b.Append(s.ToString(Formatting.None)).Append('\n'); foreach (var l in unread) b.Append(l).Append('\n'); Write(shotsFile, b.ToString()); }
        void WriteSessions() => Write(sessionsFile, new JArray(Sessions.Select(s => s.DeepClone())).ToString(Formatting.Indented));

        static int At(List<JObject> l, string id) => l.FindIndex(x => (string)x["id"] == id);
        void Put(JObject s) { int i = At(Shots, (string)s["id"]); if (i >= 0) Shots[i] = s; else Shots.Add(s); }
        /// <summary>A new shot. Its session is written with it when this is the session's first.</summary>
        public void Add(JObject shot, JObject session)
        {
            bool added = false; string sid = (string)shot["sessionId"]; Do("a shot", () =>
            {
                added = At(Shots, (string)shot["id"]) < 0; Put(shot); int i = At(Sessions, sid); if (i < 0) { Sessions.Add((JObject)session.DeepClone()); i = Sessions.Count - 1; }
                var s = Sessions[i]; s["lastShotAt"] = shot["ts"]; s["shotCount"] = Shots.Count(x => (string)x["sessionId"] == sid);
            }, () =>
            {
                string line = shot.ToString(Formatting.None) + "\n", now = null; if (File.Exists(shotsFile)) using (var f = new FileStream(shotsFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) if (f.Length > 0) { f.Seek(-1, SeekOrigin.End); now = f.ReadByte() == '\n' ? "" : "\n"; }
                if (added) File.AppendAllText(shotsFile, now + line, new UTF8Encoding(false)); else WriteShots(); WriteSessions();
            });
        }
        public void Replace(JObject shot) => Do("a shot", () => Put(shot), WriteShots);
        public void EditShot(string id, string key, JToken v) => Do("a change to a shot", () => { int i = At(Shots, id); if (i >= 0) Shots[i][key] = v; }, WriteShots);
        public void PutOnClub(ICollection<string> ids, string club, string type) => Do("a change to shots", () => { foreach (var s in Shots) if (ids.Contains((string)s["id"])) OnClub(s, club, type); }, WriteShots);
        /// <summary>Writes the club into a shot, and moves its square in the wedge matrix along.</summary>
        static void OnClub(JObject s, string club, string type) { s["club"] = type; if (club == type) s.Remove("clubId"); else s["clubId"] = club; if ((string)s["tag"] is string t && t.IndexOf('|') is int i && i > 0) s["tag"] = club + t.Substring(i); }
        public void DeleteShot(string id) => Do("deleting a shot", () => Shots.RemoveAll(s => (string)s["id"] == id), WriteShots);
        public void AddSession(JObject s) => Do("a session", () => { if (At(Sessions, (string)s["id"]) < 0) Sessions.Add((JObject)s.DeepClone()); }, WriteSessions);
        public void EditSession(string id, string key, string v) => Do("a change to a session", () => { int i = At(Sessions, id); if (i >= 0) Sessions[i][key] = v; }, WriteSessions);
        public void DeleteSession(string id) => Do("deleting a session", () => { Sessions.RemoveAll(s => (string)s["id"] == id); Shots.RemoveAll(s => (string)s["sessionId"] == id); }, () => { WriteSessions(); WriteShots(); });
        public void Set(JObject v) => Do("settings", () => { foreach (var p in v.Properties()) Settings[p.Name] = p.Value.DeepClone(); }, () => Write(settingsFile, Settings.ToString(Formatting.Indented)));
        public void Set(string key, JToken v) => Do("a setting", () => Settings[key] = v, () => Write(settingsFile, Settings.ToString(Formatting.Indented)));

        /// <summary>One copy of the files for each day they were used, the last ten kept, outside the data folder.</summary>
        public static void Backup(string from, string to, Action<string> log)
        {
            try
            {
                var files = new[] { "shots.jsonl", "sessions.json", "settings.json" }.Where(f => File.Exists(Path.Combine(from, f))).ToList(); if (!files.Contains("shots.jsonl")) return; string day = Path.Combine(to, DateTime.Now.ToString("yyyy-MM-dd")); if (Directory.Exists(day)) return;
                Directory.CreateDirectory(day); foreach (var f in files) File.Copy(Path.Combine(from, f), Path.Combine(day, f), true); File.WriteAllText(Path.Combine(day, "from.txt"), from);
                foreach (var old in Directory.GetDirectories(to, "????-??-??").OrderByDescending(d => d).Skip(10)) Directory.Delete(old, true); log("copied the shot files to " + day);
            }
            catch (Exception e) when (Disk(e)) { log("no copy of the shot files: " + e.Message); }
        }
    }
}
