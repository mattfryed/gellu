using UnityEngine;

namespace Gellu
{
    public enum Pose { Spread, Straight, Squat }
    public enum Gate { Outline, Echo, Solid, Pickup, Finish }

    // XZ, expressed as two coordinates. Segment order also indexes the paint atlas.
    public sealed class Silhouette
    {
        const int Spine = 4, Limb = 5;
        const float Blend = .055f;
        public const int Count = Spine + 4*Limb;
        public BodyShape Shape { get; set; } = new BodyShape();
        public static int TipIndex(int limb) => Spine + (limb+1)*Limb - 1;
        public readonly Vector4[] bones = new Vector4[Count];
        internal readonly float[] stretch = new float[Count], restLength = new float[Count];
        internal readonly Vector2[] tipBends = new Vector2[4];
        // The two radii, inverse squared length and tangent of the taper angle.
        public readonly Vector4[] profiles = new Vector4[Count];
        readonly Vector4[] bounds = new Vector4[4];
        readonly float[] angles = new float[4];
        static readonly float[,] Angles = {
            { 34, 42, -57, -62 },
            { -69, -90, -83, -90 },
            { 0, 90, -10, -92 }
        };

        public Silhouette(Pose pose = Pose.Spread) => Set(pose);

        public void Set(Pose pose, float blend = 1, BodyBend flex = default)
        {
            for (int i = 0; i < 4; i++)
                angles[i] = Mathf.Lerp(angles[i], Angles[(int)pose,i], blend);
            // Carry the sides of the dome into the shoulders, then draw
            // the widest part of the chest down to a narrow, rounded pelvis.
            var h=Shape.head;
            var t=Shape.torso;
            var chest=new Vector2(0,t.chestHeight);
            var pelvis=chest-Vector2.up*t.Height;
            // The bottom cap can recede into the thighs without dragging
            // either socket with it. Keep a tangent even on a very short body.
            float tuck=t.Hip-Shape.legs.rootRadius*.58f-t.bottomProtrusion;
            float maxTuck=Mathf.Min(t.Hip*.72f,t.Height-Mathf.Abs(t.Chest-t.Hip)-.04f);
            var bottom=pelvis+Vector2.up*Mathf.Min(tuck,maxTuck);
            var waist=(chest+bottom)*.5f;
            float room=chest.y-waist.y-Mathf.Abs(t.Chest-t.Hip)*.5f-.01f;
            float waistRadius=(t.Chest+t.Hip)*.5f-t.taper*Mathf.Min(.048f,room);
            // The waist follows the controller most closely. The chest and
            // hips follow at different distances and carry their sockets.
            float halfHeight=chest.y-waist.y;
            var shoulderLag=Vector2.Scale(flex.torso,new Vector2(.059f,.044f));
            chest+=shoulderLag;
            var hipLag=Vector2.Scale(flex.torso,new Vector2(.036f,.034f));
            pelvis+=hipLag;
            bottom+=hipLag;
            waist+=Vector2.Scale(flex.torso,new Vector2(.003f,.01f));
            float minUpper=Mathf.Abs(t.Chest-waistRadius)+.006f;
            float minLower=Mathf.Abs(waistRadius-t.Hip)+.006f;
            waist.y=Mathf.Clamp(waist.y,bottom.y+minLower,chest.y-minUpper);
            // Keep a valid tangent between the end discs under compression.
            float minRise=Mathf.Abs(t.Chest-h.baseRadius)+.015f;
            float rise=Mathf.Max(h.rise,minRise);
            var nape=chest+new Vector2(.047f*flex.head.x,Mathf.Max(minRise,rise+.04f*flex.head.y));
            var crown=nape+new Vector2(.053f*flex.head.x,
                Mathf.Max(Mathf.Abs(h.baseRadius-h.crownRadius)+.003f,h.length+.017f*flex.head.y));
            Segment(0,crown,nape,h.crownRadius,h.baseRadius,h.length);
            Segment(1,nape,chest,h.baseRadius,t.Chest,rise);
            Segment(2,chest,waist,t.Chest,waistRadius,halfHeight);
            Segment(3,waist,bottom,waistRadius,t.Hip,halfHeight);
            float crease=t.limbCrease-.32f;
            float shoulders=Mathf.Min(t.shoulderSpread*t.Chest+crease*.10f,t.Chest+Shape.arms.rootRadius*.44f);
            float hips=Mathf.Min(t.legSpread*t.Hip+crease*.072f,t.Hip*.78f);
            for (int side = 0; side < 2; side++)
            {
                int s = side == 0 ? 1 : -1;
                var shoulder=chest+new Vector2(s*shoulders,t.shoulderLift);
                var hip=pelvis+new Vector2(s*hips,-.014f);
                Bend(2*side,shoulder,s,angles[0],angles[1],shoulderLag,flex.upperArm,flex.forearm,false);
                Bend(2*side+1,hip,s,angles[2],angles[3],hipLag,flex.thigh,flex.shin,true);
            }
        }

