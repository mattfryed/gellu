using UnityEngine;

namespace Gellu
{
    // Project the departing gate, current gate and next three onto the fit-test plane.
    public sealed class FlightPath
    {
        const int Ahead=3;
        static readonly int ExitFrame=Shader.PropertyToID("_ExitFrame");
        static readonly int TunnelEnd=Shader.PropertyToID("_TunnelEnd");
        static readonly int TunnelRange=Shader.PropertyToID("_TunnelRange");
        readonly FlightMotion motion=new FlightMotion();
        // A bend can hide the far wall behind three pickups and three
        // echoes. Keep those cross-sections even outside the gate list.
        readonly Vector4[] frames=new Vector4[6];
        readonly Vector4[] holes=new Vector4[Ahead+1], rules=new Vector4[Ahead+1];
        readonly Vector4[] poses=new Vector4[Silhouette.Count*3];
        readonly Silhouette sample=new Silhouette();

        public void Reset() => motion.Reset();

        public static void BindGate(Material field,Silhouette opening,Target gate,float progress,float bendStrength)
        {
            opening.Set(gate.pose);
            field.SetVectorArray("_Bones",opening.bones);
            field.SetVectorArray("_Profiles",opening.profiles);
            var axis=Silhouette.Rotate(Vector2.right,gate.angle);
            field.SetVector("_Hole",new Vector4(gate.center.x,gate.center.y,axis.x,axis.y));
            var bend=gate.bend*bendStrength;
            var shift=Course.Projection(bend,progress);
            field.SetVector("_Rail",new Vector4(shift.x,shift.y,0,0));
            field.SetVector("_Rules",new Vector4((int)gate.kind,gate.clearance,Goop.Band,Goop.Spacing));
        }

        public void SetShape(Material field,BodyShape shape)
        {
            sample.Shape=shape;
            for(int i=0;i<3;i++)
            {
                sample.Set((Pose)i);
                sample.bones.CopyTo(poses,i*Silhouette.Count);
            }
            field.SetVectorArray("_FutureBones",poses);
        }

        // Integrate the bend of each interval ahead of the player. As the
        // first interval shrinks to zero the second one takes its place
        // continuously, including where a straight joins a curved run.
        public static Vector2 Curve(Target[] course,int index,float remaining,float depth)
        {
            if(course==null) return Vector2.zero;
            // The plane we just passed lies behind the tangent point on
            // the same bend as the next one, at depth -progress.
            if(depth<0) return course[index].bend*(depth*depth);
            Vector2 shift=default;
            for(int i=index;i<course.Length && depth>0;i++)
            {
                float next=Mathf.Max(0,depth-remaining);
                shift+=course[i].bend*((depth-next)*(depth+next));
                remaining=1;
                depth=next;
            }
            return shift;
        }

        // xy is the screen center of a slice. zw is its right axis divided
        // by magnification, for inverse mapping to its authored coordinates.
        public static Vector4 Project(FlightCamera lens,float height,float depth,Vector2 curve,
                                      Vector2 follow,float bank)
        {
            if(depth==0) return new Vector4(0,0,1,0);
            float scale=lens.Scale(height,depth);
            float parallax=1-scale;
            // Limit the angle of long curves to keep the vanishing point in view.
            Vector2 angle=new Vector2(curve.x*.23f,curve.y*.38f)/depth;
            var center=curve*(scale/Mathf.Sqrt(1+angle.sqrMagnitude))-follow*(parallax*lens.parallax);
            // Preserve the bank rate at contact without letting the projected
            // magnification spin a foreground plane as it nears the eye.
            float tilt=depth<0 ? parallax/scale : parallax;
            var axis=Silhouette.Rotate(Vector2.right,-bank*lens.bankDegrees*tilt)/scale;
            return new Vector4(center.x,center.y,axis.x,axis.y);
        }

        public void Step(float dt,Vector2 position,Vector2 movement,Vector2 bend)
            => motion.Step(dt,position,movement,bend);

