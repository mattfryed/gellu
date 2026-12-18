// All distances here are in the authored gate's plane. The collision band
// is the glass radius. Only scattered light extends beyond the glass.
float4 _Neon, _Enamel, _FinishParams;
float4 _TunnelParams, _TunnelColors[7];
#include "FinishWall.hlsl"

float2 gateNormal(float2 p,float d)
{
    // Derive the slope in screen space, including the Y flip of a blit.
    float2 g=float2(ddx(d)*ddx(p.x),ddy(d)*ddy(p.y));
    return g*rsqrt(max(dot(g,g),1e-18));
}

float3 glassTube(float3 bg,float2 p,float dist,float2 radial,float pixel,float power)
{
    float radius=_Rules.z;
    float x=dist/radius;
    float r=abs(x);
    float w=pixel/radius;
    float mask=lineAt(x,1,w);
    float3 gas=_Neon.rgb;
    float halo=max(0,r-.73);
    float spill=.54*exp(-halo*1.4)+.122*exp(-halo*.36)+.031*exp(-halo*.105);
    bg+=power*_Neon.w*gas*spill;
    [branch] if(mask>0)
    {
        // Smaller luminous gas column, followed by a dark clear annulus
        // and a second thin image of the discharge at grazing incidence.
        float core=lineAt(x,.52,w);
        float center=lineAt(x,.22,w+.15);
        float rim=lineAt(r-.89,.083,w);
        float3 light=gas*1.12+lerp(gas,1,.94)*(.17+.73*center);
        float3 shell=bg*.30+gas*(.19+.68*rim)*power;
        float3 tube=lerp(shell,light*power,core);
        // Two long softboxes reflected in a circular cross-section. The
        // reflection rolls over the tube as the viewing angle changes.
        float3 N=float3(radial*clamp(x,-1,1),sqrt(saturate(1-x*x)));
        float3 V=normalize(float3(-p*_Flight.x,1));
        float3 R=reflect(-V,N);
        float strip=lineAt(R.y-.51+.24*R.x,.12,.09+w*1.12);
        float fresnel=rim*(.28+.72*saturate(.5+R.y));
        float shine=(.74*strip*(1-.89*core)+.42*fresnel)/(1+2*w);
        tube+=float3(.86,.95,1)*(_FinishParams.x*shine*sqrt(power));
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

float3 unfocusedGlass(float3 bg,float dist,float blur,float power)
{
    float r=_Rules.z;
    float shell=lensStrip(dist,r,blur);
    float core=lensStrip(dist,.52*r,blur);
    float hot=lensStrip(dist,.22*r,blur);
    float broad=sqrt(blur*blur+31*r*r);
    float halo=.38*lensStrip(dist,1.4*r,blur+.6*r)
              +.31*lensStrip(dist,3.1*r,broad)+.032*exp(-abs(dist)*.105/r);
    float3 gas=_Neon.rgb;
    float3 glow=gas*(.31*shell+.81*core+_Neon.w*halo)
               +lerp(gas,1,.94)*(.17*core+.73*hot)+_FinishParams.x*.048*shell;
    return bg*(1-.7*shell-.3*core)+power*glow;
}

float porcelainBorder(float2 local)
{
    float radius=_Flight.x>0 ? _TunnelParams.x : .20;
    float2 v=abs(local)-aperture+radius;
    return length(max(v,0))+min(max(v.x,v.y),0)-radius;
}

// In the distance a divider reads as a luminous plane. Up close the
// white porcelain comes through, catching colored light at the seam.
float3 luminousFace(float2 local,float3 light)
{
    float2 uv=local/aperture;
    float soft=saturate(1-.52*dot(uv,uv));
    return (.89*light+.056+soft*(.13*light+.061))*_TunnelParams.y;
}

// Measure both falloffs in the divider's own plane. The cove therefore
// banks, grows and shifts with its wall, including after contact.
float3 tunnelSurface(float2 p,float2 local,float outside,float3 nearLight,float3 farLight)
{
    float d=max(0,outside)/max(.2,_TunnelParams.z);
    float halo=exp(-.64*d), wash=exp(-.16*d);
    float vertical=local.y/(aperture.y+max(0,outside));
    float ceiling=.82+.16*vertical*vertical-.085*vertical;
    float falloff=rcp(1+.0032*dot(p,p));
    float3 diffuse=nearLight*(ceiling*falloff+.11*wash)+.011;
    // The narrow return catches the light of the next room, with a
    // broader, less intense wash continuing along the floor and ceiling.
    float3 radiance=lerp(diffuse,farLight,.34*halo+.20*wash);
    radiance+=(.056+.13*farLight)*halo+.029*wash;
    // A broad pool of reflected light below the wall gives the floor a
    // little more depth while keeping the corners seamless.
    radiance+=nearLight*(.18*max(0,-vertical)*wash*(1-halo));
    return radiance*_TunnelParams.y;
}

float3 divider(float3 bg,float3 face,float2 p,float2 local,float opening,float pixel,float depth,int slot)
{
    float outside=porcelainBorder(local);
    float3 room=_TunnelColors[slot].rgb;
    float3 light=_TunnelColors[slot==5 ? 0 : slot+1].rgb;
    float3 sides=tunnelSurface(p,local,outside,room,light);
    float3 haze=luminousFace(local,light);
    // Reflect the room on the outer roll and the adjoining room in the
    // reveal, keeping the center of a close wall recognizably ceramic.
    float edge=exp(min(0,outside)*1.15);
    float lip=exp(-max(0,opening)*3);
    float3 bounce=(room*(.064+.30*edge)+light*(.09+.20*lip))*_TunnelParams.y;
    face=face*(.81-.17*edge+.42*bounce)+bounce*.32;
    float z=max(0,depth);
    face=lerp(face,haze,1-rcp(1+2.75*z*z));
    float reveal=1-smoothstep(.015,.14,opening);
    face*=1-.38*reveal*smoothstep(.08,.8,z);
    face=lerp(bg,face,smoothstep(-pixel,pixel,opening));
    face=lerp(face,haze,smoothstep(2.8,4,z));
    return lerp(face,sides,smoothstep(-pixel,pixel,outside));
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
                 FinishSurface relief,int slot)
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
    face*=1-relief.shadow;
    [branch] if(relief.coverage>0)
    {
        float tilt=length(relief.slope);
        float3 raised=ceramic(p,relief.position,relief.slope,tilt*(1.1-.88*tilt));
        float lift=relief.height/letterHeight;
        raised*=.68+.39*lift-.18*relief.foot;
        face=lerp(face,raised,relief.coverage);
        slope=lerp(slope,tilt,relief.coverage);
    }
    // The bulk channel follows missing limbs and regrowth. Borrow it for
    // soft contact shading only as the panel comes within reach of Gellu.
    float separation=abs(depth);
    [branch] if((_Stage.w==0 || _PrintTime<.16) && separation<.24 && all(abs(p-_Player.xy)<3.7))
    {
        float2 cast=float2(.056,-.085)*(1+separation*3);
        float4 body=_Body.SampleLevel(sampler_Body,localPoint(p-cast,_Player)*_AtlasScale+.5,0);
        float proximity=1-smoothstep(.015,.24,separation);
        if(_Stage.w>0) proximity*=1-smoothstep(0,.16,_PrintTime);
        face*=1-proximity*.32*body.a;
        face+=proximity*paint(body.g,_Stage.y)*.19*body.a*slope;
    }
    if(_Flight.x>0) return divider(bg,face,p,local,opening,pixel,depth,slot);
    float fog=rcp(1+4.7*max(0,depth)*max(0,depth));
    face=lerp(float3(.026,.033,.044),face,fog);
    return lerp(bg,face,cover);
}
