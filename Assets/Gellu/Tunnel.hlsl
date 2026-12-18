// Four gate transforms plus two more tunnel sections for long turns.
// Each contains the screen center and the inverse projected right axis.
float4 _GateFrames[6], _Portals[4], _Panels[4], _FutureBones[3*SEGMENTS];
float4 _ExitFrame, _TunnelEnd;
static const float2 aperture=float2(7.1,3.98);

float lineAt(float d,float width,float aa)
{
    return 1-smoothstep(width-aa,width+aa,abs(d));
}

#include "ObstacleMaterials.hlsl"
#include "Pickup.hlsl"

FinishSurface finishInFrame(float2 p,float2 local,float4 frame,float pixel)
{
    float2 axis=normalize(frame.zw);
    float2 ray=localPoint(p,float4(0,0,axis))*_Flight.x;
    return finishSurface(local,ray,pixel);
}

float tubeDistance(float d,int kind)
{
    return kind==1 ? d-clamp(round(d/_Rules.w),0,3)*_Rules.w : d;
}

// The same three poses supply upcoming and passed gates. Only distant
// gates can skip the field outside a tight box. A foreground wall needs
// the distance even far from its opening to clear the view smoothly.
float panelField(float2 q,float4 panel)
{
    float d=10;
    int first=(int)panel.y*SEGMENTS;
    [loop] for(int i=0;i<SEGMENTS;i++)
        d=gateSegment(d,q,_FutureBones[first+i],_Profiles[i]);
    return d-panel.z;
}

// Evaluate the glass contour at the point on the tunnel receiving its
// light. The gap along the track and the distance to the nearest tube
// are both in wall units. A centered gate can light the floor without
// the hot contact reflection of an echo that actually meets the wall.
float3 neonOnWall(float3 bg,float3 hit,float depth,int kind,int panel)
{
    float z=depth*_TunnelRange.x;
    float dz=hit.z-z;
    float strength=_TunnelShade.w*_Neon.w*(1-smoothstep(2.8,4,depth));
    [branch] if(abs(dz)>=8 || strength<=0) return bg;
    float d;
    if(panel<0) d=field(localPoint(hit.xy,_Hole));
    else d=panelField(localPoint(hit.xy,_Portals[panel]),_Panels[panel]);
    float gap=tubeDistance(d,kind);
    float r2=gap*gap+dz*dz;
    float hot=exp(-5*r2);
    float pool=exp(-.10*r2)*.245+.34*exp(-.64*r2);
    float focus=exp(-.65*dz*dz-.045*gap*gap);
    float reflection=.095*focus+.56*hot;
    float power=strength*transmission(hit.z)*(1-smoothstep(5,8,abs(dz)));
    // At the cut end, a small recessed seat surrounds the bright glass.
    float contact=exp(-46*r2);
    float3 light=_Neon.rgb*(pool+reflection)+(.23*hot+.49*contact)*lerp(_Neon.rgb,1,.78);
    return bg*(1-.48*saturate(power)*contact)+power*light;
}

float3 distantPlane(float3 bg,int kind,float3 shell,float2 local,float d,float pixel,float depth,int slot)
{
    float fade=1-smoothstep(2.8,4,depth);
    float fog=fade*transmission(depth*_TunnelRange.x)/(1+.54*depth*depth);
    if(kind==2)
    {
        float trim=smoothstep(-pixel,.18+pixel,d);
        float3 face=_Enamel.rgb*(.62+.024*local.y)*(.42+.58*trim);
        return divider(bg,face,local,d,pixel,depth,slot,shell);
    }
    float r=abs(tubeDistance(d,kind));
    float weight=kind==1 && d>.5*_Rules.w ? .45 : 1;
    float rim=lineAt(r,_Rules.z,pixel);
    // Glass still absorbs some of the light behind it. Pure additive
    // tubes vanish against a bright or similarly colored divider.
    float jacket=lineAt(r,1.42*_Rules.z,pixel);
    bg*=1-.84*fog*sqrt(weight)*jacket;
    return bg+weight*fog*((.64*_Neon.rgb+.12)*rim+.119*_Neon.rgb*_Neon.w*exp(-8*r));
}

