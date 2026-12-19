#include "SplatScore.hlsl"

// x is signing time and w is the number of volumes. The ink uses the
// pickup clock rate, independent of the body circulation speed.
float4 _Signing;
float4 _SignFrames[10]; // center, size, roll
float4 _SignGlyphs[10]; // stroke range, swirl phase, time relative to impact
float4 _SignStrokes[512], _SignSpray[36];

// The vector from each stroke axis is the projected normal of its round
// cross-section. Smooth joints blend both height and slope before shading.
float3 letterUnion(float3 a,float3 b,float width)
{
    float h=saturate(.5+.5*(a.z-b.z)/width);
    float3 gel=lerp(a,b,h);
    gel.z-=width*h*(1-h);
    return gel;
}

float3 letterVolume(float2 p,float2 range,float radius)
{
    float3 best=float3(0,0,10);
    [loop] for(int j=(int)range.x;j<(int)range.y;j++)
    {
        float4 stroke=_SignStrokes[j];
        float2 q=p-stroke.xy, axis=stroke.zw-stroke.xy;
        q-=axis*saturate(dot(q,axis)/max(1e-6,dot(axis,axis)));
        best=letterUnion(best,float3(q/radius,length(q)-radius),.043);
    }
    return best;
}

float3 letterSplash(float3 surface,float2 q,int slot,float age)
{
    // Only a few short jets escape along the outer contour. No dilation
    // across internal spaces and no late movement of the stroke itself.
    float t=saturate(age/.19);
    float travel=t*(2-t);
    [unroll] for(int i=0;i<6;i++)
    {
        float4 jet=_SignSpray[slot*6+i];
        float2 v=q-jet.xy;
        float seed=frac(i*.38197+slot*.627);
        float forward=dot(v,jet.zw);
        float extension=(.14+.22*seed)*travel;
        float along=clamp(forward,.13,.13+.64*extension);
        float2 trail=v-along*jet.zw;
        float radius=lerp(.095,.027,saturate((along-.13)/max(.01,extension*.58)));
        float3 jetSurface=float3(trail/radius,length(trail)-radius);
        float2 bead=v-jet.zw*(.15+extension);
        bead.y+=.054*t*t*seed;
        float r=.038+.033*seed;
        float3 tip=float3(bead/r,length(bead)-r);
        surface=letterUnion(surface,letterUnion(jetSurface,tip,.024),.045);
    }
    return surface;
}

// Use the pickup's normalized color field across the whole glyph. The
// depth of each rounded stroke steers the eddy just like a pickup lobe.
float3 letterInk(float2 q,float2 slope,float4 glyph,float time)
{
    // Capitals already span roughly one pickup. Scale the two small marks
    // into the same range without changing their actual size on the wall.
    if(glyph.y-glyph.x==1)
    {
        float4 stroke=_SignStrokes[(int)glyph.x];
        q*=stroke.x==stroke.z ? 4.7 : 2.15;
    }
    float4 traits=frac(glyph.z*float4(2.81,4.53,1.21,7.73));
    slope*=rsqrt(max(1,dot(slope,slope)));
    float3 n=float3(slope,sqrt(saturate(1-dot(slope,slope))));
    float3 hit=float3(q,.56*n.z);
    return pickupPigment(pickupInkPosition(hit,n,1-n.z,traits,time*_PickupLook.z));
}

float3 signLetter(float3 bg,float2 p,float aa,int i)
{
    float4 frame=_SignFrames[i], glyph=_SignGlyphs[i];
    float age=glyph.w;
    float arrived=smoothstep(0,.095,age);
    float neighbor=saturate(-age-2);
    float s,c;
    sincos(frame.w,s,c);
    float2 d=(p-frame.xy)/frame.z;
    float2 local=float2(c*d.x+s*d.y,c*d.y-s*d.x);
    if(any(abs(local)>1.54)) return bg;
    float pixel=min(.12,aa/frame.z);
    float mobility=1-arrived;
    float time=_Liquid.x+_Signing.x-max(0,age-.045);
    float2 wave,stream;
    float swell;
    float2 ripple=waveSurface(local,time,0,0,wave,stream,swell);
    float2 q=lerp(local,ripple,.17+.83*mobility);
    float3 relief=rollingPaint(q+.018*_Liquid.z*wave);
    float radius=.179+.016*arrived+mobility*(_Roll.x*_Roll.y*.015*relief.z-.008*_Liquid.z*swell);
    float3 volume=letterVolume(q,glyph.xy,radius);
    [branch] if(age>=0) volume=letterSplash(volume,q,i,age);

    float dist=volume.z;
    float2 n=volume.xy;
    // A thin contact edge appears only once the ink touches porcelain.
    if(arrived>0) bg*=1-.28*arrived*exp(-max(0,dist)*30);
    [branch] if(dist>pixel) return bg;

    // Keep the player's glazing and pressure bulges over the pickup ink.
    float strength=_Liquid.z;
    float3 dye=letterInk(q,n,glyph,time);
    float lip=exp(min(0,dist)*26);
    n=lerp(n,n*(.36+.55*lip),arrived);
    n+=strength*(.058*wave+.043*sin(local*9+wave.yx+time))*(.27+.73*mobility);
    n+=_Roll.x*relief.xy*(.26+.32*mobility);
    n=float2(c*n.x-s*n.y,c*n.y+s*n.x);
    n*=rsqrt(max(1,dot(n,n)));
    float tint=.093*strength*(sin(stream.y*4.5+wave.x*.72+time*1.65)+.66*sin(stream.x*5.1-wave.y-time*1.3));
    float3 gel=enamel(dye,n,lip,tint,.03+pixel*3.6,p,1,.18);
    gel=lerp(gel,gel*.70+.052,neighbor);
    return lerp(bg,gel,1-smoothstep(-pixel,pixel,dist));
}

float3 signWall(float3 wall,float2 p,float aa)
{
    wall=splatScore(wall,p,aa);
    [loop] for(int i=0;i<(int)_Signing.w;i++)
        wall=signLetter(wall,p,aa,i);
    return wall;
}
