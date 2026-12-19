// Four gate transforms plus two more tunnel sections for long turns.
// Each contains the screen center and the inverse projected right axis.
float4 _GateFrames[6], _Portals[4], _Panels[4], _FutureBones[3*SEGMENTS];
float4 _ExitFrame, _TunnelEnd;

float lineAt(float d,float width,float aa)
{
    return 1-smoothstep(width-aa,width+aa,abs(d));
}

#include "ObstacleMaterials.hlsl"
#include "Pickup.hlsl"
#include "WallSplat.hlsl"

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
    float3 gas=panel<0 ? _Neon.rgb : _NeonPanels[max(0,panel)].rgb;
    float3 light=gas*(pool+reflection)+(.23*hot+.49*contact)*lerp(gas,1,.78);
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
        bg=divider(bg,face,local,d,pixel,depth,slot,shell);
        if(porcelainBorder(local)>0 || (depth-1)*_TunnelRange.x>max(0,shell.z)) return bg;
        // Mount the inner surface of the tube flush with the cutting edge.
        d-=_Rules.z;
    }
    float r=abs(tubeDistance(d,kind));
    float weight=kind==1 && d>.5*_Rules.w ? .45 : 1;
    float rim=lineAt(r,_Rules.z,pixel);
    // Glass still absorbs some of the light behind it. Pure additive
    // tubes vanish against a bright or similarly colored divider.
    float jacket=lineAt(r,1.42*_Rules.z,pixel);
    bg*=1-.84*fog*sqrt(weight)*jacket;
    float3 gas=slot==0 ? _Neon.rgb : _NeonPanels[max(0,slot-1)].rgb;
    return bg+weight*fog*((.64*gas+.12)*rim+.119*gas*_Neon.w*exp(-8*r));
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
float4 neonPlane(float2 p,float2 local,float d,int kind,float pixel,
                 float depth,float blur,float3 gas,float flash,out float3 light)
{
    float inside=1-smoothstep(-pixel-blur,pixel+blur,porcelainBorder(local));
    float dist=tubeDistance(d,kind);
    float primary=kind==1 && d>.5*_Rules.w ? .52 : 1;
    float power=primary/(1+1.85*depth*depth);
    float separation=1+7*dist*dist+65*depth*depth;
    light=gas*(_Neon.w*power*inside/separation);
    float footprint=sqrt(pixel*pixel+.52*blur*blur);
    float4 tube=glassTube(p,dist,gateNormal(p,d),footprint,power,gas);
    [branch] if(blur>0)
    {
        // Filter the bright discharge separately so it never snaps to a
        // stroke or vanishes between samples as it falls out of focus.
        float4 soft=unfocusedGlass(clearRay,dist,footprint,power,gas);
        [branch] if(kind==1 && blur>.18)
        {
            float4 sum=clearRay;
            [unroll] for(int band=0;band<4;band++)
                sum=unfocusedGlass(sum,d-band*_Rules.w,footprint,band==0 ? 1 : .52,gas);
            soft=lerp(soft,sum,smoothstep(.18,.34,blur));
        }
        tube=lerp(tube,soft,smoothstep(.22,1.25,blur/_Rules.z));
    }
    [branch] if(flash>0)
    {
        // A white-hot discharge inside the existing glass, with a wider,
        // colored bloom. Both use the departing tube's lens footprint.
        float spark=lensStrip(dist,.58*_Rules.z,footprint);
        float halo=lensStrip(dist,.16,.25+footprint+.16*flash);
        tube.rgb+=flash*power*(.83*spark+_Neon.w*halo*(1.28*gas+.09));
    }
    return lerp(clearRay,tube,inside*transmission(depth*_TunnelRange.x));
}

// A shallow channel holds the glass on the porcelain side of the cut.
// Both passes use the actual expanded aperture field, including its recoil.
float3 wallRim(float3 face,float2 p,float2 local,float opening,float pixel,
               float depth,float3 gas,out float3 light)
{
    float d=opening-_Rules.z;
    float inside=1-smoothstep(-pixel,pixel,porcelainBorder(local));
    float power=inside*transmission(depth*_TunnelRange.x)/(1+1.85*depth*depth);
    float2 normal=gateNormal(p,opening);
    float4 tube=glassTube(p,d,normal,pixel,power,gas);
    float groove=lineAt(d,1.35*_Rules.z,pixel+.008);
    light=gas*(_Neon.w*power/(1+7*d*d+65*depth*depth));
    return throughGlass(face*(1-.74*power*groove),lerp(clearRay,tube,inside));
}

float foregroundBlur(float travel)
{
    return _FinishParams.w*travel*(.18+1.15*travel);
}

float foregroundOpacity(float life)
{
    return 1-smoothstep(.24,.86,life);
}

