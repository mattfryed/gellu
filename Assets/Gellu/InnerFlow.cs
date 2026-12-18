using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class InnerFlow
    {
        [Tooltip("Relief and shading of the rolling paint. Pigment Depth controls the color separately.")]
        [Range(0,1.8f)] public float strength=1;
        [Tooltip("Speed of the underlying circulation. Zero pauses the current. Impacts still stir it.")]
        [Range(0,2.5f)] public float circulationSpeed=1;
        [Tooltip("Width of the individual rolling masses relative to the torso.")]
        [Range(.55f,1.6f)] public float lobeSize=1;
        [Tooltip("How far the paint lags behind swipes, turns, pose changes and cuts.")]
        [Range(0,2)] public float inertia=1;
        [Tooltip("Resistance to sloshing. Higher values damp the return sooner.")]
        [Range(.4f,2.4f)] public float viscosity=1;
        [Tooltip("How much the rolling paint pushes out the contour. Zero keeps the effect inside.")]
        [Range(0,2)] public float surfacePush=1;
        [Tooltip("Contrast of the moving pigment pools. Zero keeps the original ink color.")]
        [Range(0,2)] public float pigmentDepth=1;
        [Tooltip("Stretch and folding of the currents under the skin.")]
        [Range(0,2)] public float currentFold=1;
        [Tooltip("How much nearby paint dips and rebounds around a shedding drop.")]
        [Range(0,2)] public float surfaceTension=1;
        [Tooltip("Strength of the traveling pressure wave after a cut.")]
        [Range(0,2)] public float cutWave=1;
        [Tooltip("How much surrounding paint draws inward while feeding new growth.")]
        [Range(0,2)] public float regrowthPull=1;
        [Tooltip("How far newly exposed edges pull into rounded pools. Does not restore lost paint.")]
        [Range(0,2)] public float cutRecoil=1;
        [Tooltip("Seconds for the exposed edge to settle after a cut.")]
        [Range(.15f,1.2f)] public float cutSettleTime=.55f;
        [Tooltip("Width of the strands joining torn paint to the body. Zero removes the strands.")]
        [Range(0,2)] public float strandThickness=1;
        [Tooltip("How far the strands stretch before pinching off and how strongly the drops rebound.")]
        [Range(.25f,2)] public float strandElasticity=1;
        [Tooltip("Variation in time between drops. Zero gives an even rhythm. Higher values mix quick pairs with longer pauses.")]
        [Range(0,1)] public float sheddingVariation=.85f;
        [Tooltip("How strongly nearby pieces of torn paint pull together as they fly.")]
        [Range(0,2)] public float clumpAttraction=1;
        [Tooltip("How far torn paint curls into ribbons and uneven lobes before rounding off.")]
        [Range(0,2)] public float fragmentVariation=1;
        [Tooltip("Amount of little secondary droplets released as thin strands snap.")]
        [Range(0,2)] public float satellites=1;
        [Tooltip("Travel speed of the separated paint after the strands snap.")]
        [Range(.25f,2)] public float breakawaySpeed=1;
        [Tooltip("Seconds until the last detached drop has contracted to a point.")]
        [Range(.5f,1.22f)] public float fragmentLifetime=1.18f;
        [Tooltip("Seconds to grow the available paint from the core out to the tips.")]
        [Range(.35f,2.5f)] public float regrowTime=1.04f;
    }

    // A circulating core and two return paths through the shoulders.
    // All positions live in body space, independent of the camera and course.
    sealed class Circulation
    {
        readonly Vector4[] masses=new Vector4[5];
        Vector2 offset, velocity;
        float phase, twist, turnRate;
        static class Id
        {
            public static readonly int Masses=Shader.PropertyToID("_Masses"), Roll=Shader.PropertyToID("_Roll"),
                DyeFlow=Shader.PropertyToID("_DyeFlow");
        }
        public InnerFlow Settings { get; set; } = new InnerFlow();

        public void Reset()
        {
            offset=velocity=default;
            phase=twist=turnRate=0;
        }

        internal void OffsetIdle(float seconds) => phase=seconds*Settings.circulationSpeed;

        public void Stir(Vector2 impulse)
        {
            velocity=Vector2.ClampMagnitude(velocity+impulse,5);
            turnRate=Mathf.Clamp(turnRate+impulse.y*.7f,-4,4);
        }

        public void Step(float dt, int steps, Vector2 flow, float spin, BodyShape.Torso torso)
        {
            float h=dt/steps;
            float drag=7.5f*Settings.viscosity;
            // Translational slosh and torsion return at different rates. A
            // change in direction carries the lower pool past the upper pool.
            for(int i=0;i<steps;i++)
            {
                velocity-=((offset+.38f*flow)*66+drag*velocity)*h;
                offset+=velocity*h;
                turnRate+=((Mathf.Clamp(spin/280,-1,1)-twist)*46-drag*turnRate)*h;
                twist+=turnRate*h;
            }
            phase+=dt*Settings.circulationSpeed;
            float t=phase;
            var slosh=Vector2.ClampMagnitude(offset*Settings.inertia,.48f);
            float shear=Mathf.Clamp(twist*Settings.inertia,-1,1);
            for(int i=0;i<masses.Length;i++)
            {
                // The main three volumes follow an oval. The changing depth
                // hands the highlight from one to the next as they pass.
                bool shoulder=i>=3;
                float side=i==3 ? -1 : 1;
                float a=shoulder ? t*1.83f+side*1.2f : t*1.37f+i*2.094395f;
                float x=shoulder ? side*(.66f+.36f*Mathf.Sin(a)) :
                    .43f*Mathf.Cos(a)+.13f*Mathf.Sin(.83f*t+i);
                float y=shoulder ? .87f+.19f*Mathf.Cos(a) : .52f+.51f*Mathf.Sin(a);
                float depth=.5f+.5f*Mathf.Cos(a+.57f*t+i*.87f);
                float width=Mathf.Lerp(torso.Hip,torso.Chest,y);
                x+=slosh.x*(.62f+y)+shear*(y-.45f);
                y+=slosh.y*(.54f-.29f*y)-shear*x*.088f;
                float radius=width*Settings.lobeSize*(shoulder ? .49f : .72f)*(.9f+.20f*depth);
                float lift=(shoulder ? .67f : .83f)*(.56f+.44f*depth);
                masses[i]=new Vector4(x*width,torso.chestHeight+(y-1)*torso.Height,1/radius,lift);
            }
        }

        public void Bind(Material field)
        {
            field.SetVectorArray(Id.Masses,masses);
            field.SetVector(Id.Roll,new Vector4(Settings.strength,Settings.surfacePush,Settings.pigmentDepth,Settings.currentFold));
            var slosh=Vector2.ClampMagnitude(offset*Settings.inertia,.48f);
            field.SetVector(Id.DyeFlow,new Vector4(phase,slosh.x,slosh.y,Mathf.Clamp(twist*Settings.inertia,-1,1)));
        }
    }
}
