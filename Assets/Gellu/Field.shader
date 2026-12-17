Shader "Gellu/Field"
{
    // Graphics.Blit binds each source through this property.
    Properties
    {
        [HideInInspector] _MainTex ("Cell atlas", 2D) = "black" {}
        [HideInInspector] _PressureMap ("Local paint pressure", 2D) = "black" {}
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
            float field(float2 p)
            {
                float d=10;
                [unroll] for(int i=0;i<SEGMENTS;i++)
                {
                    float2 a=p-_Bones[i].xy, b=_Bones[i].zw-_Bones[i].xy;
                    float4 profile=_Profiles[i];
                    float t=saturate((dot(a,b)+abs(a.x*b.y-a.y*b.x)*profile.w)*profile.z);
                    float e=length(a-b*t)-lerp(profile.x,profile.y,t);
                    float h=max(.055-abs(d-e),0);
                    d=min(d,e)-h*h/.22;
                }
                return d-_Rules.y;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p=i.pointXZ;
                float aa=max(.002,fwidth(p.y)*.75);
                [branch] if(_Preview>0) return float4(drawLiquid(float3(.021,.024,.030),p,aa),1);
                int kind=(int)_Rules.x;
                float t=_Stage.x;
                float scale=1/(1+.88*(1-t));
                float2 q=localPoint(p,_Hole);
                float d=field(q);
                float2 moving=localPoint((p-_Rail.xy)/scale,_Hole);
                float wallD=field(moving);
                float nearD=abs(wallD);
                if(kind==1 && wallD>0) nearD=abs(wallD-min(3,round(wallD/_Rules.w))*_Rules.w);
                float3 bg=float3(.009,.012,.018);
                float3 white=float3(.84,.87,.87);
                float3 c=bg;
                float2 box=abs(p-_Rail.xy)-float2(7.1,3.98)*scale;
                float edge=max(box.x,box.y);
                float inside=1-smoothstep(-aa,aa,edge);
                float borderLine=1-smoothstep(aa,aa*2,abs(edge));
                // Expanding plane with a thin projection of the opening at impact.
                // Faint depth frames show the rail independently of the cutting lines.
                [unroll] for(int j=1;j<=5;j++)
                {
                    float depth=(j-t)/5.0;
                    float2 frame=abs(p-_Rail.zw*depth*depth)-float2(7.1,3.98)/(1+.88*depth);
                    float railDistance=abs(max(frame.x,frame.y));
                    c+=float3(.045,.085,.11)*(1-smoothstep(aa,aa*2,railDistance))*sin(depth*3.14159);
                }
                c+=borderLine*.26+inside*.012;
                if(kind==2 || kind==4)
                {
                    float wall=kind==4 ? 1 : smoothstep(-aa,aa,wallD);
                    c=lerp(c,white*(.35+.65*t),inside*wall);
                }
                if(kind<3)
                {
                    float band=kind==2 ? .018 : _Rules.z;
                    float3 rim=abs(wallD)<band+aa ? white : white*.36;
                    c=lerp(c,rim,(1-smoothstep(band-aa,band+aa,nearD))*inside);
                    float3 guide=_FX.w>=.99999 ? float3(.09,1,.55) : float3(.23,.51,.59);
                    c=lerp(c,guide,1-smoothstep(.012,.012+aa,abs(d)));
                }
                if(kind==3 || kind<2)
                {
                    float r=length(moving);
                    c=lerp(c,float3(.12,1,.63),1-smoothstep(.18-aa,.18+aa,r));
                    c+=float3(.12,.55,.38)*(1-smoothstep(0,aa*2,abs(r-.25-.045*sin(_Time.y*5))));
                }

                if(_FX.x>0 && _Liquid.w<=0)
                {
                    float dye;
                    float4 patch=cutSurface(p,float3x3(1,0,0,0,1,0,0,0,1),dye);
                    c=drawCut(c,patch,dye,aa);
                }
                if(_Stage.w==1)
                {
                    // Final print. Each earned paint tier leaves a separate ring.
                    float2 impact=p-_Player.xy*.48;
                    float r=length(impact)/(.35+sqrt(_FX.z*.01)*.93);
                    float a=atan2(impact.y,impact.x);
                    r+=.07*sin(7*a)+.06*sin(13*a)+.035*sin(31*a);
                    float2 grid=impact*3;
                    float2 jitter=float2(hash21(floor(grid)+5),hash21(floor(grid)+13));
                    float drops=length(frac(grid)-.26-.48*jitter);
                    float dotSize=.23*hash21(floor(grid));
                    float mask=max(1-smoothstep(1,1.015,r),
                        step(drops,dotSize)*step(r,1.53)*step(.55,hash21(floor(grid))));
                    c=lerp(white,ink(floor(saturate(1-r)*(_FX.z*.01)+.001)),mask);
                }
                else if(_Liquid.w>0) c=drawLiquid(c,p,aa);
                return float4(c,1);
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
                    total+=2*weight;
                }
                // Lightly prefilter the fine channel used for cuts. The raw
                // stamp grid can otherwise show through on a moving diagonal.
                float2 fine=1.28*_BlurAxis*_MainTex_TexelSize.xy;
                float cover=.4*cell.r+.3*(tex2D(_MainTex,i.uv-fine).r+tex2D(_MainTex,i.uv+fine).r);
                return float4(cover,cell.g,sum/total);
            }
            ENDHLSL
        }
    }
}
