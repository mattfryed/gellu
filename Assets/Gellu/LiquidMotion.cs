using UnityEngine;

namespace Gellu
{
    // Render-only secondary motion. The rig and the material cells never read it back.
    public sealed class LiquidMotion
    {
        const int TipCount=4, DropCount=6;
        struct Bead
        {
            public Vector2 anchor, center, velocity, stretch, tension, bend;
            public float fullness;
        }
        struct Drop
        {
            public int cell, tip, donor;
            public Vector2 direction, origin, drift;
            public float age, life, radius, stretchTime, depth, scatter, speed;
        }
        readonly Bead[] beads=new Bead[TipCount];
        readonly Drop[] drops=new Drop[DropCount];
        readonly Circulation circulation=new Circulation();
        readonly LayerMotion layers=new LayerMotion();
        public InnerFlow Interior { get => circulation.Settings; set => circulation.Settings=value; }
        readonly Vector4[] lobes=new Vector4[TipCount], anchors=new Vector4[TipCount], spray=new Vector4[DropCount];
        // Bounded separately so a burst never overwrites an attached bud.
        readonly Vector4[] stems=new Vector4[2];
        readonly Vector4[] dents=new Vector4[DropCount], dropRest=new Vector4[DropCount], dropFlow=new Vector4[DropCount];
        readonly Vector4[] dropFlight=new Vector4[DropCount];
        int dentCount, freshDrops;
        readonly System.Random random;
        int lastRegion;
        float clock, untilDrop, speed;
        Vector2 flow;
        public Vector2 Flow => flow;
        public float Rebound { get; private set; }

        // Visual randomness never consumes a course or gameplay random value.
        public LiquidMotion() : this(System.Environment.TickCount) {}
        public LiquidMotion(int seed) => random=new System.Random(seed);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

        public void Reset()
        {
            circulation.Reset();
            layers.Reset();
            System.Array.Clear(beads,0,beads.Length);
            System.Array.Clear(drops,0,drops.Length);
            System.Array.Clear(lobes,0,lobes.Length);
            System.Array.Clear(anchors,0,anchors.Length);
            System.Array.Clear(spray,0,spray.Length);
            System.Array.Clear(stems,0,stems.Length);
            System.Array.Clear(dents,0,dents.Length);
            System.Array.Clear(dropRest,0,dropRest.Length);
            System.Array.Clear(dropFlow,0,dropFlow.Length);
            System.Array.Clear(dropFlight,0,dropFlight.Length);
            dentCount=freshDrops=0;
            clock=speed=Rebound=0;
            flow=default;
            lastRegion=-1;
            untilDrop=Range(.35f,.78f);
        }

        // Start a cast of otherwise identical bodies at different points in
        // their idle currents, without simulating seconds of shed droplets.
        internal void OffsetIdle(float seconds)
        {
            clock=seconds;
            circulation.OffsetIdle(seconds);
        }

        public void ChangePose(Pose next=Pose.Spread)
        {
            speed=5;
            circulation.Stir(next==Pose.Straight ? Vector2.up*3.5f : Vector2.down*2.8f);
        }

        public void Impact(Vector2 cut,float amount)
        {
            // Leave most of the recoil at the cut. Only a small impulse
            // reaches the center of mass, even after a large loss.
            speed=.55f+Mathf.Min(1.05f,amount*.035f);
            circulation.Stir(-cut.normalized*(speed*.48f));
        }

        public void Step(float dt,Silhouette rig,Goop skin,Vector2 position,float angle,
                         Vector2 movement,float spin,float bounce,float shedding,bool falling)
        {
            clock+=dt;
            Vector2 current=Silhouette.Rotate(movement,-angle)/Mathf.Max(dt,.0001f);
            flow=Vector2.Lerp(flow,Vector2.ClampMagnitude(current*.125f,1),1-Mathf.Exp(-dt*12));
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*150));
            circulation.Step(dt,steps,flow,spin,rig.Shape.torso);
            layers.Step(dt,movement,angle,spin,rig);
            float h=dt/steps;
            for(int s=0;s<steps;s++)
            {
                speed-=(Rebound*760+speed*19)*h;
                Rebound+=speed*h;
            }

