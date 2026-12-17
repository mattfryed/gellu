// Both URP gameplay and the edit-mode flight preview draw in impact-plane units.
float gateSegment(float d,float2 p,float4 bone,float4 profile)
{
    float2 a=p-bone.xy,b=bone.zw-bone.xy;
    float t=saturate((dot(a,b)+abs(a.x*b.y-a.y*b.x)*profile.w)*profile.z);
    float e=length(a-b*t)-lerp(profile.x,profile.y,t);
    float h=max(.055-abs(d-e),0);
    return min(d,e)-h*h/.22;
}

float field(float2 p)
{
    float d=10;
    [unroll] for(int i=0;i<SEGMENTS;i++)
        d=gateSegment(d,p,_Bones[i],_Profiles[i]);
    return d-_Rules.y;
}

float3 classicField(float2 p,float aa)
{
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
    return c;
}

#include "Tunnel.hlsl"

float4 drawCourse(float2 p,float aa)
{
    float3 c;
    [branch] if(_Flight.x>0) c=tunnelField(p,aa);
    else c=classicField(p,aa);
    float3 white=float3(.84,.87,.87);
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
