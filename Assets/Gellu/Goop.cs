using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gellu
{
    // Each cell is anchored in its bone's tangent frame, never in screen space.
    // A single cell is both a damage sample and a draw sample.
    public sealed partial class Goop
    {
        // Keep 60 texels per unit and room for the longest limbs.
        public const int Size = 384;
        public const float Span = Size/60f;
        const float Step = .022f;
        public const float Band = .052f, Spacing = .64f;
        struct Cell
        {
            public int bone;
            public float along, across, paint;
            public Vector2 rest, radial;
            public float seam, recoveredAt;
            public int waveIndex;
            public bool gone;
        }
        readonly Cell[] cells;
        readonly Vector2[] coordinates;
        readonly float[] referenceArea = new float[Silhouette.Count];
        readonly float[] density = new float[Silhouette.Count];
        readonly Vector2[] axes = new Vector2[Silhouette.Count];
        readonly Vector2[] extension = new Vector2[Silhouette.Count];
        readonly Vector2[] origins = new Vector2[Silhouette.Count];
        internal readonly Silhouette hole = new Silhouette();
        int nextGrowth, growthAmount;
        float growthProgress;
        readonly float[] weight = new float[Size*Size];
        readonly float[] pigment = new float[Size*Size];
        readonly Vector2[] material = new Vector2[Size*Size];
        readonly Vector2[] crossSection = new Vector2[Size*Size];
        readonly Color32[] sectionPixels = new Color32[Size*Size];
        internal readonly PaintWaves waves=new PaintWaves();
        readonly Color32[] pixels = new Color32[Size*Size];
        // A bin covers three atlas texels. Padding keeps the compact kernel
        // inside the grid even for a cut at the outermost fingertip.
        const int Reach=3, Grid=Size/3+2*(Reach+1);
        const float Pitch=3*Span/Size;
        readonly Vector2[] bins=new Vector2[Grid*Grid]; // x surviving, y cut
        readonly bool[] nearCut=new bool[Grid*Grid];
        readonly float[] fresh=new float[Grid*Grid];
        readonly Vector2[] fromCut, toCut, impulse;
        float cutProgress, cutBlend, cutAmount, recoil;
        public CutPaint Fragments { get; }
        bool refill;
        public Vector2 CutPoint { get; private set; }
        float reserve;
        public float Score => 100f * (cells.Length - Lost + reserve) / cells.Length;
        public int Lost { get; private set; }
        public float Paint => reserve/cells.Length;
        // Paint already committed to a repair should not flash as a new layer.
        public float VisiblePaint => Mathf.Max(0,reserve-Lost)/cells.Length;
        public float Fit { get; private set; }
        public bool Aligned { get; private set; }
        public bool TouchingPickup { get; private set; }

        public Goop()
        {
            var rig = hole;
            var points = new List<Cell>();
            for (int i=0; i<Silhouette.Count; i++)
            {
                Vector4 b = rig.bones[i];
                float length = new Vector2(b.z-b.x,b.w-b.y).magnitude;
                var profile = rig.profiles[i];
                referenceArea[i]=Area(profile);
                density[i]=1;
                int width = Mathf.CeilToInt(Mathf.Max(profile.x,profile.y)/Step);
                int end = Mathf.CeilToInt((length+profile.y)/Step);
                for(int j=-width; j<=end; j++)
                for(int k=-width; k<=width; k++)
                {
                    float x=j*Step, y=k*Step;
                    if (Silhouette.SegmentDistance(x,y,length,0,profile)>0) continue;
                    points.Add(new Cell {bone=i, along=x, across=y});
                }
            }
            cells = points.ToArray();
            arrival=new float[cells.Length];
            order=new int[cells.Length];
            rankedTier=-1;
            fromCut=new Vector2[cells.Length];
            toCut=new Vector2[cells.Length];
            impulse=new Vector2[cells.Length];
            Fragments=new CutPaint(cells.Length);
            OrderGrowth(rig);
            // Store material coordinates once. Edits stretch the same cells,
            // including missing ones, so a cut and its regrowth order survive.
            coordinates=new Vector2[cells.Length];
            Bind(rig);
            for(int i=0;i<cells.Length;i++)
            {
                ref var cell=ref cells[i];
                cell.rest=Local(cell);
                cell.waveIndex=waves.Register(cell.rest);
                var p=rig.profiles[cell.bone];
                float length=1/Mathf.Sqrt(p.z);
                coordinates[i]=new Vector2((cell.along+p.x)/(length+p.x+p.y),
                    cell.across/Mathf.Max(.00001f,HalfWidth(cell.along,length,p)));
                BindRadius(ref cell,length,p);
            }
        }

        // A pulse starts in the torso, branches at the hips and shoulders,
        // then travels along each limb's centerline, widening behind the tip.
        // Compute the arrival order once in the rest pose so bending an elbow
        // cannot make paint jump from a nearby torso or another limb.
        void OrderGrowth(Silhouette rig)
        {
            const int firstLimb=4;
            float coreY=rig.bones[2].w; // Waist in the vertical rest spine.
            float FromCore(float x,float y) => Mathf.Sqrt(2.25f*x*x+(y-coreY)*(y-coreY));
            var starts=new float[Silhouette.Count];
            for(int limb=0,b=firstLimb;b<Silhouette.Count;limb++)
            {
                float distance=FromCore(rig.bones[b].x,rig.bones[b].y);
                for(;b<=Silhouette.TipIndex(limb);b++)
                {
                    starts[b]=distance;
                    distance+=1/Mathf.Sqrt(rig.profiles[b].z);
                }
            }
            for(int i=0;i<cells.Length;i++)
            {
                var c=cells[i];
                if(c.bone<firstLimb)
                {
                    arrival[i]=FromCore(c.across,rig.bones[c.bone].y-c.along);
                    continue;
                }
                var p=rig.profiles[c.bone];
                float length=1/Mathf.Sqrt(p.z);
                float axis=Mathf.Clamp(c.along,0,length);
                float cap=c.along-axis;
                float radius=Mathf.Lerp(p.x,p.y,axis/length);
                arrival[i]=starts[c.bone]+axis+1.65f*(c.across*c.across+cap*cap)/radius;
            }
            Array.Sort(arrival,cells);
        }

        // The two circular caps meet the straight side at the tangent points.
        static float HalfWidth(float x,float length,Vector4 p)
        {
            float slope=(p.y-p.x)/length;
            if(x < -slope*p.x) return Mathf.Sqrt(Mathf.Max(0,p.x*p.x-x*x));
            if(x > length-slope*p.y) return Mathf.Sqrt(Mathf.Max(0,p.y*p.y-(x-length)*(x-length)));
            return (p.x+slope*x)*Mathf.Sqrt(1+p.w*p.w);
        }

        static float Area(Vector4 p) => (1/Mathf.Sqrt(p.z)+.7854f*(p.x+p.y))*(p.x+p.y);

        public void Reshape(BodyShape shape)
        {
            refill=Lost!=0;
            hole.Shape=shape;
            hole.Set(Pose.Spread);
            for(int i=0;i<Silhouette.Count;i++)
            {
                var p=hole.profiles[i];
                // Allow for the wider sample spacing on an enlarged segment.
                density[i]=Mathf.Max(1,Area(p)/referenceArea[i]);
            }
            for(int i=0;i<cells.Length;i++)
            {
                ref var cell=ref cells[i];
                var p=hole.profiles[cell.bone];
                float length=1/Mathf.Sqrt(p.z);
                cell.along=coordinates[i].x*(length+p.x+p.y)-p.x;
                cell.across=coordinates[i].y*HalfWidth(cell.along,length,p);
                BindRadius(ref cell,length,p);
            }
        }

        // The title shares its uncut scratch body across five projections.
        // Cache only the material samples, never lit pixels or fluid motion.
        internal sealed class Projection
        {
            readonly Vector4[] bones=new Vector4[Silhouette.Count];
            readonly Color32[] atlas=new Color32[Size*Size];
            const float Tolerance=.35f*Span/Size;

            internal void Raster(Goop paint,Silhouette rig,Texture2D texture,bool dirty)
            {
                for(int i=0;!dirty && i<bones.Length;i++)
                    dirty=(bones[i]-rig.bones[i]).sqrMagnitude>Tolerance*Tolerance;
                if(!dirty)
                {
                    // Skin() needs this actor's coverage and shedding needs its
                    // current bone transforms, even on a sub-texel move.
                    paint.Bind(rig);
                    Array.Copy(atlas,paint.pixels,atlas.Length);
                    texture.SetPixels32(atlas);
                    texture.Apply(false);
                    return;
                }
                for(int i=0;i<bones.Length;i++)
                {
                    // Keep stretched reaches from thinning between samples.
                    float density=Mathf.Max(1,Area(paint.hole.profiles[i])/paint.referenceArea[i]);
                    paint.density[i]=density*Mathf.Max(1,1+rig.stretch[i]);
                }
                paint.Raster(rig,texture);
                Array.Copy(rig.bones,bones,bones.Length);
                Array.Copy(paint.pixels,atlas,atlas.Length);
            }
        }

        public void Reset(float startingGoop=100)
        {
            nextGrowth=growthAmount=Lost=0;
            Fragments.Reset();
            waves.Reset();
            ClearCut();
            CutPoint=default;
            for (int i=0; i<cells.Length; i++)
            {
                cells[i].gone=false;
                cells[i].seam=cells[i].recoveredAt=0;
            }
            reserve=Mathf.Max(0,startingGoop-100)*cells.Length/100f;
            ResetCoating();
        }

        // Ease the available paint over a full beat even for a small nick.
        // Round the cumulative amount so frame rate cannot change the budget.
        public int Grow(float dt,float seconds)
        {
            if(dt<=0 || Lost==0 || reserve<1) return 0;
            int available=Mathf.Min(Lost,Mathf.FloorToInt(reserve));
            if(growthAmount==0)
            {
                growthAmount=available;
                growthProgress=0;
            }
            growthProgress=Mathf.Clamp01(growthProgress+dt/Mathf.Max(.01f,seconds));
            int remaining=Mathf.RoundToInt(growthAmount*Mathf.SmoothStep(1,0,growthProgress));
            return Restore(available-remaining);
        }

        public int Regrow(float fraction)
        {
            growthAmount=0;
            int budget=Mathf.Min(Mathf.CeilToInt(Mathf.Clamp01(fraction)*cells.Length),Mathf.FloorToInt(reserve));
            return Restore(Mathf.Min(budget,Lost),false);
        }

        int Restore(int n,bool animate=true)
        {
            if(n<=0) return 0;
            // Between impacts the cursor only moves forward, skipping survivors.
            for(int i=0;i<n;i++)
            {
                while(!cells[nextGrowth].gone) nextGrowth++;
                waves.Restore(cells[nextGrowth].waveIndex);
                cells[nextGrowth].recoveredAt=animate ? layerClock+RepairLag : 0;
                if(animate) recoverUntil=layerClock+RepairLag;
                cells[nextGrowth++].gone=false;
            }
            Lost-=n;
            reserve-=n;
            if(Lost==0) ClearCut();
            else refill=true;
            return n;
        }

        void ClearCut()
        {
            Array.Clear(fromCut,0,fromCut.Length);
            Array.Clear(toCut,0,toCut.Length);
            cutProgress=cutBlend=1;
            recoil=cutAmount=0;
            refill=false;
        }

        // At impact find the exposed lip in the current pose. Store the recoil
        // in each cell's bone frame so a subsequent pose carries the lip with it.
        void ShapeCut(bool impact)
        {
            if(impact) Fragments.Form(front);
            Array.Clear(bins,0,bins.Length);
            Array.Clear(nearCut,0,nearCut.Length);
            for(int i=0;i<cells.Length;i++)
            {
                Vector2 p=Local(cells[i])/Pitch;
                int k=Bin(p.y)*Grid+Bin(p.x);
                if(!cells[i].gone) { bins[k].x++; continue; }
                if(bins[k].y++>0) continue;
                // Mark once per occupied bin. Most survivors need no kernel.
                for(int y=-Reach;y<=Reach;y++)
                for(int x=-Reach;x<=Reach;x++) nearCut[k+y*Grid+x]=true;
            }
            for(int i=0;i<cells.Length;i++)
            {
                if(cells[i].gone)
                {
                    fromCut[i]=toCut[i]=impulse[i]=default;
                    cells[i].seam=0;
                    continue;
                }
                Vector2 local=Local(cells[i]);
                if(impact)
                {
                    fromCut[i]=Vector2.LerpUnclamped(fromCut[i],toCut[i],cutBlend)+recoil*impulse[i];
                    Fragments.Attach(local);
                }
                var axis=axes[cells[i].bone];
                var delta=EdgeOffset(local/Pitch,out var pull,out cells[i].seam);
                toCut[i]=new Vector2(Vector2.Dot(delta,axis),axis.x*delta.y-axis.y*delta.x);
                if(impact) impulse[i]=new Vector2(Vector2.Dot(pull,axis),axis.x*pull.y-axis.y*pull.x);
            }
            if(impact)
            {
                Fragments.Release();
                recoil=cutProgress=cutBlend=0;
            }
            refill=false;
        }

        static int Bin(float p) => Mathf.Clamp(Mathf.RoundToInt(p)+Grid/2,Reach,Grid-1-Reach);

        Vector2 EdgeOffset(Vector2 p,out Vector2 pull,out float seam)
        {
            pull=default;
            seam=0;
            int cx=Bin(p.x), cy=Bin(p.y);
            if(!nearCut[cy*Grid+cx]) return default;
            float live=0, total=0, severed=0;
            Vector2 center=default, original=default, contact=default;
            for(int y=cy-Reach;y<=cy+Reach;y++)
            for(int x=cx-Reach;x<=cx+Reach;x++)
            {
                var d=new Vector2(x-Grid/2-p.x,y-Grid/2-p.y);
                float w=1-d.sqrMagnitude/12.25f; // Radius of 3.5 bins.
                if(w<=0) continue;
                int k=y*Grid+x;
                var mass=bins[k]*(w*w);
                float hit=fresh[k]*w;
                severed+=hit;
                contact+=d*hit;
                live+=mass.x;
                total+=mass.x+mass.y;
                center+=d*mass.x;
                original+=d*(mass.x+mass.y);
            }
            if(live<=0 || total<=live) return default;
            seam=Mathf.Clamp01(2.3f*(1-live/total));
            // Only this impact can excite the spring. Old cuts keep their
            // rounded edges but do not twitch when another limb is struck.
            if(severed>0)
            {
                var away=center/live-contact/severed;
                pull=Vector2.ClampMagnitude(away*.042f,.091f)*Mathf.Clamp01(severed/total*1.65f);
            }
            // Corners retract toward the surviving paint. The rim just behind
            // them swells outward along the old surface, clear of the wound.
            float edge=Mathf.SmoothStep(0,1,2*(1-live/total));
            float rim=4*edge*(1-edge);
            var delta=.72f*edge*(center/live)-.82f*rim*(original/total);
            return Vector2.ClampMagnitude(delta*Pitch,.06f);
        }

        public bool AdvanceCut(float dt,float amount,float settleTime)
        {
            if(Lost==0) return false;
            bool changed=cutAmount!=amount || (amount>0 && dt>0 && cutProgress<1);
            cutAmount=amount;
            cutProgress=Mathf.Clamp01(cutProgress+dt/Mathf.Max(.01f,settleTime));
            float remaining=1-cutProgress;
            cutBlend=1-remaining*remaining*remaining;
            recoil=remaining*remaining*Mathf.Sin(12.6f*cutProgress);
            return refill || changed;
        }

        void Bind(Silhouette rig)
        {
            PrepareThickness();
            for (int i=0; i<Silhouette.Count; i++)
            {
                Vector4 b=rig.bones[i];
                origins[i]=new Vector2(b.x,b.y);
                axes[i]=new Vector2(b.z-b.x,b.w-b.y).normalized;
                extension[i]=new Vector2(rig.restLength[i],rig.stretch[i]);
            }
        }

        Vector2 Local(Cell p)
        {
            var v=axes[p.bone];
            // Stretch paint between the joints while keeping both caps round.
            var scale=extension[p.bone];
            float along=p.along+Mathf.Clamp(p.along,0,scale.x)*scale.y;
            // The opening stays authored at the bare shape. The actual paint
            // samples move out in their tangent frames as each layer arrives.
            float h=MaterialThickness(p);
            along+=p.radial.x*h;
            float across=p.across+p.radial.y*h;
            return origins[p.bone]+new Vector2(v.x*along-v.y*across,v.y*along+v.x*across);
        }

        public static bool Cuts(Gate gate,float distance)
        {
            if(gate==Gate.Solid) return distance>0;
            if(gate==Gate.Outline) return Mathf.Abs(distance)<Band;
            if(gate!=Gate.Echo || distance < -Band) return false;
            return Mathf.Abs(distance-Mathf.Min(3,Mathf.Round(distance/Spacing))*Spacing)<Band;
        }

        // Return the number of cells cut. A preview never consumes material.
        public int Evaluate(Silhouette body, Vector2 center, float rotation, Target target,
                            bool impact=false, Texture2D splat=null)
        {
            Bind(body);
            hole.Set(target.pose);
            Vector2 offset=Silhouette.Rotate(center-target.center,-target.angle);
            Vector2 dir=Silhouette.Rotate(Vector2.right,rotation-target.angle);
            int inside=0, live=0, hit=0;
            if(impact) CutPoint=default;
            TouchingPickup=false;
            float nearest=.19f*.19f;
            if(splat is object) Clear();
            for (int i=0; i<cells.Length; i++)
            {
                if(cells[i].gone) continue;
                live++;
                var local=Local(cells[i]);
                Vector2 q=offset+new Vector2(dir.x*local.x-dir.y*local.y,dir.y*local.x+dir.x*local.y);
                if(q.sqrMagnitude<nearest)
                {
                    nearest=q.sqrMagnitude;
                    TouchingPickup=true;
                    pickupCell=i;
                }
                float d=hole.Distance(q)-target.clearance;
                if(d<=0) inside++;
                if(!Cuts(target.kind,d)) continue;
                hit++;
                if(!impact) continue;
                if(hit==1)
                {
                    Fragments.Reset();
                    Array.Clear(fresh,0,fresh.Length);
                }
                Fragments.Add(local,cells[i].paint,cells[i].rest);
                waves.Remove(cells[i].waveIndex);
                fresh[Bin(local.y/Pitch)*Grid+Bin(local.x/Pitch)]++;
                if(hit==1 || local.sqrMagnitude>CutPoint.sqrMagnitude) CutPoint=local;
                if(splat is object) Stamp(local,cells[i]);
                cells[i].gone=true;
                if(hit==1) nextGrowth=growthAmount=0;
                Lost++;
            }
            if(splat is object && impact && hit>0) Upload(splat);
            if(impact && hit>0) ShapeCut(true);
            Fit=live==0 ? 0 : inside/(float)live;
            // A sample can be inside the opening and still touch the glass.
            Aligned=live>0 && inside==live && hit==0;
            return hit;
        }

        // Buds use the same moving material as the raster, even when a cut
        // recoils or a pose moves one limb across another.
        internal int SampleCount => cells.Length;
        internal Vector2 RestPoint(int index) => cells[index].rest;
        internal float PaintRank(int index) => cells[index].paint;
        internal bool TrySurfacePoint(int index,out Vector2 point,out int bone)
        {
            var cell=cells[index];
            bone=cell.bone;
            point=default;
            if(cell.gone) return false;
            if(cutAmount>0)
            {
                var drift=(Vector2.LerpUnclamped(fromCut[index],toCut[index],cutBlend)+impulse[index]*recoil)*cutAmount;
                cell.along+=drift.x;
                cell.across+=drift.y;
            }
            point=Local(cell);
            return true;
        }

        public void Raster(Silhouette body,Texture2D texture,Texture2D sections=null)
        {
            Bind(body);
            if(refill) ShapeCut(false);
            Clear();
            for(int i=0;i<cells.Length;i++)
                if(TrySurfacePoint(i,out var point,out _)) Stamp(point,cells[i]);
            Upload(texture,sections);
        }

        void Clear()
        {
            Array.Clear(weight,0,weight.Length);
            Array.Clear(pigment,0,pigment.Length);
            Array.Clear(material,0,material.Length);
            if(ShowingSections) Array.Clear(crossSection,0,crossSection.Length);
        }

        void Stamp(Vector2 p,Cell cell)
        {
            float x=p.x*(Size/Span)+Size*.5f-.5f, y=p.y*(Size/Span)+Size*.5f-.5f;
            int cx=(int)(x+.5f), cy=(int)(y+.5f);
            if(cx<2 || cx>=Size-2 || cy<2 || cy>=Size-2) return;
            bool section=ShowingSections;
            float repair=section ? Mathf.Clamp01((cell.recoveredAt-layerClock)/RepairLag) : 0;
            for(int j=cy-2;j<=cy+2;j++)
            for(int i=cx-2;i<=cx+2;i++)
            {
                float f=1-((x-i)*(x-i)+(y-j)*(y-j))*.21f;
                if(f<=0) continue;
                int k=j*Size+i;
                float contribution=f*f*density[cell.bone];
                weight[k]+=contribution;
                pigment[k]+=contribution*cell.paint;
                material[k].x+=contribution*cell.rest.x;
                material[k].y+=contribution*cell.rest.y;
                if(section)
                {
                    crossSection[k].x+=contribution*cell.seam;
                    crossSection[k].y+=contribution*repair;
                }
            }
        }

        void Upload(Texture2D texture,Texture2D sections=null)
        {
            bool section=sections is object && ShowingSections;
            for (int i=0;i<pixels.Length;i++)
            {
                float w=weight[i];
                if(w<.001f) { pixels[i]=default; if(section) sectionPixels[i]=default; continue; }
                // Raw BA encodes rest coordinates weighted by coverage. The
                // unmodified input and cut copy survive the density blits.
                byte coverage=(byte)Mathf.Min(255,w*100);
                float scale=.25f*coverage/w;
                if(section)
                    sectionPixels[i]=new Color32((byte)(scale*4*crossSection[i].x+.5f),
                        (byte)(scale*4*crossSection[i].y+.5f),coverage,255);
                pixels[i]=new Color32(coverage,(byte)(coverage*pigment[i]/w+.5f),
                    (byte)(.5f*coverage+scale*material[i].x+.5f),
                    (byte)(.5f*coverage+scale*material[i].y+.5f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            if(section)
            {
                sections.SetPixels32(sectionPixels);
                sections.Apply(false);
            }
        }

        // Query the CPU copy of the drawn skin, never a GPU readback. Used after
        // Raster so a missing hand can't emit drops from its empty bone.
        internal float Skin(Vector2 p)
        {
            int x=(int)((p.x/Span+.5f)*Size), y=(int)((p.y/Span+.5f)*Size);
            if(x<4 || x>=Size-4 || y<4 || y>=Size-4) return 0;
            int cover=0;
            for(int j=y-4;j<=y+4;j++)
            for(int i=x-4;i<=x+4;i++) cover+=pixels[j*Size+i].r;
            return cover/(81f*255);
        }
    }
}
