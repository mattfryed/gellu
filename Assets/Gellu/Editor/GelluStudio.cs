using UnityEngine;

namespace Gellu
{
    internal enum PreviewMotion { Still, Drag, Auto }
    internal enum PreviewView { Body, Orthographic, Perspective }

    internal sealed class GelluStudio : System.IDisposable
    {
        readonly Silhouette rig;
        readonly Goop paint=new Goop();
        readonly LiquidMotion motion=new LiquidMotion();
        readonly BodyMotion bodyMotion=new BodyMotion();
        readonly FlightPath path=new FlightPath();
        readonly Silhouette opening=new Silhouette();
        readonly Material material;
        readonly LiquidCanvas canvas;
        RenderTexture image;
        int revision=-1, startingGoop=-1;
        Pose pose;
        float change, lastPaint, cutScore;
        bool dirty=true, regrowing;
        Vector4 mark, view, player=new Vector4(0,0,1,0);
        PreviewMotion travel;
        PreviewView mode;
        Target[] course;
        int courseSeed, gateIndex, firstBend, startIndex;
        float gateTime, fitTimer, lightTime;
        bool clean, testImpact, wallPaint;
        PickupCrossing pickup;
        Vector2 drag;
        float travelTime;
        float printTime;
        bool capturePrint;
        internal bool Printing { get; private set; }
        internal Vector2 Position { get; private set; }
        internal float Score => paint.Score;
        internal bool CanPlacePickup { get; private set; }
        internal float Progress => course==null ? 0 : gateTime/course[gateIndex].seconds;

        internal bool CutActive => paint.Lost>0 || paint.Fragments.Active;

        internal GelluStudio(Pose pose)
        {
            this.pose=pose;
            rig=new Silhouette(pose);
            material=new Material(Shader.Find("Hidden/Gellu/Studio")) {hideFlags=HideFlags.HideAndDontSave};
            canvas=new LiquidCanvas(material);
            motion.Reset();
        }

        internal void Switch(Pose next,float duration)
        {
            pose=next;
            change=duration;
            if(duration>0) motion.ChangePose(next);
            else { rig.Set(pose); motion.Reset(); dirty=true; }
        }

        internal void SetView(PreviewView next)
        {
            // Changing lenses keeps the exact same flight, motion and paint.
            // Returning to the smaller body frame recenters the figure.
            if(next==PreviewView.Body && mode!=next)
            {
                ClearCrossing();
                fitTimer=0;
                Position=drag=default;
                travelTime=0;
                bodyMotion.Reset();
                motion.Reset();
                path.Reset();
                dirty=true;
            }
            mode=next;
        }

        internal void SetMotion(PreviewMotion next)
        {
            if(next==travel) return;
            travel=next;
            // Pick up the current pose, position and momentum without snapping to center.
            if(next==PreviewMotion.Drag) return;
            travelTime=0;
            Position=drag=default;
            bodyMotion.Reset();
            motion.Reset();
            path.Reset();
            dirty=true;
        }

        internal void Drag(Vector2 delta)
        {
            if(!Printing && travel==PreviewMotion.Drag) drag+=delta;
        }

        // Repeatable starts, stops and a quick change of direction. The
        // pauses leave time to see follow-through at normal or quarter speed.
        static Vector2 AutoPosition(float t)
        {
            var right=Vector2.right;
            var left=Vector2.left;
            var high=new Vector2(.25f,1);
            var low=new Vector2(.25f,-1);
            if(t<.9f) return Vector2.Lerp(Vector2.zero,right,t/.38f);
            if(t<2.15f) return Vector2.Lerp(right,left,(t-.9f)/.76f);
            if(t<2.66f) return Vector2.Lerp(left,high,(t-2.15f)/.51f);
            if(t<3.48f) return Vector2.Lerp(high,low,(t-2.66f)/.34f);
            return Vector2.Lerp(low,Vector2.zero,(t-3.48f)/.22f);
        }

