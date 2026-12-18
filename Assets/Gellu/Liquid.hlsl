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

// A curved surface reflects two narrow, stationary rectangular lights.
float glint(float2 normal,float softness)
{
    float2 q=float2(abs(normal.x),normal.y)-float2(.62,.38);
    q=float2(q.x-.32*q.y,q.y+.32*q.x);
    float2 edge=abs(q)-float2(.064,.102);
    return 1-smoothstep(-softness,softness,max(edge.x,edge.y));
}

float4 _TunnelBody, _TunnelRim;

// The broad face picks up a little diffuse color. Steeper parts of the
// skin reflect the surrounding cove, strongest on the side near a wall.
// Use the moving surface normal in screen axes, independent of pose.
float3 tunnelReflection(float3 c,float2 n,float rim)
{
    if(_Flight.x<=0 || _TunnelBody.w<=0) return c;
    float facing=saturate(dot(n,n));
    float side=smoothstep(.10,.94,facing);
    float nearWall=saturate(.48+dot(n,_Player.xy*float2(.11,.19)));
    float edge=saturate(.75*side+.66*rim);
    float3 room=lerp(_TunnelBody.rgb,_TunnelRim.rgb,edge);
    float wrap=.045+.095*saturate(.42-n.y)+edge*(.32+.25*nearWall);
    float strength=_TunnelBody.w;
    if(_Stage.w>0) strength*=1-smoothstep(0,.16,_PrintTime);
    // Keep pigment in the reflection and reserve the sharp white glints
    // for the key lights. A dark swatch contributes no light.
    float peak=max(room.r,max(room.g,room.b));
    float3 reflected=room*(.78+.22*c);
    return c+min(strength*wrap,1.0)*(reflected-.77*peak*c);
}

float3 enamel(float3 dye,float2 n,float rim,float tint,float softness)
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
    c=tunnelReflection(c,n,rim);
    c=lerp(c,float3(1,1,.96),glint(n,softness)*.93);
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

float2 wavePoint(float2 local,out float2 wave,out float2 stream,out float swell)
{
    float time=_Liquid.x;
    float bounce=_Liquid.y;
    float strength=_Liquid.z;
    float2 wind=_Wind.xy;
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
float4 skinOver(float4 bg,float2 local,float4 torn,float tornColor,float aa,float3 tubeLight)
{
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
        // See a little farther around the paint when Gellu is off axis.
        // Change the viewing direction for the reflection, never coverage.
        float2 eyeRay=(_Player.xy+screenAxis(local,_Player))*_Flight.x;
        normal+=eyeRay*(.36*sqrt(saturate(1-dot(normal,normal))));
        normal=lerp(normal,torn.xy,strand);
        normal*=rsqrt(max(1,dot(normal,normal)));
        float pool=sin(stream.y*4.5+wave.x*.72+time*1.65)+.66*sin(stream.x*5.1-wave.y-time*1.3);
        float rim=exp(min(0,dist)*31);
        rim=lerp(rim,saturate(dot(bud.xy,bud.xy)),lift);
        rim=lerp(rim,saturate(dot(normal,normal)),strand*_Tear.y);
        float transfer=max(budMix,lift);
        rest=lerp(rest-.055*dip.yz-.12*pressure.yz-transport,source.xy,transfer);
        float pigment=pigmentAt(rest);
        coating=lerp(coating,ink(incoming.z),incoming.w);
        coating=lerp(coating,paint(source.z,_Stage.y),transfer);
        float3 bodyDye=flownDye(coating,pigment,lerp(data.a,.32,transfer));
        float3 dye=lerp(bodyDye,tornDye(torn.z,_FX.y,tornColor),strand);
        float tint=(strength*pool*.105+roll*(relief.z-.42)*.17+.045*dip.w+.075*pressure.w)
                    *(1-transfer)*(1-strand);
        tint+=_Roll.z*.118*lerp(pigment,tornColor,strand)+pickup.w*(1-strand);
        float3 c=enamel(dye,normal,rim,tint,.029+aa*3.6);
        c=coatLight(c,lip,screenAxis(lip.xy,_Player));
        if(_Stage.w>0) c=lerp(c,bg.rgb,smoothstep(.08,.74,squeeze));
        // Let a passing tube catch the curved wet edge without tinting
        // the whole figure or changing the cut silhouette.
        float grazing=.36*rim+.22*dot(normal,normal);
        c+=grazing*(tubeLight-.32*c*max(tubeLight.r,max(tubeLight.g,tubeLight.b)));
        c+=.014*(hash21(floor(local*315))-.5);
        bg=lerp(bg,float4(c,1),1-smoothstep(-aa,aa,dist));
    }
    return bg;
}

float3 skin(float3 bg,float2 local,float4 torn,float tornColor,float aa,float3 tubeLight)
{
    return skinOver(float4(bg,1),local,torn,tornColor,aa,tubeLight).rgb;
}

float3 drawLiquid(float3 bg,float2 p,float aa,float3 tubeLight)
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
            bg=drawCut(bg,torn,dye,aa);
            torn.w=1;
        }
    }
    [branch] if(inBody) bg=skin(bg,local,torn,dye,aa,tubeLight);
    return drawDrops(bg,p,aa,float3x3(1,0,0,0,1,0,0,0,1));
}

float3 drawLiquid(float3 bg,float2 p,float aa)
{
    return drawLiquid(bg,p,aa,0);
}
