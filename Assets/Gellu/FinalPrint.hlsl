// All distances here are in the captured pose until conversion to wall units.
#define PRINT_JETS 28
Texture2D _PrintDistance;
float _PrintSpread;
float4 _PrintJets[8*PRINT_JETS], _PrintBeads[8*PRINT_JETS];

float poolJoin(float d,float e,float width)
{
    float h=max(0,width-abs(d-e));
    return min(d,e)-.25*h*h/width;
}

// Thin threads and tiny beads can be narrower than a derivative quad.
// Carry a rounded slope with their distance, including through a merge.
float3 gelDrop(float2 v,float radius)
{
    float r=length(v);
    return float3(v/max(.009,max(radius,r)),r-radius);
}

float3 gelJoin(float3 d,float3 e,float width)
{
    float h=saturate(.5+.5*(d.z-e.z)/width);
    float3 joined=lerp(d,e,h);
    joined.z-=h*(1-h)*width;
    return joined;
}

float3 jetFrame(float3 d,float2 axis,float2 side)
{
    return float3(d.x*axis+d.y*side,d.z);
}

// A flying drop stretches along its path. On contact only its shape
// changes. Neighbors can join as their footprints round out in place.
void sprayDrop(float2 b,float2 landing,float radius,float t,float hit,inout float3 drops)
{
    float u=saturate(t/hit);
    float age=max(0,t-hit);
    float2 v=b-landing*(u*(1.64-.64*u));
    float settle=smoothstep(.81,1,u);
    float jiggle=sin(26*age)*exp(-age*6.5);
    v.x*=lerp(.57,.97,settle)+.085*jiggle;
    float r=radius*(.72+.23*settle+.14*smoothstep(0,.38,age)+.09*jiggle);
    drops=gelJoin(drops,gelDrop(v,r),.001+.54*r);
}

// Follow the same curved centerline on the way out and back. Moving
// the tip never pivots or stretches the part already on the porcelain.
float arcOffset(float s,float bow)
{
    return bow*4*s*(1-s);
}

