using UnityEngine;

namespace Gellu
{
    // One interval per opening, four hoops per interval. All positions
    // are projected onto the same XZ plane that the fit test uses.
    public sealed class FlightPath
    {
        const int Steps=4, Ahead=3;
        readonly FlightMotion motion=new FlightMotion();
        readonly Vector4[] frames=new Vector4[(Ahead+1)*Steps+1];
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
            field.SetVector("_Rail",new Vector4(shift.x,shift.y,bend.x,bend.y));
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
            if(course==null || depth<=0) return Vector2.zero;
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
            var axis=Silhouette.Rotate(Vector2.right,-bank*lens.bankDegrees*parallax)/scale;
            return new Vector4(center.x,center.y,axis.x,axis.y);
        }

        public void Step(float dt,Vector2 position,Vector2 movement,Vector2 bend)
            => motion.Step(dt,position,movement,bend);

        public void Bind(Material field,FlightCamera lens,float height,Target[] course,
                         int index,float progress,float bendStrength)
        {
            float remaining=1-progress;
            float distance=lens.Distance(height);
            for(int i=0;i<frames.Length;i++)
            {
                float depth=remaining+(i-Steps)/(float)Steps;
                var curve=Curve(course,index,remaining,depth)*bendStrength;
                // Behind the player a frame is already outside the screen
                // long before reaching the eye. Stop short of the singularity.
                depth=Mathf.Max(depth,-.65f*distance/(13*lens.tunnelDepth));
                frames[i]=Project(lens,height,depth,curve,motion.Offset,motion.Bank);
            }
            for(int i=0;i<holes.Length;i++)
            {
                int j=i==Ahead ? index-1 : index+1+i;
                if(course==null || j<0 || j>=course.Length)
                {
                    rules[i]=new Vector4(-1,0,0,0);
                    continue;
                }
                var gate=course[j];
                var axis=Silhouette.Rotate(Vector2.right,gate.angle);
                holes[i]=new Vector4(gate.center.x,gate.center.y,axis.x,axis.y);
                rules[i]=new Vector4((int)gate.kind,(int)gate.pose,gate.clearance,0);
            }
            // The crossed opening continues past the camera for a brief beat.
            float passed=course==null || index==0 ? 1 : Mathf.Clamp01(progress*course[index].seconds/.38f);
            field.SetVector("_Flight",new Vector4(1/distance,lens.dropletDepth,remaining,passed));
            field.SetVectorArray("_Tunnel",frames);
            field.SetVectorArray("_Portals",holes);
            field.SetVectorArray("_Panels",rules);
        }
    }
}