            for(int i=0;i<TipCount;i++)
            {
                int tip=Silhouette.TipIndex(i);
                var bone=rig.bones[tip];
                var anchor=new Vector2(bone.z,bone.w);
                var axis=(anchor-new Vector2(bone.x,bone.y)).normalized;
                ref var b=ref beads[i];
                // The limb already trailed the player's acceleration. Carry
                // most of that bend into the bead, leaving its spring free
                // to react to pose changes, cuts and the remaining motion.
                var carried=.84f*(rig.tipBends[i]-b.bend);
                b.bend=rig.tipBends[i];
                b.center+=carried;
                b.anchor+=carried;
                float fullness=Mathf.InverseLerp(.42f,.82f,skin.Skin(anchor));
                if(b.fullness==0 || fullness==0)
                {
                    b.center=b.anchor=anchor;
                    b.velocity=b.stretch=default;
                }
                // A small amount of the mass stays in the old pose until the
                // neck pinches off, then overshoots and merges into the new tip.
                Vector2 wind=b.tension-.085f*flow+.021f*axis*Mathf.Sin(clock*4.2f+i*2)
                    +new Vector2(anchor.y,-anchor.x)*Mathf.Clamp(spin*.00024f,-.09f,.09f);
                float stiffness=655+i*62;
                for(int s=1;s<=steps;s++)
                {
                    var target=Vector2.Lerp(b.anchor,anchor,(float)s/steps)+wind;
                    b.velocity+=((target-b.center)*stiffness-b.velocity*24)*h;
                    b.center+=b.velocity*h;
                }
                b.anchor=anchor;
                b.fullness=fullness;
                // Let the neck draw out over several frames even on a fast switch.
                var lag=Vector2.ClampMagnitude((b.center-anchor)*bounce,.53f);
                b.stretch=Vector2.Lerp(b.stretch,lag,1-Mathf.Exp(-dt*28));
                var delta=b.stretch;
                var p=anchor+delta;
                float pull=Mathf.Clamp01(delta.magnitude/.51f);
                float radius=fullness*(rig.profiles[tip].y+.019f*Mathf.Sin(pull*Mathf.PI*.81f));
                lobes[i]=new Vector4(p.x,p.y,radius,pull);
                anchors[i]=new Vector4(anchor.x,anchor.y,1/Mathf.Max(.0001f,delta.sqrMagnitude),fullness);
            }

