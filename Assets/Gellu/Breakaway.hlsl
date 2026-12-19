#define CUT_PATCHES 24
float4 _Patches[CUT_PATCHES], _Roots[CUT_PATCHES], _Stretch[CUT_PATCHES];
float4 _Folds[CUT_PATCHES], _Flecks[CUT_PATCHES];
float4 _PatchLayers[CUT_PATCHES]; // direction to top coat, coated fraction, spin
float4 _Tear; // seconds from impact, rounding progress, bounds, active bridges
float _PatchCount;

float4 mergePaint(float4 a,float4 b,float k)
{
    float h=saturate(.5+.5*(a.w-b.w)/k);
    float4 v=lerp(a,b,h);
    v.w-=k*h*(1-h);
    return v;
}

// In the moving patch frame, sweep a thread along an arc. The arc closes
// as the thread shortens and fattens, conserving its area until it folds.
float3 freePaint(float2 s,float radius,float form,float bend)
{
    float2 n=s/max(.001,radius);
    float d=length(s)-radius;
    [branch] if(form>.001)
    {
        float halfLength=radius*min(1.92,1.72*form);
        float a=abs(bend);
        float sn,cs;
        sincos(a,sn,cs);
        float r=halfLength/a;
        float2 u=float2(abs(s.x),r*sn/a-sign(bend)*s.y);
        float2 dir=u/max(.00001,length(u));
        if(u.x*cs>u.y*sn) dir=float2(sn,cs);
        float2 delta=(u-r*dir)*float2(sign(s.x),-sign(bend));
        float k=.63662*halfLength;
        float tube=sqrt(radius*radius+k*k)-k;
        // Use the outer sphere normal through the center when the two ends meet.
        n=lerp(n,delta/max(.001,tube),smoothstep(.2,1.15,r/tube));
        d=length(delta)-tube;
    }
    else if(form<-.001)
    {
        float amount=min(1.27,-form);
        float2 v=n-float2(.88+.14*bend,.25+.3*bend)*amount;
        float a=length(n)-1+.109*amount;
        float b=length(v)-.53;
        float h=saturate(.5+.5*(a-b)/.48);
        n=lerp(n,v/.53,h);
        d=radius*(lerp(a,b,h)-.48*h*(1-h));
    }
    return float3(n,d);
}

// Follow a seam through the rotating, stretched patch. As surface tension
// rounds it off, the exposed face winds into a tongue of underlying paint.
// Use the coat count at impact even if the player has since collected more.
float foldedDepth(float2 uv,float radius,float4 deposit,float age)
{
    float roll=smoothstep(.035,.52,age);
    float spin=deposit.w;
    float curl=min(1.4,_LayerResponse.y)*saturate(_Coat.x);
    float turn=sign(spin)*curl*roll*(2.15+abs(spin)*.83);
    float2 p=turnPool(uv,float2(.13,-.09),turn,1.45);
    float seam=p.y+.32*sin(2.7*p.x+spin+.91*roll)+.12*spin;

    // A partly coated patch keeps the color on the side where it landed.
    // Approximate the area of a circular segment, then fold that boundary.
    float split=1-2*deposit.z;
    float edge=split*(.78+.22*split*split);
    float covered=smoothstep(edge-.11,edge+.11,dot(p,deposit.xy));
    if(deposit.z<.001 || deposit.z>.999) covered=deposit.z;
    float surface=floor(_FX.y)+covered;

    // Keep only a broad streak in a small droplet. Finer strata become
    // visible in larger pools as they swallow neighboring fragments.
    float bands=min(surface,1+3*smoothstep(.06,.22,radius));
    float face=1-smoothstep(.045,.56,abs(seam));
    float pull=saturate(curl*smoothstep(.03,.19,age))*(.87+.13*roll);
    return max(0,surface-bands*face*pull);
}

float cutScale()
{
    float travel=max(0,_Tear.x-.14)*_Tear.y;
    return flightScale(travel*(1.9+5.2*travel));
}

