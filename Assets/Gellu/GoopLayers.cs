using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gellu
{
    [Serializable]
    public sealed class GoopLayers
    {
        [Tooltip("Actual thickness of each coat for fit, cuts and rendering. Zero keeps the original body size.")]
        [Range(0,2)] public float thickness=1;
        [Tooltip("Seconds for a full layer to flow over Gellu. Small pickups spread faster.")]
        [Range(.35f,3)] public float growTime=1.45f;
        [Tooltip("How far the surface dips at the join and rounds above the new coat before settling. Zero keeps the thickness with a simple transition.")]
        [Range(0,2)] public float edgeRoll=1;
        [Tooltip("Slow motion of the paint boundary after a pickup has settled.")]
        [Range(0,2)] public float drift=1;
        [Tooltip("How far each coat slides and gathers on a turn, stop or change of pose.")]
        [Range(0,2)] public float inertia=1;
        [Tooltip("How far the layers pull apart and curl back at an exposed edge.")]
        [Range(0,2)] public float cutCurl=1;
        [Tooltip("Height of the incoming bead and strength of its pressure wave.")]
        [Range(0,2)] public float pickupResponse=1;
        [Tooltip("How far each extra coat spreads beyond the previous color on the final wall. 1 keeps the original spacing. Preview with Test Splat and +100 Goop.")]
        [Range(.25f,2)] public float finalSplatSpread=1;
        [ColorUsage(false)] public Color firstInk=new Color(.998f,.898f,.108f);
        [ColorUsage(false)] public Color secondInk=new Color(.14f,.94f,.839f);
        [ColorUsage(false)] public Color thirdInk=new Color(.41f,.59f,1);
        [ColorUsage(false)] public Color fourthInk=new Color(.987f,.248f,.742f);

        static class PrintId
        {
            public static readonly int Time=Shader.PropertyToID("_PrintTime"),
                Spread=Shader.PropertyToID("_PrintSpread");
        }

        // The body atlas freezes at impact. Keep the finish controls live
        // in both views even when the print clock is paused.
        public void BindPrint(Material field,float time)
        {
            field.SetFloat(PrintId.Time,time);
            field.SetFloat(PrintId.Spread,finalSplatSpread);
        }

        internal void Bind(Material field,float speed)
        {
            field.SetVector("_Coat",new Vector4(thickness,edgeRoll,drift,speed));
            field.SetVector("_LayerResponse",new Vector4(inertia,cutCurl,pickupResponse,0));
            field.SetColor("_Ink1",firstInk.linear);
            field.SetColor("_Ink2",secondInk.linear);
            field.SetColor("_Ink3",thirdInk.linear);
            field.SetColor("_Ink4",fourthInk.linear);
        }
    }

    public sealed partial class Goop
    {
        public GoopLayers Layers { get; set; } = new GoopLayers();
        public float Coating { get; private set; }
        internal float CoatSpeed { get; private set; }
        struct Deposit
        {
            public int tier;
            public Vector2 site;
            public float after;
        }
        readonly List<Deposit> contacts=new List<Deposit>();
        internal readonly PickupMotion pickups=new PickupMotion();
        readonly float[] arrival;
        readonly int[] order;
        int rankedTier, pickupCell, previewIndex;
        // Capture this separately at crossing. The next fit sample immediately
        // starts looking for the next pickup, even during absorption.
        internal int PickupCell => pickupCell;
        float rankedThrough;
        bool newContact;
        float coatFrom,coatTo,coatTime,wait;
        const float RepairLag=.56f;
        float layerClock,recoverUntil;
        internal bool ShowingSections => Lost>0 || recoverUntil>layerClock;
        internal float PeelTime => cutProgress;
        float baseDepth,extraDepth,front;

        // Offset a sample along its tapered capsule's radial direction. A
        // sample on the centerline stays there. A sample on the outer edge
        // moves by the full coat thickness, including round fingertips.
        static void BindRadius(ref Cell c,float length,Vector4 p)
        {
            float axis=Mathf.Clamp(c.along+Mathf.Abs(c.across)*p.w,0,length);
            c.radial=new Vector2(c.along-axis,c.across)/Mathf.Lerp(p.x,p.y,axis/length);
        }

        // Same bounded growth curve as coatHeight in Coating.hlsl.
        float Height(float count)
        {
            float x=count*Layers.thickness;
            return .104f*x/(5+x);
        }

        void PrepareThickness()
        {
            float tier=Mathf.Floor(Coating);
            baseDepth=Height(tier);
            extraDepth=Height(tier+1)-baseDepth;
            float f=Coating-tier;
            front=f+.028f*(Mathf.SmoothStep(0,1,(f-.94f)/.06f)+Mathf.SmoothStep(0,1,f/.06f)-1);
        }

        float MaterialThickness(Cell c)
        {
            if(Coating<=0) return 0;
            float coverage=Mathf.Clamp01((front-c.paint+.02f)*25);
            float h=baseDepth+extraDepth*coverage*coverage*(3-2*coverage);
            if(c.recoveredAt>layerClock)
                h*=Mathf.SmoothStep(1,0,(c.recoveredAt-layerClock)/RepairLag);
            return h;
        }

        void ResetCoating()
        {
            contacts.Clear();
            pickups.Reset();
            previewIndex=0;
            pickupCell=-1;
            layerClock=recoverUntil=wait=0;
            rankedTier=-1;
            coatTime=1;
            CoatSpeed=0;
            Coating=coatFrom=coatTo=VisiblePaint;
            OrderCoat();
        }

        public void SupplyRepair(float units)
        {
            reserve+=Mathf.Max(0,units)*cells.Length/100f;
            growthAmount=0;
        }

        public bool CollectAt(Vector2 local,float units)
        {
            float best=.075f*.075f;
            int index=-1;
            for(int i=0;i<cells.Length;i++)
            {
                if(!TrySurfacePoint(i,out var p,out _)) continue;
                float d=(local-p).sqrMagnitude;
                if(d<best) { best=d; index=i; }
            }
            if(index<0 || units<=0) return false;
            DepositAt(units,index);
            return true;
        }

        public void Collect(float units,bool atPickup=false)
        {
            if(atPickup) { DepositAt(units,pickupCell); return; }
            // Reproducible contact sites for the Studio toolbar. A missing
            // limb cannot receive a pickup. Find the closest surviving cell.
            float angle=previewIndex++*2.4f;
            var site=new Vector2(.36f*Mathf.Sin(angle)-.06f,.15f+.39f*Mathf.Cos(angle));
            int index=-1;
            float best=float.PositiveInfinity;
            for(int i=0;i<cells.Length;i++)
            {
                if(cells[i].gone) continue;
                float d=(cells[i].rest-site).sqrMagnitude;
                if(d<best) { best=d; index=i; }
            }
            DepositAt(units,index);
        }

        void DepositAt(float units,int index)
        {
            if(units<=0) return;
            float before=VisiblePaint;
            SupplyRepair(units);
            if(index<0) return;
            int tier=Mathf.FloorToInt(before);
            pickups.Add(index,units,VisiblePaint>0 ? tier+1 : 0);
            if(VisiblePaint<=before) return;
            // Share an advancing front between adjacent pickups. A distant
            // pickup feeds a second pool, keeping the already wet area fixed.
            for(int n=tier;n<VisiblePaint;n++)
            {
                float after=Mathf.Max(0,before-n);
                for(int j=contacts.Count-1;j>=0;j--)
                    if(contacts[j].tier==n && contacts[j].after>=after) contacts.RemoveAt(j);
                contacts.Add(new Deposit {tier=n,site=cells[index].rest,after=after});
                if(n!=rankedTier) continue;
                // Replaying a depleted layer replaces part of its history.
                // Otherwise only the newly fed, dry region needs sorting.
                if(after<=rankedThrough) rankedTier=-1;
                else newContact=true;
            }
            if(coatTime>=1) wait=.095f;
        }

        // Score settles immediately. The visible paint eases independently,
        // including a draw-down when spare paint is committed to a repair.
        public bool AdvanceCoating(float dt)
        {
            if(dt<=0) return false;
            bool refreshing=recoverUntil>layerClock;
            layerClock+=dt;
            pickups.Step(dt);
            float target=VisiblePaint;
            if(Lost>0 && target>Coating) target=Coating;
            if(Mathf.Abs(target-coatTo)>1e-6f)
            {
                coatFrom=Coating;
                coatTo=target;
                coatTime=0;
            }
            if(coatTime>=1) return refreshing;
            float delta=coatTo-coatFrom;
            if(wait>0 && delta>0)
            {
                float delay=Mathf.Min(wait,dt);
                dt-=delay;
                wait-=delay;
                if(dt<=0) return refreshing;
            }
            float duration=delta<0 ? .48f : Layers.growTime*(.32f+.68f*Mathf.Abs(delta));
            coatTime=Mathf.Clamp01(coatTime+dt/Mathf.Max(.01f,duration));
            Coating=coatTime==1 ? coatTo : Mathf.SmoothStep(coatFrom,coatTo,coatTime);
            CoatSpeed=delta*6*coatTime*(1-coatTime)/Mathf.Max(.01f,duration);
            OrderCoat();
            return true;
        }

        // Seed a connected pool on the actual contact patch. Studio pickups
        // and partially filled starting tiers have repeatable starting points.
        // Warp a distance field in the permanent material frame, so a bend
        // carries the advancing edge with it instead of repainting the limb.
        void OrderCoat()
        {
            int tier=Mathf.FloorToInt(Coating);
            // At an exact tier no partial front remains. A later pickup
            // can start on a different limb, even at the same score.
            if(Coating==tier) { rankedTier=-1; return; }
            if(tier==rankedTier && !newContact) return;
            newContact=false;
            float phase=tier*2.39f;
            Vector2 Fold(Vector2 p)
            {
                float a=4.7f*p.x+2.2f*p.y+phase;
                float b=5.1f*p.y-1.6f*p.x-phase;
                return new Vector2(p.x+.121f*Mathf.Sin(b+.62f*Mathf.Sin(a))+.042f*Mathf.Cos(2*a-b),
                    p.y+.119f*Mathf.Sin(a-.75f*Mathf.Cos(b))+.053f*Mathf.Sin(2*b+a));
            }
            if(tier!=rankedTier)
            {
                rankedTier=tier;
                rankedThrough=0;
                var start=new Vector2(-.10f*Mathf.Cos(phase),.12f+.31f*Mathf.Cos(phase));
                foreach(var deposit in contacts)
                    if(deposit.tier==tier && deposit.after==0) start=deposit.site;
                Seed(start);
            }
            foreach(var deposit in contacts)
            {
                if(deposit.tier!=tier || deposit.after<=rankedThrough) continue;
                rankedThrough=deposit.after;
                int dry=Mathf.Min(order.Length,Mathf.CeilToInt((deposit.after+.012f)*order.Length));
                Vector2 origin=Fold(deposit.site);
                for(int i=dry;i<order.Length;i++)
                {
                    var p=cells[order[i]].rest;
                    float cost=.6f*(p-deposit.site).sqrMagnitude+.38f*(Fold(p)-origin).sqrMagnitude;
                    arrival[i]=Mathf.Min((i-dry)/(float)order.Length,cost);
                }
                RankPaint(dry);
            }

            void Seed(Vector2 start)
            {
                var seed=Fold(start);
                Vector2 bias=new Vector2(.24f*Mathf.Cos(phase+.4f),.16f*Mathf.Sin(phase+.8f));
                for(int i=0;i<cells.Length;i++)
                {
                    var p=cells[i].rest;
                    var v=Fold(p)-seed;
                    var delta=p-start;
                    float r=.75f*Mathf.Sqrt(v.x*v.x+.79f*v.y*v.y)+.25f*delta.magnitude;

                    // Quicker rivulets run down the body and curl out along each
                    // limb. Vary resistance across the limb as well as along it
                    // so the front doesn't arrive like four straight cuffs.
                    float side=Mathf.Clamp(p.x*6,-1,1);
                    float arm=Mathf.Clamp01((Mathf.Abs(p.x)-.25f)*4)*Mathf.Clamp01((p.y-.29f)*4);
                    float lane=p.x+side*.53f*Mathf.Min(0,p.y+.39f);
                    lane=Mathf.Lerp(lane,.65f*p.x-side*.78f*(p.y-.38f),arm);
                    float channel=Mathf.Sin(19*lane+.97f*Mathf.Sin(5*p.y+phase)+phase+.36f*p.y);
                    float eddy=Mathf.Sin(10*p.x-7*p.y+phase+.66f*Mathf.Cos(8*p.y+phase));
                    float variation=.211f*channel+.093f*eddy;
                    float drift=Mathf.Clamp(Vector2.Dot(bias,delta),-.34f*r,.34f*r);
                    arrival[i]=r+Mathf.Min(1,r*1.85f)*variation+drift;
                    order[i]=i;
                }
                // Quantiles give the same material budget to a 17-point pickup
                // whether the front is on a broad shoulder or a narrow wrist.
                RankPaint(0);
            }
        }

        void RankPaint(int from)
        {
            Array.Sort(arrival,order,from,order.Length-from);
            for(int i=from;i<order.Length;i++) cells[order[i]].paint=(i+.5f)/order.Length;
        }
    }
}
