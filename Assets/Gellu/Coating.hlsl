// The front atlas already contains the expanded material positions. Only
// transient displacement is added there. The volume starts from bare bones.
float coatHeight(float layers)
{
    float x=layers*_Coat.x;
    return .104*x/(5+x);
}

float4 layerSlip(float tier,float2 q)
{
    float4 flow=_LayerLag[clamp((int)tier-1,0,3)]*_LayerResponse.x;
    flow.xy+=float2(-q.y,q.x)*flow.z;
    // The core grips the first coats. Let the outside sheet slide over
    // them without stripping every color off the tips on a pose change.
    float outside=saturate(tier/max(1,_Stage.y));
    flow.xy*=lerp(.40,1.16,outside*outside);
    flow.w*=lerp(.10,.86,outside*outside);
    float reach=smoothstep(.28,1.45,length(q));
    flow.xy-=q*flow.w*.078*reach;
    return flow;
}

struct CoatSurface
{
    float baseRise;  // already present in the front atlas
    float shift;     // signed relief relative to that atlas
    float wet;       // top pigment coverage
    float4 lip;      // outward slope, contact and crest
};

// x is signed distance into the new coat in units of shoulder width.
// The old surface dips into the contact at zero. The new paint rises
// entirely on its own side, rounds over, then settles at one coat high.
// Return both height and its derivative so the reflection follows the roll.
float2 wetSection(float x,float roll)
{
    float3 u=saturate(float3(x+1,x,(x-1)*.8));
    // The steepest part is just above the contact, well below the crest.
    const float bias=.72;
    float3 du=float3(1,1+bias*(1-2*u.y),.8);
    u.y+=bias*u.y*(1-u.y);
    float3 change=float3(-.13*roll,1+.30*roll,-.17*roll);
    return float2(dot(change,u*u*(3-2*u)),dot(change,6*u*(1-u)*du));
}

// Use the same moving paint coordinates for height, light and color.
// Estimate distance from the local rate of change of the paint order.
// This keeps the lip about the same width on a wrist and a broad chest.
CoatSurface coatAt(float4 data,float2 q)
{
    CoatSurface coat=(CoatSurface)0;
    float amount=_Stage.y;
    float tier=floor(amount);
    float f=frac(amount);
    float2 slip=layerSlip(tier+1,q).xy;
    float2 uv=(q-slip)*_AtlasScale+.5;
    float4 back=_Body.SampleLevel(sampler_Body,uv,0);
    float carry=smoothstep(.02,.3,back.b);
    float rank=lerp(data.g,back.g,carry);
    float t=_Liquid.x;
    float activity=smoothstep(0,.11,min(f,1-f));
    float2 phase=float2(6*q.y+3.2*q.x-t*1.37,9.4*q.x-2*q.y+t*1.8);
    float drift=.013*_Coat.z*activity;
    rank=saturate(rank+drift*dot(sin(phase),float2(1,.62)));
    float margin=coatFront(rank,amount);
    coat.wet=smoothstep(-.008,.009,margin);
    float h=smoothstep(-.020,.020,margin);
    float bottom=coatHeight(tier);
    float layer=coatHeight(tier+1)-bottom;
    coat.baseRise=bottom+layer*smoothstep(-.020,.020,coatFront(data.g,amount));
    float gate=smoothstep(.018,.21,data.b);
    float roll=_Coat.y*smoothstep(.008,.052,min(f,1-f));
    [branch] if(roll>0 && layer>0 && gate>0 && abs(margin)<.24)
    {
        uv+=slip*(1-carry)*_AtlasScale;
        float2 tap=float2(.044*_AtlasScale,0);
        float2 slope=float2(
            _Body.SampleLevel(sampler_Body,uv+tap,0).g-_Body.SampleLevel(sampler_Body,uv-tap,0).g,
            _Body.SampleLevel(sampler_Body,uv+tap.yx,0).g-_Body.SampleLevel(sampler_Body,uv-tap.yx,0).g)/.088;
        float2 wave=cos(phase)*float2(1,.62)*drift;
        slope+=wave.x*float2(3.2,6)+wave.y*float2(9.4,-2);
        float rate=length(slope);
        float width=.036+1.62*layer;
        float span=clamp(width*rate,.012,.10);
        float x=margin/span;
        float2 section=wetSection(x,roll);
        float weight=saturate(roll)*smoothstep(.018,.15,rate);
        h=lerp(h,section.x,weight);
        // Color starts at the bottom of the dip. Only soften the join.
        float aa=clamp(.007*rate,.0025,.013);
        coat.wet=lerp(coat.wet,smoothstep(-aa,aa,margin),weight);
        float2 outward=slope/max(rate,span/width);
        coat.lip.xy=outward*(layer/width)*section.y;
        coat.lip.zw=1-smoothstep(0,float2(.52,.63),abs(float2(x,x-.87)));
        coat.lip.zw*=min(1,layer*60)*roll;
        coat.lip*=weight*smoothstep(.10,.55,data.b);
    }
    float depth=bottom+h*layer;
    float2 carried=lerp(layerSlip(tier,q).xy,slip,saturate(h));
    float pushed=_Body.SampleLevel(sampler_Body,(q-carried)*_AtlasScale+.5,0).b;
    // On braking the forward edge bunches up. Only liquid already here
    // can move, and a dry area cannot sprout a second silhouette.
    float bunch=(pushed-data.b)*clamp(depth*1.25,0,.035);
    coat.shift=(depth-coat.baseRise+bunch)*gate;
    return coat;
}

