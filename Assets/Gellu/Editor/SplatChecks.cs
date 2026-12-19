using System;
using System.IO;
using UnityEngine;

namespace Gellu
{
    public static class SplatChecks
    {
        static void Check(bool condition,string message)
        {
            if(!condition) throw new InvalidOperationException(message);
        }

        public static void Run()
        {
            CheckInitials();
            // No editor or cabinet board is opened, even for recovery tests.
            string root=Path.Combine(Path.GetTempPath(),"Gellu-SplatChecks-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                CheckScores(root);
                CheckSession(Path.Combine(root,"kiosk"));
            }
            finally { Directory.Delete(root,true); }
        }

        static void CheckSession(string root)
        {
            var options=new SplatSettings {enableEventBoard=true,eventName="Festival",fixedEventSeed=114,
                saveSplatImages=false};
            var scores=new SplatScores(root);
            var input=new TiltInput {keyboardPreview=false};
            using var session=new SplatSession(options,scores);
            session.BeginRun(400,17);
            session.Finish(402,.5f);
            Check(!session.Qualified,"Test goop qualified for a score");
            Check(session.BeginRun(100,17)==114,"Event did not override the normal seed");
            session.AdvanceTitle(13);
            Check(!session.Attracting,"Empty cabinet displayed a champion");
            session.Finish(0,0);
            Check(!session.Qualified,"Empty run qualified for a score");
            session.BeginRun(100,17);
            options.eventName="Next event";
            session.Finish(145,.5f);
            session.AdvanceResult(1.5f,input);
            Check(session.Initials!=null && session.Capture==null,"Expected initials without a photo");
            session.Initials.Sample(.02f,0,false,true);
            session.Initials.Sample(21,0);
            session.AdvanceResult(.02f,input);
            Check(session.Placed && scores.Board("Festival").Count==1 && scores.Board("Next event").Count==0 &&
                scores.Board("")[0].initials=="A--" && scores.Board("")[0].seed==114,
                "An idle player lost their initials, route or original board");
            Check(session.AdvanceResult(15.1f,input)==SplatSession.Action.ReturnToTitle,
                "A completed entry left the cabinet occupied");
            options.eventName="Festival";
            session.BeginRun(100,17);
            session.AdvanceTitle(12);
            Check(session.Screen==SplatSession.Page.Champion && session.BoardKey=="Festival","Missing event champion");
            session.AdvanceTitle(6);
            Check(session.Screen==SplatSession.Page.Gallery,"Champion did not lead into Best Splats");
            session.AdvanceTitle(10);
            Check(!session.Attracting,"Attract reel did not return to title");
            session.AdvanceTitle(12);
            Check(session.Attracting && session.BoardKey=="","Attract reel failed to alternate boards");
            options.enableEventBoard=false;
            Check(session.BeginRun(100,17)==17,"Disabled event affected the route");
            session.Finish(302.4f,.55f);
            session.AdvanceResult(1.6f,input);
            var name=session.Initials;
            name.Sample(.04f,0);
            for(int i=0;i<3;i++) name.Sample(.04f,0,false,true);
            session.AdvanceResult(.01f,input);
            Check(session.Screen==SplatSession.Page.Landing && scores.Board("")[0].initials=="AAA",
                "Final throw must be visible with score already saved");
            session.AdvanceResult(SplatSignature.Flight,input);
            Check(session.Initials!=null && session.Initials.Complete,"Final throw ended before contact");
            session.AdvanceResult(SplatSignature.LandingDuration,input);
            Check(session.Placed && session.Initials==null && scores.Board("").Count==2,
                "Final landing lost the gallery or submitted twice");

            options.saveSplatImages=true;
            session.BeginRun(100,17);
            session.Finish(187,0);
            session.AdvanceResult(1,input);
            session.Initials.Sample(.03f,0,false,true);
            session.Initials.Sample(21,0);
            session.AdvanceResult(.02f,input);
            Check(session.Screen==SplatSession.Page.Landing && session.Initials.Complete &&
                session.Initials.Text=="A--" && session.Capture!=null,
                "Photo timeout must show the submitted name without a selector");
            scores.Reload();
            Check(scores.Board("").Count==3 && scores.Board("")[1].signedCard &&
                scores.Board("")[1].initials=="A--" && !scores.Board("")[0].signedCard,
                "Photo capture must not delay saving the score or reclassify older entries");
        }