float3 castGel(float3 d,float2 q,int tier,float age,float exposure)
{
    float3 stray=float3(0,0,10);
    [loop] for(int j=0;j<PRINT_JETS;j++)
    {
        int k=tier*PRINT_JETS+j;
        float4 jet=_PrintJets[k];
        float4 bead=_PrintBeads[k];
        float t=age-contactDelay(jet.xy)*.74;
        float len=max(.001,length(jet.zw));
        float2 axis=jet.zw/len;
        float2 side=float2(-axis.y,axis.x);
        float2 v=q-jet.xy;
        float2 b=float2(dot(v,axis),dot(v,side));
        float flight=bead.x;
        float seed=bead.w;
        float width=bead.y;
        // A larger pool can feed longer tongues. Borrow from the free
        // flight budget so the spray still lands inside the panel.
        float extra=min(.68*flight,len*.51*(_PrintSpread-1))*saturate(min(tier,_PrintCore.w));
        len+=extra;
        flight-=max(0,extra);
        // Cull in the jet's frame before evaluating the moving surface.
        [branch] if(t<=0 || width<=0 || b.x<-.45-width || b.x>len+flight+.52 ||
                   abs(b.y)>.42+width*1.55+flight*.18) continue;

        float hit=.16+.082*seed;
        float u=saturate(t/hit);
        float landed=max(0,t-hit);
        float gather=smoothstep(0,.64+.72*seed,landed);
        float relax=smoothstep(0,.24+.21*seed,landed);
        float jiggle=sin(24*landed)*exp(-landed*5.6);
        // Limit recoil in wall units even on the longest throws.
        float pull=min(.078/len,.095)*(.58*relax+.42*gather);
        float head=u*(2-u)-pull;
        float bow=(seed-.5)*len*.15;
        float2 end=float2(len*head,arcOffset(head,bow));
        float s=clamp(b.x/len,0,head);
        float2 delta=b-float2(len*s,arcOffset(s,bow));
        float w=width*smoothstep(0,.063,t);
        float skirt=1-smoothstep(0,1,s);
        float waist=4*s*(1-s);
        // Retain a stout neck on most lobes. The few that part leave
        // their material in the rounded tip and the shoulder of the pool.
        float split=(1-smoothstep(.14,.44,seed))*smoothstep(.14,.34,len);
        float pinch=split*smoothstep(.65*hit,hit+.15,t);
        float r=w*(.18+.17*seed+.18*(1-relax)*waist+.044*jiggle);
        r+=w*.097*waist*sin(9*s+13*seed);
        r+=min(w*(.81+.39*seed),end.x*.37)*skirt*skirt;
        r-=w*pinch*smoothstep(.28,.64,s)*(1-smoothstep(.80,1,s))*.84;
        float3 neck=gelDrop(delta,r);
        float tip=w*(bead.z*(.75+.22*relax+.14*gather)+.14*pinch+.066*jiggle);
        float3 bulb=gelDrop(b-end,tip);
        float joint=.001+.68*w;
        float3 strand=jetFrame(gelJoin(neck,bulb,joint),axis,side);
        d=gelJoin(d,strand,joint*2.25);

        // Most of the spray stays together. A partial layer shares the
        // released volume with the one underneath it.
        [branch] if(exposure>0 && b.x>-.25 && abs(b.y)<.35+flight*.18)
        {
            float size=exposure*sqrt(w)*(.083+.136*bead.z+.044*seed);
            float arrival=.21+.102*seed+.043*flight;
            float2 land=float2(len+flight*(.18+.56*seed),(bead.z-.52)*flight*.34);
            float3 drops=float3(0,0,10);
            sprayDrop(b,land,size,t,arrival,drops);
            if(seed<.46)
            {
                float2 neighbor=land+size*float2(1.22,2.1*bead.z-1.2);
                sprayDrop(b,neighbor,.67*size,t,arrival*1.13,drops);
            }
            if(bead.z>.46)
            {
                float2 ray=float2(len+flight,(seed-.47)*.31*flight);
                sprayDrop(b,ray,size*(.28+.34*seed),t,arrival*1.06,drops);
            }
            // A few small flecks travel in the wake of heavier clumps.
            if(flight>.32 && seed>.19)
            {
                float2 fleck=land+float2(.10+.27*bead.z,.25*(seed-.63))*flight;
                sprayDrop(b,fleck,size*(.16+.15*seed),t,arrival*.94,drops);
            }
            if(drops.z<stray.z) stray=jetFrame(drops,axis,side);
        }
    }
    return gelJoin(d,stray,.05*exposure+.001);
}

// Surface tension bridges the hard steps. Filter the letter cross-section
// at mid-height so the sheet turns continuously even at an occluding lip.
// The same rounded profile drives the footprint, timing and wet reflection.
void drapeFilm(float2 p,float2 ray,inout FinishSurface surface)
{
    float2 mid=p-ray*(.5*letterHeight);
    float r=.062+.032*saturate(_PrintCore.w*.33);
    float2 a=float2(r,r),b=float2(r,-r);
    float4 taps=float4(typeDistance(mid+a),typeDistance(mid-a),
                       typeDistance(mid+b),typeDistance(mid-b));
    float2 slope=(taps.x-taps.y)*a+(taps.z-taps.w)*b;
    slope*=rsqrt(max(.000001,dot(slope,slope)));
    float sd=lerp(typeDistance(mid),dot(taps,.25),.78);
    float bend=1.86*r+abs(dot(ray,slope))*.5*letterHeight;
    float rise=1-smoothstep(-bend,bend,sd);
    surface.height=rise*letterHeight;
    surface.position=p-ray*surface.height;
    surface.slope=slope*(1-smoothstep(0,bend,abs(sd-.012)));
    surface.foot=smoothstep(0,bend,sd)*(1-smoothstep(bend,bend+.10,sd));
}