// The cut starts in the exact footprint of the lost material. Morph the
// distance field into moving pools. Only silhouette coverage is antialiased.
float4 cutSurface(float2 p,float3x3 rotation,out float dye)
{
    dye=0;
    float2 q=localPoint(p,_Mark);
    float4 patch=float4(0,0,floor(_FX.y),1);
    float age=_Tear.x;
    // Connected pools share a depth so their original attraction and
    // coalescence still meet. Enlarge the cull box about the lens axis,
    // including off-center cuts whose projected centers move outward.
    float scale=cutScale();
    float2 mark=-localPoint(0,_Mark);
    if(any(abs(q)>_Tear.z*scale+abs(mark)*(scale-1))) return patch;
    [loop] for(int i=0;i<(int)_PatchCount;i++)
    {
        float4 piece=_Patches[i];
        float4 root=_Roots[i];
        // Keep the attachment on Gellu. Ease only its free end into flight
        // as the neck pinches, including the satellite born at that pinch.
        float zoom=root.z>0 ? lerp(1,scale,smoothstep(.66,1,root.w)) : scale;
        float2 offset=mark*(zoom-1);
        float radius=piece.z*zoom;
        float depth=age*(.22+.34*piece.w);
        float2 center=mul(rotation,float3(piece.xy,depth)).xy*zoom+offset;
        float2 v=q-center;
        float4 fold=_Folds[i];
        float4 fleck=_Flecks[i];
        fleck.z*=zoom;
        float2 fv=q-(mul(rotation,float3(fleck.xy,depth)).xy*zoom+offset);
        float bound=radius*(1.6+min(2.2,2*abs(fold.z)))+(root.z>0?.95:.12);
        bool nearFleck=fleck.z>.0001 && dot(fv,fv)<.01*zoom*zoom;
        if(!nearFleck && (radius<.001 || dot(v,v)>bound*bound)) continue;

        // Independent, area-preserving squash along each patch's moving axis.
        float4 basis=_Stretch[i];
        float2 axis=mul(rotation,float3(basis.xy,0)).xy;
        axis=dot(axis,axis)<1e-5 ? float2(1,0) : normalize(axis);
        float2 side=float2(-axis.y,axis.x);
        float2 s=float2(dot(axis,v)/basis.z,dot(side,v)*basis.z);
        float3 surface=freePaint(s,radius,fold.z,fold.w);
        float2 uv=lerp(s/max(.001,radius),surface.xy,.63*saturate(abs(fold.z)));
        float4 bulb=float4(surface.x*axis+surface.y*side,0,surface.z);
        [branch] if(root.z>.0005)
        {
            float2 r=mul(rotation,float3(root.xy,0)).xy;
            float2 anchor=localPoint(_Player.xy+screenAxis(r,_Player),_Mark);
            float2 span=center-anchor;
            float t=saturate(dot(q-anchor,span)/max(.00001,dot(span,span)));
            // Motion of the player can put the two ends under extra strain.
            float pinch=max(root.w,smoothstep(.45,.79,length(span)));
            float2 bend=float2(-span.y,span.x)*basis.w*.42*(1-pinch);
            float2 u=q-anchor-t*span-bend*t*(1-t);
            // Each bowed strand pinches at a slightly different point. Let
            // the two ends retract separately, still buried in their pools.
            float split=.48+.14*basis.w;
            float z=(t-split)/(t<split ? split : 1-split);
            float waist=.7-1.4*smoothstep(.36,.96,pinch);
            float ends=1.16-1.6*smoothstep(.66,1,pinch);
            // Clear the smooth union radius too, so crossing strings cannot
            // keep a speck of paint suspended once both have snapped.
            float neck=root.z*lerp(waist,ends,z*z)-.13*smoothstep(.81,1,pinch);
            float4 strand=float4(u/max(.01,neck),0,length(u)-neck);
            float bridge=max(.001,.48*root.z*(1-pinch));
            float2 across=float2(-span.y,span.x)/max(.001,length(span));
            // Pull the same bands lengthwise through the thinning filament.
            float2 bridgeUV=float2(2*t-1,dot(u,across)/max(.01,neck));
            uv=lerp(uv,bridgeUV,saturate(.5+.5*(bulb.w-strand.w)/bridge));
            bulb=mergePaint(bulb,strand,bridge);
        }
        float join=max(.001,min(.097,radius*.92));
        if(nearFleck)
        {
            float smallJoin=fleck.z*.80;
            float d=length(fv)-fleck.z;
            join=lerp(join,min(join,smallJoin),saturate(.5+.5*(bulb.w-d)/smallJoin));
            float2 bead=fv/max(.001,fleck.z);
            uv=lerp(uv,bead,saturate(.5+.5*(bulb.w-d)/smallJoin));
            bulb=mergePaint(bulb,float4(bead,0,d),smallJoin);
        }
        float h=saturate(.5+.5*(patch.w-bulb.w)/join);
        [branch] if(h>0 && bulb.w<.3) dye=lerp(dye,tornPigment(fold.xy),h);
        bulb.z=floor(_FX.y);
        [branch] if(_FX.y>0 && h>0 && bulb.w<.14)
            bulb.z=foldedDepth(uv,piece.z,_PatchLayers[i],age);
        patch=mergePaint(patch,bulb,join);
    }

    [branch] if(_Tear.y<1)
    {
        float3 origin=mul(float3(q,0),rotation);
        float3 view=mul(float3(0,0,1),rotation);
        float2 sheet=origin.xy-view.xy*origin.z/(abs(view.z)<.01?.01:view.z);
        float2 uv=sheet*(_AtlasScale/(1+.19*age))+.5;
        float4 raw=_Debris.SampleLevel(sampler_Body,uv,0);
        float2 tap=float2(.044*_AtlasScale,0);
        float2 dx=_Debris.SampleLevel(sampler_Body,uv-tap,0).ba-_Debris.SampleLevel(sampler_Body,uv+tap,0).ba;
        float2 dy=_Debris.SampleLevel(sampler_Body,uv-tap.yx,0).ba-_Debris.SampleLevel(sampler_Body,uv+tap.yx,0).ba;
        float2 n=float2(dx.x,dy.x)*1.25+float2(dx.y,dy.y)*2.18;
        float d=(.36-raw.b)*.166+(.31-raw.a)*.069;
        float f=max(_Tear.y,1-smoothstep(.03,.27,abs(view.z)));
        float level=wetIndex(raw.g,_FX.y);
        [branch] if(level>0 && d>-.085)
        {
            // Expose the sliced side of the sheet, leaving the old outside
            // silhouette intact. Surviving material lies across the split.
            float2 atCut=localPoint(_Mark.xy+screenAxis(sheet,_Mark),_Player);
            float nearBody=_Body.SampleLevel(sampler_Body,atCut*_AtlasScale+.5,0).a;
            float edge=smoothstep(-.08,.003,d)*smoothstep(.025,.32,nearBody);
            float lift=saturate(_LayerResponse.y*_Coat.x)*smoothstep(.004,.08,age);
            level-=min(level,3)*edge*lift;
        }
        dye=lerp(tornPigment(cutRest(uv)),dye,f);
        patch=lerp(float4(mul(rotation,float3(n,0)).xy,level,d),patch,f);
    }
    patch.xy=screenAxis(patch.xy,_Mark);
    return patch;
}

float3 drawCut(float3 bg,float4 patch,float dye,float aa,float2 p,float4 glass)
{
    [branch] if(patch.w<aa)
    {
        float2 n=patch.xy;
        n*=rsqrt(max(1,dot(n,n)));
        float rim=lerp(exp(min(0,patch.w)*39),saturate(dot(n,n)),_Tear.y);
        float scale=cutScale();
        float3 c=enamel(tornDye(patch.z,_FX.y,dye),n,rim,_Roll.z*.118*dye,.062,p,scale,0);
        bg=lerp(bg,flyingPaint(c,scale,glass),1-smoothstep(-aa,aa,patch.w));
    }
    return bg;
}
