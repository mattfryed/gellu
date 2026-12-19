Shader "Hidden/Gellu/Studio"
{
    Properties
    {
        [HideInInspector] _MainTex ("Cell atlas", 2D) = "black" {}
        [HideInInspector] _GuideMap ("Dashed opening distance", 2D) = "black" {}
        [HideInInspector] _FilmHeight ("Wet relief in wall space", 2D) = "black" {}
        [HideInInspector] _PrintDistance ("Impact distance", 2D) = "white" {}
        [HideInInspector] _GelluType ("Finish lettering distance", 2D) = "white" {}
        [HideInInspector] _PressureMap ("Local paint pressure", 2D) = "black" {}
        [HideInInspector] _Sections ("Exposed and healing paint", 2D) = "black" {}
        [HideInInspector] _MaterialCells ("Material coordinates", 2D) = "black" {}
        [HideInInspector] _CutCells ("Removed material coordinates", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Studio
            #include "UnityCG.cginc"
            #include "../LiquidField.hlsl"
            #include "../CourseView.hlsl"
            #include "../SplatSignature.hlsl"
            float4x4 _StudioRotation;
            float4 _View;
            #include "../StudioVolume.hlsl"

            float4 Studio(v2f_img i) : SV_Target
            {
                float2 p=(i.uv*2-1)*_View.xy;
                float aa=max(.002,fwidth(p.y)*.75);
                [branch] if(_View.w>0)
                {
                    float4 result=drawCourse(p,aa);
                    [branch] if(_Stage.w>0 && _Signing.w>0)
                        result.rgb=signWall(result.rgb,p,aa);
                    return result;
                }
                float3 bg=float3(.021,.024,.030);
                float3 volume=0;
                [branch] if(_View.z>0)
                {
                    volume=studioVolume(bg,p,aa);
                    if(_View.z>=1) return float4(volume,1);
                }
                return float4(lerp(drawLiquid(bg,p,aa),volume,_View.z),1);
            }
            ENDHLSL
        }
        UsePass "Gellu/Field/DENSITY"
        UsePass "Gellu/Field/PRINTHEIGHT"
    }
}
