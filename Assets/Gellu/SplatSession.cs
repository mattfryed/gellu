using System;
using UnityEngine;

namespace Gellu
{
    // Owns the overlay and the clocks that continue after the course stops.
    // The simulation stays on its final frame until retry or return to title.
    public sealed class SplatSession : IDisposable
    {
        public enum Page { Title, Champion, Gallery, Result, Sign, Landing, Placed }
        public enum Action { Wait, Retry, ReturnToTitle }
        public Page Screen { get; private set; }
        public bool Attracting => Screen==Page.Champion || Screen==Page.Gallery;
        public bool Placed => Screen==Page.Placed;
        public SplatInitials Initials { get; private set; }
        public string BoardKey { get; private set; }="";
        public int Rank { get; private set; }
        public bool Qualified => Rank>0 && Rank<=capacity;
        public float Age { get; private set; }
        public SplatCapture Capture { get; private set; }

        readonly SplatScores scores;
        readonly SplatGallery gallery;
        readonly SplatSignature signature=new SplatSignature();
        readonly SplatSettings settings;
        // Let the last letter flatten and its droplets settle. The final
        // quarter second on the wall is available for PNG compression.
        const float PhotoTime=SplatSignature.LandingDuration-.25f;
        int capacity,runSeed;
        float score,announceAt;
        string runEvent,highlight,notice;
        bool eligible,nextAllTime;

        public SplatSession(SplatSettings settings,SplatScores scores=null)
        {
            this.settings=settings;
            this.scores=scores ?? new SplatScores();
            gallery=new SplatGallery(this.scores);
            if(this.scores.Error!="") Debug.LogWarning(this.scores.Error);
        }

        void Show(Page page)
        {
            Age=0;
            Screen=page;
        }

        // Pin the route and event together. Editing an event mid-flight must
        // never put a score from the previous route onto the new board.
        public int BeginRun(int startingGoop,int seed)
        {
            ReleaseCapture();
            Show(Page.Title);
            Rank=0;
            Initials=null;
            highlight=notice=null;
            BoardKey="";
            capacity=settings.Capacity;
            eligible=settings.enableHighScores && startingGoop==100;
            runEvent=settings.enableHighScores ? settings.EventKey : "";
            if(runEvent!="" && settings.fixedEventSeed!=0) seed=settings.fixedEventSeed;
            runSeed=seed==0 ? Environment.TickCount : seed;
            return runSeed;
        }

        public void AdvanceTitle(float dt)
        {
            if(!settings.enableHighScores || !settings.enableAttractMode)
            {
                if(Attracting) Show(Page.Title);
                return;
            }
            Age+=dt;
            if(Screen==Page.Title && Age>=settings.titleDuration)
            {
                string key=settings.EventKey;
                bool hasEvent=key!="" && scores.Board(key).Count>0;
                bool hasAll=scores.Board("").Count>0;
                if(!hasEvent && !hasAll) { Age=0; return; }
                BoardKey=hasEvent && (!hasAll || !nextAllTime) ? key : "";
                nextAllTime=BoardKey!="";
                Show(Page.Champion);
            }
            else if(Screen==Page.Champion && Age>=settings.showcaseDuration) Show(Page.Gallery);
            else if(Screen==Page.Gallery && Age>=settings.leaderboardDuration) Show(Page.Title);
        }

        public void Finish(float goop,float bannerTime)
        {
            Show(Page.Result);
            score=goop;
            announceAt=bannerTime;
            if(!eligible || goop<=0 || !settings.enableHighScores) return;
            int all=scores.Rank("",score);
            int local=runEvent=="" ? int.MaxValue : scores.Rank(runEvent,score);
            BoardKey=local<=all ? runEvent : "";
            Rank=Math.Min(all,local);
            if(Qualified && settings.saveSplatImages) Capture=new SplatCapture(Rank==1);
        }

