#define CUT_PATCHES 24
float4 _Patches[CUT_PATCHES], _Roots[CUT_PATCHES], _Stretch[CUT_PATCHES];
float4 _Folds[CUT_PATCHES], _Flecks[CUT_PATCHES];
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

// The cut starts in the exact footprint of the lost material. Morph the
// distance field into moving pools. Only silhouette coverage is antialiased.
float4 cutSurface(float2 p,float3x3 rotation,out float dye)
{
    dye=0;
    float2 q=localPoint(p,_Mark);
    float4 patch=float4(0,0,0,1);
    if(max(abs(q.x),abs(q.y))>_Tear.z) return patch;
    float age=_Tear.x;
    [loop] for(int i=0;i<(int)_PatchCount;i++)
    {
        float4 piece=_Patches[i];
        float radius=piece.z;
        float depth=age*(.22+.34*piece.w);
        float2 center=mul(rotation,float3(piece.xy,depth)).xy;
        float2 v=q-center;
        float4 root=_Roots[i];
        float4 fold=_Folds[i];
        float4 fleck=_Flecks[i];
        float2 fv=q-mul(rotation,float3(fleck.xy,depth)).xy;
        float bound=radius*(1.6+min(2.2,2*abs(fold.z)))+(root.z>0?.95:.12);
        bool nearFleck=fleck.z>.0001 && dot(fv,fv)<.01;
        if(!nearFleck && (radius<.001 || dot(v,v)>bound*bound)) continue;

        // Independent, area-preserving squash along each patch's moving axis.
        float4 basis=_Stretch[i];
        float2 axis=mul(rotation,float3(basis.xy,0)).xy;
        axis=dot(axis,axis)<1e-5 ? float2(1,0) : normalize(axis);
        float2 side=float2(-axis.y,axis.x);
        float2 s=float2(dot(axis,v)/basis.z,dot(side,v)*basis.z);
        float3 surface=freePaint(s,radius,fold.z,fold.w);
        float4 bulb=float4(surface.x*axis+surface.y*side,piece.w,surface.z);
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
            float4 strand=float4(u/max(.01,neck),piece.w,length(u)-neck);
            bulb=mergePaint(bulb,strand,max(.001,.48*root.z*(1-pinch)));
        }
        float join=max(.001,min(.097,radius*.92));
        if(nearFleck)
        {
            float smallJoin=fleck.z*.80;
            float d=length(fv)-fleck.z;
            join=lerp(join,min(join,smallJoin),saturate(.5+.5*(bulb.w-d)/smallJoin));
            bulb=mergePaint(bulb,float4(fv/max(.001,fleck.z),piece.w,d),smallJoin);
        }
        float h=saturate(.5+.5*(patch.w-bulb.w)/join);
        [branch] if(h>0 && bulb.w<.3) dye=lerp(dye,tornPigment(fold.xy),h);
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
        dye=lerp(tornPigment(cutRest(uv)),dye,f);
        patch=lerp(float4(mul(rotation,float3(n,0)).xy,raw.g,d),patch,f);
    }
    patch.xy=screenAxis(patch.xy,_Mark);
    return patch;
}

float3 drawCut(float3 bg,float4 patch,float dye,float aa)
{
    [branch] if(patch.w<aa)
    {
        float2 n=patch.xy;
        n*=rsqrt(max(1,dot(n,n)));
        float rim=lerp(exp(min(0,patch.w)*39),saturate(dot(n,n)),_Tear.y);
        float3 c=enamel(tornDye(patch.z,_FX.y,dye),n,rim,_Roll.z*.118*dye,.062);
        bg=lerp(bg,c,1-smoothstep(-aa,aa,patch.w));
    }
    return bg;
}