// Evaluate the same contours for the visible color and for the lamp.
// Only the camera projection shifts the footprint around a raised lip.
void printSheets(float2 p,float2 ray,float aa,out float2 bodyPoint,
                 out FinishSurface surface,out float2 q,out float3 sheets[8])
{
    float time=_PrintTime;
    float2 impact=_Player.xy+screenAxis(_PrintCore.xy,_Player);
    float2 center=lerp(impact,_PrintFrame.xy,smoothstep(0,.15,time));
    surface=(FinishSurface)0;
    float u=saturate(time/.164);
    float scale=lerp(1,_PrintCore.z,u*(2-u));
    q=localPoint(p,float4(center,_Player.zw))/scale;
    float lag=contactDelay(q);
    q*=1+.093*sin(19*time)*lag*13*(1-smoothstep(.06,.205,time));
    bodyPoint=impact+screenAxis(q,_Player);

    // Project the flattening body onto the actual receiver. A sheet
    // spending part of its reach wrapping a return arrives later and
    // gathers at the foot. Preserve the raised body until local contact.
    drapeFilm(p,ray,surface);
    float rise=surface.height/letterHeight;
    float origin=1-smoothstep(-.14,.14,typeDistance(center));
    float crossing=abs(rise-origin);
    float travel=.019*(1-rise)+.013*crossing;
    float transfer=smoothstep(.015,.16,time-lag*.5);
    float2 filmPoint=localPoint(surface.position,float4(center,_Player.zw));
    float2 direction=filmPoint/max(.38,length(filmPoint));
    filmPoint+=direction*(.092*crossing-.027*surface.foot);
    q=lerp(q,filmPoint/scale,transfer);

    float2 wave,stream;
    float swell;
    float2 source=wavePoint(q+_PrintCore.xy,wave,stream,swell);
    float age=max(0,time-lag-travel);
    float phase=_PrintFrame.w;
    float spread=smoothstep(0,.135,age);
    // The folds are fixed in the contact frame. The reflection can
    // keep rippling long after the perimeter has stuck to the wall.
    float2 curl=sin(8*q.yx+phase+1.22*sin(6*q+phase)+.84);
    float2 pool=q+spread*(.026*curl+.011*sin(q.yx*24+curl)-.07*_Wind.xy);
    source=lerp(source,pool+_PrintCore.xy,spread);
    float2 uv=source*_AtlasScale+.5;
    float base=_PrintDistance.SampleLevel(sampler_Body,uv,0).r;
    base+=length(uv-saturate(uv))/_AtlasScale;
    base-=spread*(.028*_PrintFrame.z+.021*surface.foot);

    // Expand the pooled body once per coating. Only this pool is inherited.
    // A torn streamer never turns into a stack of concentric outlines.
    [unroll] for(int i=0;i<8;i++) sheets[i]=float3(0,0,10);
    float coats=_PrintCore.w;
    float2 radial=pool/max(.32,length(pool));
    // The outward rush drags pigment into long radial folds. Short
    // waves ride on a few broad, pressure-driven fans of paint.
    float theta=atan2(pool.y,pool.x+.00001);
    float angle=theta+.046*sin(6*theta+3*length(pool)+phase)+.058;
    float lobe=.56*cos(3*angle+phase)+.44*cos(5*angle-phase);
    float ridge=sin(13*angle+phase+curl.x*.7);
    float fine=sin(31*angle+1.17*ridge+curl.y);
    float thread=sin(54*angle+1.8*ridge+2.2*fine);
    float2 horizontal=float2(_Player.z,-_Player.w);
    float side=abs(dot(horizontal,radial));
    float fan=.34*lobe+.132*ridge+.083*fine+.025*thread+.26*dot(_Wind.xy,radial);
    // A glancing throw leaves one heavier fan across the plate.
    fan+=.32*side*side*(.58+cos(angle+phase+1.55));
    float bridge=.33+.11*side;
    // Keep the base imprint fixed. Taper only the extra expansion as
    // the outermost sheets approach the physical edges of the slab.
    float2 extent=abs(p)/aperture;
    float room=1-smoothstep(.69,.96,max(extent.x,extent.y));
    float spacing=min(1,_PrintSpread)+max(0,_PrintSpread-1)*room;
    [loop] for(int tier=0;tier<=int(ceil(coats));tier++)
    {
        float a=printAge(tier);
        if(a<=0) continue;
        float wet=sqrt(saturate(coats-tier+1));
        float t=max(0,a-lag*.67-travel);
        float f=saturate(t/.153);
        float release=f*(2-f);
        float fold=sin(8*angle+tier*4.17+phase+1.2*ridge+.84*curl.x+.27*fine);
        if(tier>0)
        {
            float settle=max(0,t-.153);
            float push=wet*release*(1+.032*(1-smoothstep(0,.53,settle))
                                   +.018*sin(24*settle)*exp(-settle*6));
            float width=(.135-.009*tier)*push*spacing;
            base-=width*max(.12,1+.73*fold+fan);
            // Press together the webs in the gaps between the limbs.
            // The pressure drops at the tips and stays high near the core.
            bridge+=push*(.47-.046*tier)*max(.13,.87+.16*side+fan+.37*fold)*lerp(1,spacing,.64);
            float web=length(pool)-bridge;
            base=poolJoin(base,web+.55*(1-push),.23*push+.001);
        }
        sheets[tier].z=base;
    }

    // Differentiate only the broad sheets, in uniform control flow.
    float2 pixel=float2(ddx(p.x),ddy(p.y));
    [unroll] for(int sheet=1;sheet<8;sheet++)
    {
        float d=sheets[sheet].z*scale;
        float2 n=float2(ddx(d),ddy(d))/pixel;
        sheets[sheet].xy=localPoint(n,float4(0,0,_Player.zw))*rsqrt(max(1,dot(n,n)));
    }
    // Round the stamped cell grid at the core. The base ink is often
    // thinner than the wave passing across it, especially at a fingertip.
    float2 tap=float2(.055*_AtlasScale,0);
    sheets[0].xy=float2(
        _PrintDistance.SampleLevel(sampler_Body,uv+tap,0).r-_PrintDistance.SampleLevel(sampler_Body,uv-tap,0).r,
        _PrintDistance.SampleLevel(sampler_Body,uv+tap.yx,0).r-_PrintDistance.SampleLevel(sampler_Body,uv-tap.yx,0).r)/.11;
    float border=porcelainBorder(p);
    [branch] if(border<aa)
    [loop] for(int layer=0;layer<=int(ceil(coats));layer++)
    {
        float a=printAge(layer);
        if(a<=0) continue;
        float exposure=sqrt(saturate(1-abs(coats-layer)));
        float3 film=sheets[layer];
        film=castGel(film,q,layer,a-travel,exposure);
        film.z*=scale;
        sheets[layer]=film;
    }
}

