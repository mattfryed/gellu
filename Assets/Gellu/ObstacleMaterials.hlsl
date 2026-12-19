// All distances here are in the authored gate's plane. The collision band
// is the glass radius. Only scattered light extends beyond the glass.
float4 _Neon, _NeonPanels[4], _Enamel, _FinishParams;
Texture2D _GuideMap;
float4 _Guide; // inverse map span, distance range, animated radius, alignment
#include "TunnelSurface.hlsl"
#include "FinishWall.hlsl"

float2 gateNormal(float2 p,float d)
{
    // Derive the slope in screen space, including the Y flip of a blit.
    float2 g=float2(ddx(d)*ddx(p.x),ddy(d)*ddy(p.y));
    return g*rsqrt(max(dot(g,g),1e-18));
}

// Distances to round-ended strokes baked in the opening's local frame.
// Grow the actual stroke, with only subpixel coverage at its boundary.
float3 fitGuide(float3 bg,float2 q,float aa,float visible)
{
    float radius=_Guide.z;
    [branch] if(radius<=0 || visible<=0) return bg;
    float d=(1-_GuideMap.SampleLevel(sampler_Body,q*_Guide.x+.5,0).r)*_Guide.y;
    aa=min(aa,_Guide.y-radius);
    float coverage=saturate((radius-d+aa)/(2*aa))*saturate(radius/aa);
    float3 gas=_Neon.rgb;
    // Preserve the hue. Lift the lighter channels as well so a saturated
    // primary can brighten even when one component is already at one.
    float peak=max(gas.r,max(gas.g,gas.b));
    float3 color=lerp(.63*gas,gas+.20*peak,_Guide.w);
    return lerp(bg,saturate(color),coverage*visible);
}

float4 glassTube(float2 p,float dist,float2 radial,float pixel,float power,float3 gas)
{
    float radius=_Rules.z;
    float x=dist/radius;
    float r=abs(x);
    float w=pixel/radius;
    float mask=lineAt(x,1,w);
    float halo=max(0,r-.73);
    float spill=.54*exp(-halo*1.4)+.122*exp(-halo*.36)+.031*exp(-halo*.105);
    float4 bg=float4(power*_Neon.w*gas*spill,1);
    [branch] if(mask>0)
    {
        // Smaller luminous gas column, followed by a dark clear annulus
        // and a second thin image of the discharge at grazing incidence.
        float core=lineAt(x,.52,w);
        float center=lineAt(x,.22,w+.15);
        float rim=lineAt(r-.89,.083,w);
        float3 light=gas*1.12+lerp(gas,1,.94)*(.17+.73*center);
        float4 shell=bg*.30+float4(gas*(.19+.68*rim)*power,0);
        float4 tube=lerp(shell,float4(light*power,0),core);
        // Two long softboxes reflected in a circular cross-section. The
        // reflection rolls over the tube as the viewing angle changes.
        float3 N=float3(radial*clamp(x,-1,1),sqrt(saturate(1-x*x)));
        float3 V=normalize(float3(-p*_Flight.x,1));
        float3 R=reflect(-V,N);
        float strip=lineAt(R.y-.51+.24*R.x,.12,.09+w*1.12);
        float fresnel=rim*(.28+.72*saturate(.5+R.y));
        float shine=(.74*strip*(1-.89*core)+.42*fresnel)/(1+2*w);
        tube.rgb+=float3(.86,.95,1)*(_FinishParams.x*shine*sqrt(power));
        bg=lerp(bg,tube,mask);
    }
    return bg;
}

// Integral of a lit strip across a soft lens footprint. Once the footprint
// is wider than the tube the peak falls as its light spreads out.
float lensStrip(float d,float width,float blur)
{
    return smoothstep(-blur,blur,d+width)-smoothstep(-blur,blur,d-width);
}

float4 unfocusedGlass(float4 bg,float dist,float blur,float power,float3 gas)
{
    float r=_Rules.z;
    float shell=lensStrip(dist,r,blur);
    float core=lensStrip(dist,.52*r,blur);
    float hot=lensStrip(dist,.22*r,blur);
    float broad=sqrt(blur*blur+31*r*r);
    float halo=.38*lensStrip(dist,1.4*r,blur+.6*r)
              +.31*lensStrip(dist,3.1*r,broad)+.032*exp(-abs(dist)*.105/r);
    float3 glow=gas*(.31*shell+.81*core+_Neon.w*halo)
               +lerp(gas,1,.94)*(.17*core+.73*hot)+_FinishParams.x*.048*shell;
    return bg*(1-.7*shell-.3*core)+float4(power*glow,0);
}

