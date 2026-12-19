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

float3 classicField(float2 p,float aa,out float3 tubeLight,out float wallD)
{
    tubeLight=0;
    int kind=(int)_Rules.x;
    float t=_Stage.x;
    float scale=1/(1+.88*(1-t));
    float2 local=(p-_Rail.xy)/scale;
    float2 moving=localPoint(local,_Hole);
    wallD=field(moving);
    float nearD=abs(wallD);
    if(kind==1 && wallD>0) nearD=abs(wallD-min(3,round(wallD/_Rules.w))*_Rules.w);
    float3 bg=float3(.009,.012,.018);
    float3 c=bg;
    float2 box=abs(p-_Rail.xy)-float2(7.1,3.98)*scale;
    float edge=max(box.x,box.y);
    float inside=1-smoothstep(-aa,aa,edge);
    float borderLine=1-smoothstep(aa,aa*2,abs(edge));
    // Keep just the boundary of the approaching obstacle plane.
    c+=borderLine*.26+inside*.012;
    if(kind==4)
    {
        FinishSurface hit=finishSurface(local,float2(0,0),aa/scale);
        c=porcelain(bg,p,local,2,2,aa/scale,1-t,hit,0,0);
    }
    else if(kind==2)
    {
        c=porcelain(c,p,local,wallD,wallD,aa/scale,1-t,(FinishSurface)0,0,0);
        c=wallRim(c,p,local,wallD,aa/scale,1-t,_Neon.rgb,tubeLight);
    }
    else if(kind<2)
    {
        float band=_Rules.z;
        float3 rim=_Neon.rgb;
        if(abs(wallD)>=band+aa) rim*=.36;
        c=lerp(c,rim,(1-smoothstep(band-aa,band+aa,nearD))*inside);
    }
    if(kind==3 || kind<2)
        c=drawPickup(c,p,local,_Hole.xy,float2(1,0),kind,aa/scale,0,0);
    return c;
}

#include "FinalPrint.hlsl"

// A miss stays in the exiting gate's frame. A catch leaves that frame
// at contact, stretching from the old center to the moving patch of skin.
float4 crossingPickup(float2 p,float aa)
{
    float units=_Crossing.z;
    float age=_Crossing.w;
    bool caught=units>0;
    float life=max(_Flight.w,1-_Flight.z);
    [branch] if(units==0 || (caught ? age>=.42 : life>=.86 || _Flight.w<0)) return clearRay;

    int kind=abs(units)>6 ? 3 : 0;
    float2 axis=_ExitFrame.zw;
    float2 delta=localPoint(p,_ExitFrame)-_Crossing.xy;
    float pixel=aa*length(axis);
    float blur=foregroundBlur(_Flight.w);
    float opacity=foregroundOpacity(life);
    float feed=0;
    [branch] if(caught)
    {
        float2 site=_Player.xy+screenAxis(_Intake.xy,_Player);
        float2 pull=site-_Crossing.xy;
        float lengthPull=length(pull);
        float2 along=lengthPull>.001 ? pull/lengthPull : _Player.zw;
        float2 side=float2(-along.y,along.x);
        float pinch=smoothstep(.045,.365,age);
        float swell=sin(3.14159*smoothstep(0,.17,age));
        float radius=1+.12*swell-.94*pinch;
        // The cap follows most of the motion immediately. Only the tail
        // trails behind, so a fast translation cannot shed a caught pickup.
        float drag=(1-smoothstep(.01,.25,age))*min(.34,lengthPull);
        float2 offset=p-site+along*(.58*drag);
        float axial=dot(offset,along)/(radius+1.35*drag);
        float lateral=dot(offset,side)/radius;
        float neck=saturate(3*drag+.65*swell);
        lateral*=1+neck*(.26+.39*clamp(axial,-1,1));
        delta=along*axial+side*lateral;
        axis=float2(1,0);
        pixel=aa/radius;
        blur=0;
        feed=smoothstep(.065,.31,age);
        opacity=1-smoothstep(.225,.42,age);
    }
    float4 blob=passingPickup(p,delta,0,axis,kind,pixel,blur);
    [branch] if(caught && blob.w<1)
    {
        // Ink flows into the raised bead and pressure wave already bound
        // to the same skin cell. Occlusion opens gradually at contact.
        float wet=_Body.SampleLevel(sampler_Body,localPoint(p,_Player)*_AtlasScale+.5,0).b;
        opacity*=1-smoothstep(.03,.32,wet)*(1-smoothstep(0,.065,age));
        blob.rgb=lerp(blob.rgb,(1-blob.w)*ink(_Intake.z),.78*feed);
    }
    return lerp(clearRay,blob,opacity);
}

float4 drawCourse(float2 p,float aa)
{
    float3 c=0,tubeLight=0;
    float4 glass=clearRay;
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
        float3 shell=0;
        float wallD,throughOpening;
        float4 deposit;
        [branch] if(_Flight.x>0)
            c=perspectiveField(p,aa,tubeLight,shell,wallD);
        else c=classicField(p,aa,tubeLight,wallD);
        c=passingPlane(c,p,aa,shell,tubeLight,throughOpening,glass,deposit);
        // A fatal collision stops on the current wall at unit scale.
        if(_Stage.z>0 && _Rules.x==2 && _FX.z<.01 && _Flight.w<0)
            deposit=float4(p,aa,smoothstep(-aa,aa,min(wallD,-porcelainBorder(p))));
        [branch] if(_Stage.z>0 && deposit.w>0)
            c=wallSplat(c,deposit.xy,deposit.z,deposit.w);
        if(_Rules.x<3) c=fitGuide(c,localPoint(p,_Hole),aa,throughOpening);
        // Apply the same ray to the tunnel and each liquid surface.
        float4 blob=crossingPickup(p,aa);
        glass=float4(blob.rgb+blob.w*glass.rgb,blob.w*glass.w);
        c=throughGlass(c,glass);
        if(_FX.x>0 && _Liquid.w<=0)
        {
            float dye;
            float4 patch=cutSurface(p,float3x3(1,0,0,0,1,0,0,0,1),dye);
            c=drawCut(c,patch,dye,aa,p,glass);
        }
    }
    [branch] if(raised) c=drawLiquid(c,p,aa,tubeLight,glass);
    return float4(c,1);
}
