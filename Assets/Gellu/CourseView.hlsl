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
    // The guide and both faces of a porcelain cutout share this walk.
    // Keep it rolled to avoid tripling the 24-segment shader expansion.
    [loop] for(int i=0;i<SEGMENTS;i++)
        d=gateSegment(d,p,_Bones[i],_Profiles[i]);
    return d-_Rules.y;
}

#include "Tunnel.hlsl"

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
    [branch] if(kind==4)
    {
        float2 local=(p-_Rail.xy)/scale;
        FinishSurface hit=finishSurface(local,float2(0,0),aa/scale);
        return porcelain(bg,p,local,2,2,aa/scale,1-t,hit,0);
    }
    float3 white=float3(.84,.87,.87);
    float3 c=bg;
    float2 box=abs(p-_Rail.xy)-float2(7.1,3.98)*scale;
    float edge=max(box.x,box.y);
    float inside=1-smoothstep(-aa,aa,edge);
    float borderLine=1-smoothstep(aa,aa*2,abs(edge));
    // Keep just the boundary of the approaching obstacle plane.
    c+=borderLine*.26+inside*.012;
    if(kind==2)
    {
        float wall=smoothstep(-aa,aa,wallD);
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

#include "FinalPrint.hlsl"

float4 drawCourse(float2 p,float aa)
{
    float3 c=0,tubeLight=0;
    bool raised=_Liquid.w>0;
    [branch] if(_Stage.w>0)
    {
        float2 contact;
        c=finalPrint(p,aa,contact);
        p=contact;
        raised=printAge(0)<.32;
    }
    else
    {
        [branch] if(_Flight.x>0) c=perspectiveField(p,aa,tubeLight);
        else c=classicField(p,aa);
        if(_FX.x>0 && _Liquid.w<=0)
        {
            float dye;
            float4 patch=cutSurface(p,float3x3(1,0,0,0,1,0,0,0,1),dye);
            c=drawCut(c,patch,dye,aa);
        }
    }
    [branch] if(raised) c=drawLiquid(c,p,aa,tubeLight);
    return float4(c,1);
}
