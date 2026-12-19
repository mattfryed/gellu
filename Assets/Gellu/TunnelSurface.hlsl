// The radius and wall units are shared with the cut plates and the print.
float4 _TunnelColors[7];
float4 _TunnelRange; // gate spacing in world units, horizon in gate intervals

float porcelainBorder(float2 local)
{
    float radius=_Flight.x>0 ? _TunnelParams.x : .20;
    float2 v=abs(local)-aperture+radius;
    return length(max(v,0))+min(max(v.x,v.y),0)-radius;
}

float3 nearWall(float2 p)
{
    return wallExit(float3(0,0,-rcp(max(_Flight.x,.001))),float3(p,0));
}

// Locate the actual receiving surface once per pixel. Its xy follows
// the bank and bend. Its z is signed distance from the play plane.
float3 tunnelHit(float2 p)
{
    if(porcelainBorder(p)>=0) return nearWall(p);
    float3 a=float3(p,0);
    [loop] for(int i=0;i<6;i++)
    {
        float depth=_Flight.z+i;
        if(depth>=_TunnelRange.y) break;
        float3 b=float3(localPoint(p,_GateFrames[i]),depth*_TunnelRange.x);
        if(porcelainBorder(b.xy)>=0) return wallExit(a,b);
        a=b;
    }
    float3 end=float3(localPoint(p,_TunnelEnd),_TunnelRange.y*_TunnelRange.x);
    if(porcelainBorder(end.xy)>=0) return wallExit(a,end);
    return float3(0,0,1e4); // The ray reaches the distant face.
}

float transmission(float z)
{
    return exp(-.020*_TunnelParams.w*max(0,z));
}

float3 throughAir(float3 radiance,float3 room,float z)
{
    float3 mist=(.12*room+float3(.04,.052,.09))*_TunnelParams.y;
    return lerp(mist,radiance,transmission(z));
}

float3 tunnelSurface(float3 hit,float outside,float3 room,float3 light)
{
    float d=max(0,outside)/max(.2,_TunnelParams.z);
    float halo=exp(-.65*d), wash=exp(-.17*d);
    float vertical=hit.y/aperture.y;
    float floorLight=smoothstep(.45,1,-vertical);
    float facing=wallFacing(vertical,floorLight);
    float3 diffuse=room*(facing+.10*wash)+.011;
    float3 radiance=lerp(diffuse,light,.30*halo+.16*wash);
    radiance+=(.055+.13*light)*halo+.026*wash;
    radiance+=room*(.15*floorLight*wash*(1-halo));
    // Illuminate the actual rounded section. The divider still masks any
    // part of the wave on the other side of a solid wall.
    [branch] if(_PassMotion.w>0) radiance+=.68*passWave(hit.z);
    [branch] if(_PassLight.w>0)
        radiance+=(_PassLight.rgb+.08)*(.22*_PassLight.w*exp(-.18*hit.z*hit.z));
    radiance*=wallVisibility(hit.xy);
    return throughAir(radiance*_TunnelParams.y,room,hit.z);
}

// A divider owns the light on the near side, leaving the view through
// its opening untouched. This also shades the distant cap at depth four.
float3 divider(float3 bg,float3 face,float2 local,float opening,float pixel,float depth,int slot,float3 hit)
{
    float outside=porcelainBorder(local);
    // On a turn the ray may have left the tunnel before reaching the
    // last interval leading to this wall. In that case it sees the
    // nearer side, even inside the projected rectangle or its cutout.
    float behindTurn=(depth-1)*_TunnelRange.x-max(0,hit.z);
    if(behindTurn>0) outside=max(outside,.20*behindTurn);
    float3 room=_TunnelColors[slot].rgb;
    float3 light=_TunnelColors[slot==5 ? 0 : slot==4 ? 6 : slot+1].rgb;
    float3 sides=tunnelSurface(hit,outside,room,light);
    float2 uv=local/aperture;
    float soft=saturate(1-.52*dot(uv,uv));
    float3 haze=(.89*light+.056+soft*(.13*light+.061))*_TunnelParams.y;
    float z=max(0,depth);
    float farFade=smoothstep(2.8,4,z);
    face=lerp(face,haze,1-(1-farFade)/(1+2.75*z*z));
    // The horizon has no cutout. Introduce its shadow and reflected
    // light with the opening when the plate first enters the gate list.
    float reveal=(1-farFade)*(1-smoothstep(.015,.14,opening));
    face*=1-.38*reveal*smoothstep(.08,.8,z);

    // Diffuse bounce has a broad reach. The glaze picks up a narrower
    // reflection, then both fall into the contact shadow at the joint.
    float edge=exp(min(0,outside)*1.05/max(.2,_TunnelParams.z));
    float lip=(1-farFade)*exp(-max(0,opening)*3);
    float3 bounce=room*(.07+.69*edge+.28*edge*edge*_Enamel.w)+light*(.05+.24*lip);
    float strength=_TunnelShade.y*_TunnelParams.y;
    face=face*(1-.35*edge*saturate(strength))+strength*bounce*(.37+.28*face);
    face*=1-.14*_TunnelShade.x*cornerOcclusion(local);
    face=throughAir(face,room,z*_TunnelRange.x);
    float coverage=behindTurn>0 ? 1 : lerp(smoothstep(-pixel,pixel,opening),1,farFade);
    float gap=abs(outside);
    float occlusion=(.31*exp(-gap*24)+.17*exp(-gap*4.5))*_TunnelShade.z;
    float3 surface=lerp(face,sides,smoothstep(-pixel,pixel,outside));
    return lerp(bg,surface*(1-occlusion),coverage);
}
