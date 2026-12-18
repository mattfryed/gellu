using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class ObstacleMaterials
    {
        [Header("Neon tubes")]
        [Tooltip("Color of the gas inside outline and echo gates.")]
        [ColorUsage(false)] public Color neonColor=new Color32(255,56,97,255);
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

        [Header("Perspective")]
        [Tooltip("Defocus on neon tubes between Gellu and the lens. Zero keeps the glass sharp. Porcelain openings stay sharp as they expand.")]
        [Range(0,2)] public float foregroundBlur=1;

        static class Id
        {
            public static readonly int Neon=Shader.PropertyToID("_Neon"),
                Enamel=Shader.PropertyToID("_Enamel"),
                FinishParams=Shader.PropertyToID("_FinishParams");
        }

        public void Bind(Material field)
        {
            var gas=neonColor.linear;
            var ceramic=porcelainColor.linear;
            field.SetVector(Id.Neon,new Vector4(gas.r,gas.g,gas.b,glow));
            field.SetVector(Id.Enamel,new Vector4(ceramic.r,ceramic.g,ceramic.b,glaze));
            field.SetVector(Id.FinishParams,new Vector4(glassReflection,wallThickness,bevel,foregroundBlur));
        }
    }
}