// Keep the plane on the camera track. For a wall, expand both faces of
// the hole by the same distance, retaining the glazed cross-section.
float3 passingPlane(float3 bg,float2 p,float aa,float3 shell,inout float3 tubeLight,
                    out float guide,out float4 glass,out float4 deposit)
{
    guide=1;
    glass=clearRay;
    deposit=0;
    float4 panel=_Panels[3];
    int kind=(int)panel.x;
    [branch] if(kind<0 || kind>=3) return bg;
    float travel=_Flight.w;
    float progress=1-_Flight.z;
    float life=max(progress,travel);
    [branch] if(kind==2 ? panel.w>=10 : life>=.86) return bg;
    float inv=length(_ExitFrame.zw);
    float2 local=localPoint(p,_ExitFrame);
    float pixel=aa*inv;
    float d=panelField(localPoint(local,_Portals[3]),panel)-panel.w;
    float4 color;
    float opacity=1;
    float edge;
    float2 stain=local;
    [branch] if(kind==2)
    {
        float2 nearPoint=p*(1-_FinishParams.y*_Flight.x/inv);
        float2 front=localPoint(nearPoint,_ExitFrame);
        float frontD=panelField(localPoint(front,_Portals[3]),panel)-panel.w;
        color=float4(porcelain(bg,p,local,d,frontD,pixel,-progress,(FinishSurface)0,5,shell),0);
        float3 reflected;
        color.rgb=wallRim(color.rgb,p,local,d,pixel,0,_NeonPanels[3].rgb,reflected);
        tubeLight+=reflected*(1-smoothstep(0,.32,life));
        [branch] if(_PassLight.w>0)
        {
            // Follow the stretching aperture. Keep the clear opening and
            // the far side of the divider free of light from the bevel.
            float g=max(0,min(d,frontD));
            float band=.85*exp(-g*10)+.19*exp(-g*2.6);
            float face=smoothstep(-pixel,pixel,min(d,-porcelainBorder(local)));
            color.rgb+=face*band*_PassLight.w*(_PassLight.rgb+.29);
        }
        // With a long lens, the expanding aperture can reach the cove
        // before the outer rim has left the screen. Clear the cove too.
        float outside=porcelainBorder(local);
        float cleared=max(smoothstep(0,.75,-d),smoothstep(9,10,panel.w));
        color.rgb=lerp(color.rgb,bg,cleared);
        // The next guide is visible through the opening, never on the glaze.
        float cover=smoothstep(-pixel,pixel,min(d,-outside));
        guide=lerp(1-smoothstep(-pixel,pixel,max(d,outside)),1,cleared);
        // Trace any fresh paint back along the expanding edge's normal
        // to its original point of contact on the plate.
        float2 axis=_ExitFrame.zw/inv;
        float stretch=panel.w*(1-smoothstep(.18,1.25,d));
        stain-=stretch*localPoint(gateNormal(p,d),float4(0,0,axis));
        edge=cover*(1-cleared);
    }
    else
    {
        float blur=foregroundBlur(travel);
        float3 reflected;
        // Only the glass crosses the player. Its pool of light stays on the wall.
        color=neonPlane(p,local,d,kind,pixel,0,blur,_NeonPanels[3].rgb,_PassLight.w,reflected);
        tubeLight+=reflected*(1-smoothstep(0,.32,life));
        opacity=foregroundOpacity(life);
        if(_Flight.x>0) bg=lerp(bg,neonOnWall(bg,shell,-progress,kind,3),opacity);
        edge=lineAt(tubeDistance(d,kind),_Rules.z,pixel)*(1-smoothstep(.015,.14,blur));
    }
    // The opening lights the wet edge on Gellu's side of the gate.
    [branch] if(_PassLight.w>0)
    {
        float gap=kind==2 ? d : tubeDistance(d,kind);
        tubeLight+=(_PassLight.rgb+.24)*(_PassLight.w*1.68*exp(-2.1*gap*gap));
    }
    if(kind==2)
    {
        deposit=float4(stain,pixel,edge);
        return color.rgb;
    }
    [branch] if(_Stage.z>0 && edge>0)
    {
        float2 uv=localPoint(stain,_Mark)*_AtlasScale+.5;
        float4 mark=_Debris.SampleLevel(sampler_Body,uv,0);
        float wet=smoothstep(.046,.42,mark.b);
        float3 pigment=paint(mark.g,_FX.y)*(.65+.35*wet)+.46*lineAt(mark.b-.30,.09,.08);
        color=lerp(color,float4(pigment,0),wet*edge);
    }
    glass=lerp(clearRay,color,opacity);
    return bg;
}

float3 perspectiveField(float2 p,float aa,out float3 tubeLight,out float3 shell,out float wallD)
{
    tubeLight=0;
    shell=tunnelHit(p);
    float3 c=distantGates(p,aa,shell);
    int kind=(int)_Rules.x;
    if(kind<2) c=neonOnWall(c,shell,_Flight.z,kind,-1);
    float3 background=c;
    float4 frame=_GateFrames[0];
    float scale=rsqrt(dot(frame.zw,frame.zw));
    float2 local=localPoint(p,frame);
    float2 q=localPoint(local,_Hole);
    wallD=kind>=3 ? 10 : field(q);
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
        if(kind==2) c=wallRim(c,p,local,wallD,pixel,_Flight.z,_Neon.rgb,tubeLight);
    }
    else if(kind<2)
    {
        c=throughGlass(c,neonPlane(p,local,wallD,kind,pixel,_Flight.z,0,_Neon.rgb,0,tubeLight));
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
    // A fraction of a display level breaks up bands in large, smooth
    // patches of light. Anchor to the view to keep paused frames stable.
    float grain=frac(52.982*frac(dot(p/aa,float2(.05033,.00438))))-.5;
    c+=grain*(.007*sqrt(saturate(c)));
    return c;
}
