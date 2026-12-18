using UnityEngine;

namespace Gellu
{
    // A title is five small, articulated volumes. The same curves drive the
    // opening tumble, held letters and the collapse into the player's rig.
    public sealed class TitleSequence
    {
        public const float Duration=1.03f; // shared with the neutral sample window
        public const int Count=5;
        static readonly float[] Centers={-3.85f,-1.89f,-.075f,1.775f,3.776f};
        static readonly float[] Delay={.08f,.32f,0,.43f,.19f};
        static readonly float[] Spin={3.64f,-4.12f,-2.85f,3.53f,-3.9f};
        // Sample the curves at crown, nape, shoulder, waist and hip, then
        // along each limb at its joint arc and the base and end of the tip.
        static readonly float[] Spine={1,.76f,.51f,.255f,0};
        static readonly float[] Limb={0,.285f,.425f,.55f,.804f,1};
        // On straighter reaches the last knot is just the curled toe.
        static readonly float[] Reach={0,.218f,.34f,.465f,.715f,1};
        static readonly float[] Hook={0,.31f,.485f,.65f,.827f,1};
        static readonly int[] Parts={0,4,2,3,1};
        public readonly Silhouette[] actors=new Silhouette[Count];
        // World origin, inverse atlas span and rotation in degrees.
        public readonly Vector4[] frames=new Vector4[Count];
        public Vector4 Screen { get; private set; }
        public Vector4 Stage { get; private set; }

        public TitleSequence()
        {
            for(int i=0;i<Count;i++) actors[i]=new Silhouette();
        }

        static float Ramp(float from,float to,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

        public void Sample(Silhouette rig,float time,float mergeTime,float aspect)
        {
            float height=FlightCamera.HalfHeight(aspect);
            float width=Mathf.Max(7.6f,height*aspect);
            float unit=Mathf.Min(width*.173f,height*.335f);
            Stage=new Vector4(time,mergeTime,unit,Ramp(.58f,.725f,mergeTime));
            Screen=new Vector4(width,height,0,0);
            for(int i=0;i<Count;i++) Pose(i,rig,time,mergeTime,height,unit);
        }

        void Pose(int i,Silhouette rig,float time,float merge,float height,float unit)
        {
            // The heavier core lands first. The distal joints follow and ring
            // down around it. Show the front of the character during the roll.
            float age=Mathf.Max(0,time-Delay[i]);
            float fall=Mathf.Clamp01(age/1.08f);
            float free=1-fall;
            float settle=Mathf.Max(0,age-1.08f);
            float pulse=Mathf.Sin(17*settle)*Mathf.Exp(-6.6f*settle);
            float side=Centers[i];
            float phase=2.57f*i;
            float life=Ramp(.86f,1.53f,age)*(1-Ramp(0,.28f,merge));
            float angle=Spin[i]*(1-Ramp(.05f,1.12f,age))-.225f*pulse*Mathf.Sign(Spin[i])+.013f*life*Mathf.Sin(1.71f*time+phase);
            float pitch=Mathf.Sin(5*free)*.61f;
            float scale=unit*(1-.53f*free);
            float rise=(height+1.04f*unit)*free*(.92f+.08f*free);
            float hover=.034f*life*Mathf.Sin(time*(1.89f+.127f*i)+phase);
            var center=new Vector2(unit*(side+.61f*free*Mathf.Sin(phase+.65f)),
                rise+unit*(.226f-.39f*pulse+hover));
            // A small outward anticipation, then a bowed flight path with
            // the hands and feet trailing the change in momentum.
            float release=Ramp(0,.114f,merge)*(1-Ramp(.114f,.29f,merge));
            float join=Ramp(.105f,.59f+.015f*Mathf.Abs(side),merge);
            float arc=4*join*(1-join);
            float unfold=Ramp(.563f,.841f,merge);
            float stretch=Mathf.Sin(28*Mathf.Max(0,merge-.726f))*(1-Ramp(.80f,.925f,merge));
            center*=1-join;
            center.x+=unit*(side*.042f*release+.43f*arc*Mathf.Sin(phase));
            center.y+=unit*(.064f*release+arc*Mathf.Cos(phase+.52f)*.73f);
            float roll=angle+arc*Mathf.Sign(Spin[i])*1.38f;
            var orientation=Quaternion.Euler(pitch*Mathf.Rad2Deg,0,roll*Mathf.Rad2Deg);
            float pack=Ramp(.11f,.55f,merge);
            float flatten=.14f*pulse+.115f*release;
            var initial=Quaternion.Euler(0,0,i switch {0=>168,3=>-88,4=>62,_=>0});

            Vector2 Joint(int part,float t,Vector2 target)
            {
                var point=TitlePoses.Sample(i,part,t,time,life);
                float tip=part==0 ? .2f*t : t*t;
                float loosen=1-Ramp(.34f,1.015f+.108f*tip,age);
                point=Vector3.Lerp(point,initial*(Vector3)target*.68f,loosen);
                point.x*=1+flatten;
                point.y*=1-flatten;
                point.y+=tip*(.15f*pulse-.09f*free);
                Vector2 v=orientation*point*(scale*(1-.95f*pack));
                v.x+=arc*unit*.13f*side*tip;
                target.x*=1-.079f*stretch;
                target.y*=1+.095f*stretch;
                return Vector2.Lerp(v+center,target,unfold);
            }

            // Express every joint relative to the chest. This keeps the dye
            // and droplet anchors in body space even on the inverted G.
            var actor=actors[i];
            actor.Shape=rig.Shape;
            float bodyScale=scale*Mathf.Lerp(.68f,.94f,Ramp(.34f,1.015f,age));
            bodyScale=Mathf.Lerp(Mathf.Lerp(bodyScale,1.34f,pack),1,unfold);
            Vector2 End(int b) => new Vector2(rig.bones[b].z,rig.bones[b].w);
            var chest=Joint(0,Spine[2],End(1));
            var hip=Joint(0,0,End(3));
            var up=(chest-hip).normalized;
            if(up==Vector2.zero) up=Vector2.up;
            var right=new Vector2(up.y,-up.x);
            var origin=chest-up*(rig.Shape.torso.chestHeight*bodyScale);
            frames[i]=new Vector4(origin.x,origin.y,1/(bodyScale*Goop.Span),
                Mathf.Atan2(right.y,right.x)*Mathf.Rad2Deg);
            Vector2 Local(Vector2 p) => new Vector2(Vector2.Dot(p-origin,right),Vector2.Dot(p-origin,up))/bodyScale;
            int bone=0;
            foreach(int part in Parts)
            {
                var knots=part==0 ? Spine : i==0 && part>=3 ? Hook :
                    TitlePoses.HasShortTip(i,part) ? Reach : Limb;
                var start=Local(Joint(part,knots[0],rig.bones[bone]));
                for(int j=1;j<knots.Length;j++,bone++)
                {
                    var end=Local(Joint(part,knots[j],End(bone)));
                    var radius=rig.profiles[bone];
                    actor.Segment(bone,start,end,radius.x,radius.y,rig.restLength[bone]);
                    start=end;
                }
            }
        }
    }
}