// One glaze and lighting environment for both the slab and raised type.
float3 ceramic(float2 p,float2 local,float2 tilt,float edge)
{
    float3 N=float3(tilt,sqrt(saturate(1-dot(tilt,tilt))));
    float3 V=normalize(float3(-p*_Flight.x,1));
    float3 R=reflect(-V,N);
    float key=saturate(dot(N,float3(-.46,.64,.615)));
    float shade=.31+.50*key+.098*local.y/aperture.y-.038*local.x/aperture.x;
    float3 face=_Enamel.rgb*shade;
    // Pearly cool skylight, opposed by a long warm highlight in the glaze.
    float2 q=R.xy+float2(.018*local.y,-.018*local.x);
    float panel=q.x-.43*q.y+.22;
    float window=lineAt(panel,.052,.058)*smoothstep(-.24,.18,q.y);
    float broad=exp(-22*panel*panel)*smoothstep(-.38,.28,q.y);
    float stripe=lineAt(q.y+.115*q.x+.25,.013,.034);
    float3 gloss=float3(.95,.975,1)*(.145*window+.11*broad+.062*stripe);
    float edgeLight=pow(saturate(.5+.5*R.y),7)+.57*pow(saturate(.5-.5*R.x),14);
    gloss+=edge*(.62*edgeLight+.08);
    return face+gloss*_Enamel.w;
}

// Project the thickness of the reveal along the view ray. The slab opens
// out towards the eye, so even off-axis the back edge is the true opening.
float3 porcelain(float3 bg,float2 p,float2 local,float opening,float frontOpening,float pixel,float depth,
                 FinishSurface relief,int slot,float3 shell)
{
    float outside=porcelainBorder(local);
    float cover=smoothstep(-pixel,pixel,min(opening,-outside));
    // Round the transition where the near face falls behind the far lip.
    float h=saturate(1-abs(opening-frontOpening)/.07);
    float lip=min(opening,frontOpening)-.0175*h*h-.057*_FinishParams.y;
    float2 toHole=-gateNormal(p,lip);
    float2 toEdge=gateNormal(p,outside);
    float margin=-outside*(_Flight.x>0 ? 3.5 : 1);
    float front=min(lip,margin);
    float2 side=lip < margin ? toHole : toEdge;
    float bevel=_FinishParams.z;
    float slope=saturate(1-front/bevel);
    float3 N=float3(side*slope,sqrt(saturate(1-slope*slope)));
    float key=saturate(dot(N,float3(-.46,.64,.615)));
    float3 white=_Enamel.rgb;
    float3 face=ceramic(p,local,N.xy,slope*smoothstep(-pixel,bevel*.34,front));
    // A recessed, shaded return and a narrow glint along the back edge.
    float u=saturate(opening/max(.001,opening-lip));
    float3 recess=white*float3(.82,.90,1)*(.17+.29*key)*(.57+.43*u);
    recess+=.105*_Enamel.w*lineAt(opening,.009,pixel);
    face=lerp(recess,face,smoothstep(-pixel,pixel,lip));
    face*=1-.16*exp(-max(0,opening)*5.5);
    [branch] if(relief.finish>0)
    {
        float2 tilt=lerp(N.xy,relief.slope,relief.coverage);
        float3 normal=float3(tilt,sqrt(saturate(1-dot(tilt,tilt))));
        face=finishShade(white,float3(relief.position,relief.height),normal,_Enamel.w,0,relief.foot,pixel);
        slope=length(tilt);
    }
    // The bulk channel follows missing limbs and regrowth. Borrow it for
    // soft contact shading only as the panel comes within reach of Gellu.
    float separation=abs(depth);
    [branch] if((_Stage.w==0 || _PrintTime<.16) && separation<.24 && all(abs(p-_Player.xy)<3.7))
    {
        float2 cast=float2(.056,-.085)*(1+separation*3);
        float strength=.32;
        if(relief.finish>0)
        {
            FinishLight key=finishLightAt(float3(relief.position,relief.height));
            float gap=.18+separation*2;
            cast=-key.L.xy*gap/max(.28,key.L.z);
            strength=.26*_KeyShadow.y*saturate(dot(key.flux,float3(.3,.6,.1))*1.45)*saturate(key.L.z*4);
        }
        float4 body=_Body.SampleLevel(sampler_Body,localPoint(p-cast,_Player)*_AtlasScale+.5,0);
        float proximity=1-smoothstep(.015,.24,separation);
        if(_Stage.w>0) proximity*=1-smoothstep(0,.16,_PrintTime);
        face*=1-proximity*strength*body.a;
        face+=proximity*paint(body.g,_Stage.y)*.19*body.a*slope;
    }
    if(_Flight.x>0) return divider(bg,face,local,opening,pixel,depth,slot,shell);
    float fog=rcp(1+4.7*max(0,depth)*max(0,depth));
    face=lerp(float3(.026,.033,.044),face,fog);
    return lerp(bg,face,cover);
}