        Vector2 Move(float dt,float size,float aspect,float span)
        {
            if(travel==PreviewMotion.Still || (dt<=0 && drag==Vector2.zero)) return default;
            var from=Position;
            float width=size*aspect;
            var room=new Vector2(Mathf.Min(2.7f,Mathf.Max(width-span,width*.29f)),Mathf.Min(1.15f,size*.36f));
            if(travel==PreviewMotion.Auto)
            {
                travelTime=(travelTime+dt)%4.2f;
                Position=Vector2.Scale(room,AutoPosition(travelTime));
            }
            else
            {
                if(mode!=PreviewView.Body) room=new Vector2(5.36f,2.22f);
                Position=Vector2.Min(room,Vector2.Max(-room,Position+drag*(2*size)));
                drag=default;
            }
            return Position-from;
        }

        internal void ResetGoop()
        {
            paint.Reset(startingGoop);
            motion.Reset();
            ClearCrossing();
            fitTimer=0;
            regrowing=false;
            dirty=true;
            if(Printing) TestSplat();
        }

        internal void Collect(float amount)
        {
            paint.Collect(amount);
            regrowing=paint.Lost>0;
            if(!Printing) return;
            // While the course is frozen a toolbar pickup would otherwise
            // show up in the print without ever being visible on the body.
            if(!regrowing)
            {
                float layers=Mathf.Abs(paint.VisiblePaint-paint.Coating);
                dirty|=paint.AdvanceCoating(.1f+paint.Layers.growTime*(1+layers));
            }
            TestSplat();
        }

        internal void TestSplat()
        {
            Printing=capturePrint=true;
            printTime=0;
            CanPlacePickup=false;
        }

        internal void SignSample(GelluGame game,SplatSignature signature,string initials)
        {
            // The gallery's private studio skips the flight. Bind the last
            // gate so the score tubes have the same width and gas as in play.
            EnsureCourse(game.seed);
            gateIndex=course.Length-1;
            FlightPath.BindGate(material,opening,course[gateIndex],1,game.bendStrength);
            signature.Bind(material,SplatInitials.Settled(initials),Score,game);
        }

        internal void EndSplat()
        {
            Printing=capturePrint=false;
            material.SetVector("_Signing",Vector4.zero);
        }

        // Match the last rendered frame's UV and localPoint transforms. A
        // tilted volume needs a depth hit, so use the toolbar in that view.
        internal bool CollectAt(Vector2 uv,float amount)
        {
            if(!CanPlacePickup) return false;
            float x=(2*uv.x-1)*view.x-player.x;
            float y=(2*uv.y-1)*view.y-player.y;
            var local=new Vector2(x*player.z+y*player.w,y*player.z-x*player.w);
            if(!paint.CollectAt(local,amount)) return false;
            regrowing=paint.Lost>0;
            return true;
        }

        internal void Cut()
        {
            wallPaint=false;
            // Replay with the layers added before the original test cut.
            if(CutActive) paint.Reset(cutScore);
            cutScore=paint.Score;
            lastPaint=paint.Coating;
            var gate=new Target(Gate.Solid,pose,-.34f,0,0,.17f,1);
            if(paint.Evaluate(rig,default,0,gate,true,canvas.cells)==0) return;
            canvas.RecordCut();
            motion.Impact(paint.CutPoint,cutScore-paint.Score);
            mark=player;
            dirty=true;
            regrowing=false;
        }

        internal void Regrow()
        {
            if(paint.Lost==0) return;
            // A partial pickup can run out before the repair finishes. Top
            // it up only if needed, otherwise spend the existing reserve.
            float missing=startingGoop-paint.Score;
            if(missing>0) paint.SupplyRepair(missing+.001f);
            regrowing=true;
        }

        void EnsureCourse(int seed)
        {
            // Start at a bend for immediate comparison. A zero seed uses a
            // repeatable demo route without touching the actual game's seed.
            if(course!=null && courseSeed==seed) return;
            courseSeed=seed;
            course=Course.Create(courseSeed==0 ? 1 : courseSeed);
            firstBend=Mathf.Max(0,System.Array.FindIndex(course,g=>g.bend!=Vector2.zero));
            gateIndex=startIndex=firstBend;
            gateTime=fitTimer=lightTime=0;
            ClearCrossing();
            path.Reset();
        }

        void ClearCrossing()
        {
            clean=testImpact=wallPaint=false;
            pickup=default;
        }