float3 distantGates(float2 p,float aa,float3 shell)
{
    float2 endPoint=localPoint(p,_TunnelEnd);
    float pixel=aa*length(_TunnelEnd.zw);
    float3 c=divider(0,0,endPoint,2,pixel,_TunnelRange.y,4,shell);
    [loop] for(int i=2;i>=0;i--)
    {
        float4 panel=_Panels[i];
        int kind=(int)panel.x;
        if(kind<0) continue;
        float4 frame=_GateFrames[1+i];
        float2 local=localPoint(p,frame);
        float depth=_Flight.z+i+1;
        if(kind<2) c=neonOnWall(c,shell,depth,kind,i);
        // A solid divides the entire tunnel. Its exterior also occludes
        // more distant geometry on the far side of a bend.
        if(kind!=2 && kind!=4 && (porcelainBorder(local)>0 || shell.z<depth*_TunnelRange.x)) continue;
        float2 q=localPoint(local,_Portals[i]);
        float footprint=aa*length(frame.zw);
        if(kind==4)
        {
            FinishSurface hit=finishInFrame(p,local,frame,footprint);
            c=porcelain(c,p,local,2,2,footprint,depth,hit,i+1,shell);
            continue;
        }
        if(kind<3)
        {
            float limit=3.2+panel.z+(kind==1 ? 3*_Rules.w : 0);
            float d=10;
            [branch] if(max(abs(q.x),abs(q.y))<=limit) d=panelField(q,panel);
            c=distantPlane(c,kind,shell,local,d,footprint,depth,i+1);
        }
        if(kind!=2)
            c=drawPickup(c,p,local,_Portals[i].xy,frame.zw,kind,footprint,depth,i+1);
    }
    return c;
}

// The tube has the same cross-section, glass reflections and illumination
// on both sides of the focal plane. Only the lens footprint changes.
float3 neonPlane(float3 bg,float2 p,float2 local,float d,int kind,float pixel,
                 float depth,float blur,out float3 light)
{
    float inside=1-smoothstep(-pixel-blur,pixel+blur,porcelainBorder(local));
    float dist=tubeDistance(d,kind);
    float primary=kind==1 && d>.5*_Rules.w ? .52 : 1;
    float power=primary/(1+1.85*depth*depth);
    float separation=1+7*dist*dist+65*depth*depth;
    light=_Neon.rgb*(_Neon.w*power*inside/separation);
    float footprint=sqrt(pixel*pixel+.52*blur*blur);
    float3 tube=glassTube(bg,p,dist,gateNormal(p,d),footprint,power);
    [branch] if(blur>0)
    {
        // Filter the bright discharge separately so it never snaps to a
        // stroke or vanishes between samples as it falls out of focus.
        float3 soft=unfocusedGlass(bg,dist,footprint,power);
        [branch] if(kind==1 && blur>.18)
        {
            float3 sum=bg;
            [unroll] for(int band=0;band<4;band++)
                sum=unfocusedGlass(sum,d-band*_Rules.w,footprint,band==0 ? 1 : .52);
            soft=lerp(soft,sum,smoothstep(.18,.34,blur));
        }
        tube=lerp(tube,soft,smoothstep(.22,1.25,blur/_Rules.z));
    }
    return lerp(bg,tube,inside*transmission(depth*_TunnelRange.x));
}

// Keep the plane on the camera track. For a wall, expand both faces of
// the hole by the same distance, retaining the glazed cross-section.
float3 passingPlane(float3 bg,float2 p,float aa,float3 shell,inout float3 tubeLight,out float guide)
{
    guide=1;
    float4 panel=_Panels[3];
    int kind=(int)panel.x;
    [branch] if(kind<0) return bg;
    float travel=_Flight.w;
    float progress=1-_Flight.z;
    float life=max(progress,travel);
    [branch] if(kind==2 ? panel.w>=10 : life>=.86) return bg;
    float inv=length(_ExitFrame.zw);
    float2 local=localPoint(p,_ExitFrame);
    float pixel=aa*inv;
    float d=panelField(localPoint(local,_Portals[3]),panel)-panel.w;
    float3 color;
    float opacity=1;
    float edge;
    float2 stain=local;
    [branch] if(kind==2)
    {
        float2 nearPoint=p*(1-_FinishParams.y*_Flight.x/inv);
        float2 front=localPoint(nearPoint,_ExitFrame);
        float frontD=panelField(localPoint(front,_Portals[3]),panel)-panel.w;
        color=porcelain(bg,p,local,d,frontD,pixel,-progress,(FinishSurface)0,5,shell);
        // With a long lens, the expanding aperture can reach the cove
        // before the outer rim has left the screen. Clear the cove too.
        float outside=porcelainBorder(local);
        float cleared=max(smoothstep(0,.75,-d),smoothstep(9,10,panel.w));
        color=lerp(color,bg,cleared);
        // The next guide is visible through the opening, never on the glaze.
        float cover=smoothstep(-pixel,pixel,min(d,-outside));
        guide=lerp(1-smoothstep(-pixel,pixel,max(d,outside)),1,cleared);
        // Trace any fresh paint back along the expanding edge's normal
        // to its original point of contact on the plate.
        float2 axis=_ExitFrame.zw/inv;
        stain-=panel.w*localPoint(gateNormal(p,d),float4(0,0,axis));
        edge=cover*(1-smoothstep(.075,.48,d));
    }
    else
    {
        float blur=_FinishParams.w*travel*(.18+1.15*travel);
        float3 reflected;
        float3 lit=neonOnWall(bg,shell,-progress,kind,3);
        color=neonPlane(lit,p,local,d,kind,pixel,0,blur,reflected);
        tubeLight+=reflected*(1-smoothstep(0,.32,life));
        opacity=1-smoothstep(.24,.86,life);
        edge=lineAt(tubeDistance(d,kind),_Rules.z,pixel)*(1-smoothstep(.015,.14,blur));
    }
    [branch] if(_Stage.z>0 && edge>0)
    {
        float2 uv=localPoint(stain,_Mark)*_AtlasScale+.5;
        float4 mark=_Debris.SampleLevel(sampler_Body,uv,0);
        float wet=smoothstep(.046,.42,mark.b);
        float3 pigment=paint(mark.g,_FX.y)*(.65+.35*wet)+.46*lineAt(mark.b-.30,.09,.08);
        color=lerp(color,pigment,wet*edge);
    }
    return lerp(bg,color,opacity);
}

