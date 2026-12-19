using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class ObstacleMaterials
    {
        [Header("Neon tubes")]
        [Tooltip("Tube and guidance color in practice and before the first solid wall.")]
        [ColorUsage(false)] public Color neonColor=new Color32(255,56,97,255);
        [Tooltip("Tube and guidance colors after each solid wall, in course order. The sequence wraps to Neon Color. Clear this list for a single color.")]
        [ColorUsage(false)] public Color[] neonSectionColors={
            new Color32(30,242,255,255), new Color32(255,197,44,255),
            new Color32(167,101,255,255), new Color32(68,255,172,255),
            new Color32(255,103,47,255), new Color32(81,138,255,255),
            new Color32(255,67,219,255), new Color32(195,255,78,255)
        };
        [Tooltip("Strength of the halo around the luminous core.")]
        [Range(0,2)] public float glow=1;
        [Tooltip("Strength of reflections on the round glass casing.")]
        [Range(0,2)] public float glassReflection=1;

        [Header("Porcelain walls")]
        [Tooltip("Color of the fired porcelain beneath the glaze.")]
        [ColorUsage(false)] public Color porcelainColor=new Color32(255,246,230,255);
        [Tooltip("Depth of the wall visible through the opening. The cutting plane stays fixed.")]
        [Range(.1f,1)] public float wallThickness=.48f;
        [Tooltip("Width of the rounded edge around the cutout.")]
        [Range(.03f,.25f)] public float bevel=.135f;
        [Tooltip("Strength of highlights on the enamel finish.")]
        [Range(0,2)] public float glaze=1;

        [Header("Goop pickups")]
        [Tooltip("Visual size of the floating goop. The collection point stays at its center.")]
        [Range(.65f,1.6f)] public float pickupSize=1;
        [Tooltip("How far the lobes lift, stretch and settle around the core.")]
        [Range(0,1.6f)] public float pickupMotion=1;
        [Tooltip("Speed of pickup movement and of the ink drifting through pickups and initials. Zero stops that drift while letters can still be thrown.")]
        [Range(0,2)] public float pickupSpeed=1;
        [Tooltip("How much lobe travel and tempo vary between pickups. Zero gives them the same amplitude and speed.")]
        [Range(0,1.5f)] public float motionVariation=1;
        [Tooltip("How far the ink twists and slides through each pickup and initial. The outer shapes move independently.")]
        [Range(0,2)] public float colorSwirl=1;
        [Tooltip("Pearly color shift over the curves of pickups and initials. Uses Base Ink and all four layer inks.")]
        [Range(0,2)] public float iridescence=1;

        [Header("Perspective")]
        [Tooltip("Defocus on passing glass and missed pickups. Zero keeps both sharp. The porcelain rim follows its expanding opening in focus.")]
        [Range(0,2)] public float foregroundBlur=1;

        [Header("Clean pass")]
        [Tooltip("Brief light from the passed neon glass or the porcelain opening.")]
        [Range(0,2)] public float discharge=1;
        [Tooltip("Visual compression, rebound and pigment movement. Leaves collision and scoring unchanged.")]
        [Range(0,2)] public float passRebound=1;
        [Tooltip("Intensity of the traveling light on the tunnel and its reflection in the goop.")]
        [Range(0,2)] public float tunnelWave=1;

        static class Id
        {
            public static readonly int Neon=Shader.PropertyToID("_Neon"),
                NeonPanels=Shader.PropertyToID("_NeonPanels"),
                Enamel=Shader.PropertyToID("_Enamel"),
                PickupLook=Shader.PropertyToID("_PickupLook"),
                PickupFlow=Shader.PropertyToID("_PickupFlow"),
                PassLight=Shader.PropertyToID("_PassLight"),
                PassMotion=Shader.PropertyToID("_PassMotion"),
                FinishParams=Shader.PropertyToID("_FinishParams");
        }

        readonly Vector4[] neonPanels=new Vector4[4];

        Vector4 Neon(int section)
        {
            int swatch=section%(1+(neonSectionColors?.Length ?? 0));
            var gas=(swatch==0 ? neonColor : neonSectionColors[swatch-1]).linear;
            return new Vector4(gas.r,gas.g,gas.b,glow);
        }

        // A wall's guide belongs to its approach side. Advance the color
        // only after crossing it, independently of the tunnel's color clock.
        void BindNeon(Material field,Target[] course,int index)
        {
            int count=course?.Length ?? 0;
            index=Mathf.Clamp(index,0,count);
            int section=0;
            for(int i=0;i<index;i++)
                if(course[i].kind==Gate.Solid) section++;
            var gas=Neon(section);
            field.SetVector(Id.Neon,gas);

            // Match FlightPath's three upcoming panels and departing panel.
            neonPanels[3]=index>0 && course[index-1].kind==Gate.Solid ? Neon(section-1) : gas;
            for(int i=0;i<3;i++)
            {
                if(index+i<count && course[index+i].kind==Gate.Solid) gas=Neon(++section);
                neonPanels[i]=gas;
            }
            field.SetVectorArray(Id.NeonPanels,neonPanels);
        }

        public void Bind(Material field,int gateIndex=0,int seed=0,Target[] course=null,CleanPass pass=default)
        {
            BindNeon(field,course,gateIndex);
            var light=neonPanels[3];
            light.w=pass.flash*discharge;
            field.SetVector(Id.PassLight,light);
            field.SetVector(Id.PassMotion,new Vector4(pass.core*passRebound,pass.tips*passRebound,
                                                     pass.depth,pass.wave*tunnelWave));
            var ceramic=porcelainColor.linear;
            field.SetVector(Id.Enamel,new Vector4(ceramic.r,ceramic.g,ceramic.b,glaze));
            field.SetVector(Id.PickupLook,new Vector4(pickupSize,pickupMotion,pickupSpeed,iridescence));
            // Keep the run offset exactly representable as a float without
            // advancing the course or tunnel palette random generators.
            float offset=(unchecked((uint)seed*2654435769u)>>8)*(1f/16777216f);
            field.SetVector(Id.PickupFlow,new Vector4(motionVariation,colorSwirl,gateIndex,offset));
            field.SetVector(Id.FinishParams,new Vector4(glassReflection,wallThickness,bevel,foregroundBlur));
        }
    }
}