            if(dt>0 && falling && shedding>0 && (untilDrop-=dt*shedding)<=0)
                StartDrop(rig,skin);
            StepDrops(dt,rig,skin,position,angle);
        }

        static Vector2 Tangent(Silhouette rig,int bone)
        {
            var b=rig.bones[bone];
            return new Vector2(b.z-b.x,b.w-b.y).normalized;
        }

        // Depth of the front skin at a material sample in the rotated preview.
        static float SurfaceDepth(Silhouette rig,Vector2 p)
        {
            float depthSq=0;
            for(int j=0;j<Silhouette.Count;j++)
            {
                var b=rig.bones[j];
                var profile=rig.profiles[j];
                var delta=p-new Vector2(b.x,b.y);
                var axis=new Vector2(b.z-b.x,b.w-b.y);
                float t=Mathf.Clamp01(Vector2.Dot(delta,axis)*profile.z);
                float radius=Mathf.Lerp(profile.x,profile.y,t);
                depthSq=Mathf.Max(depthSq,radius*radius-(delta-axis*t).sqrMagnitude);
            }
            return Mathf.Sqrt(depthSq);
        }

        void StartDrop(Silhouette rig,Goop skin)
        {
            int free=-1, attached=0;
            for(int i=0;i<DropCount;i++)
            {
                if(drops[i].life==0) { if(free<0) free=i; }
                else if(drops[i].cell>=0) attached++;
            }
            // Wait for space instead of truncating an earlier release.
            if(free<0 || attached>=stems.Length) { untilDrop=0; return; }
            float overshoot=untilDrop;
            untilDrop=.16f;
            if(skin.Lost==skin.SampleCount) return;
            bool front=Range(0,1)<.31f;
            for(int k=0;k<48;k++)
            {
                int cell=random.Next(skin.SampleCount);
                if(!skin.TrySurfacePoint(cell,out var p,out int bone)) continue;
                int region=bone<4 ? bone/2 : 2+(bone-4)/5;
                if(k<24 && region==lastRegion) continue;
                if(attached>0 && (p-(Vector2)stems[0]).sqrMagnitude<.09f) continue;

                float cover=skin.Skin(p);
                Vector2 outward;
                float depth=0;
                if(front)
                {
                    if(cover<.84f) continue;
                    depth=SurfaceDepth(rig,p);
                    if(depth<.055f) continue;
                    outward=Silhouette.Rotate(p.sqrMagnitude<.01f?Vector2.up:p.normalized,Range(-72,72));
                }
                else
                {
                    // The density gradient finds the exposed side, including
                    // the inside of a bent knee and the lip of a fresh cut.
                    if(cover<.30f || cover>.80f) continue;
                    var x=Vector2.right*.062f;
                    var y=Vector2.up*.062f;
                    var normal=new Vector2(skin.Skin(p-x)-skin.Skin(p+x),skin.Skin(p-y)-skin.Skin(p+y));
                    if(normal.sqrMagnitude<.15f) continue;
                    outward=normal.normalized;
                    if(skin.Skin(p+outward*.15f)>.16f || skin.Skin(p+outward*.27f)>.28f) continue;
                }
                var tangent=Tangent(rig,bone);
                int limb=region-2;
                int tip=limb>=0 && bone==Silhouette.TipIndex(limb) ? limb : -1;
                drops[free]=new Drop {
                    cell=cell, tip=tip, donor=cell, depth=depth,
                    direction=new Vector2(Vector2.Dot(tangent,outward),tangent.x*outward.y-tangent.y*outward.x),
                    radius=Range(.038f,.077f), stretchTime=Range(.30f,.51f), life=Range(.68f,1.05f),
                    scatter=Range(-21,21), speed=Range(.51f,1.03f)
                };
                lastRegion=region;
                // Short pairs alternate with longer quiet stretches. Keep the
                // average interval near one second before the rate multiplier.
                float roll=Range(0,1);
                float gap=roll<.22f ? Range(.19f,.43f) : roll>.76f ? Range(1.42f,2.28f) : Range(.53f,1.26f);
                untilDrop=Mathf.Max(0,Mathf.Lerp(1,gap,Interior.sheddingVariation)+overshoot);
                return;
            }
        }

        // The broad depression supplies the visible bead. For a radial kernel
        // (1-s)^3 (1-2s), s = distance squared / width squared, the displaced
        // volume is .15 * pi * width squared * height. Match the growing sphere
        // before scaling by the visual control. No gameplay paint is consumed.
        void DrawFrom(Vector2 root,float radius,float amount,float time)
        {
            if(Interior.surfaceTension<=0) return;
            float width=.038f+3.88f*radius;
            float height=-(4f/.45f)*radius*radius*radius/(width*width);
            if(time>0)
            {
                // Matching displacement and velocity at release keeps the
                // pinch continuous. The restoring wave spreads as it damps.
                float phase=time*26;
                amount*=Mathf.Exp(-8*time)*(Mathf.Cos(phase)+(8f/26)*Mathf.Sin(phase));
                amount*=1-Mathf.SmoothStep(0,1,(time-.32f)/.20f);
                width*=1+time*1.9f;
            }
            dents[dentCount++]=new Vector4(root.x,root.y,1/(width*width),height*amount*Interior.surfaceTension);
        }

        void StepDrops(float dt,Silhouette rig,Goop skin,Vector2 position,float angle)
        {
            int count=0;
            dentCount=0;
            stems[0]=stems[1]=default;
            for(int j=0;j<TipCount;j++) beads[j].tension=default;
            for(int i=0;i<DropCount;i++)
            {
                ref var drop=ref drops[i];
                if(drop.life==0) continue;
                drop.age+=dt;
                if(drop.cell>=0)
                {
                    // A cut owns the removed paint. Do not shed it a second time.
                    if(!skin.TrySurfacePoint(drop.cell,out var root,out int bone))
                    {
                        drop=default;
                        spray[i]=default;
                        continue;
                    }
                    var axis=Tangent(rig,bone);
                    var outward=axis*drop.direction.x+new Vector2(-axis.y,axis.x)*drop.direction.y;
                    if(drop.tip>=0) root+=beads[drop.tip].stretch;
                    bool front=drop.depth>0;
                    float u=Mathf.Clamp01(drop.age/drop.stretchTime);
                    float bud=Mathf.SmoothStep(0,1,u/.48f);
                    float pull=Mathf.SmoothStep(0,1,(u-.22f)/.78f);
                    float length=front ? drop.radius*.85f*pull : (.05f+drop.radius)*bud+drop.radius*1.9f*pull;
                    var local=root+outward*length;
                    // Sample the donor even when the bulb extends beyond the
                    // atlas. The release frame freezes these values for flight.
                    var rest=skin.RestPoint(drop.cell);
                    dropRest[i]=new Vector4(rest.x,rest.y,skin.PaintRank(drop.cell),skin.Coating);
                    if(u<1)
                    {
                        DrawFrom(root,drop.radius,bud*bud*bud*(.65f+.35f*pull),0);
                        if(drop.tip>=0) beads[drop.tip].tension=outward*(.043f*bud);
                        if(!front) root-=outward*.032f;
                        stems[count++]=new Vector4(root.x,root.y,i+1,drop.depth);
                        spray[i]=new Vector4(local.x,local.y,drop.radius*bud,u-1);
                        continue;
                    }
                    if(drop.tip>=0) beads[drop.tip].velocity-=outward*2.3f;
                    drop.origin=position+Silhouette.Rotate(local,angle);
                    drop.drift=Silhouette.Rotate(outward,angle+drop.scatter)*drop.speed;
                    if(front) drop.depth+=drop.radius*2.65f;
                    freshDrops|=1<<i;
                    drop.cell=-1;
                    drop.age=0;
                }
                // Follow the donor rather than the departing drop. A cut can
                // take this patch away without interrupting the free flight.
                if(drop.donor>=0)
                {
                    if(drop.age>=.52f || !skin.TrySurfacePoint(drop.donor,out var site,out _))
                        drop.donor=-1;
                    else
                    {
                        if(drop.tip>=0) site+=beads[drop.tip].stretch;
                        DrawFrom(site,drop.radius,1,drop.age);
                    }
                }
                if(drop.age>=drop.life)
                {
                    drop=default;
                    spray[i]=default;
                    continue;
                }
                float t=drop.age/drop.life;
                float scale=1+.80f*t*t;
                Vector2 p=drop.origin*(1+.08f*t*t)+drop.drift*drop.age*scale;
                float wobble=1+.14f*Mathf.Sin(24*t)*Mathf.Exp(-5*t);
                float radius=drop.radius*wobble*scale*Mathf.SmoothStep(1,0,(t-.45f)/.55f);
                spray[i]=new Vector4(p.x,p.y,radius,drop.depth+.82f*t);
                // The orthographic path above already imitates enlargement.
                // Give the lens the underlying trajectory and physical radius.
                // Start depth at zero even on a bud lifted off the front skin.
                var free=drop.origin+drop.drift*drop.age;
                dropFlight[i]=new Vector4(free.x,free.y,radius/scale,drop.age*(1.6f+6.8f*t));
            }
        }

        // Step rebuilds these radii from the simulation every frame. Shrink
        // the remaining droplets before their title bodies leave the frame.
        internal void RetractDrops(float scale)
        {
            for(int i=0;i<DropCount;i++)
            {
                spray[i].z*=scale;
                dropFlight[i].z*=scale;
            }
        }

        static class Id
        {
            public static readonly int Liquid=Shader.PropertyToID("_Liquid"), Wind=Shader.PropertyToID("_Wind"),
                Beads=Shader.PropertyToID("_Beads"), Anchors=Shader.PropertyToID("_Anchors"), Drops=Shader.PropertyToID("_Drops"),
                Stems=Shader.PropertyToID("_Stems"),
                Dents=Shader.PropertyToID("_Dents"), DentCount=Shader.PropertyToID("_DentCount"),
                DyeFlow=Shader.PropertyToID("_DyeFlow"), DropFlow=Shader.PropertyToID("_DropFlow"),
                DropRest=Shader.PropertyToID("_DropRest"), DropFlight=Shader.PropertyToID("_DropFlight"),
                BaseInk=Shader.PropertyToID("_BaseInk");
        }

        public void Bind(Material field,Color color,float flowAmount,float bounce,bool visible)
        {
            circulation.Bind(field);
            layers.Bind(field);
            if(freshDrops!=0)
            {
                var dyeFlow=field.GetVector(Id.DyeFlow);
                for(int i=0;i<DropCount;i++)
                    if((freshDrops & (1<<i))!=0) dropFlow[i]=dyeFlow;
                freshDrops=0;
            }
            field.SetVectorArray(Id.DropFlow,dropFlow);
            field.SetVectorArray(Id.DropRest,dropRest);
            field.SetVectorArray(Id.DropFlight,dropFlight);
            field.SetInt(Id.DentCount,dentCount);
            if(dentCount>0) field.SetVectorArray(Id.Dents,dents);
            field.SetColor(Id.BaseInk,color.linear);
            field.SetVector(Id.Liquid,new Vector4(clock,Rebound*bounce,flowAmount,visible?1:0));
            field.SetVector(Id.Wind,flow);
            field.SetVectorArray(Id.Beads,lobes);
            field.SetVectorArray(Id.Anchors,anchors);
            field.SetVectorArray(Id.Drops,spray);
            field.SetVectorArray(Id.Stems,stems);
        }
    }
}