float3 perspectiveField(float2 p,float aa,out float3 tubeLight)
{
    tubeLight=0;
    float3 shell=tunnelHit(p);
    float3 c=distantGates(p,aa,shell);
    int kind=(int)_Rules.x;
    if(kind<2) c=neonOnWall(c,shell,_Flight.z,kind,-1);
    float3 background=c;
    float4 frame=_GateFrames[0];
    float scale=rsqrt(dot(frame.zw,frame.zw));
    float2 local=localPoint(p,frame);
    float2 q=localPoint(local,_Hole);
    float wallD=kind>=3 ? 10 : field(q);
    float pixel=aa/scale;
    if(kind==2 || kind==4)
    {
        // Intersect the same camera ray with the front and rear surfaces.
        // Only a solid cutout needs a second sample of the opening.
        float2 nearPoint=p*(1-_FinishParams.y*_Flight.x*scale);
        float frontD=kind==2 ? field(localPoint(localPoint(nearPoint,frame),_Hole)) : 10;
        FinishSurface hit=(FinishSurface)0;
        [branch] if(kind==4) hit=finishInFrame(p,local,frame,pixel);
        c=porcelain(c,p,local,wallD,frontD,pixel,_Flight.z,hit,0,shell);
    }
    else if(kind<2)
    {
        c=neonPlane(c,p,local,wallD,kind,pixel,_Flight.z,0,tubeLight);
    }
    // The next obstacle also changes roles on a crossing. Ease in its
    // detailed material from the exact distant representation.
    [branch] if(_Flight.z>.86 && kind<3)
    {
        float3 farColor=background;
        if(kind==2 || porcelainBorder(local)<=0)
            farColor=distantPlane(background,kind,shell,local,wallD,pixel,_Flight.z,0);
        float detail=1-smoothstep(.86,1,_Flight.z);
        c=lerp(farColor,c,detail);
        tubeLight*=detail;
    }
    if((kind==3 || kind<2) && porcelainBorder(local)<=0)
        c=drawPickup(c,p,local,_Hole.xy,frame.zw,kind,pixel,_Flight.z,0);
    float throughOpening;
    c=passingPlane(c,p,aa,shell,tubeLight,throughOpening);
    if(kind<3)
    {
        // This guide stays exactly on the CPU opening through every bend.
        float d=field(localPoint(p,_Hole));
        float3 guide=_FX.w>=.99999 ? float3(.06,1,.47) : float3(.17,.69,.86);
        // A fine dark keyline preserves the impact silhouette against
        // white walls and across the echo bands.
        // Hand off the guide without drawing a new outline over the
        // previous plane on the contact frame.
        float entering=_Panels[3].x<0 ? 1 : smoothstep(0,.085,1-_Flight.z);
        if(_Panels[3].x==2) entering=throughOpening*smoothstep(.045,.18,1-_Flight.z);
        float visibility=entering*smoothstep(0,kind==2 ? .033 : .075,_Flight.z);
        float feedback=entering*smoothstep(0,.048,_Flight.z);
        if(_Flight.w<0)
        {
            visibility=kind==2 ? 1 : 0;
            feedback=kind==2 ? 1 : .46;
        }
        c=lerp(c,float3(.002,.014,.022),.86*visibility*lineAt(d,max(.030,2.35*aa),aa));
        c=lerp(c,guide,feedback*lineAt(d,max(.013,aa),aa));
    }
    // A fraction of a display level breaks up bands in large, smooth
    // patches of light. Anchor to the view to keep paused frames stable.
    float grain=frac(52.982*frac(dot(p/aa,float2(.05033,.00438))))-.5;
    return c+grain*(.007*sqrt(saturate(c)));
}
