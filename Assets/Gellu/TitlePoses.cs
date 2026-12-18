using UnityEngine;

namespace Gellu
{
    // Each letter has a hip-to-crown spine, far and near legs, then far and
    // near arms. Knots use the two-unit-high study's page coordinates, depth
    // toward the viewer. All thickness comes from the player's body shape.
    internal static class TitlePoses
    {
        static readonly float[] Centers={ .88f,.80f,.78f,.83f,.94f };
        static readonly Vector3[][] Curves={
            // G, inverted curl
            new Vector3[] { new(.47f,.36f,0),new(.328f,.759f,0),new(.342f,1.087f,0),
                            new(.56f,1.47f,0),new(.776f,1.643f,.032f),new(.983f,1.732f,.094f) },
            new Vector3[] { new(.43f,.365f,-.145f),new(.83f,.155f,-.11f),new(1.14f,.132f,-.11f),
                            new(1.52f,.235f,-.1f),new(1.655f,.36f,-.09f) },
            new Vector3[] { new(.51f,.41f,.15f),new(.84f,.298f,.16f),new(1.13f,.25f,.16f),
                            new(1.461f,.321f,.13f),new(1.578f,.423f,.13f) },
            new Vector3[] { new(.712f,1.465f,-.18f),new(1.028f,1.579f,-.146f),new(1.342f,1.645f,-.1f),
                            new(1.516f,1.423f,-.106f),new(1.549f,1.109f,-.09f),new(1.45f,.971f,-.09f),
                            new(1.093f,.983f,-.09f) },
            new Vector3[] { new(.637f,1.507f,.252f),new(.997f,1.759f,.322f),new(1.393f,1.788f,.205f),
                            new(1.625f,1.586f,.148f),new(1.658f,1.196f,.121f),new(1.561f,1.12f,.094f),
                            new(1.19f,1.108f,.09f) },

            // E, split reach
            new Vector3[] { new(.355f,1.724f,0),new(.334f,1.279f,0),new(.348f,.883f,0),
                            new(.312f,.516f,.06f),new(.304f,.256f,.07f) },
            new Vector3[] { new(.33f,1.664f,-.125f),new(.921f,1.666f,-.12f),new(1.352f,1.698f,-.12f),
                            new(1.485f,1.639f,-.115f) },
            new Vector3[] { new(.33f,1.793f,.135f),new(.917f,1.817f,.13f),new(1.398f,1.862f,.125f),
                            new(1.542f,1.803f,.131f) },
            new Vector3[] { new(.432f,.777f,-.16f),new(.538f,.353f,-.115f),new(.707f,.156f,-.042f),
                            new(1.105f,.129f,0),new(1.418f,.125f,.01f),new(1.546f,.151f,0) },
            new Vector3[] { new(.344f,.947f,.27f),new(.851f,.971f,.22f),new(1.197f,.954f,.197f),
                            new(1.303f,.974f,.182f) },

            // L, seated
            new Vector3[] { new(.378f,1.698f,0),new(.343f,1.183f,0),new(.353f,.771f,0),
                            new(.362f,.449f,0),new(.403f,.249f,.02f) },
            new Vector3[] { new(.373f,1.667f,-.126f),new(.904f,1.671f,-.136f),new(1.30f,1.646f,-.136f),
                            new(1.394f,1.475f,-.136f) },
            new Vector3[] { new(.34f,1.78f,.135f),new(.914f,1.818f,.125f),new(1.389f,1.862f,.117f),
                            new(1.538f,1.735f,.11f) },
            new Vector3[] { new(.424f,.76f,-.20f),new(.744f,1.23f,-.189f),new(.705f,1.603f,-.165f),
                            new(.833f,1.648f,-.15f) },
            new Vector3[] { new(.363f,.824f,.303f),new(.187f,1.312f,.315f),new(.117f,1.818f,.252f),
                            new(.237f,1.907f,.231f) },

            // L, legs raised
            new Vector3[] { new(.327f,1.68f,0),new(.667f,1.66f,0),new(.948f,1.645f,0),
                            new(1.194f,1.634f,0),new(1.402f,1.632f,.018f) },
            new Vector3[] { new(.385f,1.65f,-.151f),new(.421f,.852f,-.113f),new(.433f,.251f,-.112f),
                            new(.547f,.137f,-.113f) },
            new Vector3[] { new(.303f,1.689f,.145f),new(.216f,.864f,.145f),new(.177f,.248f,.145f),
                            new(.299f,.098f,.143f) },
            new Vector3[] { new(.97f,1.617f,-.24f),new(.619f,1.79f,-.219f),new(.218f,1.844f,-.174f),
                            new(.127f,1.824f,-.172f) },
            new Vector3[] { new(.987f,1.637f,.264f),new(.63f,1.84f,.267f),new(.199f,1.899f,.208f),
                            new(.109f,1.872f,.17f) },

            // U, cradle
            new Vector3[] { new(1.293f,1.61f,0),new(.968f,1.694f,0),new(.588f,1.538f,0),
                            new(.335f,1.30f,0),new(.208f,1.072f,0) },
            new Vector3[] { new(1.31f,1.61f,-.135f),new(1.581f,1.16f,-.115f),new(1.603f,.821f,-.14f),
                            new(1.572f,.263f,-.14f),new(1.455f,.130f,-.14f) },
            new Vector3[] { new(1.271f,1.602f,.132f),new(1.652f,1.251f,.152f),new(1.757f,.828f,.15f),
                            new(1.757f,.251f,.15f),new(1.658f,.095f,.15f) },
            new Vector3[] { new(.55f,1.494f,-.189f),new(.243f,.789f,-.126f),new(.184f,.244f,-.099f),
                            new(.172f,.116f,-.10f) },
            new Vector3[] { new(.586f,1.514f,.262f),new(.463f,.823f,.273f),new(.414f,.261f,.182f),
                            new(.37f,.132f,.18f) },
        };

