// Rotated authoring view. A segment sweeps a sphere of varying radius along
// the same centerline that sweeps a disc in the front view. Keep the analytic
// gradient in xyz beside the signed distance in w to avoid extra normal rays.
float4 studioSphere(float3 delta,float radius)
{
    float r=length(delta);
    return float4(delta/max(r,1e-6),r-radius);
}

float4 studioUnion(float4 a,float4 b,float width)
{
    float t=saturate(.5+.5*(a.w-b.w)/width);
    float4 surface=lerp(a,b,t);
    surface.w-=width*t*(1-t);
    return surface;
}

float4 studioBody(float3 p)
{
    float4 body=float4(0,0,1,10);
    [unroll] for(int i=0;i<SEGMENTS;i++)
    {
        float3 delta=p-float3(_Bones[i].xy,0);
        float3 axis=float3(_Bones[i].zw-_Bones[i].xy,0);
        float4 profile=_Profiles[i];
        float t=saturate((dot(delta,axis)+length(cross(delta,axis))*profile.w)*profile.z);
        float4 segment=studioSphere(delta-t*axis,lerp(profile.x,profile.y,t));
        // Each limb starts with one shoulder or hip join after the spine.
        float blend=i<4 ? .06 : (i-4)%5==0 ? lerp(.14,.02,_Crease) : .016;
        body=studioUnion(body,segment,blend);
    }

    // Carve the swept volume with the same moving paint edge as the game.
    // Bevel the intersection so a cut catches light when seen from the side.
    [branch] if(_HasCuts>0 && body.w<.14)
    {
        float2 uv=p.xy*_AtlasScale+.5;
        float edge=paintDistance(_Body.SampleLevel(sampler_Body,uv,0))+.14*abs(p.z)-.014;
        float2 tap=float2(.042*_AtlasScale,0);
        float2 g=float2(dot(bulk(uv-tap)-bulk(uv+tap),float2(.68,.32)),
                        dot(bulk(uv-tap.yx)-bulk(uv+tap.yx),float2(.68,.32)));
        float3 slope=normalize(float3(g,p.z>=0?.08:-.08));
        body=-studioUnion(-body,-float4(slope,edge),.051);
    }

    // A lagging bead can be obscured by a nearer limb as the figure rotates.
    [unroll] for(int j=0;j<4;j++)
    {
        float4 drop=_Beads[j];
        float3 delta=p-float3(drop.xy,0);
        [branch] if(drop.z>.005 && dot(delta,delta)<.64)
        {
            float4 root=_Anchors[j];
            float3 axis=float3(drop.xy-root.xy,0);
            float3 baseDelta=p-float3(root.xy,0);
            float t=saturate(dot(baseDelta,axis)*root.z);
            float u=2*t-1;
            float waist=lerp(.071,-.054,smoothstep(.5,1,drop.w));
            float4 neck=studioSphere(baseDelta-axis*t,lerp(waist,.068,u*u)*root.w);
            float4 bulb=studioUnion(studioSphere(delta,drop.z),neck,.042);
            body=studioUnion(body,bulb,.055+.033*sin(drop.w*3.14159));
        }
    }
    return body;
}

