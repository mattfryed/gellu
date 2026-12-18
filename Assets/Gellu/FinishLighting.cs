using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Gellu
{
    // The finish is drawn inside the course quad. Its relief needs the same
    // scene light data in the game camera and the offscreen Studio material.
    public static class FinishLighting
    {
        static readonly Vector3 Position=new Vector3(-3.35f,6.2f,3.3f);
        static readonly Color Tint=new Color(1,.965f,.92f);
        const float Range=23, Strength=.70f;
        static readonly int KeyPosition=Shader.PropertyToID("_KeyPosition"),
            KeyColor=Shader.PropertyToID("_KeyColor"), KeyCone=Shader.PropertyToID("_KeyCone"),
            KeyShadow=Shader.PropertyToID("_KeyShadow");

        public static Light Create(Scene scene)
        {
            var source=new GameObject("Finish Light");
            if(source.scene!=scene) SceneManager.MoveGameObjectToScene(source,scene);
            source.transform.position=Position;
            source.transform.rotation=Quaternion.LookRotation(-Position,Vector3.forward);
            var light=source.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=Range;
            light.color=Tint;
            light.intensity=1;
            light.shadows=LightShadows.Soft;
            light.shadowStrength=Strength;
            // The procedural relief has its own map. A point light would
            // otherwise reserve six high resolution faces in the URP atlas.
            if(Application.isPlaying)
                light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier=
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            return light;
        }

        public static bool Supported(LightType type) =>
            type==LightType.Point || type==LightType.Spot || type==LightType.Directional;

        public static void Bind(Material field,Light light,float radius,float fill)
        {
            // An unassigned edit-mode preview uses the exact runtime defaults
            // without creating a scene object or dirtying the user's scene.
            var type=light ? light.type : LightType.Point;
            Vector3 forward=light ? light.transform.forward : -Position.normalized;
            Vector3 p=light ? light.transform.position : Position;
            float range=light ? light.range : Range;
            var color=light ? light.color.linear : Tint.linear;
            float shadow=light ? light.shadowStrength : Strength;
            float outer=-2, coneScale=0;
            if(light)
            {
                if(light.useColorTemperature)
                    color*=Mathf.CorrelatedColorTemperatureToRGB(light.colorTemperature);
                color*=light.intensity;
                if(light.shadows==LightShadows.None) shadow=0;
                if(light.shadows!=LightShadows.Soft) radius=0;
                if(!light.enabled || !light.gameObject.activeInHierarchy || !Supported(type))
                {
                    shadow=0;
                    color=Color.black;
                }
                if(type==LightType.Spot)
                {
                    outer=Mathf.Cos(light.spotAngle*.5f*Mathf.Deg2Rad);
                    float inner=Mathf.Cos(light.innerSpotAngle*.5f*Mathf.Deg2Rad);
                    coneScale=1/Mathf.Max(.00001f,inner-outer);
                }
            }
            // The printed wall occupies XZ and rises along +Y toward the eye.
            bool sun=type==LightType.Directional;
            if(sun) p=-forward;
            field.SetVector(KeyPosition,new Vector4(p.x,p.z,p.y,sun ? 0 : 1/Mathf.Max(.0001f,range*range)));
            field.SetVector(KeyColor,color);
            field.SetVector(KeyCone,new Vector4(forward.x,forward.z,forward.y,outer));
            field.SetVector(KeyShadow,new Vector4(radius,shadow,fill,coneScale));
        }
    }
}
