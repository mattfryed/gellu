using UnityEngine;

namespace Gellu
{
    // Each coat stores independent momentum. XY stays in screen space until
    // sampling, so rotating a moving body cannot generate a second impulse.
    public sealed class LayerMotion
    {
        const int Count=4;
        readonly Vector4[] displacement=new Vector4[Count], velocity=new Vector4[Count];
        readonly Vector4[] layers=new Vector4[Count];
        readonly Vector2[] tips=new Vector2[4];
        bool posed;
        Vector2 previousTravel;
        float previousSpin;

        // Local displacement in body units, signed twist in radians, stretch.
        public Vector4 this[int i] => layers[i];

        public void Reset()
        {
            previousTravel=default;
            previousSpin=0;
            posed=false;
            for(int i=0;i<Count;i++) displacement[i]=velocity[i]=layers[i]=default;
        }

        Vector4 PoseImpulse(Silhouette rig,float angle)
        {
            float strain=0, spread=0, lift=0;
            for(int i=0;i<tips.Length;i++)
            {
                var bone=rig.bones[Silhouette.TipIndex(i)];
                // Count only articulation. Acceleration flex is already
                // represented in the travel spring.
                var tip=new Vector2(bone.z,bone.w)-rig.tipBends[i];
                Vector2 delta=posed ? tip-tips[i] : default;
                tips[i]=tip;
                strain+=delta.magnitude;
                spread+=i<2 ? delta.x : -delta.x;
                lift+=delta.y;
            }
            posed=true;
            // Give one side a slight lead during a symmetrical pose change.
            var kick=Silhouette.Rotate(new Vector2(-.16f*spread,-.39f*lift),angle);
            return new Vector4(kick.x,kick.y,.17f*spread,.88f*strain);
        }

        public void Step(float dt,Vector2 movement,float angle,float spin,Silhouette rig)
        {
            if(dt<=0) return;
            var travel=Vector2.ClampMagnitude(movement/(8*dt),1);
            float turn=Mathf.Clamp(spin/320,-1,1);
            var target=new Vector4(-travel.x,-travel.y,-turn,0);
            var change=new Vector4(previousTravel.x-travel.x,previousTravel.y-travel.y,previousSpin-turn,0);
            // At a stop the paint first has to cross its steady trailing
            // distance. Return some of that stored tension to the impulse.
            float braking=Mathf.Max(0,previousTravel.magnitude-travel.magnitude);
            var release=previousTravel.normalized*(1.8f*braking);
            previousTravel=travel;
            previousSpin=turn;

            var pose=PoseImpulse(rig,angle);
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*240));
            float h=dt/steps;
            for(int i=0;i<Count;i++)
            {
                float frequency=24-4*i, damping=1.28f-.12f*i;
                var position=displacement[i];
                var impulse=change*(4.4f-.23f*i)+new Vector4(release.x,release.y,0,0);
                var speed=velocity[i]+impulse*frequency;
                // Distribute travel of the joints over the sampled interval.
                for(int j=0;j<steps;j++)
                {
                    speed+=(frequency*(target-position)-damping*speed)*(frequency*h)+pose*(frequency/steps);
                    position+=speed*h;
                }
                if(position.sqrMagnitude<1e-6f && speed.sqrMagnitude<.0004f) position=speed=default;
                displacement[i]=position;
                velocity[i]=speed;
                var offset=Silhouette.Rotate(Vector2.ClampMagnitude(position,2.9f),-angle)*(.015f+.01f*i);
                layers[i]=new Vector4(offset.x,offset.y,Mathf.Clamp(position.z,-2.8f,2.8f)*(.011f+.008f*i),
                    Mathf.Clamp01(position.w*(.58f+.10f*i)));
            }
        }

        public void Bind(Material field) => field.SetVectorArray("_LayerLag",layers);
    }
}
