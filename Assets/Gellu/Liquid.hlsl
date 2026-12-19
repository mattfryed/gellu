// The body atlas contains coverage, paint rank, rounded coverage and bulk density.
// All displacements below are local to the rendered surface.
float2 bulk(float2 uv)
{
    return _Body.SampleLevel(sampler_Body,uv,0).ba;
}

float2 screenAxis(float2 v,float4 frame)
{
    return float2(dot(v,float2(frame.z,-frame.w)),dot(v,frame.wz));
}

// The studio and print use two stationary rectangular lights.
float glint(float2 normal,float softness)
{
    float2 q=float2(abs(normal.x),normal.y)-float2(.62,.38);
    q=float2(q.x-.32*q.y,q.y+.32*q.x);
    float2 edge=abs(q)-float2(.064,.102);
    return 1-smoothstep(-softness,softness,max(edge.x,edge.y));
}

float4 _TunnelBody, _TunnelRim; // incident colors, body reflection and gloss in w

float wallMix()
{
    if(_Flight.x<=0) return 0;
    float amount=saturate(_TunnelBody.w);
    if(_Stage.w>0) amount*=1-smoothstep(0,.16,_PrintTime);
    return amount;
}

float3 studioEnamel(float3 dye,float2 n,float rim,float tint,float softness)
{
    float light=saturate(.53+.53*n.y-.115*n.x+tint);
    float3 honey=lerp(dye*dye*.46,dye,light);
    float3 lit=1-(1-dye)*(1-dye);
    float3 top=lerp(lit,float3(1,.985,.86),.082);
    float3 c=lerp(honey,top,smoothstep(.32,1.03,light));
    float3 edge=lerp(lit,1,.47+.18*n.y);
    c=lerp(c,edge,rim*(.82+.17*n.y));
    float spread=length(float2(abs(n.x)-.6,n.y-.36));
    c+=.085*exp(-12*spread*spread);
    c=lerp(c,float3(1,1,.96),glint(n,softness)*.93);
    return c;
}

// Evaluate four soft emitters in wall units. A finite luminous area
// subtends more of the hemisphere at close range. The wrapped cosine
// accounts for rays arriving across the width of each emitter.
float3 wallEnamel(float3 dye,float2 slope,float rim,float tint,float softness,float2 p,float2 eyeRay)
{
    float3 n=normalize(float3(slope,sqrt(max(.025,1-dot(slope,slope)))));
    float3 v=normalize(float3(-eyeRay,1));
    // Keep free drops that stray outside the rounded section on its inside.
    float2 center=clamp(p,-aperture+_TunnelParams.x,aperture-_TunnelParams.x);
    float2 offset=p-center;
    p=center+offset*min(1,(_TunnelParams.x-.01)*rsqrt(max(.0001,dot(offset,offset))));

    // Right, ceiling, left, floor. Compute distances at the actual point
    // on the skin so a reaching hand can be much brighter than the torso.
    float4 gap=float4(aperture-p,aperture+p);
    float4 area=rcp(1+gap*gap*.085);
    float4 cosine=saturate(float4(n.xy,-n.xy)+.21*n.z);
    float side=wallFacing(p.y/aperture.y,smoothstep(.45,1,-p.y/aperture.y));
    float4 emission=float4(side,wallFacing(1,0),side,wallFacing(-1,1));
    float direct=dot(area*cosine,emission)*wallVisibility(p);
    float power=_TunnelParams.y*max(1,_TunnelBody.w);
    float3 room=_TunnelBody.rgb*power;
    float peak=max(room.r,max(room.g,room.b));

    // Leave some light in the volume of the paint. Only the illuminated
    // side gets the strong colored scatter through the thinner wet edge.
    float facing=saturate(dot(n,v));
    float3 pigment=lerp(.38*dye*dye,dye,saturate(.20+.39*n.z+tint));
    float3 c=pigment*(.44+.30*peak)+dye*(.39*peak+.58*room)*direct;
    float3 edge=lerp(room,_TunnelRim.rgb*power,saturate(.8*rim+.7*(1-facing)));
    c+=direct*(.20+.42*rim+.24*(1-facing))*edge*(.68+.32*dye);

    // Trace the mirror direction to the same rounded walls as the camera.
    // Model a broad luminous patch with a tighter core on each surface.
    // The reflected patch grows in angular size as the skin moves closer.
    float3 r=reflect(-v,n);
    float3 origin=float3(p,0);
    float3 hit=wallExit(origin,origin+24*r);
    float distanceToWall=length(hit-origin);
    float vertical=hit.y/aperture.y;
    float along=hit.x/aperture.x*vertical;
    float depth=(hit.z-1.18)/(.35+softness*distanceToWall);
    // The soft part wraps through the play plane and around the corner.
    // This keeps the nearer wall visible in the reflection at close range.
    float broad=hit.z/(1.32+.095*distanceToWall);
    float core=exp(-depth*depth)*(.24+.76*exp(-5.8*along*along));
    float patch=core+.23*exp(-broad*broad-.55*along*along);
    float light=wallFacing(vertical,smoothstep(.45,1,-vertical))*wallVisibility(hit.xy);
    float gloss=_TunnelRim.w*light*patch*(.46+1.25/(1+.10*distanceToWall*distanceToWall));
    float3 reflected=lerp(room,_TunnelRim.rgb*power,smoothstep(-.52,.52,-r.z));
    // The mirror ray uses positive Z toward the eye, opposite the course.
    [branch] if(_PassMotion.w>0)
        c+=passWave(-hit.z)*(_TunnelRim.w*light*(.17+.32*(1-facing))/(1+.035*distanceToWall*distanceToWall));
    // Compress the peak as a unit to keep the color of a close reflection.
    float hot=max(reflected.r,max(reflected.g,reflected.b));
    return c+gloss/(1+.60*gloss*hot)*(1.23*reflected+.36*hot-.62*c*hot);
}

