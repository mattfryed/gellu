using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class TunnelLighting
    {
        [Tooltip("Radius shared by the tunnel, porcelain walls and finish in wall units.")]
        [Range(.25f,3.8f)] public float cornerRadius=1.45f;
        [Tooltip("Soft shadow along the four rounded corners of the tunnel.")]
        [Range(0,2)] public float cornerShadow=1;
        [Tooltip("Intensity of the tunnel light, including reflections on the porcelain and Gellu.")]
        [Range(0,2)] public float brightness=1;
        [Tooltip("Light from the four tunnel surfaces on Gellu and loose paint in Perspective. Zero restores studio lighting. One uses the walls alone. Higher values brighten them.")]
        [Range(0,2)] public float bodyReflection=1;
        [Tooltip("Strength of the moving wall highlights on wet paint. Zero leaves the soft directional lighting.")]
        [Range(0,2)] public float bodyGloss=1;
        [Tooltip("How far the color at a divider spreads along the tunnel.")]
        [Range(.2f,2.5f)] public float glowWidth=1;
        [Tooltip("How much tunnel color reflects onto the porcelain near its perimeter.")]
        [Range(0,2)] public float wallBounce=1;
        [Tooltip("Contact shadow on both sides of the joint between a divider and the tunnel.")]
        [Range(0,2)] public float jointShadow=1;
        [Tooltip("Light cast by nearby tubes onto the sides, ceiling and floor. Also follows Neon Color and Glow.")]
        [Range(0,2)] public float neonSpill=1;
        [Tooltip("Darken distant surfaces and soften contrast beyond Gellu. Zero clears the air.")]
        [Range(0,2)] public float distanceFog=1;
        [Tooltip("Seconds per color. Zero holds each section's initial color.")]
        [Range(0,20)] public float cycleSeconds=6;
        [ColorUsage(false)] public Color[] palette={
            new Color32(253,131,131,255), new Color32(44,193,235,255),
            new Color32(235,94,175,255), new Color32(70,211,198,255),
            new Color32(203,141,250,255), new Color32(56,142,238,255),
            new Color32(100,114,223,255), new Color32(144,98,227,255)
        };

        static readonly int Params=Shader.PropertyToID("_TunnelParams");
        static readonly int Shade=Shader.PropertyToID("_TunnelShade");
        static readonly int Colors=Shader.PropertyToID("_TunnelColors");
        static readonly int Body=Shader.PropertyToID("_TunnelBody");
        static readonly int Rim=Shader.PropertyToID("_TunnelRim");
        readonly Vector4[] colors=new Vector4[7];
        int[] order;
        int lastSeed;

        // Shuffle indices only. Live edits to a swatch don't restart the
        // cycle, and light never consumes randomness from the course.
        void Shuffle(int seed,int count)
        {
            if(order!=null && order.Length==count && lastSeed==seed) return;
            lastSeed=seed;
            order=new int[count];
            var random=new System.Random(seed);
            for(int i=0;i<count;i++)
            {
                int pick=random.Next(i+1);
                order[i]=order[pick];
                order[pick]=i;
            }
        }

        Color Swatch(int section,int step)
        {
            // Visit every offset once in shuffled order. Each section
            // traverses the palette without repeating a neighbor's color
            // at the same step, even across the last-to-first transition.
            int shift=order[step%order.Length]-order[0]+order.Length;
            return palette[order[(section+shift)%order.Length]];
        }

        Vector4 Light(int section,float phase)
        {
            if(order.Length==0) return ((Color)new Color32(100,114,223,255)).linear;
            int step=Mathf.FloorToInt(phase);
            // Stagger the crossfades slightly, keeping adjacent chambers
            // one swatch apart even as a wall passes the camera.
            float start=.24f+.16f*Mathf.Sin(section*2.4f);
            float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,1,phase-step));
            return Color.Lerp(Swatch(section,step),Swatch(section,step+1),mix).linear;
        }

        public void Bind(Material field,Target[] course,int index,Gate kind,int seed,float seconds,
                         float progress=0,int startIndex=0)
        {
            Shuffle(seed,palette?.Length ?? 0);
            float phase=cycleSeconds>0 ? seconds/Mathf.Max(.1f,cycleSeconds) : 0;
            int section=0;
            if(course!=null)
                for(int j=0;j<index;j++) if(course[j].kind==Gate.Solid) section++;
            colors[5]=Light(Mathf.Max(0,section-1),phase);
            colors[0]=Light(section,phase);
            // Match _GateFrames. Each slot stores the incident light.
            // The extra slot supplies the view through the last aperture.
            for(int i=0;i<4;i++)
            {
                Gate gate=i==0 ? kind : Gate.Outline;
                if(course!=null && index+i<course.Length) gate=course[index+i].kind;
                colors[i+1]=gate==Gate.Solid || gate==Gate.Finish ? Light(++section,phase) : colors[i];
            }
            colors[6]=Light(section+1,phase);
            field.SetVector(Params,new Vector4(cornerRadius,brightness,glowWidth,distanceFog));
            field.SetVector(Shade,new Vector4(cornerShadow,wallBounce,jointShadow,neonSpill));
            field.SetVectorArray(Colors,colors);

            // As the back of the figure enters the next room, the front
            // still faces the old one. Use the same signed distance on
            // either side of a divider, including the frame it changes slots.
            Vector4 front=colors[0],rim=front;
            if(course!=null)
            {
                bool entering=progress>=.5f && kind==Gate.Solid;
                bool leaving=progress<.5f && index>startIndex && course[index-1].kind==Gate.Solid;
                if(entering || leaving)
                {
                    float depth=entering ? progress-1 : progress;
                    float width=Mathf.Clamp(.28f*glowWidth,.1f,.48f);
                    Vector4 from=entering ? colors[0] : colors[5];
                    Vector4 to=entering ? colors[1] : colors[0];
                    front=Vector4.Lerp(from,to,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.5f*width,width,depth)));
                    rim=Vector4.Lerp(from,to,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-width,.5f*width,depth)));
                }
            }
            // Keep the lighting mode independent of exposure. Dimming the
            // tunnel to black must not bring the two studio lights back.
            front.w=bodyReflection;
            rim.w=bodyGloss;
            field.SetVector(Body,front);
            field.SetVector(Rim,rim);
        }
    }
}
