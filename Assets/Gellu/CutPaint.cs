using UnityEngine;

namespace Gellu
{
    // Each impact starts with the actual removed material. A small number of
    // patches carry its mass and pigment as surface tension pulls it together.
    public sealed class CutPaint
    {
        const int Capacity=24; // CUT_PATCHES in Breakaway.hlsl
        struct Patch
        {
            public Vector2 center, root, drift, velocity, axis, rest, coatAxis;
            public float coverage;
            public float radius, rank, squeeze, spring, lifetime, spin, delay, stretchRate;
            public float width, restLength, hold, pinch, bow, form, fleckChance;
            public Vector2 fleck, fleckSpeed;
            public float birth, fleckSize;
        }
        readonly Patch[] patches=new Patch[Capacity];
        readonly Vector2[] samples, material;
        readonly Vector2[] mean=new Vector2[Capacity];
        readonly float[] pigment, nearest;
        readonly Vector4[] sums=new Vector4[Capacity];
        readonly Vector3[] deposit=new Vector3[Capacity];
        readonly Vector4[] bulbs=new Vector4[Capacity], roots=new Vector4[Capacity], shape=new Vector4[Capacity];
        readonly Vector4[] folds=new Vector4[Capacity], flecks=new Vector4[Capacity];
        readonly Vector4[] layers=new Vector4[Capacity];
        int samplesUsed, count;
        uint seed=3197;
        float age;
        public bool Active => count>0;
        public int Count => count;

        internal CutPaint(int capacity)
        {
            samples=new Vector2[capacity];
            material=new Vector2[capacity];
            pigment=new float[capacity];
            nearest=new float[capacity];
        }

        internal void Reset()
        {
            age=0;
            count=samplesUsed=0;
        }

        internal void Add(Vector2 local,float rank,Vector2 rest)
        {
            samples[samplesUsed]=local;
            material[samplesUsed]=rest;
            pigment[samplesUsed++]=rank;
        }

        float RandomUnit()
        {
            seed=unchecked(seed*1664525u+1013904223u);
            return (seed>>8)*(1f/16777216);
        }

