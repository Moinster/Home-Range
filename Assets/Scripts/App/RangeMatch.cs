using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>The part of the game that lets several people play the same round: whose ball it is, and what happens after a shot.</summary>
    public partial class RangeApp
    {
        float passAt; bool hostWait; public OthersView Others { get; private set; } string houseText;
        /// <summary>Another course is being opened.</summary>
        public bool Leaving { get; private set; }
        /// <summary>RH or LH: whoever swings now.</summary>
        public string Handed => (Round != null ? Match.Turn?.Hand : null) ?? Store.Settings.Handed;
        /// <summary>The last ball has come to rest and has been looked at.</summary>
        public bool Settled => !Ball.Flying && !flew && Time.time - Ball.FinishedAt > 1.2f;
        /// <summary>The next golfer or the next hole comes up by itself in a moment.</summary>
        public bool Passing => passAt > 0 || nextHole > 0;
        /// <summary>This golfer's shot is still under way, so there is nothing to tell the others yet.</summary>
        public bool InAir(Golfer g) => g == Match.Turn && (Ball.Flying || settling);
        /// <summary>We are watching a shot of someone at another PC.</summary>
        public bool Watching(Golfer g) => g == Match.Turn && flew && !g.Here || Others != null && Others.Has(g);

        void Seated(Golfer g)
        {
            var r = g.Round; r.CountPutts = Options.countPutts; r.Gimme = Options.gimme; r.NewLie += () => { if (r == Round) Stand(); g.Dirty = true; }; r.Changed += () => { if (r == Round && Sky) Sky.Breeze(); if (hud.Menu != null) hud.Refresh(); g.Dirty = true; };
            if (g == Match.Turn && Round != null) { Round = r; if (Ball) Stand(); }
        }
        /// <summary>May the player here swing, aim or drop now? With say it explains why not.</summary>
        public bool MyTurn(bool say = false)
        {
            if (Round == null) return true; string no = !Match.Ours ? $"It is {Match.Turn.Name}'s turn" : Online.IsGuest && !Match.Together && Online.Now.State != "playing" ? "The connection to the host is gone. One moment, please" : hostWait ? "One moment: the host says who is next" : null; if (no != null && say) hud.Say(no); return no == null;
        }
        /// <summary>The next golfer steps up to their ball.</summary>
        public void TurnTo(Golfer g)
        {
            if (g?.Round == null) return; var old = Match.Turn; if (old != null && old.Here && Source != null) { old.Club = Source.ClubId; old.ClubBefore = clubBefore; }
            passAt = nextHole = 0; hostWait = settling = flew = false; if (old?.Later != null) { var l = old.Later.Value; old.Later = null; old.Round?.Load(l.s); } Match.Turn = g; Round = g.Round; Rig.Sunk = false; if (g.Later != null) { var l = g.Later.Value; g.Later = null; g.Round.Load(l.s); }
            Others?.Drop(g); Ball.Clear(); if (g.Here) { clubBefore = g.ClubBefore ?? MyBag.Any("DR"); string c = g.Club ?? MyBag.Any("DR"); if (Source != null && Source.ClubId != c && (MyBag.TypeOf(c) != "PT" || Round.Putting)) Source.SelectClub(c); } Equip(); if (Sky) Sky.Breeze(); Stand(); Rig.Snap(); if (g != old && Match.Several) hud.Say(g.Name + "'s turn"); hud.Refresh(); if (Match.Decides) Online.Now?.TurnChanged();
        }
        /// <summary>Tells the launch monitor and the shot files who swings, and which way round.</summary>
        void Equip() { if (Own != null) { var g = Round == null ? null : Match.Turn; Own.Visitor = g == null || !g.Here || g == Match.Owner ? null : g.Name; Own.Hand = g != null && g.Here ? g.Hand : null; } LieOptions(); }

        /// <summary>A golfer has played: now the next one, or the next hole.</summary>
        void Played(string did, float wait)
        {
            var g = Match.Turn; g.Did = did; g.Dirty = true; if (Match.Alone) { if (Round.Score.Done) nextHole = Time.time + (did == "pick" ? 6 : 9); return; } if (Match.Decides) passAt = Time.time + (Round.Options?.Show == true ? 12 : wait); else hostWait = true;
        }
        void Pass()
        {
            passAt = 0; if (Round == null || !Match.Decides) return; if (Match.Alone && Match.Turn.Round != null && !Match.Turn.Away) return; var n = Match.Next(); if (n == null) { if (Match.Turn.Away || Match.Turn.Round == null) { var x = Match.Group.FirstOrDefault(); if (x != null) TurnTo(x); } if (nextHole == 0) nextHole = Time.time + 5; return; }
            if (n != Match.Turn) TurnTo(n); else { hostWait = false; Online.Now?.TurnChanged(); }
        }
        /// <summary>The golfer whose turn it is went away.</summary>
        public void Skip(string text) { hud.Say(text); if (Match.Decides) passAt = Time.time + .5f; }
        /// <summary>Someone new stands on the tee.</summary>
        public void Came() { if (Match.Together || Ball.Flying || settling) return; bool was = Match.Over; Match.Over = false; if (was || Round.Score.Done) { nextHole = 0; passAt = Time.time + 1.5f; } }
        /// <summary>Lets this golfer play now, out of turn, or take the last shot back.</summary>
        public void GiveTurn(Golfer g)
        {
            if (g == Match.Turn || g?.Round == null || g.Away) return; if (!Match.Decides) { if (g.Here) Online.Now?.Ask(g); else hud.Say("The host can do that"); return; } if (Ball.Flying || settling || Match.Together && !g.Here) return;
            if (!Match.Together && g.Round.Index != Match.Hole) return; TurnTo(g); if (Match.Next() == null) nextHole = Time.time + 20;
        }
        void WalkTo(int hole) { nextHole = passAt = 0; settling = false; Match.Walk(hole); TurnTo(Match.Next() ?? Match.Group[0]); Rig.Snap(); }
        /// <summary>The host's word: this hole, this golfer.</summary>
        public void HostSays(string id, int hole, int walks, bool over, List<string> order)
        {
            if (order != null) Match.SetOrder(order); hole = Mathf.Clamp(hole, 0, Round.File.holes.Length - 1); bool walked = walks != Match.Walks || hole != Match.Hole; hostWait = false;
            if (walked) { settling = false; Match.Walks = walks; Match.Hole = hole; foreach (var g in Match.All.Where(g => g.Round != null && !g.Away && (g.Here || g.Round.Index != hole))) { g.Later = null; g.Round.GoTo(hole); } }
            bool ended = over && !Match.Over; Match.Over = over; var t = Match.All.FirstOrDefault(g => g.Id == id); if (t?.Round != null && (t != Match.Turn || walked)) TurnTo(t); if (ended) hud.Go("scorecard"); hud.Refresh();
        }

        /// <summary>A shot from another PC. The one whose turn it is gets the camera; the others fly beside the game.</summary>
        public void Watch(Golfer g, CourseShot c, Shot s)
        {
            if (g.Later != null) { var l = g.Later.Value; g.Later = null; g.Round.Load(l.s); } if (g.Round.LastId == s.Id) g.Round.Undo();      // the same swing with better numbers
            g.Round.Mirror(c, s.Club, s.Id); if (g != Match.Turn || Match.Together) { Others.Fly(g, c); return; } settling = false; nextHole = passAt = 0; Selected = s; Playing = s.Id; flew = true; Rig.Sunk = c.Holed; Ball.Play(c.Path, c.Times, c.Landing, BallView.ClubColor(s.Club), s.Launch); hud.Refresh();
        }
        /// <summary>Where a ball somewhere else lies now, and the card that goes with it.</summary>
        public void Heard(Golfer g, CourseRound.Saved s, string did, bool choose)
        {
            int was = g.Round.Score.Total; bool done = g.Round.Score.Done, played = did == "shot" || did == "pick"; g.Round.Load(s); if (g != Match.Turn || !Match.Decides || Match.Together) return; if (did == "undo") { passAt = nextHole = 0; return; }
            if (played || g.Round.Score.Total != was || g.Round.Score.Done && !done) { if (Match.Alone) return; passAt = Time.time + (choose ? 12 : did == "pick" ? 2.5f : 3.5f); }
        }
        /// <summary>A ball from another PC stopped here too.</summary>
        void Landed() { var g = Match.Turn; if (g != null && !g.Here && g.Later != null) { var l = g.Later.Value; g.Later = null; Heard(g, l.s, l.did, l.choose); } }

        /// <summary>The host changed the rules, the weather or the flags.</summary>
        public void HouseChanged()
        {
            if (Match.House == null) return; Match.House.Put(Options); string now = Match.House.Text + Match.Wind; if (now != houseText) { houseText = now; RuleOptions(); LieOptions(); Sky.Apply(); } if (Round != null && Match.Pins != null) UseHostPins(); hud.Refresh();
        }
        void UseHostPins() { pinsWait = Ball.Flying || settling; if (pinsWait) return; PinSet = Match.PinName; if (PutPins(Round.File, Match.Pins)) Repinned(); }
        void Repinned() { Flags(); slopesFor = -1; foreach (var g in Match.All) if (g.Round != null) g.Round.PinsMoved(); Phone.CourseChanged(); }
        /// <summary>The online game is over. Everyone at this PC can play on.</summary>
        public void OnlineEnded(string why)
        {
            hostWait = false; if (Match.Mine != null) { var m = Match.Mine; Match.Mine = null; Match.House = null; m.Put(Options); Options.Save(); if (!Leaving) { RuleOptions(); LieOptions(); if (Sky) Sky.Apply(); } }
            if (Leaving) return; if (Round != null) { Others.Clear(); Match.Follow(); if (!Match.Turn.Here) TurnTo(Match.Next() ?? Match.Here.First()); } if (why != null) hud.Say(why); hud.Refresh();
        }

        /// <summary>One more at this PC, in the middle of a round: they start on this hole.</summary>
        public void AddPlayer() { bool alone = Match.Alone; var g = Match.Add(); if (Round != null) { if (alone) Match.Follow(); Match.Seat(g); Came(); } Online.Now?.PlayersChanged(); hud.Refresh(); }
        public void RemovePlayer(Golfer g)
        {
            if (!g.Here || Match.Here.Count() < 2 || Ball.Flying && g == Match.Turn) return; bool turn = g == Match.Turn; Match.Remove(g); if (Round != null && turn) { if (Match.Decides) TurnTo(Match.Next() ?? Match.Group[0]); else hostWait = true; } else Equip(); Online.Now?.PlayersChanged(); hud.Refresh();
        }
        public void RenamePlayer(Golfer g, string name) { name = Golfer.Clean(name); if (Match.All.Any(x => x != g && x.Name == name)) { hud.Say($"There is a {name} already"); return; } g.Name = name; g.Asked = null; if (g == Match.Owner) { Options.playerName = name; Options.Save(); } Equip(); Online.Now?.PlayersChanged(); hud.Refresh(); }
        public void TurnHand(Golfer g, string hand) { g.Hand = hand; Equip(); Online.Now?.PlayersChanged(); hud.Refresh(); }
    }
}
