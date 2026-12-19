using UnityEngine;

namespace Gellu
{
    // A visual sample on the course clock. After contact the next gate's
    // elapsed time is also the age of the preceding gate's response.
    public readonly struct CleanPass
    {
        public readonly float flash, core, tips, depth, wave;

        CleanPass(float flash,float core,float tips,float depth,float wave)
        {
            this.flash=flash;
            this.core=core;
            this.tips=tips;
            this.depth=depth;
            this.wave=wave;
        }

        // A player can miss an outline entirely without losing any paint.
        public static bool Qualifies(Gate kind,bool aligned) =>
            aligned && (kind==Gate.Outline || kind==Gate.Echo || kind==Gate.Solid);

        static float Rebound(float t)
        {
            if(t<.065f) return Mathf.SmoothStep(-.018f,.053f,t/.065f);
            if(t<.175f) return Mathf.SmoothStep(.053f,-.017f,(t-.065f)/.110f);
            if(t<.30f) return Mathf.SmoothStep(-.017f,.006f,(t-.175f)/.125f);
            return Mathf.SmoothStep(.006f,0,(t-.30f)/.22f);
        }

        public static CleanPass Sample(Target next,float elapsed,bool aligned,bool cleared,FlightCamera lens)
        {
            if(cleared && elapsed<.60f)
            {
                float flash=Mathf.SmoothStep(1,0,(elapsed-.025f)/.275f);
                float wave=Mathf.SmoothStep(0,1,(elapsed-.09f)/.055f)
                          *Mathf.SmoothStep(1,0,(elapsed-.34f)/.26f);
                // The pulse starts on the passed plane. Subtract camera
                // travel so the crest moves in the tunnel's frame.
                float depth=lens.GateSpacing*(2*Mathf.Max(0,elapsed-.09f)-elapsed/next.seconds);
                return new CleanPass(flash,Rebound(elapsed),Rebound(elapsed-.049f),depth,wave);
            }
            float remaining=next.seconds-elapsed;
            if(remaining>=.08f || !Qualifies(next.kind,aligned)) return default;
            float squeeze=Mathf.SmoothStep(-.018f,0,remaining/.08f);
            return new CleanPass(0,squeeze,squeeze,0,0);
        }
    }
}