        void Bend(int limb, Vector2 start, int side, float upper, float lower,
                  Vector2 deflection, Vector2 proximal, Vector2 distal, bool leg)
        {
            var shape=leg ? Shape.legs : Shape.arms;
            upper+=shape.camber*1.24f;
            lower+=shape.camber*.45f;
            // Split the turn across a short arc, keeping the elbows and
            // knees continuous as the distal end catches up.
            int i = Spine+limb*Limb;
            float u=shape.upperLength*shape.overallLength, l=shape.lowerLength*shape.overallLength;
            float bend=Mathf.Min(shape.bendSoftness,Mathf.Min(u,l)*.55f);
            float root=shape.rootRadius*(1+.16f*shape.taper)*(1-.42f*(Shape.torso.limbCrease-.32f));
            float endRadius=Mathf.Max(.05f,shape.endRadius*(1-.32f*shape.taper));
            float joint=Mathf.Lerp(shape.jointRadius,Mathf.Lerp(root,endRadius,u/(u+l)),.62f*Mathf.Abs(shape.taper));
            float above=joint+.015f+shape.taper*.01f, below=joint-.008f-shape.taper*.008f;
            // Preserve the tangent across extreme combinations of the dials.
            root=Mathf.Clamp(root,above-.94f*(u-bend),above+.94f*(u-bend));
            endRadius=Mathf.Min(endRadius,below+.94f*(l-bend));
            float tip=Mathf.Clamp(shape.tipRadius*(1-.48f*shape.tipTaper),
                Mathf.Max(.042f,endRadius-shape.tipLength*.94f),Mathf.Min(.16f,endRadius+shape.tipLength*.94f));
            // Reserve the rounded tip and three texels of paint at maximum reach.
            float room=Goop.Span*.5f-.055f-Mathf.Max(Mathf.Abs(start.x),Mathf.Abs(start.y))-tip;
            float reachLimit=room/(u+l+shape.tipLength);
            Vector2 Place(int index,Vector2 from,float length,float degrees,float r0,float r1,
                          Vector2 lag,float leverage)
            {
                float angle=degrees*Mathf.Deg2Rad;
                var axis=new Vector2(side*Mathf.Cos(angle),Mathf.Sin(angle));
                // Perpendicular load bends the joint. Axial load shortens
                // or lengthens even a limb pointing straight into the wind.
                float turn=(axis.x*lag.y-axis.y*lag.x)*leverage*23;
                float reach=length*Mathf.Min(reachLimit,1+.114f*leverage*Vector2.Dot(axis,lag));
                reach=Mathf.Max(reach,Mathf.Abs(r1-r0)+.002f);
                var span=Rotate(axis,turn)*reach;
                deflection+=span-axis*length;
                Segment(index,from,from+span,r0,r1,length);
                return from+span;
            }
            var a=Place(i,start,u-bend,upper,root,above,proximal,.29f);
            var b=Place(i+1,a,bend,Mathf.Lerp(upper,lower,.25f),above,joint,proximal,.52f);
            var c=Place(i+2,b,bend,Mathf.Lerp(upper,lower,.75f),joint,below,distal,.76f);
            var end=Place(i+3,c,l-bend,lower,below,endRadius,distal,1);
            float curl = leg ? Mathf.Lerp(66,41,Mathf.InverseLerp(-90,-62,lower)) : -6;
            Place(i+4,end,shape.tipLength,lower+curl+shape.tipCurl,endRadius,tip,distal,1.23f);
            tipBends[limb]=deflection;

            // The envelope stays inside the bounds of its endpoint discs.
            Vector2 min = start - Vector2.one*profiles[i].x;
            Vector2 max = start + Vector2.one*profiles[i].x;
            for(int j=i; j<i+Limb; j++)
            {
                var point = new Vector2(bones[j].z,bones[j].w);
                var radius = Vector2.one*profiles[j].y;
                min = Vector2.Min(min,point-radius);
                max = Vector2.Max(max,point+radius);
            }
            bounds[limb] = new Vector4(min.x,min.y,max.x,max.y);
        }

