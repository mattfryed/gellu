Shader "Gellu/Field"
{
    // Graphics.Blit binds each source through this property.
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
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 pointXZ : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                o.pointXZ = world.xz;
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            // Gellu fragment
            #include "LiquidField.hlsl"
            #include "CourseView.hlsl"
            #include "SplatSignature.hlsl"
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p=i.pointXZ;
                float aa=max(.002,fwidth(p.y)*.75);
                [branch] if(_Preview>0) return float4(drawLiquid(float3(.021,.024,.030),p,aa),1);
                float4 result=drawCourse(p,aa);
                [branch] if(_Stage.w>0 && _Signing.w>0)
                    result.rgb=signWall(result.rgb,p,aa);
                return result;
            }
            ENDHLSL
        }

        // Explicit blit only. Keep fine coverage and pigment rank in RG.
        // A pair of Gaussians rounds the contour (B) and estimates volume (A).
        Pass
        {
            Name "Density"
            Tags { "LightMode"="GelluDensity" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Density
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _BlurAxis;

            float4 Density(v2f_img i) : SV_Target
            {
                float4 cell=tex2D(_MainTex,i.uv);
                float2 sum=lerp(cell.ba,cell.rr,_BlurAxis.x);
                float order=cell.g;
                float2 total=1;
                // Pair adjacent taps with bilinear sampling. The first pass
                // reads raw coverage, the second reads the two horizontal sums.
                [unroll] for(int j=0;j<12;j++)
                {
                    float offset=1.5+2*j;
                    float2 weight=2*exp(-.5*offset*offset/float2(3.5*3.5,8.4*8.4));
                    float2 delta=offset*_BlurAxis*_MainTex_TexelSize.xy;
                    float4 pair=tex2D(_MainTex,i.uv-delta)+tex2D(_MainTex,i.uv+delta);
                    sum+=weight*lerp(pair.ba,pair.rr,_BlurAxis.x);
                    order+=weight.x*pair.g;
                    total+=2*weight;
                }
                // Lightly prefilter the fine channel used for cuts. The raw
                // stamp grid can otherwise show through on a moving diagonal.
                float2 fine=1.28*_BlurAxis*_MainTex_TexelSize.xy;
                float cover=.4*cell.r+.3*(tex2D(_MainTex,i.uv-fine).r+tex2D(_MainTex,i.uv+fine).r);
                // G is premultiplied by coverage. Normalize after both axes
                // so empty texels never turn into a ring of fresh paint.
                order/=lerp(max(.0001,sum.x),total.x,_BlurAxis.x);
                return float4(cover,order,sum/total);
            }
            ENDHLSL
        }

        // One wall-space height field for all receivers. Explicit blit only.
        Pass
        {
            Name "PrintHeight"
            Tags { "LightMode"="GelluPrintHeight" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Height
            // This pass uses the letter and footprint SDFs without _Body.
            #define sampler_Body sampler_linear_clamp
            #include "UnityCG.cginc"
            #include "LiquidField.hlsl"
            #include "CourseView.hlsl"
            float2 Height(v2f_img input) : SV_Target
            {
                return printHeight((input.uv-.5)*filmSpan);
            }
            ENDHLSL
        }
    }
}
