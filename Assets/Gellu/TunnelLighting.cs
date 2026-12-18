using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class TunnelLighting
    {
        [Tooltip("Radius shared by the tunnel, porcelain walls and finish in wall units.")]
        [Range(.25f,3.8f)] public float cornerRadius=2.25f;
        [Tooltip("Intensity of the light on the tunnel and reflected in the porcelain.")]
        [Range(0,2)] public float brightness=1;
        [Tooltip("How far the color at a divider spreads along the tunnel.")]
        [Range(.2f,2.5f)] public float glowWidth=1;
        [Tooltip("Seconds per color. Zero holds each section's initial color.")]
        [Range(0,20)] public float cycleSeconds=6;
        [ColorUsage(false)] public Color[] palette={
            new Color32(253,131,131,255), new Color32(44,193,235,255),
            new Color32(235,94,175,255), new Color32(70,211,198,255),
            new Color32(203,141,250,255), new Color32(56,142,238,255),
            new Color32(100,114,223,255), new Color32(144,98,227,255)
        };

        static readonly int Params=Shader.PropertyToID("_TunnelParams");
        static readonly int Colors=Shader.PropertyToID("_TunnelColors");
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

        public void Bind(Material field,Target[] course,int index,Gate kind,int seed,float seconds)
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
            field.SetVector(Params,new Vector4(cornerRadius,brightness,glowWidth,0));
            field.SetVectorArray(Colors,colors);
        }
    }
}