        // Uniform Catmull-Rom, with the endpoints held for rounded tips.
        internal static bool HasShortTip(int letter,int part) => Curves[letter*5+part].Length==4;

        static Vector3 Curve(Vector3[] knots,float t)
        {
            int end=knots.Length-1;
            float u=t*end;
            int i=Mathf.Min((int)u,end-1);
            u-=i;
            Vector3 a=knots[Mathf.Max(0,i-1)], b=knots[i], c=knots[i+1], d=knots[Mathf.Min(end,i+2)];
            return b+.5f*u*((c-a)+u*((2*a-5*b+4*c-d)+u*(3*(b-c)+d-a)));
        }

        // A slow slip, a quick catch and a small settling rebound. Stagger the
        // large gestures so only one letter competes for attention at a time.
        static readonly float[] Start={ 9.7f,6.5f,15.65f,3.35f,12.7f };
        static float Gesture(int letter,float time)
        {
            float s=Mathf.Repeat(time-Start[letter],17.5f);
            if(s>=1.6f) return 0;
            if(s<.75f) return Mathf.SmoothStep(0,1,s/.75f);
            if(s<1.04f) return Mathf.SmoothStep(1,-.18f,(s-.75f)/.29f);
            if(s<1.27f) return Mathf.SmoothStep(-.18f,.055f,(s-1.04f)/.23f);
            return Mathf.SmoothStep(.055f,0,(s-1.27f)/.33f);
        }

        internal static Vector3 Sample(int letter,int part,float t,float time,float life)
        {
            t=Mathf.Clamp01(t);
            var chain=Curves[5*letter+part];
            var p=Curve(chain,t);
            p.x-=Centers[letter];
            p.y=1-p.y;
            if(life<=0) return p;

            bool leg=part==1 || part==2;
            float phase=time*(1.66f+.137f*letter)+letter*2.3f;
            float breath=Mathf.Sin(phase)*life;
            float tip=t*t;
            float twitch=life*tip*Mathf.Sin(phase*1.53f+.48f*part-1.9f*t);
            float beat=Gesture(letter,time-.075f*t)*life;
            float reach=tip*beat;

            p.y+=.012f*breath*(p.y+.7f)+.013f*twitch;
            p.z+=.023f*twitch;

            switch(letter)
            {
                case 0: // Curl the feet and hook towards each other, keeping the G open.
                    if(leg) p.y-=.095f*reach;
                    if(part>=3) { p.x-=.072f*reach; p.y+=.067f*reach; }
                    break;
                case 1: // Reach with the middle bar while the upper arm lifts.
                    if(part==4) { p.x+=.135f*reach; p.y-=.066f*reach; }
                    if(part==3) p.y+=.054f*reach;
                    break;
                case 2: // Dip the head to glance at a flexing pair of toes.
                    if(part==0) { p.x+=.094f*reach; p.y-=.058f*reach; }
                    if(leg) p.y+=.103f*reach+.014f*twitch;
                    break;
                case 3: // Roll both legs about their hip sockets, letting the knees trail.
                    if(leg)
                    {
                        float angle=(.20f+.048f*t)*beat+.019f*breath;
                        var hip=new Vector2(chain[0].x-Centers[letter],1-chain[0].y);
                        var delta=new Vector2(p.x,p.y)-hip;
                        var end=hip+Silhouette.Rotate(delta,-angle*Mathf.Rad2Deg);
                        p.x=end.x;
                        p.y=end.y;
                    }
                    if(part==0) p.y+=.078f*reach;
                    break;
                case 4: // Draw hands and feet in, then let the cradle spring open.
                    if(part!=0) p.x+=(leg ? -1 : 1)*(.13f*reach+.028f*tip*breath);
                    else p.y+=.054f*reach;
                    break;
            }
            return p;
        }
    }
}