        void Place()
        {
            var entry=SplatEntry.Create(Initials.Result,score,runSeed);
            entry.signedCard=Capture!=null;
            bool saved=scores.Submit(entry,runEvent,capacity,null,Capture?.Replay);
            if(!saved) ReleaseCapture();
            gallery.Clear();
            if(scores.Error!="") Debug.LogWarning(scores.Error);
            if(saved)
            {
                highlight=entry.id;
                notice=scores.Error!="" ? "SCORE SAVED   /   CHECK STORAGE" : null;
                if(runEvent!="" && notice==null)
                {
                    int all=Position(""),local=Position(runEvent);
                    if(all>0 && local>0) notice=$"ALL TIME  #{all:00}     /     EVENT  #{local:00}";
                }
            }
            else notice="SCORE NOT SAVED   /   CHECK STORAGE";
            // Commit on the final tap, even if the cabinet shuts down before
            // the photograph. On timeout there's no last throw to wait for.
            if(Initials.Complete) Show(Page.Landing);
            else if(Capture!=null)
            {
                Initials.StampBlanks();
                Show(Page.Landing);
                Age=PhotoTime;
            }
            else { Initials=null; Show(Page.Placed); }

            int Position(string key)
            {
                var list=scores.Board(key);
                for(int i=0;i<list.Count;i++) if(list[i].id==entry.id) return i+1;
                return 0;
            }
        }

        // A new record owns its button presses until signing is complete.
        // Keep the result timeout independent from the name-entry timeout.
        public Action AdvanceResult(float dt,TiltInput input)
        {
            Age+=dt;
            if(Screen==Page.Landing)
            {
                Initials.Sample(dt,0);
                if(Age>=SplatSignature.LandingDuration)
                {
                    if(Capture!=null && !scores.SaveCard(highlight,Capture.Image))
                    {
                        notice="SCORE SAVED   /   PHOTO UNAVAILABLE";
                        if(scores.Error!="") Debug.LogWarning(scores.Error);
                    }
                    ReleaseCapture();
                    Initials=null;
                    Show(Page.Placed);
                }
                return Action.Wait;
            }
            if(Screen==Page.Result && Qualified && Age>=announceAt+.94f)
            {
                Initials=new SplatInitials(settings.initialsLength,settings.initialsTimeout);
                Initials.Suspend();
                Show(Page.Sign);
            }
            if(Screen==Page.Sign)
            {
                if(Initials.Read(input,dt))
                {
                    Place();
                    input.Clear();
                }
                return Action.Wait;
            }
            if(Screen==Page.Result && Qualified) return Action.Wait;
            input.Read(dt,false,false);
            if(input.AnyClick && Age>.25f) return Action.Retry;
            if(Age>=settings.resultsTimeout) return Action.ReturnToTitle;
            return Action.Wait;
        }

        public void BindWall(Camera view,Transform surface,Material field,GelluGame game,float elapsed)
        {
            signature.Bind(field,Initials,score,game);
            if(Capture==null) return;
            if(Screen==Page.Result) Capture.SampleReplay(view,surface,field,elapsed);
            else if(Screen==Page.Landing && Age>=PhotoTime) Capture.Photograph(view,surface,field);
        }

        public void DrawAttract(Rect area,bool practice)
        {
            var board=scores.Board(BoardKey);
            string prompt=practice ? "RED    /    START COURSE           BLUE    /    FIT TEST" : "PRESS EITHER BUTTON TO START";
            if(Screen==Page.Champion && board.Count>0) gallery.Champion(area,board[0],BoardKey,Age,prompt);
            else gallery.Draw(area,board,BoardKey,settings.Capacity,Age,prompt);
        }

        public void DrawResult(Rect area,GelluGame game,float coats)
        {
            if(Placed)
            {
                var prompt=notice==null ? "PRESS EITHER BUTTON TO PLAY AGAIN" : notice+"          /          PRESS EITHER TO PLAY AGAIN";
                gallery.Draw(area,scores.Board(BoardKey),BoardKey,capacity,Age,prompt,highlight);
                return;
            }
            if(!Qualified)
            {
                if(Rank>0 && Age>announceAt+.75f)
                    gallery.Standings(area,scores.Board(BoardKey),BoardKey,capacity,score);
                return;
            }
            if(Screen==Page.Result && Age>=announceAt)
                gallery.Announce(area,Rank,BoardKey,Age-announceAt,game,coats);
        }

        public void Reload()
        {
            scores.Reload();
            gallery.Clear();
            nextAllTime=false;
            if(Attracting) Show(Page.Title);
        }

        void ReleaseCapture()
        {
            Capture?.Dispose();
            Capture=null;
        }

        public void Dispose()
        {
            ReleaseCapture();
            gallery.Dispose();
        }
    }
}
