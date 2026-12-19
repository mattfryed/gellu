Texture2D _Body, _Debris;
SamplerState sampler_Body;
#define SEGMENTS 24
float4 _Bones[SEGMENTS], _Profiles[SEGMENTS], _Player, _Hole, _Mark, _Rules, _FX, _Stage, _Rail;
float4 _Liquid, _Wind, _BaseInk, _Beads[4], _Anchors[4], _Drops[6];
float _Crease, _HasCuts, _AtlasScale, _Preview;
float4 _Masses[5], _Roll;
float4 _Ink1, _Ink2, _Ink3, _Ink4, _Coat;
float4 _LayerResponse, _LayerLag[4], _SectionState;
float4 _Flight; // inverse eye distance, droplet travel, depth to next gate, fraction to lens (-1 when stationary)
float4 _PassLight;  // departing section's linear neon color, discharge strength
float4 _PassMotion; // core and tip expansion, wave depth in wall units, intensity
float4 _Crossing; // original center, pickup units (+ caught, - missed), seconds past contact
float4 _Intake;   // local contact on the moving skin, destination ink, unused

// Use the same moving band for a tunnel hit and a reflected ray. Positive
// depth runs down the course. The front broadens as it loses energy.
float3 passWave(float depth)
{
    float offset=(depth-_PassMotion.z)/(1.18+.085*max(0,_PassMotion.z));
    float band=exp(-offset*offset)+.36*exp(-.19*offset*offset);
    return (_PassLight.rgb+.16)*(_PassMotion.w*band);
}
// A passing tube adds emitted light (rgb) and transmits a fraction (w)
// of whatever is behind the glass. A clear ray leaves the scene unchanged.
static const float4 clearRay=float4(0,0,0,1);
float3 throughGlass(float3 color,float4 glass)
{
    return glass.rgb+glass.w*color;
}
float4 _PrintCore, _PrintFrame;
float _PrintTime, _PrintStep;
// Each skin lets go from the core toward the extremities. The innermost
// layer is the last to touch the wall. Both views use the contact clock.
float printAge(float tier)
{
    return _PrintTime-_PrintStep*max(0,_PrintCore.w-tier);
}
float contactDelay(float2 q)
{
    return min(.071,.032*length(q)+.005*(1+sin(q.x*6+3*q.y)));
}
Texture2D _Sections;
float2 localPoint(float2 p, float4 frame)
{
    float2 d=p-frame.xy;
    return float2(dot(d,frame.zw),dot(d,float2(-frame.w,frame.z)));
}
float3 ink(float tier)
{
    float n=fmod(tier,5);
    if(n<1) return _BaseInk.rgb;
    if(n<2) return _Ink1.rgb;
    if(n<3) return _Ink2.rgb;
    if(n<4) return _Ink3.rgb;
    return _Ink4.rgb;
}
float coatFront(float rank,float amount)
{
    float f=frac(amount);
    return f-rank+.028*(smoothstep(.94,1,f)+smoothstep(0,.06,f)-1);
}
float wetIndex(float rank,float amount)
{
    return floor(amount)+smoothstep(-.008,.009,coatFront(rank,amount));
}
float3 paint(float rank, float amount)
{
    return lerp(ink(floor(amount)),ink(floor(amount)+1),
        smoothstep(-.006,.009,coatFront(rank,amount)));
}
float hash21(float2 p)
{
    return frac(sin(dot(p,float2(37.1,91.7)))*4391.52);
}
#include "TunnelWalls.hlsl"
#include "Liquid.hlsl"