// Weighted gathers keep the edge attached to its donor cells as they bend.
float2 sectionAt(float2 uv)
{
    float2 tap=float2(.024*_AtlasScale,0);
    float3 s=_Sections.SampleLevel(sampler_Body,uv-tap,0).rgb
            +_Sections.SampleLevel(sampler_Body,uv+tap,0).rgb
            +_Sections.SampleLevel(sampler_Body,uv-tap.yx,0).rgb
            +_Sections.SampleLevel(sampler_Body,uv+tap.yx,0).rgb;
    return saturate(s.rg/max(.08,s.b));
}

float3 coatLight(float3 color,float4 lip,float2 outward)
{
    float facing=saturate(.35+dot(outward,float2(-.6,1.55)));
    color*=1-.055*(1-facing)*lip.z;
    return lerp(color,float3(1,.99,.93),lip.w*.095*facing);
}

// A new patch starts at the core. Successively higher strata arrive later.
// Cut edges have separate retraction delays, rolled edges and settling rates.
float3 layerStack(float2 q,float2 outside,float dist,float wet,
                  inout float4 lip,out float2 transport)
{
    transport=0;
    float amount=_Stage.y;
    float top=ceil(amount);
    float first=max(0,top-4);
    float3 color=ink(first);
    // During transfer even layers below the four live cut fronts surface.
    if(_Stage.w>0)
        for(int buried=3;buried>0;buried--)
            if(buried<=first) color=lerp(color,ink(buried-1),smoothstep(.006,.061,printAge(buried)-contactDelay(q)));
    float2 edge=0;
    [branch] if(_SectionState.x>0) edge=sectionAt(q*_AtlasScale+.5);
    float2 dir=outside*rsqrt(max(.04,dot(outside,outside)));
    float radius=length(q);
    float depth=max(0,-dist);
    float roll=0;
    [loop] for(int i=0;i<4;i++)
    {
        float index=first+i+1;
        if(index>top) break;
        float4 flow=layerSlip(index,q);
        float amountHere=index<=floor(amount) ? 1 : wet;
        float curl=sin(q.y*6.8+index*2+2.3*q.x+flow.w);
        float draw=-dot(flow.xy,dir)+flow.w*(.052+.019*curl)*smoothstep(.18,1.24,radius);
        float thin=smoothstep(.012,.052,draw)*smoothstep(-.018,.022,draw*.78-depth);
        float phase=saturate((_SectionState.y-.038*i)*1.4);
        float pull=smoothstep(0,.37,phase)*(1+.20*sin(phase*12-i*.6)*(1-phase));
        float peeled=edge.x*pull*min(1.34,_LayerResponse.y);
        float rim=.71-.183*i+.034*curl;
        float exposed=smoothstep(rim-.103,rim+.103,peeled);
        float fresh=smoothstep(.015,.99,1-edge.y);
        float restore=smoothstep((i+.08)/4.3,(i+.96)/4.3,fresh);
        float visible=amountHere*(1-thin)*(1-exposed)*restore;
        // Strip this pigment off the raised body only as it reaches the
        // wall. Unreleased paint keeps its original pickup pattern.
        if(_Stage.w>0) visible*=1-smoothstep(.006,.061,printAge(index)-contactDelay(q));
        float ridge=(1-smoothstep(0,.175,abs(peeled-rim)))*smoothstep(.01,.12,peeled);
        roll=max(roll,ridge*amountHere*restore);
        color=lerp(color,ink(index),visible);
        transport=lerp(transport,flow.xy,visible);
    }
    lip.xy+=dir*(.30*roll*_LayerResponse.y);
    lip.w+=.62*roll;
    return color;
}
