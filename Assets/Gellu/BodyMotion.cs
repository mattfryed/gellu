using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class MovementResponse
    {
        [Tooltip("How far the arms trail at the elbows and hands.")]
        [Range(0,2)] public float armBend=1;
        [Tooltip("How far the legs trail at the knees and feet.")]
        [Range(0,2)] public float legBend=1;
        [Tooltip("Extra movement of the neck and crown relative to the shoulders.")]
        [Range(0,2)] public float headLag=1;
        [Tooltip("How much the shoulders and hips trail the waist.")]
        [Range(0,2)] public float torsoBend=1;
        [Tooltip("Response to changes of speed and direction. Higher values give a stronger kick on braking.")]
        [Range(0,2)] public float followThrough=1;
        [Tooltip("How quickly the bounce dies out. Higher values settle with less overshoot.")]
        [Range(.55f,1.65f)] public float damping=1;
    }

    public struct BodyBend
    {
        internal Vector2 torso, head, upperArm, forearm, thigh, shin;
    }

    // Solve in screen space. Turning the character rotates the rig under the
    // existing momentum, without fabricating any translational acceleration.
    public sealed class BodyMotion
    {
        struct Spring
        {
            public Vector2 offset, velocity;

            public void Integrate(float h,Vector2 travel,Vector2 impulse,float frequency,float damping)
            {
                // Sustained drag opposes travel. A change in speed first
                // applies an impulse, so braking can carry the tip past rest.
                velocity-=frequency*(impulse+h*(frequency*(offset+.38f*travel)+damping*velocity));
                offset+=h*velocity;
            }

            public bool Resting()
            {
                if(offset.sqrMagnitude>1e-6f || velocity.sqrMagnitude>.0004f) return false;
                this=default;
                return true;
            }
        }

        Spring torso, head, arms, legs;
        Vector2 previous;
        bool active;

        public void Reset()
        {
            torso=head=arms=legs=default;
            previous=default;
            active=false;
        }

        public bool Step(float dt,Vector2 displacement,float referenceSpeed,MovementResponse settings)
        {
            if(dt<=0) return false;
            var travel=Vector2.ClampMagnitude(displacement/(dt*Mathf.Max(1,referenceSpeed)),1.25f);
            if(!active && travel.sqrMagnitude<1e-9f) return false;
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*180));
            float h=dt/steps;
            // Spread the velocity change across the substeps. This avoids
            // dividing noisy controller samples by frame time a second time.
            var impulse=(travel-previous)*(1.84f*settings.followThrough/steps);
            float d=settings.damping;
            for(int s=0;s<steps;s++)
            {
                torso.Integrate(h,travel,impulse,26,1.35f*d);
                head.Integrate(h,travel,impulse,20,1.16f*d);
                arms.Integrate(h,travel,impulse,18,1.02f*d);
                legs.Integrate(h,travel,impulse,15,1.08f*d);
            }
            previous=travel;
            active=travel.sqrMagnitude>1e-9f || !(torso.Resting() && head.Resting() && arms.Resting() && legs.Resting());
            return true;
        }

        public BodyBend Sample(float angle,float flexAmount,MovementResponse settings)
        {
            if(!active || flexAmount<=0) return default;
            var right=Silhouette.Rotate(Vector2.right,-angle);
            Vector2 Local(Vector2 screen,float scale)
            {
                var v=Vector2.ClampMagnitude(screen*(scale*flexAmount/.035f),1.48f);
                return new Vector2(v.x*right.x-v.y*right.y,v.x*right.y+v.y*right.x);
            }
            // Proximal joints lead the tips slightly, giving a wave down a
            // limb on a reversal instead of a rigid swing at the socket.
            return new BodyBend {
                torso=Local(torso.offset,settings.torsoBend),
                head=Local(head.offset,settings.headLag),
                upperArm=Local(arms.offset+.024f*arms.velocity,settings.armBend),
                forearm=Local(arms.offset,settings.armBend),
                thigh=Local(legs.offset+.028f*legs.velocity,settings.legBend),
                shin=Local(legs.offset,settings.legBend)
            };
        }
    }
}