float3 enamel(float3 dye,float2 n,float rim,float tint,float softness,float2 projected,float scale,float studioTilt)
{
    float mixLight=wallMix();
    float3 c=0;
    [branch] if(mixLight<1)
    {
        float2 tilted=n+projected*_Flight.x*studioTilt;
        tilted*=rsqrt(max(1,dot(tilted,tilted)));
        c=studioEnamel(dye,tilted,rim,tint,softness);
    }
    [branch] if(mixLight>0)
    {
        float3 walls=wallEnamel(dye,n,rim,tint,softness,projected/scale,projected*_Flight.x);
        c=lerp(c,walls,mixLight);
    }
    return c;
}

#include "Pigment.hlsl"
#include "Coating.hlsl"
#include "Absorption.hlsl"
#include "Shedding.hlsl"
#include "Breakaway.hlsl"

// Height and outward slope of one continuous sheet of paint. Sum the
// gradients before lighting so overlapping volumes share a reflection.
float3 rollingPaint(float2 q)
{
    float3 relief=0;
    [unroll] for(int i=0;i<5;i++)
    {
        float4 mass=_Masses[i];
        float2 v=(q-mass.xy)*mass.z;
        float height=mass.w*exp(-dot(v,v));
        relief+=height*float3(2*v,1);
    }
    return relief;
}

float2 waveSurface(float2 local,float time,float bounce,float2 wind,out float2 wave,out float2 stream,out float swell)
{
    float strength=_Liquid.z;
    float radius=length(local);
    // Travelling bulges, with slower currents under the skin. Air flows away
    // from the centre in the camera projection, biased by lateral movement.
    stream=local*(1+.046*sin(5*radius-3.4*time))+wind*.12;
    wave=sin(stream.yx*7+float2(2.2,-2.65)*time+sin(stream*4.5-time));
    swell=sin(10*radius-4.7*time+.65*wave.y);
    float2 q=local+strength*(.016*wave-.012*local*swell+.03*wind*radius);
    q+=bounce*(float2(-.32,.36)*local+.145*wave);
    return q;
}

float2 wavePoint(float2 local,out float2 wave,out float2 stream,out float swell)
{
    return waveSurface(local,_Liquid.x,_Liquid.y,_Wind.xy,wave,stream,swell);
}

float paintDistance(float4 data)
{
    float dist=(.46-data.b)*.156+(.41-data.a)*.082;
    // Concave corners have more bulk behind the edge than a thin limb.
    float valley=smoothstep(.40,.69,data.a)*(1-smoothstep(.50,.90,data.b));
    dist+=(_Crease-.32)*.087*valley;
    // A deep channel through thick paint must outlive the impact ripple.
    return dist+_HasCuts*.027*smoothstep(.42,.70,data.a)*(1-smoothstep(.02,.55,data.r));
}

