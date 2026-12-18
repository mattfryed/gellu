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

        [Header("Goop pickups")]
        [Tooltip("Visual size of the floating goop. The collection point stays at its center.")]
        [Range(.65f,1.6f)] public float pickupSize=1;
        [Tooltip("How far the lobes lift, stretch and settle around the core.")]
        [Range(0,1.6f)] public float pickupMotion=1;
        [Tooltip("Overall speed of the pickup undulation and color drift. Zero freezes both.")]
        [Range(0,2)] public float pickupSpeed=1;
        [Tooltip("How much lobe travel and tempo vary between pickups. Zero gives them the same amplitude and speed.")]
        [Range(0,1.5f)] public float motionVariation=1;
        [Tooltip("How far the ink currents twist and slide over each blob, independently of lobe movement.")]
        [Range(0,2)] public float colorSwirl=1;
        [Tooltip("Amount of pearly color shift across curved surfaces. Uses Base Ink and all four layer inks.")]
        [Range(0,2)] public float iridescence=1;

        [Header("Perspective")]
        [Tooltip("Defocus on neon tubes between Gellu and the lens. Zero keeps the glass sharp. Porcelain openings stay sharp as they expand.")]
        [Range(0,2)] public float foregroundBlur=1;

        static class Id
        {
            public static readonly int Neon=Shader.PropertyToID("_Neon"),
                Enamel=Shader.PropertyToID("_Enamel"),
                PickupLook=Shader.PropertyToID("_PickupLook"),
                PickupFlow=Shader.PropertyToID("_PickupFlow"),
                FinishParams=Shader.PropertyToID("_FinishParams");
        }

        public void Bind(Material field,int gateIndex=0,int seed=0)
        {
            var gas=neonColor.linear;
            var ceramic=porcelainColor.linear;
            field.SetVector(Id.Neon,new Vector4(gas.r,gas.g,gas.b,glow));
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