        static void CheckScores(string root)
        {
            const string all="",night="Night, One",other="Night Two";
            var scores=new SplatScores(root);
            var first=SplatEntry.Create("ACE",214.01f,51);
            var tie=SplatEntry.Create("ACE",214.04f,52);
            Check(scores.Submit(first,night,2,new byte[]{1},new byte[]{2}),"Cannot save first splat");
            Check(!scores.Submit(first,night,2,null,null),"One finish posted twice");
            Check(scores.Rank(all,tie.score)==2 && scores.Submit(tie,night,2,null,null),
                "A displayed tie passed the earlier run or repeated initials were rejected");
            scores=new SplatScores(root);
            var board=scores.Board(all);
            Check(board.Count==2 && board[0].id==first.id && board[1].id==tie.id &&
                  Math.Abs(board[1].score-tie.score)<.001f,"Reload changed ranking or raw score");
            Check(scores.Rank(night,214.03f)==3 &&
                  !scores.Submit(SplatEntry.Create("AAA",214.03f,53),night,2,null,null),
                "A tie displaced the last qualifying run");

            var csv=Path.Combine(root,"results.csv");
            Check(scores.Export(csv,night),"CSV export failed");
            var rows=File.ReadAllLines(csv);
            Check(rows.Length==3 && rows[1].Contains("\"Night, One\",1,\"ACE\",214.0,") &&
                  rows[1].Contains(first.id) && rows[2].Contains(tie.id),"CSV lost names, ranking or precision");

            var eventOnly=SplatEntry.Create("---",42,54);
            Check(scores.Submit(eventOnly,other,2,null,null) && scores.Board(other)[0].id==eventOnly.id &&
                  scores.Board(all)[1].id==tie.id,"An event-only finish changed all-time standings");
            Check(scores.Clear(night) && scores.Submit(SplatEntry.Create("MAX",300,55),other,2,null,null),
                "Independent event reset failed");
            scores=new SplatScores(root);
            Check(scores.Board(night).Count==0 && scores.Board(other).Count==2 &&
                  scores.Board(all).Count==2 && scores.Board(all)[1].id==first.id &&
                  scores.ReadImage(first.id)?[0]==1 && scores.ReadImage(first.id,true)?[0]==2,
                "Reset or eviction removed a shared splat");

            File.WriteAllText(Path.Combine(root,"scores.json"),"{");
            scores.Reload();
            Check(scores.Board(all).Count==2 && scores.Board(all)[1].id==tie.id &&
                  scores.Board(other).Count==1 && scores.ReadImage(first.id)?[0]==1,
                "Corrupt standings did not recover from the last backup");
        }

        public static void CheckSignature(GelluGame game)
        {
            var material=new Material(Shader.Find("Gellu/Field"));
            try
            {
                var signature=new SplatSignature();
                signature.Bind(material,SplatInitials.Settled("A--"),187,game);
                Check(material.GetVector("_Signing").w==3 &&
                    material.GetVectorArray("_SignGlyphs")[2].w>.19f &&
                    material.GetVector("_SplatDigits")==SplatSignature.ScoreDigits(187),
                    "Gallery card did not show the landed signature and score");
                var name=new SplatInitials(6,20);
                name.Sample(.4f,0);
                for(int i=0;i<40;i++)
                {
                    signature.Bind(material,name,183.6f,game);
                    var frames=material.GetVectorArray("_SignFrames");
                    Check(material.GetVector("_Signing").w==3 && Mathf.Abs(frames[1].x)<.01f &&
                          frames[1].z>frames[0].z && frames[1].z>frames[2].z,"Selected volume is off center");
                    name.Sample(.02f,1);
                    name.Sample(.11f,0);
                }
                for(int i=0;i<6;i++) name.Sample(.06f,0,false,true);
                signature.Bind(material,name,183.6f,game);
                var flying=material.GetVectorArray("_SignFrames");
                Check(flying[0].x<flying[5].x && Mathf.Abs(flying[5].x)<.01f,"Rapid throws did not depart separately");
                name.Sample(.8f,0);
                signature.Bind(material,name,183.6f,game);
                var landed=material.GetVectorArray("_SignFrames");
                for(int i=0;i<6;i++)
                    Check(landed[i].x<0 && landed[i].y>1 && (i==0 || landed[i-1].x<landed[i].x),
                        "Initials left the upper-left area or changed order");
                signature.Bind(material,null,183.6f,game);
                Check(material.GetVector("_Signing").w==0,"Signing overlay remained active after submission");
            }
            finally { UnityEngine.Object.DestroyImmediate(material); }
        }

        static void CheckInitials()
        {
            Check(SplatSignature.ScoreDigits(98.96f)==new Vector4(0,9,9,0) &&
                  SplatSignature.ScoreDigits(307.36f)==new Vector4(3,0,7,4) &&
                  SplatSignature.ScoreDigits(.02f)==new Vector4(-1,-1,0,1),
                  "Tube digits must match displayed precision, leading zeros and tiny finishes");
            var name=new SplatInitials(3,20);
            const float dt=.02f;
            name.Sample(dt,1,true);
            name.Sample(dt,1);
            Check(name.Text=="A--" && name.Index==0,"A held turn entered the first initial");
            name.Sample(dt,0);
            name.Sample(dt,-1);
            Check(name.Text=="?--","Initials failed to wrap left");
            name.Sample(dt,0);
            name.Sample(dt,1);
            Check(name.Text=="A--","Initials failed to wrap right");
            name.Sample(dt,0);
            name.Sample(dt,1);
            name.Sample(dt,0,false,true);
            name.Sample(dt,0,false,true);
            Check(name.Result=="BA-","One-frame taps failed to confirm initials");
            for(int i=0;i<50;i++) name.Sample(dt,0,true,i==0);
            name.Sample(dt,0);
            Check(name.Index==1 && name.Result=="B--","A hold must undo exactly one initial");
            name.Sample(dt,0,true,true);
            name.Suspend();
            name.Sample(dt,0);
            Check(name.Index==1,"Focus loss confirmed an initial");
            name.Sample(dt,0,true,true);
            name.Sample(dt,0);
            Check(name.Sample(dt,0,false,true) && name.Result=="BAA","Final tap did not submit");

            var idle=new SplatInitials(3,1);
            idle.Sample(dt,0);
            idle.Sample(dt,0,false,true);
            idle.Sample(dt,1);
            for(int i=0;i<55;i++) idle.Sample(dt,1);
            Check(idle.Sample(dt,0) && idle.Result=="A--","Abandoned tilt blocked timeout or signed an unconfirmed letter");
        }
    }
}
