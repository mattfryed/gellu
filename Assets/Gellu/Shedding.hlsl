// XY locates surviving paint. Z is the one-based bud slot, W the surface
// depth. A zero depth denotes an exposed contour.
float4 _Stems[2];
float4 _DropRest[6], _DropFlow[6], _Dents[6];
float4 _DropFlight[6]; // unprojected center, radius, travel toward the lens
float _DentCount;

// Signed height and its negative gradient describe the same tension wave.
// The last channel gives the shader a bounded lighting response.
float4 shedResponse(float2 p)
{
    float3 response=0;
    [loop] for(int i=0;i<(int)_DentCount;i++)
    {
        float4 site=_Dents[i];
        float2 v=p-site.xy;
        float s=dot(v,v)*site.z;
        if(s>=1) continue;
        float a=site.w*(1-s)*(1-s);
        response.x+=a*(1-s)*(1-2*s);
        response.yz+=2*a*site.z*v*(5-8*s);
    }
    return float4(response,clamp(response.x*27,-1,1));
}

// Gradient in xyz and signed distance in w, shared by the game and
// the rotated volume preview. Thin the neck before releasing the bulb.
float4 shedding(float3 p,bool projected,out float lift,out float3 source)
{
    float4 nearest=float4(0,0,0,1);
    lift=0;
    source=0;
    [unroll] for(int i=0;i<2;i++)
    {
        float4 stem=_Stems[i];
        float3 q=p-float3(stem.xy,projected?0:stem.w);
        [branch] if(stem.z>.5 && dot(q,q)<.25)
        {
            int slot=max(0,(int)stem.z-1);
            float4 bud=_Drops[slot];
            float fraction=1+bud.w;
            float rise=!projected && stem.w>0 ? 2.65*bud.z*smoothstep(.23,.99,fraction) : 0;
            float3 axis=float3(bud.xy-stem.xy,rise);
            float t=saturate(dot(q,axis)/max(.00001,dot(axis,axis)));
            float waist=lerp(.74,-.67,smoothstep(.48,.95,fraction));
            float end=1.08*(1-smoothstep(.65,.98,fraction));
            float u=2*t-1;
            float radius=bud.z*lerp(waist,end,u*u);
            float3 v=q-axis*t;
            float3 r=q-axis;
            float neck=length(v)-radius;
            float bulb=length(r)-bud.z;
            float k=max(.001,bud.z*.46);
            float h=saturate(.5+.5*(bulb-neck)/k);
            float d=lerp(bulb,neck,h)-k*h*(1-h);
            if(d<nearest.w)
            {
                float3 n=lerp(r/max(.005,bud.z),v/max(.009,radius),h);
                // On the camera-facing skin the bulb is inside the silhouette.
                // Roll its reflection up from the surrounding paint as it lifts.
                lift=0;
                if(projected && stem.w>0)
                {
                    float riseMix=smoothstep(.14,.86,fraction);
                    lift=riseMix*(1-smoothstep(-.006,lerp(.04,.007,riseMix),bulb));
                    n=lerp(n,r/max(.005,bud.z),riseMix);
                }
                n*=rsqrt(max(1,dot(n,n)));
                source=_DropRest[slot].xyz;
                nearest=float4(n,d);
            }
        }
    }
    return nearest;
}

// Shared by free droplets and torn paint. Compress travel smoothly as it
// approaches half the camera distance, so the projection stays below 2x
// even at the widest lens. The original lifetimes still shrink paint to zero.
float flightScale(float travel)
{
    float z=travel*_Flight.x*_Flight.y;
    return rcp(1-z*rsqrt(1+4*z*z));
}

// Invert the projection to compare a flying bead or cut with the
// departing plane in fractions of the distance to the camera.
float3 flyingPaint(float3 color,float scale,float4 glass)
{
    return 1-rcp(scale)>_Flight.w ? color : throughGlass(color,glass);
}

float4 dropsOver(float4 bg,float2 p,float aa,float3x3 rotation,float4 glass)
{
    [loop] for(int i=0;i<6;i++)
    {
        float4 drop=_Drops[i];
        if(drop.w<0 || drop.z<=0) continue;
        float3 sphere=float3(mul(rotation,float3(drop.xy,drop.w)).xy,drop.z);
        float scale=1;
        [branch] if(_Flight.x>0 && _Flight.y>0)
        {
            float4 free=_DropFlight[i];
            scale=flightScale(free.w);
            sphere=lerp(sphere,free.xyz,saturate(_Flight.y))*scale;
        }
        float2 v=p-sphere.xy;
        if(_Stage.w>0) sphere.z*=1-smoothstep(.015,.16,_PrintTime);
        // The antialiasing band can still cover a pixel after the bead
        // has fully transferred. It no longer has a surface normal.
        if(sphere.z<=0) continue;
        float edge=length(v)-sphere.z;
        [branch] if(edge<aa)
        {
            float2 n=v/max(aa,sphere.z);
            // The bead carries its own rank, reserve color and release-time
            // pigment. A pickup during flight cannot repaint it.
            float4 rest=_DropRest[i];
            float pigment=pigmentWithFlow(rest.xy,_DropFlow[i]);
            float3 baseColor=flownDye(paint(rest.z,rest.w),pigment,saturate(drop.z*6));
            float3 color=enamel(baseColor,n,saturate(dot(n,n)),_Roll.z*.118*pigment,.093,p,scale,0);
            color=flyingPaint(color,scale,glass);
            // The spring and radius control disappearance. Only the
            // subpixel silhouette receives fractional pixel coverage.
            bg=lerp(bg,float4(color,1),saturate(sphere.z/aa)*(1-smoothstep(-aa,aa,edge)));
        }
    }
    return bg;
}

float3 drawDrops(float3 bg,float2 p,float aa,float3x3 rotation,float4 glass)
{
    return dropsOver(float4(bg,1),p,aa,rotation,glass).rgb;
}
