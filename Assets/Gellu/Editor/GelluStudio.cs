using UnityEngine;

namespace Gellu
{
    internal enum PreviewMotion { Still, Drag, Auto }

    internal sealed class GelluStudio : System.IDisposable
    {
        readonly Silhouette rig;
        readonly Goop paint=new Goop();
        readonly LiquidMotion motion=new LiquidMotion();
        readonly BodyMotion bodyMotion=new BodyMotion();
        readonly Material material;
        readonly LiquidCanvas canvas;
        RenderTexture image;
        int revision=-1, startingGoop=-1;
        Pose pose;
        float change, lastPaint, cutScore;
        bool dirty=true, regrowing;
        Vector4 mark, player=new Vector4(0,0,1,0);
        PreviewMotion travel;
        Vector2 drag;
        float travelTime;
        internal Vector2 Position { get; private set; }
        internal float Score => paint.Score;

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

        internal void SetMotion(PreviewMotion next)
        {
            if(next==travel) return;
            travel=next;
            travelTime=0;
            Position=drag=default;
            bodyMotion.Reset();
            motion.Reset();
            dirty=true;
        }

        internal void Drag(Vector2 delta)
        {
            if(travel==PreviewMotion.Drag) drag+=delta;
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
            if(travel==PreviewMotion.Still || dt<=0) return default;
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
                Position=Vector2.Min(room,Vector2.Max(-room,Position+drag*(2*size)));
                drag=default;
            }
            return Position-from;
        }

        internal void ResetGoop()
        {
            paint.Reset(startingGoop);
            motion.Reset();
            regrowing=false;
            dirty=true;
        }

        internal void Collect(float amount)
        {
            paint.Collect(amount);
            regrowing=paint.Lost>0;
        }

        internal void Cut()
        {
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
            if(missing>0) paint.Collect(missing+.001f);
            regrowing=true;
        }

        internal RenderTexture Draw(GelluGame game,float dt,Vector3 angles,float zoom,int width,int height)
        {
            if(revision!=game.EditRevision)
            {
                revision=game.EditRevision;
                rig.Shape=game.bodyShape;
                paint.Reshape(game.bodyShape);
                motion.Interior=game.internalFlow;
                dirty=true;
            }
            if(startingGoop!=game.startingGoop)
            {
                startingGoop=game.startingGoop;
                ResetGoop();
            }
            float aspect=width/(float)height;
            float size=game.bodyShape.PreviewSize(aspect)/zoom;
            if(travel!=PreviewMotion.Still) size*=1.42f;
            var movement=Move(dt,size,aspect,game.bodyShape.PreviewSize(1)*.87f);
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
            dirty=false;
            motion.Step(dt,rig,paint,Position,angles.z,movement,0,game.bounce,game.shedding,true);
            motion.Bind(material,game.baseInk,game.surfaceFlow,game.bounce,true);
            material.SetVectorArray("_Bones",rig.bones);
            material.SetVectorArray("_Profiles",rig.profiles);
            material.SetVector("_Player",player);
            material.SetVector("_Mark",mark);
            material.SetVector("_FX",new Vector4(paint.Fragments.Active?1:0,lastPaint,paint.Score,1));
            material.SetVector("_Stage",new Vector4(1,paint.Coating,0,0));
            var rotation=Matrix4x4.Rotate(Quaternion.Euler(angles));
            // Ease into the volumetric lighting over the first few degrees of tilt.
            float tilt=Mathf.SmoothStep(0,1,(1-rotation.m22)*60);
            material.SetMatrix("_StudioRotation",rotation);
            material.SetVector("_View",new Vector4(size*aspect,size,tilt,0));
            if(!image || image.width!=width || image.height!=height)
            {
                if(image) Object.DestroyImmediate(image);
                image=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                    {hideFlags=HideFlags.HideAndDontSave};
            }
            var previous=RenderTexture.active;
            try { Graphics.Blit(null,image,material,0); }
            finally { RenderTexture.active=previous; }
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