// An opaque course and an isolated title performer share this exact surface.
// The fourth channel carries coverage when drawing into a transparent target.
float4 skinOver(float4 bg,float2 local,float4 torn,float tornColor,float aa,float3 tubeLight,float4 glass)
{
    // The pressure pulse reaches the extremities after the chest. Deform
    // only the surface lookup, leaving the pose, cut and pickup tests alone.
    float2 projected=_Player.xy+screenAxis(local,_Player);
    float stretch=lerp(_PassMotion.x,_PassMotion.y,smoothstep(.38,1.75,length(local)));
    local/=1+stretch;
    float time=_Liquid.x, strength=_Liquid.z, swell;
    float2 wave,stream,wind=_Wind.xy;
    float2 q=wavePoint(local,wave,stream,swell);
    float2 uv=q*_AtlasScale+.5;
    float4 data=_Body.SampleLevel(sampler_Body,uv,0);
    float dist=paintDistance(data);
    CoatSurface coat=(CoatSurface)0;
    [branch] if(_Stage.y>0) coat=coatAt(data,q);
    float4 incoming;
    float4 pickup=absorption(q,incoming);
    dist-=coat.shift+pickup.x*smoothstep(.02,.4,data.b);
    float2 rest=q;
    float4 pressure=0;
    [branch] if(data.a>.015)
    {
        rest=restPoint(uv);
        pressure=exchangeResponse(rest);
        dist-=pressure.x*smoothstep(.1,.48,data.b);
    }
    float3 relief=0;
    [branch] if(_Roll.x>0 && data.a>.08)
    {
        relief=rollingPaint(q+.018*strength*wave);
        // Let broad swells push the skin only where material survives.
        dist-=min(.035,_Roll.x*_Roll.y*.032*relief.z)*smoothstep(.16,.52,data.b);
    }
    dist+=strength*(.009*swell+.006*sin(9.4*stream.y+2*wave.x+time));
    // Preserve the last few cells if the remaining mass is too thin to round.
    if(_FX.z<10) dist=min(dist,.022-.112*data.r);
    float closest=1;
    float join=.12;
    float2 bulb=0;
    [unroll] for(int j=0;j<4;j++)
    {
        float4 drop=_Beads[j];
        float2 v=q-drop.xy;
        if(drop.z>.005) drop.z+=max(0,coat.baseRise+coat.shift)*smoothstep(.018,.21,data.b)*.72;
        float d=length(v)-drop.z;
        [branch] if(drop.z>.005 && d<.64)
        {
            float2 n=v/drop.z;
            // A stretched lobe keeps a waist between two round ends. When
            // the waist passes zero the strand splits, then closes on return.
            float4 root=_Anchors[j];
            float2 axis=drop.xy-root.xy;
            float t=saturate(dot(q-root.xy,axis)*root.z);
            float u=2*t-1;
            float waist=lerp(.071,-.054,smoothstep(.50,1,drop.w));
            float thickness=lerp(waist,.068,u*u)*root.w;
            float2 offset=(q-root.xy)-axis*t;
            float neck=length(offset)-thickness;
            float mixNeck=saturate(.5+.5*(d-neck)/.042);
            d=lerp(d,neck,mixNeck)-.042*mixNeck*(1-mixNeck);
            n=lerp(n,offset/max(.035,thickness),mixNeck);
            if(d<closest)
            {
                closest=d;
                bulb=n;
                join=.055+.033*sin(drop.w*3.14159);
            }
        }
    }
    // The same smooth union blends the normal and the silhouette, so the
    // reflection flows across a neck as it closes.
    float blend=saturate(.5+.5*(dist-closest)/join);
    dist=lerp(dist,closest,blend)-join*blend*(1-blend);
    float4 dip=shedResponse(local);
    dist-=dip.x;
    float lift;
    float3 source;
    float4 bud=shedding(float3(local,0),true,lift,source);
    float budMix=saturate(.5+.5*(dist-bud.w)/.055);
    dist=lerp(dist,bud.w,budMix)-.055*budMix*(1-budMix);
    // Blend both sides of a tear into one reflective surface until the thin
    // part of each bridge vanishes. Move the free pools into their own pass.
    float softness=lerp(.157,.018,smoothstep(.038,.238,_Tear.x));
    float strand=saturate(.5+.5*(dist-torn.w)/softness);
    dist=lerp(dist,torn.w,strand)-softness*strand*(1-strand);
    // The raised part gets shallower and loses its thin edges first as
    // it feeds the pool. Only the remaining crest carries body reflections.
    float squeeze=0;
    if(_Stage.w>0)
    {
        squeeze=smoothstep(.004,.145,printAge(0)-contactDelay(local)+.024*(1-data.a));
        dist+=squeeze*squeeze*.28;
    }
    aa=max(aa,min(aa*2,.59*fwidth(dist)));
    [branch] if(dist<=aa*1.6)
    {
        float2 tap=float2(.044*_AtlasScale,0);
        float2 du=bulk(uv-tap)-bulk(uv+tap);
        float2 dv=bulk(uv-tap.yx)-bulk(uv+tap.yx);
        float2 normal=float2(du.y,dv.y)*3.35+float2(du.x,dv.x)*.38;
        float4 lip=coat.lip;
        float2 transport=0;
        float3 coating=_BaseInk.rgb;
        [branch] if(_Stage.y>0)
        {
            coating=layerStack(q,normal,dist,coat.wet,lip,transport);
            lip*=(1-strand)*(1-max(budMix,lift))*(1-incoming.w);
        }
        float roll=_Roll.x*smoothstep(.20,.86,data.b)*smoothstep(0,.18,relief.z);
        normal+=roll*relief.xy*.81;
        normal+=pressure.yz;
        normal=lerp(normal,bulb,blend);
        normal=(normal+lip.xy)*rsqrt(1+dot(lip.xy,lip.xy));
        normal+=pickup.yz;
        normal=lerp(normal,.46*normal+.54*incoming.xy,incoming.w);
        normal+=dip.yz;
        normal=lerp(normal,bud.xy,max(budMix,lift));
        normal+=strength*(.058*wave+.043*sin(local*9+wave.yx+time)+.095*wind);
        normal=screenAxis(normal,_Player);
        // Only the studio uses the old off-axis approximation. The wall
        // reflection has its own view ray and needs the unshifted normal.
        float studioTilt=.36*(1-strand)*sqrt(saturate(1-dot(normal,normal)));
        normal=lerp(normal,torn.xy,strand);
        normal*=rsqrt(max(1,dot(normal,normal)));
        float pool=sin(stream.y*4.5+wave.x*.72+time*1.65)+.66*sin(stream.x*5.1-wave.y-time*1.3);
        float rim=exp(min(0,dist)*31);
        rim=lerp(rim,saturate(dot(bud.xy,bud.xy)),lift);
        rim=lerp(rim,saturate(dot(normal,normal)),strand*_Tear.y);
        float transfer=max(budMix,lift);
        rest=lerp(rest-.055*dip.yz-.12*pressure.yz-transport,source.xy,transfer);
        // Advect the existing pigment briefly as the two regions catch up.
        rest+=(_PassMotion.x-_PassMotion.y)*float2(rest.y,-rest.x)*.86;
        float pigment=pigmentAt(rest);
        coating=lerp(coating,ink(incoming.z),incoming.w);
        coating=lerp(coating,paint(source.z,_Stage.y),transfer);
        float3 bodyDye=flownDye(coating,pigment,lerp(data.a,.32,transfer));
        float3 dye=lerp(bodyDye,tornDye(torn.z,_FX.y,tornColor),strand);
        float tint=(strength*pool*.105+roll*(relief.z-.42)*.17+.045*dip.w+.075*pressure.w)
                    *(1-transfer)*(1-strand);
        tint+=_Roll.z*.118*lerp(pigment,tornColor,strand)+pickup.w*(1-strand);
        float3 c=enamel(dye,normal,rim,tint,.029+aa*3.6,projected,1,studioTilt);
        // In the tunnel the lip slope already steers the highlight.
        c=lerp(coatLight(c,lip,screenAxis(lip.xy,_Player)),c*(1-.035*lip.z),wallMix());
        if(_Stage.w>0) c=lerp(c,bg.rgb,smoothstep(.08,.74,squeeze));
        // Let a passing tube catch the curved wet edge without tinting
        // the whole figure or changing the cut silhouette.
        float grazing=.36*rim+.22*dot(normal,normal);
        c+=grazing*(tubeLight-.32*c*max(tubeLight.r,max(tubeLight.g,tubeLight.b)));
        c+=.014*(hash21(floor(local*315))-.5);
        bg=lerp(bg,float4(throughGlass(c,glass),1),1-smoothstep(-aa,aa,dist));
    }
    return bg;
}

float3 drawLiquid(float3 bg,float2 p,float aa,float3 tubeLight,float4 glass)
{
    float2 local=localPoint(p,_Player);
    float4 torn=float4(0,0,0,1);
    float dye=0;
    bool inBody=dot(local,local)<3.75*3.75;
    [branch] if(_FX.x>0)
    {
        torn=cutSurface(p,float3x3(1,0,0,0,1,0,0,0,1),dye);
        if((_Tear.x>.254 && _Tear.w==0) || !inBody)
        {
            bg=drawCut(bg,torn,dye,aa,p,glass);
            torn.w=1;
        }
    }
    [branch] if(inBody) bg=skinOver(float4(bg,1),local,torn,dye,aa,tubeLight,glass).rgb;
    return drawDrops(bg,p,aa,float3x3(1,0,0,0,1,0,0,0,1),glass);
}

float3 drawLiquid(float3 bg,float2 p,float aa)
{
    return drawLiquid(bg,p,aa,0,clearRay);
}