        // Start just before contact. The normal crossing test still decides
        // success, so dragging away during the approach also previews a miss.
        internal Target TestPass(GelluGame game,Gate kind,bool offset=false)
        {
            EnsureCourse(game.seed);
            gateIndex=startIndex=System.Array.FindIndex(course,g=>g.kind==kind);
            var gate=course[gateIndex];
            gateTime=Mathf.Max(0,gate.seconds-.45f);
            fitTimer=0;
            ClearCrossing();
            testImpact=offset && kind==Gate.Solid;
            if(testImpact && CutActive) paint.Reset(cutScore);
            path.Reset();
            bodyMotion.Reset();
            SetMotion(PreviewMotion.Drag);
            drag=default;
            Position=gate.center+(offset ? Vector2.right*(testImpact ? .68f : 2.65f) : Vector2.zero);
            Switch(gate.pose,0);
            return gate;
        }

        void BindCourse(GelluGame game,float dt,float size,float angle,Vector2 movement,bool refresh)
        {
            EnsureCourse(game.seed);
            gateTime+=dt;
            lightTime+=dt;
            while(gateTime>=course[gateIndex].seconds)
            {
                // Only the explicit Wall Hit test cuts the preview skin.
                // Normal flight previews feedback without changing the score.
                var passed=course[gateIndex];
                bool impact=testImpact && passed.kind==Gate.Solid;
                float before=paint.Score;
                int cut=paint.Evaluate(rig,Position,angle,passed,impact,impact ? canvas.cells : null);
                wallPaint=impact && cut>0;
                testImpact=false;
                if(wallPaint)
                {
                    cutScore=before;
                    mark=player;
                    lastPaint=paint.Coating;
                    canvas.RecordCut();
                    paint.Fragments.BindWallSplat(material);
                    motion.Impact(paint.CutPoint,before-paint.Score);
                    regrowing=false;
                    canvas.Draw(paint,rig,game.internalFlow,0,true);
                }
                pickup.Capture(paint,passed,cut,true);
                clean=CleanPass.Qualifies(passed.kind,paint.Aligned);
                gateTime-=passed.seconds;
                if(++gateIndex==course.Length)
                {
                    gateIndex=startIndex=firstBend;
                    ClearCrossing();
                }
                fitTimer=0;
            }
            var gate=course[gateIndex];
            fitTimer-=dt;
            if(fitTimer<=0 || (dt==0 && (refresh || movement!=Vector2.zero)))
            {
                // Sample fit only. Passing a gate never cuts or awards goop.
                paint.Evaluate(rig,Position,angle,gate);
                fitTimer=.065f;
            }
            path.Step(dt,Position,movement,gate.bend*game.bendStrength);
            FlightPath.BindGate(material,opening,gate,Progress,game.bendStrength);
            canvas.BindGuide(opening,gate,Progress,paint.Aligned);
            pickup.Bind(material,paint,gateTime,player);
            path.Bind(material,game.flightCamera,size,course,gateIndex,Progress,game.bendStrength,startIndex,
                  orthographic:mode==PreviewView.Orthographic);
        }

