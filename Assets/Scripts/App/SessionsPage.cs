using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    public class SessionsPage : Page
    {
        string id; int show = 60;
        public SessionsPage(RangeApp app) : base(app) { }
        public override void Draw(VisualElement p)
        {
            var st = App.Store; Ui.Text(p, "Sessions", "h1"); if (st.Sessions.Count == 0) { Ui.Text(p, App.Own != null ? "Hit your first shot and it will be kept here." : "Your sessions come from the Home Range app. Start it with start.bat and they'll appear here.", "para"); return; }
            if (id == null || !st.Sessions.Any(s => s.Id == id)) id = st.SessionId; var se = st.Sessions.FirstOrDefault(s => s.Id == id) ?? st.Sessions.Last(); id = se.Id; string sid = id; bool live = App.Source.Connected;
            var r = Ui.Row(p); r.style.alignItems = Align.FlexStart; var left = Ui.Box(r, "chartcard"); left.style.width = 250; left.style.flexShrink = 0; Ui.Btn(left, "New session", false, App.Hud.AskNewSession, "accent").style.marginLeft = 0;
            foreach (var s in st.Sessions.Reverse())
            {
                var b = Ui.Btn(left, "", s.Id == id, () => { id = s.Id; show = 60; App.Hud.Refresh(); }, "sess", "session/" + s.Id); Ui.Text(b, s.Name + (s.Id == st.SessionId ? "  (current)" : ""), "sessname").pickingMode = PickingMode.Ignore; Ui.Text(b, $"{s.Started:MMM d yyyy, h:mm tt}  ·  {st.Shots.Count(x => x.SessionId == s.Id && !x.IsDemo)} shots", "dimsmall").pickingMode = PickingMode.Ignore;
            }
            var c = Ui.Box(r, "chartcard"); c.style.flexGrow = 1; c.style.flexShrink = 1; var head = Ui.Row(c); var name = Ui.Field(head, "sessionname", se.Name, v => st.EditSession(sid, "name", v)); name.style.flexGrow = 1; Ui.Btn(head, "Save CSV", false, () => App.ExportCsv(), "plain");
            Ui.Btn(head, "Delete session", false, () => App.Hud.Ask("Delete this session?", $"\"{se.Name}\" and all its shots will be gone for good. This can't be undone.", "Delete session", _ => { id = null; st.DeleteSession(sid); }, null, true), "danger");
            var note = Ui.Field(c, "sessionnote", se.Note, v => st.EditSession(sid, "note", v), 0, true); note.style.minHeight = 54; note.style.marginTop = 6; if (string.IsNullOrEmpty(se.Note)) Ui.Text(c, "Notes: swing thoughts, what you worked on. Click away to save.", "note"); if (!live) Ui.Text(c, "The Home Range app isn't running, so changes can't be saved right now.", "note").style.color = Ui.Warn;
            var shots = st.Shots.Where(s => s.SessionId == id && !s.IsDemo).OrderByDescending(s => s.Ts).ToList(); if (shots.Count == 0) { Ui.Text(c, "No shots in this session.", "dim"); return; }
            var clubs = MyBag.All.Select(o => o.Id).ToList(); var names = clubs.Select(Club.Line).ToList(); var page = shots.Take(show).ToList();
            Ui.Table(c, new float[] { 74, 112, 128, 164, 48, 48, 44, 54, 54, 52, 44, 50, 118 }, new[] { "Time", "Club", "Ball", "Device", "Carry", "Total", "Off", "Speed", "Launch", "Spin", "Axis", "Smash", "" }, page.Select(s =>
            {
                var balls = st.Settings.Balls.ToList(); if (s.Ball != null && !balls.Contains(s.Ball)) balls.Add(s.Ball); var holder = new VisualElement(); holder.style.flexDirection = FlexDirection.Row; holder.style.alignItems = Align.Center; var cb = Ui.Pick(holder, "sclub/" + s.Id, names, clubs.IndexOf(s.Key), i => st.PutOnClub(new[] { s.Id }, clubs[i])); cb.text = Club.Tag(s.Key) + "  ▾"; cb.AddToClassList("tiny"); if (s.Swing != null) Ui.Text(holder, s.Swing, "dimsmall");
                var bh = new VisualElement(); Ui.Pick(bh, "sball/" + s.Id, balls, balls.IndexOf(s.Ball), i => st.EditShot(s.Id, "ball", balls[i])).AddToClassList("tiny"); var act = new VisualElement(); act.style.flexDirection = FlexDirection.Row; Ui.Btn(act, s.Excluded ? "Include" : "Exclude", false, () => st.EditShot(s.Id, "excluded", !s.Excluded), "tiny", "ex/" + s.Id);
                Ui.Btn(act, "Delete", false, () => App.Hud.Ask("Delete this shot?", $"{Club.NameOf(s.Key)}, {F(s.Carry)} yd carry. This can't be undone. To only leave a mishit out of the averages, use Exclude.", "Delete shot", _ => st.DeleteShot(s.Id), null, true), "tiny", "del/" + s.Id);
                return new object[] { s.Time.ToString("h:mm tt"), holder, bh, (Named.Device(s.Device) ?? "").Replace("Garmin ", "").Replace("LM connector", "LM"), F(s.Carry, 1), F(s.Total, 1), F(s.Offline, 1), F(s.Launch.BallSpeedMph, 1), F(s.Launch.LaunchDeg, 1), F(s.Launch.SpinRpm), F(s.Launch.SpinAxisDeg, 1), F(s.Smash, 2), act };
            }), null, i => page[i].Excluded ? "faded" : null);
            if (shots.Count > show) Ui.Btn(c, $"Show more ({shots.Count - show} left)", false, () => { show += 100; App.Hud.Refresh(); }, "plain");
        }
    }
}