float3 studioVolume(float3 background,float2 plane,float aa)
{
    // The inverse of a rotation is its transpose. Transform one orthographic
    // ray into body space, then clip it against the slab containing the rig.
    float3x3 rotation=(float3x3)_StudioRotation;
    float3 origin=mul(float3(plane-_Player.xy,0),rotation);
    // The player and the cut frame already carry the in-plane rotation.
    float3x3 undoRoll=float3x3(_Player.z,_Player.w,0,-_Player.w,_Player.z,0,0,0,1);
    float3 towardsEye=mul(float3(0,0,1),rotation);
    if(_FX.x>0)
    {
        float dye;
        float4 patch=cutSurface(plane,mul(undoRoll,rotation),dye);
        background=drawCut(background,patch,dye,aa,plane,clearRay);
    }
    float startZ=3.8, endZ=-3.8;
    if(abs(towardsEye.z)>.0001)
    {
        float2 span=(float2(-.8,.8)-origin.z)/towardsEye.z;
        startZ=min(startZ,max(span.x,span.y));
        endZ=max(endZ,min(span.x,span.y));
    }
    else if(abs(origin.z)>.8) startZ=endZ;

    float closest=aa;
    float3 hit=0, gradient=0;
    float3 donor=0;
    float budMix=0;
    float strength=_Liquid.z;
    float z=startZ;
    [loop] for(int stepIndex=0;stepIndex<64 && z>endZ;stepIndex++)
    {
        float3 p=origin+z*towardsEye;
        float2 wave,stream;
        float swell;
        float2 q=wavePoint(p.xy,wave,stream,swell);
        float4 body=studioBody(float3(q,p.z));
        float lift;
        float3 source;
        float4 bud=shedding(p,false,lift,source);
        [branch] if(body.w<.12)
        {
            if(_Stage.y>0)
            {
                float4 skinData=_Body.SampleLevel(sampler_Body,q*_AtlasScale+.5,0);
                CoatSurface coat=coatAt(skinData,q);
                // The cut mask already contains the physical thickness.
                body.w-=coat.shift+coat.baseRise*(1-_HasCuts*(1-smoothstep(.2,.72,skinData.b)));
            }
            float4 poolAtRay;
            body.w-=absorption(q,poolAtRay).x;
            body.w-=shedResponse(p.xy).x;
            if(_Exchange.x>0) body.w-=.031*clamp(pressureAt(restPoint(q*_AtlasScale+.5)*.25+.5),-1.15,1.15);
        }
        float transfer=saturate(.5+.5*(body.w-bud.w)/.055);
        body=studioUnion(body,bud,.055);
        body.w+=strength*(.009*swell+.006*sin(9.4*stream.y+2*wave.x+_Liquid.x));
        body.w-=min(.035,_Roll.x*_Roll.y*.032*rollingPaint(q+.018*strength*wave).z);
        if(body.w<closest)
        {
            closest=body.w;
            hit=p;
            gradient=body.xyz;
            donor=source;
            budMix=transfer;
        }
        if(body.w<aa*.08) break;
        // Bounded steps near the silhouette retain subpixel grazing hits.
        z-=max(aa*.8,body.w*.70);
    }

    [branch] if(closest<aa)
    {
        float2 wave,stream;
        float swell;
        float2 q=wavePoint(hit.xy,wave,stream,swell);
        float3 relief=rollingPaint(q+.018*strength*wave);
        float roll=_Roll.x*smoothstep(0,.18,relief.z);
        float2 slope=roll*.81*relief.xy+strength*(.058*wave+.043*sin(hit.xy*9+wave.yx+_Liquid.x)+.095*_Wind.xy);
        float2 uv=q*_AtlasScale+.5;
        float2 rest=restPoint(uv);
        float4 pressure=exchangeResponse(rest);
        float4 dip=shedResponse(hit.xy);
        float4 data=_Body.SampleLevel(sampler_Body,uv,0);
        CoatSurface coat=coatAt(data,q);
        float4 incoming;
        float4 pickup=absorption(q,incoming);
        float4 lip=coat.lip;
        float2 transport;
        float3 coating=layerStack(q,gradient.xy,paintDistance(data),coat.wet,lip,transport);
        lip*=(1-budMix)*(1-incoming.w);
        // A raised edge changes the surface normal even at grazing angles.
        float3 n=mul(rotation,gradient+float3(lip.xy,0));
        n*=rsqrt(max(1e-6,dot(n,n)));
        float rim=pow(1-saturate(n.z),1.6);
        slope+=(pressure.yz+dip.yz+pickup.yz)*(1-budMix);
        slope=lerp(slope,incoming.xy,incoming.w);
        n+=mul(rotation,float3(slope,0))*saturate(n.z);
        n*=rsqrt(max(1,dot(n,n)));
        float pool=sin(stream.y*4.5+wave.x*.72+_Liquid.x*1.65)+.66*sin(stream.x*5.1-wave.y-_Liquid.x*1.3);
        float pigment=pigmentAt(lerp(rest-.055*dip.yz-.12*pressure.yz-transport,donor.xy,budMix));
        coating=lerp(coating,ink(incoming.z),incoming.w);
        coating=lerp(coating,paint(donor.z,_Stage.y),budMix);
        float3 dye=flownDye(coating,pigment,lerp(data.a,.32,budMix));
        float tint=strength*pool*.105+roll*(relief.z-.42)*.17+.045*dip.w+.075*pressure.w+_Roll.z*.118*pigment+pickup.w;
        float3 color=studioEnamel(dye,n.xy,rim,tint,.029+aa*3.6);
        color=coatLight(color,lip,mul(rotation,float3(lip.xy,0)).xy);
        color+=.014*(hash21(floor(hit.xy*315)+floor(hit.z*315)*float2(11,17))-.5);
        background=lerp(background,color,1-smoothstep(0,aa,closest));
    }
    float3x3 tilt=mul(rotation,undoRoll);
    float2 samplePoint=plane-_Player.xy+mul(tilt,float3(_Player.xy,0)).xy;
    return drawDrops(background,samplePoint,aa,tilt,clearRay);
}
