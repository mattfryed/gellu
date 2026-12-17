// All distances here are in the authored gate's plane. The collision band
// is the glass radius. Only scattered light extends beyond the glass.
float4 _Neon, _Enamel, _FinishParams;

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

float porcelainBorder(float2 local)
{
    float2 v=abs(local)-aperture+.20;
    return length(max(v,0))+min(max(v.x,v.y),0)-.20;
}

// Project the thickness of the reveal along the view ray. The slab opens
// out towards the eye, so even off-axis the back edge is the true opening.
float3 porcelain(float3 bg,float2 p,float2 local,float opening,float frontOpening,float pixel,float depth)
{
    float outside=porcelainBorder(local);
    float cover=smoothstep(-pixel,pixel,min(opening,-outside));
    // Round the transition where the near face falls behind the far lip.
    float h=saturate(1-abs(opening-frontOpening)/.07);
    float lip=min(opening,frontOpening)-.0175*h*h-.057*_FinishParams.y;
    float2 toHole=-gateNormal(p,lip);
    float2 toEdge=gateNormal(p,outside);
    float front=min(lip,-outside);
    float2 side=lip < -outside ? toHole : toEdge;
    float bevel=_FinishParams.z;
    float slope=saturate(1-front/bevel);
    float3 N=float3(side*slope,sqrt(saturate(1-slope*slope)));
    float3 V=normalize(float3(-p*_Flight.x,1));
    float3 R=reflect(-V,N);
    float key=saturate(dot(N,float3(-.46,.64,.615)));
    float shade=.31+.50*key+.098*local.y/aperture.y-.038*local.x/aperture.x;
    float3 white=_Enamel.rgb;
    float3 face=white*shade;
    // Pearly cool skylight, opposed by a long warm highlight in the glaze.
    float2 q=R.xy+float2(.018*local.y,-.018*local.x);
    float panel=q.x-.43*q.y+.22;
    float window=lineAt(panel,.052,.058)*smoothstep(-.24,.18,q.y);
    float broad=exp(-22*panel*panel)*smoothstep(-.38,.28,q.y);
    float stripe=lineAt(q.y+.115*q.x+.25,.013,.034);
    float3 gloss=float3(.95,.975,1)*(.145*window+.11*broad+.062*stripe);
    float edgeLight=pow(saturate(.5+.5*R.y),7)+.57*pow(saturate(.5-.5*R.x),14);
    gloss+=slope*(.62*edgeLight+.08)*smoothstep(-pixel,bevel*.34,front);
    face+=gloss*_Enamel.w;
    // A recessed, shaded return and a narrow glint along the back edge.
    float u=saturate(opening/max(.001,opening-lip));
    float3 recess=white*float3(.82,.90,1)*(.17+.29*key)*(.57+.43*u);
    recess+=.105*_Enamel.w*lineAt(opening,.009,pixel);
    face=lerp(recess,face,smoothstep(-pixel,pixel,lip));
    face*=1-.16*exp(-max(0,opening)*5.5);
    // The bulk channel follows missing limbs and regrowth. Borrow it for
    // soft contact shading only as the panel comes within reach of Gellu.
    [branch] if(depth<.24 && all(abs(p-_Player.xy)<3.7))
    {
        float2 cast=float2(.056,-.085)*(1+depth*3);
        float4 body=_Body.SampleLevel(sampler_Body,localPoint(p-cast,_Player)*_AtlasScale+.5,0);
        float proximity=1-smoothstep(.015,.24,depth);
        face*=1-proximity*.32*body.a;
        face+=proximity*paint(body.g,_Stage.y)*.19*body.a*slope;
    }
    float fog=rcp(1+4.7*depth*depth);
    face=lerp(float3(.026,.033,.044),face,fog);
    return lerp(bg,face,cover);
}