        internal void Form(float front)
        {
            // Farthest-point seeds give even a thin or distant slice a center.
            // Relax the centers twice to collect nearby material into each patch.
            int next=samplesUsed/2;
            while(count<Capacity)
            {
                var center=samples[next];
                patches[count]=new Patch {center=center};
                float far=.245f*.245f;
                next=-1;
                for(int i=0;i<samplesUsed;i++)
                {
                    float d=(center-samples[i]).sqrMagnitude;
                    if(count==0 || nearest[i]>d) nearest[i]=d;
                    if(nearest[i]>far) { far=nearest[i]; next=i; }
                }
                count++;
                if(next<0) break;
            }
            System.Array.Clear(mean,0,count);
            // Use the same coverage threshold as the body. Keep the coated
            // fraction and its centroid, since a mean rank can erase a seam.
            System.Array.Clear(deposit,0,count);
            for(int pass=0;pass<2;pass++)
            {
                System.Array.Clear(sums,0,count);
                for(int i=0;i<samplesUsed;i++)
                {
                    var p=samples[i];
                    int winner=0;
                    float best=float.MaxValue;
                    for(int j=0;j<count;j++)
                    {
                        float d=(p-patches[j].center).sqrMagnitude;
                        if(d<best) {best=d; winner=j;}
                    }
                    sums[winner]+=new Vector4(p.x,p.y,pigment[i],1);
                    if(pass==1)
                    {
                        mean[winner]+=material[i];
                        if(front>-.008f)
                        {
                            float top=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.008f,.009f,front-pigment[i]));
                            deposit[winner]+=new Vector3(p.x,p.y,1)*top;
                        }
                    }
                }
                for(int j=0;j<count;j++)
                {
                    var sum=sums[j];
                    if(sum.w>0) patches[j].center=new Vector2(sum.x,sum.y)/sum.w;
                }
            }
            for(int j=0;j<count;j++)
            {
                var sum=sums[j];
                ref var p=ref patches[j];
                p.rank=sum.z/Mathf.Max(1,sum.w);
                p.rest=mean[j]/Mathf.Max(1,sum.w);
                var paint=deposit[j];
                p.coverage=paint.z/Mathf.Max(1,sum.w);
                p.coatAxis=(new Vector2(paint.x,paint.y)-p.center*paint.z).normalized;
                p.radius=Mathf.Clamp(.0106f*Mathf.Sqrt(sum.w),.024f,.206f);
                p.root=p.center;
                nearest[j]=.285f*.285f;
            }
        }

        // Look for a surviving attachment just inside each exposed edge.
        internal void Attach(Vector2 local)
        {
            for(int j=0;j<count;j++)
            {
                float d=(local-patches[j].center).sqrMagnitude;
                if(d>=nearest[j]) continue;
                patches[j].root=local;
                nearest[j]=d;
            }
        }

        internal void Release()
        {
            for(int i=0;i<count;i++)
            {
                ref var p=ref patches[i];
                Vector2 away=p.center-p.root;
                var outward=p.center.normalized;
                if(away.sqrMagnitude<.0001f) away=outward;
                var dir=Silhouette.Rotate((away.normalized+.65f*outward).normalized,60*RandomUnit()-30);
                p.drift=dir*(.51f+.59f*RandomUnit())+outward*.26f;
                p.axis=dir;
                // Paint the seam in the rotating patch frame before release.
                var seam=p.coatAxis;
                p.coatAxis=seam.sqrMagnitude<.01f ? Vector2.up :
                    new Vector2(Vector2.Dot(seam,dir),dir.x*seam.y-dir.y*seam.x);
                p.lifetime=.78f+.22f*RandomUnit();
                p.delay=.035f*RandomUnit();
                p.spin=(RandomUnit()-.5f)*3.4f;
                p.spring=6+RandomUnit()*4;
                float heft=Mathf.InverseLerp(.025f,.16f,p.radius);
                p.stretchRate=438-210*heft+RandomUnit()*104;
                // Sink a strand into the remaining skin so the lip can pull back.
                if(nearest[i]>=.285f*.285f) continue;
                p.root-=away.normalized*.085f;
                p.restLength=Mathf.Max(.01f,Vector2.Distance(p.center,p.root));
                // A heavier pool generally leaves a longer-lived bridge.
                // Give adjacent strands independent widths, bends and release times.
                p.width=Mathf.Min(.115f,p.radius*(.48f+.53f*RandomUnit()));
                p.hold=.20f+.15f*Mathf.InverseLerp(.025f,.16f,p.radius)+.14f*RandomUnit();
                p.bow=2*RandomUnit()-1;
            }
            for(int i=0;i<count;i++)
            {
                ref var p=ref patches[i];
                // Positive forms sweep into ribbons. Negative forms carry
                // a smaller off-axis shoulder that settles back into the pool.
                float variation=.68f+.5f*RandomUnit();
                p.form=p.radius>.055f && RandomUnit()<.32f ? variation : -variation;
                p.fleckChance=RandomUnit();
            }
        }

        void DrawOut(ref Patch p,float h,InnerFlow flow)
        {
            if(p.width==0 || p.pinch>=1) return;
            if(flow.strandThickness<=0) { p.pinch=1; return; }
            var strand=p.center-p.root;
            float length=strand.magnitude;
            float extension=Mathf.Max(0,length-p.restLength);
            float duration=Mathf.Min(p.hold*(.44f+.56f*flow.strandElasticity),
                .76f*p.lifetime*flow.fragmentLifetime);
            float previous=p.pinch;
            p.pinch=Mathf.Clamp01(previous+h*(1+1.5f*extension)/duration);
            // The center of the neck in Breakaway.hlsl crosses zero at .66.
            // Tension restrains the pool, then releases into its squash spring.
            if(previous>=.66f || length<.0001f) return;
            float load=Mathf.Clamp01(extension/.16f)*Mathf.Min(1.5f,flow.strandThickness*p.width/.072f);
            var axis=strand/length;
            p.velocity-=axis*(h*2.55f*load);
            p.spring+=h*load*40;
            if(p.pinch>=.66f)
            {
                float snap=load*flow.strandElasticity;
                p.velocity+=axis*(.23f*snap);
                p.spring-=4.8f*snap;
                // A small part of the narrowing waist sometimes pinches off.
                // It travels independently but shares the parent's GPU slot.
                if(p.fleckChance<.33f*flow.satellites && length>.125f)
                {
                    p.birth=age;
                    p.fleck=p.root+strand*(.48f+.14f*p.bow);
                    var side=new Vector2(-axis.y,axis.x);
                    p.fleckSpeed=p.velocity*.62f+axis*.26f+side*Mathf.Sign(p.spin)*(.48f+.29f*Mathf.Abs(p.bow));
                    p.fleckSize=Mathf.Min(.038f,Mathf.Min(p.radius*.30f,p.width*.42f*flow.strandThickness));
                    p.radius=Mathf.Sqrt(p.radius*p.radius-p.fleckSize*p.fleckSize);
                }
            }
        }

        // Once both strands have broken, contacting patches trade momentum
        // and the smaller one drains into the larger. Transfer area in small
        // steps to keep the outline and pigment continuous through the join.
        static void Absorb(ref Patch pool,ref Patch small,float fraction)
        {
            float area=small.radius*small.radius*fraction;
            float total=pool.radius*pool.radius+area;
            float f=area/total;
            // As the remaining donor moves in, give its partner an equal
            // opposite impulse so their common center of mass keeps moving.
            float exchange=f*(2-fraction);
            Vector2 offset=small.center-pool.center;
            Vector2 relative=small.velocity-pool.velocity;
            Vector2 drift=small.drift-pool.drift;
            pool.center+=exchange*offset;
            pool.velocity+=exchange*relative;
            pool.drift+=exchange*drift;
            pool.rank+=f*(small.rank-pool.rank);
            pool.coverage+=f*(small.coverage-pool.coverage);
            pool.rest+=f*(small.rest-pool.rest);
            pool.radius=Mathf.Sqrt(total);
            small.radius*=Mathf.Sqrt(1-fraction);
            small.center-=offset*fraction;
            small.velocity-=relative*fraction;
            small.drift-=drift*fraction;
        }

        public void Step(float dt,InnerFlow flow)
        {
            if(count==0) return;
            // Short substeps keep the spring and mutual attraction stable on slow frames.
            for(float left=dt;left>0;left-=.008f)
            {
                float h=Mathf.Min(left,.008f);
                age+=h;
                for(int i=0;i<count;i++)
                {
                    ref var a=ref patches[i];
                    if(age>=a.lifetime*flow.fragmentLifetime)
                    {
                        patches[i--]=patches[--count];
                        continue;
                    }
                    if(age<a.delay) continue;
                    if(a.fleckSize>0) a.fleck+=a.fleckSpeed*h;
                    if(a.radius<.001f) continue;
                    for(int j=0;j<i;j++)
                    {
                        ref var b=ref patches[j];
                        if(b.radius<.001f) continue;
                        Vector2 delta=b.center-a.center;
                        float d=delta.magnitude;
                        float reach=.27f+1.45f*(a.radius+b.radius);
                        if(d>=reach) continue;
                        float f=1-d/reach;
                        // Dissipate relative speed as the surfaces touch. Free
                        // pairs otherwise fly straight through one another.
                        float touch=Mathf.SmoothStep(0,1,1.55f-d/(a.radius+b.radius));
                        var impulse=(delta*(136*f*f)+(b.velocity-a.velocity)*(15*touch))*h*flow.clumpAttraction;
                        float ratio=b.radius*b.radius/(a.radius*a.radius+b.radius*b.radius);
                        a.velocity+=impulse*ratio;
                        b.velocity-=impulse*(1-ratio);
                        if(flow.clumpAttraction>0 && age>.28f && age<flow.fragmentLifetime*.60f &&
                            (a.width==0 || a.pinch>.84f) && (b.width==0 || b.pinch>.84f) &&
                            d<(a.radius+b.radius)*.90f)
                        {
                            float fraction=Mathf.Min(.6f,20*h*touch*flow.clumpAttraction);
                            if(a.radius>=b.radius) Absorb(ref a,ref b,fraction);
                            else Absorb(ref b,ref a,fraction);
                        }
                    }
                    float t=age-a.delay;
                    var launch=a.drift*(flow.breakawaySpeed*Mathf.SmoothStep(0,1,t/.12f));
                    a.velocity+=(launch-a.velocity)*(h*(t<.17f?19:1.45f));
                    DrawOut(ref a,h,flow);
                    a.center+=a.velocity*h;
                    a.spring-=(a.squeeze*a.stretchRate+a.spring*7)*h;
                    a.squeeze+=a.spring*h;
                    float tumble=a.form>0 ? 3.8f : 1.4f;
                    a.axis=Silhouette.Rotate(a.axis,h*57*(a.spin+Mathf.Sign(a.spin)*tumble*flow.fragmentVariation));
                }
            }
        }

        // Snapshot the footprint before Step pulls the free fragments away.
        // SetVectorArray copies the values, so Bind can reuse both buffers.
        public void BindWallSplat(Material field)
        {
            var low=new Vector2(10,10);
            var high=-low;
            for(int i=0;i<count;i++)
            {
                ref var p=ref patches[i];
                var axis=p.axis.sqrMagnitude>.01f ? p.axis : Vector2.up;
                float reach=p.radius*(1.8f+1.85f*p.fleckChance);
                bulbs[i]=new Vector4(p.center.x,p.center.y,p.radius,p.coverage);
                shape[i]=new Vector4(axis.x,axis.y,reach,p.spin);
                var pad=Vector2.one*(reach+2.35f*p.radius+.1f);
                low=Vector2.Min(low,p.center-pad);
                high=Vector2.Max(high,p.center+pad);
            }
            field.SetVector("_WallBounds",new Vector4(low.x,low.y,high.x,high.y));
            field.SetInt("_WallPoolCount",count);
            field.SetVectorArray("_WallPools",bulbs);
            field.SetVectorArray("_WallJets",shape);
        }

        internal void Bind(Material field,InnerFlow flow)
        {
            field.SetInt("_PatchCount",count);
            if(count==0) return;
            float box=0;
            bool attached=false;
            for(int i=0;i<count;i++)
            {
                var p=patches[i];
                float t=Mathf.Clamp01(age/(p.lifetime*flow.fragmentLifetime));
                float radius=p.radius*(1-Mathf.SmoothStep(0,1,(t-.44f)/.56f));
                float width=0;
                if(p.width>0 && p.pinch<1 && flow.strandThickness>0)
                {
                    // As the filament draws out, conserve its approximate volume.
                    float length=Mathf.Max(p.restLength,Vector2.Distance(p.center,p.root));
                    width=p.width*flow.strandThickness*Mathf.Sqrt(p.restLength/length);
                    attached=true;
                }
                float stretch=Mathf.Clamp(1+p.squeeze,.63f,1.48f);
                bulbs[i]=new Vector4(p.center.x,p.center.y,radius,p.rank);
                layers[i]=new Vector4(p.coatAxis.x,p.coatAxis.y,p.coverage,p.spin);
                roots[i]=new Vector4(p.root.x,p.root.y,width,p.pinch);
                shape[i]=new Vector4(p.axis.x,p.axis.y,stretch,p.bow);
                float heft=Mathf.InverseLerp(.025f,.165f,p.radius);
                float settle=Mathf.SmoothStep(0,1,(age-p.delay-.14f)/(.18f+.55f*heft));
                float strength=Mathf.SmoothStep(0,1,(age-.075f)/.16f)*(1-settle);
                float form=p.form*strength*(flow.fragmentVariation<=1 ? flow.fragmentVariation : 1+.42f*(flow.fragmentVariation-1));
                float curl=Mathf.Lerp(.39f,1,p.fleckChance);
                float bend=p.form>0 ? Mathf.Sign(p.spin)*(.28f+curl*(.38f+2.12f*settle)) : Mathf.Sin(9*age+p.spin);
                folds[i]=new Vector4(p.rest.x,p.rest.y,form,bend);
                box=Mathf.Max(box,Mathf.Max(Mathf.Abs(p.center.x),Mathf.Abs(p.center.y))+radius*3.8f+.15f);
                flecks[i]=default;
                if(p.fleckSize>0)
                {
                    float since=age-p.birth;
                    float size=p.fleckSize*Mathf.SmoothStep(0,1,since/.038f)*Mathf.SmoothStep(1,0,(since-.12f)/.25f);
                    size*=Mathf.SmoothStep(1,0,(t-.65f)/.35f);
                    flecks[i]=new Vector4(p.fleck.x,p.fleck.y,size,0);
                    if(size>0) box=Mathf.Max(box,Mathf.Max(Mathf.Abs(p.fleck.x),Mathf.Abs(p.fleck.y))+.1f);
                }
            }
            field.SetVectorArray("_Patches",bulbs);
            field.SetVectorArray("_PatchLayers",layers);
            field.SetVectorArray("_Roots",roots);
            field.SetVectorArray("_Stretch",shape);
            field.SetVectorArray("_Folds",folds);
            field.SetVectorArray("_Flecks",flecks);
            field.SetVector("_Tear",new Vector4(age,Mathf.SmoothStep(0,1,(age-.024f)/.235f),
                attached || age<.28f ? 3.7f : box,attached ? 1 : 0));
        }
    }
}