        internal void Segment(int i, Vector2 start, Vector2 end, float r0, float r1,float length)
        {
            bones[i] = new Vector4(start.x,start.y,end.x,end.y);
            float lengthSq = (end-start).sqrMagnitude;
            restLength[i]=length;
            stretch[i]=Mathf.Sqrt(lengthSq)/length-1;
            float dr = r1-r0;
            // A foreshortened limb can project one cap entirely into the other.
            profiles[i] = new Vector4(r0,r1,1/Mathf.Max(1e-8f,lengthSq),dr/Mathf.Sqrt(Mathf.Max(1e-8f,lengthSq-dr*dr)));
        }

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(c*v.x-s*v.y,s*v.x+c*v.y);
        }

        // Distance to the envelope of a disc changing radius along a line.
        // The tangent shifts the nearest point towards the thicker end.
        // Shared by cell seeding and contact. Mirrored in Field.shader.
        internal static float SegmentDistance(float x,float y,float dx,float dy,Vector4 profile)
        {
            float t = Mathf.Clamp01((x*dx+y*dy+Mathf.Abs(x*dy-y*dx)*profile.w)*profile.z);
            x -= t*dx;
            y -= t*dy;
            return Mathf.Sqrt(x*x+y*y)-Mathf.LerpUnclamped(profile.x,profile.y,t);
        }

        public float Distance(Vector2 p)
        {
            float d = RangeDistance(p,10,0,Spine);
            for(int limb=0; limb<bounds.Length; limb++)
            {
                // Skip a limb only if even its box cannot affect the smooth union.
                var box = bounds[limb];
                float margin = d+Blend;
                if (p.x<box.x-margin || p.x>box.z+margin ||
                    p.y<box.y-margin || p.y>box.w+margin) continue;
                d = RangeDistance(p,d,Spine+limb*Limb,Limb);
            }
            return d;
        }

        float RangeDistance(Vector2 p, float d, int start, int count)
        {
            for (int i=start; i<start+count; i++)
            {
                Vector4 b = bones[i];
                float x = p.x-b.x, y = p.y-b.y, dx = b.z-b.x, dy = b.w-b.y;
                float next = SegmentDistance(x,y,dx,dy,profiles[i]);
                float h = Mathf.Max(Blend-Mathf.Abs(d-next),0);
                d = Mathf.Min(d,next)-h*h/(4*Blend);
            }
            return d;
        }
    }

    [System.Serializable]
    public struct Target
    {
        public Gate kind;
        public Pose pose;
        public Vector2 center, bend;
        public float angle;
        [Range(.03f,.65f)] public float clearance;
        [Min(.3f)] public float seconds;

        public Target(Gate kind, Pose pose, float x, float z, float angle, float clearance, float seconds)
        {
            this.kind = kind;
            this.pose = pose;
            bend = default;
            center = new Vector2(x,z);
            this.angle = angle;
            this.clearance = clearance;
            this.seconds = seconds;
        }
    }
}