// Round the edge of each deposited coat and keep the central body
// thicker than the overlying thin skins. All heights are in wall units.
float filmDepth(float3 sheets[8])
{
    float h=0, outside=10;
    [unroll] for(int i=0;i<8;i++)
    {
        float t=saturate(-sheets[i].z/(i==0 ? .26 : .13));
        h+=(i==0 ? .14 : .058)*sqrt(t*(2-t));
        outside=min(outside,sheets[i].z);
    }
    // A rounded meniscus is shared by the whole outer footprint.
    float lip=saturate(-outside/.056);
    return h+.065*sqrt(lip*(2-lip));
}

float2 printHeight(float2 p)
{
    float2 bodyPoint,q;
    FinishSurface surface;
    float3 sheets[8];
    printSheets(p,0,.008,bodyPoint,surface,q,sheets);
    float outside=10;
    [unroll] for(int i=0;i<8;i++) outside=min(outside,sheets[i].z);
    outside=max(outside,porcelainBorder(p));
    return float2(surface.height+filmDepth(sheets),outside);
}

// Derive the wet surface from the moving contours. Only the outside edge
// has a full meniscus. Two touching colors share one continuous reflection.
float3 lightPrint(float3 wall,float2 q,float aa,float3 sheets[8],float time,FinishSurface surface)
{
    float2 normal=0;
    float2 slope=0;
    float3 pigment=0;
    float coverage=0, thickness=0, outside=10;
    [unroll] for(int j=7;j>=0;j--)
    {
        float d=sheets[j].z;
        float2 n=screenAxis(sheets[j].xy,_Player);
        float edge=clamp(.56*fwidth(d),aa,2.35*aa);
        float cover=1-smoothstep(-edge,edge,d);
        pigment=lerp(pigment,ink(j),cover/max(.0001,cover+coverage*(1-cover)));
        float depth=saturate(-d/(j==0 ? .36 : .178));
        float shoulder=(1-depth)*(1-depth)*(1-smoothstep(-.018,.026,d));
        slope+=n*shoulder*(j==0 ? .85 : .40);
        thickness+=depth*(2-depth);
        coverage=max(coverage,cover);
        if(d<outside) { normal=n; outside=d; }
    }
    if(coverage<=0) return wall;

    float depth=max(0,-outside);
    float lip=exp(-depth*14);
    float crest=exp(-abs(depth-.089)*24);
    float flow=1.95*(1-exp(-time*2.1));
    float2 wave=sin(q.yx*float2(7.1,7.5)+flow+1.3*sin(q*5-flow));
    float3 relief=rollingPaint(q+.043*wave);
    // Impact depresses the middle. Its leading ridge runs out across
    // the paint and flattens, leaving a rolled edge and a low wet center.
    float radius=length(q);
    float age=max(0,printAge(0)-.055);
    float u=saturate(age/.36);
    float front=radius-(.035+1.41*u*(2-u));
    float ridge=front*8*exp(-front*front*18)*(1-smoothstep(.11,.46,age));
    float ripple=sin(radius*13-22*age)*exp(-age*3.8);
    float2 swell=relief.xy*.38+.125*wave+q/max(.12,radius)*(.80*ridge+.15*ripple);
    slope+=normal*(.85*lip-.19*crest);
    slope+=screenAxis(swell,_Player)*saturate(.26+thickness);
    // The liquid softens the transition across a glazed corner. On a
    // visible return the film turns with the underlying ceramic normal.
    float load=saturate(thickness*.45);
    slope=slope*(1-.29*length(surface.slope))+surface.slope*(.84-.19*load);
    float3 n=normalize(float3(slope,1));
    float rim=saturate(.59*lip*lip+.14*dot(n.xy,n.xy));
    float pigmentFlow=.54*wave.x+.36*wave.y+.32*(relief.z-.4);
    float3 dye=flownDye(pigment,pigmentFlow,saturate(.22+.52*thickness));
    float height=surface.height+filmDepth(sheets);
    float3 receiver=float3(surface.position,height);
    float3 gel=finishShade(dye*(1+.10*pigmentFlow+.06*ripple),receiver,n,1,1,surface.foot,aa);
    // A thin edge transmits some of the tunnel's indirect light.
    float3 sky=float3(.74,.85,1)*(.63+.37*n.y);
    gel+=_KeyShadow.z*(rim*(.48*dye+.30*sky)+.88*glint(n.xy,.082+aa*2)*sky);
    return lerp(wall,gel,coverage);
}

float3 finalPrint(float2 p,float aa,out float2 bodyPoint)
{
    float2 ray=p*_Flight.x;
    FinishSurface relief=finishSurface(p,ray,aa);
    float3 wall=porcelain(float3(.004,.005,.009),p,p,2,2,aa,0,relief,0,nearWall(p));
    float2 q;
    FinishSurface surface;
    float3 sheets[8];
    printSheets(p,ray,aa,bodyPoint,surface,q,sheets);
    float3 color=lightPrint(wall,q,aa,sheets,_PrintTime,surface);
    return lerp(color,wall,smoothstep(-aa,aa,porcelainBorder(p)));
}
