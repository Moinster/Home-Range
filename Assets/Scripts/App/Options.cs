using System.IO;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>What the player picked in the menu, kept between runs in one small file. Window or full screen is remembered by Unity itself.</summary>
    public class Options
    {
        public int quality = -1;             // -1 = pick for this PC, 0-3 = low, medium, high, ultra
        public int coast = -1;               // waves and spray on a seashore: -1 = goes with the graphics level, 0 off, 1 simple, 2 full
        public int mirror = -1;              // the mirror in the water: -1 = only on ultra, 0 off, 1 on
        public int treeReach = -1, grassReach = -1;     // how far out trees and grass are drawn in full: -1 = goes with the graphics level, 0-3 = near, normal, far, farthest
        public int uiSize = 1;               // 0-2 = small, normal, large
        public bool showFps = true, keepTracers = true, showMarks = true;       // showMarks: dots where the session's shots stopped
        public int camera = 0;               // the view chosen last

        public bool countPutts;              // add putts by distance instead of putting
        public int gimme = 3, greenSpeed = 10, greenHelp = 2, firm = 1;       // feet; stimp; 0 nothing, 1 slope arrows, 2 arrows and the read; fairways 0 soft, 1 normal, 2 firm, 3 very firm
        public string[] grasses = new string[0];                    // grass picked for a course: its folder|the grass
        public bool phone; public string phoneKey;                  // the phone companion, and the key only its QR code holds
        public bool agent; public string agentKey;                  // the door for an AI agent on this PC, and the key in its address
        public bool autoR10 = true;                                 // connect to the Garmin R10 by itself
        public string connector; public bool startConnector = true; // the program that sends the SkyTrak's shots, and whether to start it with the game
        public string history;                                      // shot history folder the player chose; empty = found by itself
        public string[] removed = new string[0];                    // courses that come with the app and were taken off the list
        public int lies = 2;                 // what rough, sand and slopes do to a shot: 0 nothing, 1 half, 2 all of it
        public bool outOfBounds = true, dropForTwo = true, countPenalties = true, stakes = true; public int afterPenalty;    // rules for penalties; 0 let me choose, 1 always drop, 2 always hit again
        public string pins;                  // pin set picked last on a course
        public int time = 2, sky = 0, wind = 1, windFrom, sunMoves = 2, clouds = 1;       // afternoon, sunny, light wind from any direction; the sun 0 stands still, 1 real time, 2 four times as fast; clouds on a sunny day 0 none, 1 a few, 2 some, 3 many
        public int mist = -1;                // morning mist and sun rays: -1 = goes with the graphics level, 0 off, 1 on
        public bool sound = true, natureSounds = true, crowdSounds = true, chimeSounds = true;
        public int volAll = 80, volClub = 60, volBall = 80, volNature = 60, volCrowd = 60, volChimes = 60;      // 0-100
        public string playerName, hostName, joinAddress, rejoin;    // the first player here; the last game hosted and joined; the round online that can be gone on with
        public int hostPort = Net.Wire.DefaultPort; public bool hostShare = true, hostRouter, hostTogether;      // hosting: the port, others may download the course, ask the router to open the port, everyone at once
        public string tees;                  // tees picked last on a course
        public bool swapStrike;              // the launch monitor counts toward the heel instead of the toe
        public int[] targetBest = new int[4];  // best target game score for each distance band

        /// <summary>The folder the player's own things are kept in, or null when nothing should be saved.</summary>
        public static string Folder => FilePath == null ? null : Path.GetDirectoryName(Path.GetFullPath(FilePath));
        static string FilePath => RangeApp.Arg("-settings") ?? (RangeApp.Arg("-capture") != null ? null : Path.Combine(Application.persistentDataPath, "options.json"));

        public static Options Load()
        {
            var o = new Options();
            try { if (FilePath != null && File.Exists(FilePath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), o); }
            catch (System.Exception e) { Debug.LogWarning("[options] could not read, using defaults: " + e.Message); o = new Options(); }
            int V(int v) => Mathf.Clamp(v, 0, 100); o.volAll = V(o.volAll); o.volClub = V(o.volClub); o.volBall = V(o.volBall); o.volNature = V(o.volNature); o.volCrowd = V(o.volCrowd); o.volChimes = V(o.volChimes); o.quality = Mathf.Clamp(o.quality, -1, 3); o.coast = Mathf.Clamp(o.coast, -1, 2); o.mirror = Mathf.Clamp(o.mirror, -1, 1); o.clouds = Mathf.Clamp(o.clouds, 0, 3); o.treeReach = Mathf.Clamp(o.treeReach, -1, 3); o.grassReach = Mathf.Clamp(o.grassReach, -1, 3); o.uiSize = Mathf.Clamp(o.uiSize, 0, 2); o.camera = Mathf.Clamp(o.camera, 0, 4); o.time = Mathf.Clamp(o.time, 0, 3); o.sky = Mathf.Clamp(o.sky, 0, 4); o.wind = Mathf.Clamp(o.wind, 0, 3); o.windFrom = Mathf.Clamp(o.windFrom, 0, 8); o.sunMoves = Mathf.Clamp(o.sunMoves, 0, 2); o.mist = Mathf.Clamp(o.mist, -1, 1); o.lies = Mathf.Clamp(o.lies, 0, 2); o.afterPenalty = Mathf.Clamp(o.afterPenalty, 0, 2); o.gimme = Mathf.Clamp(o.gimme, 0, 10); o.greenSpeed = Mathf.Clamp(o.greenSpeed, 7, 14); o.firm = Mathf.Clamp(o.firm, 0, 3); if (o.grasses == null) o.grasses = new string[0]; o.greenHelp = Mathf.Clamp(o.greenHelp, 0, 2); if (o.hostPort < 1024 || o.hostPort > 65535) o.hostPort = Net.Wire.DefaultPort; if (o.removed == null) o.removed = new string[0]; if (o.targetBest == null || o.targetBest.Length != 4) o.targetBest = new int[4]; return o;
        }
        static string Key(string folder) => Path.GetFileName(folder.TrimEnd('/', '\\'));
        /// <summary>The grass picked for this course, or null when its region decides.</summary>
        public string GrassFor(string folder) { string k = Key(folder) + "|"; foreach (var g in grasses) if (g != null && g.StartsWith(k)) return g.Substring(k.Length); return null; }
        public void SetGrass(string folder, string id) { string k = Key(folder) + "|"; var l = new System.Collections.Generic.List<string>(grasses); l.RemoveAll(g => g == null || g.StartsWith(k)); if (id != null) l.Add(k + id); grasses = l.ToArray(); }
        /// <summary>A rule was changed that only the host can change.</summary>
        public static System.Action Refused;
        public void Save()
        {
            string text = null; if (Match.House != null && Match.Mine != null)      // in someone else's game: the host's rules stay, and the player's own are what is kept
            {
                if (!Match.House.In(this)) { Match.House.Put(this); Refused?.Invoke(); } var own = JsonUtility.FromJson<Options>(JsonUtility.ToJson(this)); Match.Mine.Put(own); text = JsonUtility.ToJson(own, true);
            }
            if (FilePath == null) return;
            try { File.WriteAllText(FilePath, text ?? JsonUtility.ToJson(this, true)); } catch (System.Exception e) { Debug.LogWarning("[options] could not save: " + e.Message); }
        }
    }
}