        // Only the opening stretches. Its plane stays on the track. Compress
        // the motion if a short interval or a close lens would cut it off.
        static float WallExpansion(float elapsed,float progress,float travel)
        {
            float t=Mathf.Clamp01(Mathf.Max(elapsed/.90f,Mathf.Max(progress,travel)/.82f));
            // One spring excursion, starting at rest and settling at the
            // slightly stretched radius before the accelerating release.
            float spring=Mathf.Clamp01(t/.20f);
            float phase=2*Mathf.PI*spring;
            float response=Mathf.Cos(phase)+(1.4f/(2*Mathf.PI))*Mathf.Sin(phase);
            float stretch=.15f*(1-response*Mathf.Exp(-1.4f*spring));
            float release=Mathf.Max(0,(t-.20f)/.80f);
            // The gate distance field is capped at ten wall units.
            return stretch+10*release*release*(.52f+.48f*release);
        }

        public void Bind(Material field,FlightCamera lens,float height,Target[] course,
                         int index,float progress,float bendStrength,int startIndex=0,bool orthographic=false)
        {
            float remaining=1-progress;
            float distance=lens.Distance(height);
            float travel=orthographic ? .88f*progress : Mathf.Clamp01(progress*lens.GateSpacing/distance);
            // Keep the light at the next wall in view even on long runs of
            // pickups. When its geometry enters the list it uses this exact
            // projection. Practice has an open, softly lit vanishing point.
            float end=course==null ? 2.4f : remaining+Ahead+1;
            if(course!=null)
                for(int j=index+Ahead+1;j<course.Length;j++)
                    if(course[j].kind==Gate.Solid || course[j].kind==Gate.Finish)
                    {
                        end=remaining+j-index;
                        break;
                    }
            for(int i=0;i<frames.Length;i++)
            {
                float depth=remaining+i;
                if(i>Ahead && depth>=end) break;
                var curve=Curve(course,index,remaining,depth)*bendStrength;
                frames[i]=Project(lens,height,depth,curve,motion.Offset,motion.Bank);
            }
            var endBend=Curve(course,index,remaining,end)*bendStrength;
            field.SetVector(TunnelRange,new Vector4(lens.GateSpacing,end,0,0));
            field.SetVector(TunnelEnd,Project(lens,height,end,endBend,motion.Offset,motion.Bank));
            // The final portal slot is the preceding obstacle. Its visibility
            // ends before the nearer of the eye and the next crossing.
            int previous=index>startIndex && travel<.96f && progress<.96f ? index-1 : -1;
            var exitFrame=new Vector4(0,0,1,0);
            for(int i=0;i<holes.Length;i++)
            {
                int j=i==Ahead ? previous : index+1+i;
                if(course==null || j<0 || j>=course.Length || (i==Ahead && course[j].kind==Gate.Finish))
                {
                    rules[i]=new Vector4(-1,0,0,0);
                    continue;
                }
                var gate=course[j];
                var axis=Silhouette.Rotate(Vector2.right,gate.angle);
                holes[i]=new Vector4(gate.center.x,gate.center.y,axis.x,axis.y);
                rules[i]=new Vector4((int)gate.kind,(int)gate.pose,gate.clearance,0);
                if(i==Ahead)
                {
                    if(gate.kind==Gate.Solid)
                        rules[i].w=WallExpansion(progress*course[index].seconds,progress,travel);
                    var curve=Curve(course,index,remaining,-progress)*bendStrength;
                    exitFrame=orthographic ? new Vector4(curve.x,curve.y,1-travel,0) :
                        Project(lens,height,-progress,curve,motion.Offset,motion.Bank);
                }
            }
            field.SetVector(ExitFrame,exitFrame);
            // A stationary target stays in focus indefinitely, with its fit guide.
            field.SetVector("_Flight",new Vector4(orthographic ? 0 : 1/distance,orthographic ? 0 : lens.dropletDepth,
                remaining,course==null ? -1 : travel));
            field.SetVectorArray("_GateFrames",frames);
            field.SetVectorArray("_Portals",holes);
            field.SetVectorArray("_Panels",rules);
        }
    }
}