        internal RenderTexture Draw(GelluGame game,float dt,Vector3 angles,float zoom,int width,int height)
        {
            if(revision!=game.EditRevision)
            {
                revision=game.EditRevision;
                rig.Shape=game.bodyShape;
                opening.Shape=game.bodyShape;
                path.SetShape(material,game.bodyShape);
                paint.Layers=game.goopLayers;
                paint.Reshape(game.bodyShape);
                motion.Interior=game.internalFlow;
                dirty=true;
            }
            if(startingGoop!=game.startingGoop)
            {
                startingGoop=game.startingGoop;
                ResetGoop();
            }
            // Freeze the live pose, cut and course. Only the print clock runs
            // until Back, including during a replay with extra paint.
            if(Printing)
            {
                printTime+=dt;
                dt=0;
            }
            float aspect=width/(float)height;
            bool flying=mode!=PreviewView.Body;
            float size=flying || Printing ? FlightCamera.HalfHeight(aspect) : game.bodyShape.PreviewSize(aspect)/zoom;
            if(flying || Printing) angles.x=angles.y=0;
            else if(travel!=PreviewMotion.Still) size*=1.42f;
            var movement=Printing ? Vector2.zero : Move(dt,size,aspect,game.bodyShape.PreviewSize(1)*.87f);
            var axis=Silhouette.Rotate(Vector2.right,angles.z);
            bool turning=player.z!=axis.x || player.w!=axis.y;
            player=new Vector4(Position.x,Position.y,axis.x,axis.y);
            if(bodyMotion.Step(dt,movement,game.input.speed,game.movementResponse) ||
               dirty || turning || (change>0 && dt>0))
            {
                rig.Set(pose,change>0 ? Mathf.Min(1,dt/change) : 0,
                    bodyMotion.Sample(angles.z,game.flexAmount,game.movementResponse));
                change=Mathf.Max(0,change-dt);
                dirty=true;
            }
            if(regrowing && paint.Grow(dt,game.internalFlow.regrowTime)>0) dirty=true;
            if(paint.Lost==0) regrowing=false;
            canvas.Draw(paint,rig,game.internalFlow,dt,dirty);
            if(!Printing) motion.Step(dt,rig,paint,Position,angles.z,movement,0,game.bounce,game.shedding,true);
            motion.Bind(material,game.baseInk,game.surfaceFlow,game.bounce,!Printing);
            if(mode!=PreviewView.Perspective) material.SetVector("_Flight",Vector4.zero);
            if(Printing)
            {
                if(capturePrint || dirty)
                {
                    canvas.CapturePrint(paint,player,game.seed==0 ? 1 : game.seed,motion.Flow);
                    capturePrint=false;
                }
                bool perspective=flying ? mode==PreviewView.Perspective : game.flightCamera.perspective;
                float lens=perspective ? 1/game.flightCamera.Distance(size) : 0;
                material.SetVector("_Flight",new Vector4(lens,game.flightCamera.dropletDepth,0,0));
                game.goopLayers.BindPrint(material,printTime);
            }
            else if(flying) BindCourse(game,dt,size,angles.z,movement,dirty);
            else
            {
                material.SetVectorArray("_Bones",rig.bones);
                material.SetVectorArray("_Profiles",rig.profiles);
            }
            // BindCourse can advance the index on this frame.
            var pass=flying && !Printing
                ? CleanPass.Sample(course[gateIndex],gateTime,paint.Aligned,clean,game.flightCamera) : default;
            game.obstacleMaterials.Bind(material,gateIndex,game.seed==0 ? 1 : game.seed,course,pass);
            if(flying || Printing)
                game.tunnelLighting.Bind(material,course,gateIndex,Printing ? Gate.Finish : course[gateIndex].kind,
                    game.seed==0 ? 1 : game.seed,lightTime,Progress,startIndex);
            dirty=false;
            material.SetFloat("_Preview",0);
            material.SetVector("_Player",player);
            material.SetVector("_Mark",mark);
            material.SetVector("_FX",new Vector4(paint.Fragments.Active?1:0,lastPaint,paint.Score,flying ? paint.Fit : 1));
            material.SetVector("_Stage",new Vector4(flying && !Printing ? Progress : 1,paint.Coating,
                flying && wallPaint && !Printing ? 1 : 0,Printing ? 1 : 0));
            var rotation=Matrix4x4.Rotate(Quaternion.Euler(angles));
            // Ease into the volumetric lighting over the first few degrees of tilt.
            float tilt=Mathf.SmoothStep(0,1,(1-rotation.m22)*60);
            material.SetMatrix("_StudioRotation",rotation);
            view=new Vector4(size*aspect,size,tilt,flying || Printing ? 1 : 0);
            material.SetVector("_View",view);
            FinishLighting.Bind(material,game.finishLight,game.finishLightRadius,game.finishLightFill);
            if(Printing) canvas.DrawPrintHeight(printTime,game.goopLayers.finalSplatSpread,game.EditRevision);
            if(!image || image.width!=width || image.height!=height)
            {
                if(image) Object.DestroyImmediate(image);
                image=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                    {hideFlags=HideFlags.HideAndDontSave};
            }
            var previous=RenderTexture.active;
            try { Graphics.Blit(null,image,material,0); }
            finally { RenderTexture.active=previous; }
            CanPlacePickup=!Printing && Mathf.Abs(angles.x)<.01f && Mathf.Abs(angles.y)<.01f;
            return image;
        }

        public void Dispose()
        {
            canvas.Dispose();
            if(material) Object.DestroyImmediate(material);
            if(image) Object.DestroyImmediate(image);
        }
    }
}
