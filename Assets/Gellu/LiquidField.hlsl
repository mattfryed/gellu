Texture2D _Body, _Debris;
SamplerState sampler_Body;
#define SEGMENTS 24
float4 _Bones[SEGMENTS], _Profiles[SEGMENTS], _Player, _Hole, _Mark, _Rules, _FX, _Stage, _Rail;
float4 _Liquid, _Wind, _BaseInk, _Beads[4], _Anchors[4], _Drops[6];
float _Crease, _HasCuts, _AtlasScale, _Preview;
float4 _Masses[5], _Roll;
float2 localPoint(float2 p, float4 frame)
{
    float2 d=p-frame.xy;
    return float2(dot(d,frame.zw),dot(d,float2(-frame.w,frame.z)));
}
float3 ink(float tier)
{
    float n=fmod(tier,5);
    if(n<1) return _BaseInk.rgb;
    if(n<2) return float3(.98,.77,.012);
    if(n<3) return float3(.02,.87,.67);
    if(n<4) return float3(.14,.31,1);
    return float3(.97,.05,.51);
}
float3 paint(float rank, float amount)
{
    float coverage=frac(amount);
    float threshold=lerp(-.025,1.025,coverage);
    return lerp(ink(floor(amount)),ink(floor(amount)+1),
        smoothstep(rank-.025,rank+.025,threshold));
}
float hash21(float2 p)
{
    return frac(sin(dot(p,float2(37.1,91.7)))*4391.52);
}
#include "Liquid.hlsl"
