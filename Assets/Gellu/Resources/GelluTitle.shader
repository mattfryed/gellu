Shader "Hidden/Gellu/Title"
{
    Properties
    {
        [HideInInspector] _MainTex ("Cell atlas", 2D) = "black" {}
        [HideInInspector] _PrintDistance ("Impact distance", 2D) = "white" {}
        [HideInInspector] _GelluType ("Finish lettering distance", 2D) = "white" {}
        [HideInInspector] _PressureMap ("Local paint pressure", 2D) = "black" {}
        [HideInInspector] _Sections ("Exposed and healing paint", 2D) = "black" {}
        [HideInInspector] _MaterialCells ("Material coordinates", 2D) = "black" {}
        [HideInInspector] _CutCells ("Removed material coordinates", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Title
            #include "UnityCG.cginc"

            Texture2D _Orange, _Yellow, _Mint, _Blue, _Pink;
            SamplerState sampler_linear_clamp;
            float4 _Frames[5], _Colors[5], _TitleScreen, _TitleStage;

            // Each offscreen surface uses premultiplied coverage. The
            // surrounding field stays transparent during the tunnel reveal.
            float4 letter(float2 p,int i)
            {
                float2 uv=(p-_Frames[i].xy)*_Frames[i].z+.5;
                if(any(abs(uv-.5)>.5)) return 0;
                if(i==0) return _Orange.SampleLevel(sampler_linear_clamp,uv,0);
                if(i==1) return _Yellow.SampleLevel(sampler_linear_clamp,uv,0);
                if(i==2) return _Mint.SampleLevel(sampler_linear_clamp,uv,0);
                if(i==3) return _Blue.SampleLevel(sampler_linear_clamp,uv,0);
                return _Pink.SampleLevel(sampler_linear_clamp,uv,0);
            }

            float4 Title(v2f_img input) : SV_Target
            {
                float2 p=(2*input.uv-1)*_TitleScreen.xy;
                float launch=_TitleStage.y, size=_TitleStage.z;
                float2 room=abs(p/size-float2(0,.226))-float2(3.89,.69);
                float dRoom=length(max(room,0))+min(max(room.x,room.y),0);
                float3 bg=float3(.0036,.0031,.015)+float3(.007,.009,.039)*exp(-.60*max(0,dRoom));
                bg+=float3(.003,.003,.011)*exp(-1.9*abs(dRoom-.72));
                float noise=frac(sin(dot(floor(input.uv*_ScreenParams.xy),float2(37.1,91.7)))*4391.52);
                bg+=.0009*(noise-.5);
                float4 body=0;
                float4 pooled=0, lead=0;
                [unroll] for(int i=0;i<5;i++)
                {
                    float2 offset=(p-_Frames[i].xy)/size;
                    bg+=.005*_Colors[i].rgb*exp(-1.36*dot(offset,offset));
                    if(i>0 && _TitleStage.w>=1) continue;
                    float4 c=letter(p,i);
                    if(i==0) lead=c;
                    // Let the dyes mingle locally when the five volumes close.
                    float w=exp(-4*dot(offset,offset));
                    pooled+=w*c;
                    body=body*(1-c.a)+c;
                }
                float join=smoothstep(.35,.53,launch)*(1-smoothstep(.62,.79,launch));
                body.rgb=lerp(body.rgb,pooled.rgb*(body.a/max(.001,pooled.a)),join*smoothstep(.001,.01,pooled.a));
                // One moving surface uncoils from the pool. Retaining all
                // five here would give the hands five different contours.
                body=lerp(body,lead,_TitleStage.w);
                float backdrop=1-smoothstep(.585,.984,launch);
                float reveal=smoothstep(.907,1.02,launch);
                return float4(bg,1)*backdrop*(1-body.a)+body*(1-reveal);
            }
            ENDHLSL
        }

        UsePass "Gellu/Field/DENSITY"

        Pass
        {
            Name "Performer"
            Tags { "LightMode"="GelluPerformer" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Performer
            #include "UnityCG.cginc"
            #include "../LiquidField.hlsl"

            float4 Performer(v2f_img input) : SV_Target
            {
                float2 offset=(input.uv-.5)/_AtlasScale;
                float2 p=offset+_Player.xy;
                float aa=max(.002,.75*fwidth(p.y));
                float2 local=localPoint(p,_Player);
                float4 c=0;
                if(all(abs(local)<3.13)) c=skinOver(c,local,float4(0,0,0,1),0,aa,0,clearRay);
                return dropsOver(c,p,aa,float3x3(1,0,0,0,1,0,0,0,1),clearRay);
            }
            ENDHLSL
        }
    }
}
