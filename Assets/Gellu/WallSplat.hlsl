// Captured in the player's frame at contact. Unlike the airborne patches,
// these centers stay on the plate, even while the player moves or regrows.
float _WallPoolCount;
float4 _WallBounds, _WallPools[CUT_PATCHES], _WallJets[CUT_PATCHES];

// XY carries the wet surface slope, Z the exposed paint layer, W the edge.
float4 wallBead(float2 v,float radius,float layer)
{
    float r=length(v);
    return float4(v/max(.001,max(r,radius)),layer,r-radius);
}

float3 wallSplat(float3 wall,float2 stain,float pixel,float cover)
{
    float2 q=localPoint(stain,_Mark);
    [branch] if(any(q<_WallBounds.xy) || any(q>_WallBounds.zw)) return wall;
    float age=_Crossing.w;
    float spread=saturate(age/.135);
    spread*=2-spread;
    float settle=smoothstep(.13,.32,age);
    float flight=saturate(age/.21);
    flight*=2-flight;

    // The exact cut stays under the spreading pools. Recover a rounded
    // profile from its frozen coverage map without sampling the live body.
    float2 uv=q*_AtlasScale+.5;
    float4 mark=_Debris.SampleLevel(sampler_Body,uv,0);
    float2 tap=float2(.036*_AtlasScale,0);
    float2 slope=float2(
        _Debris.SampleLevel(sampler_Body,uv-tap,0).b-_Debris.SampleLevel(sampler_Body,uv+tap,0).b,
        _Debris.SampleLevel(sampler_Body,uv-tap.yx,0).b-_Debris.SampleLevel(sampler_Body,uv+tap.yx,0).b);
    // Keep empty atlas texels outside the pool join, including its shadow.
    float d=(.31-mark.b)*.18-.018*spread+.12*(1-smoothstep(.005,.14,mark.b));
    float4 film=float4(slope*1.7,wetIndex(mark.g,_FX.y),d);
    [loop] for(int i=0;i<(int)_WallPoolCount;i++)
    {
        float4 pool=_WallPools[i], jet=_WallJets[i];
        float2 v=q-pool.xy;
        float r=pool.z*spread;
        float2 axis=jet.xy, side=float2(-axis.y,axis.x);
        float x=dot(v,axis), y=dot(v,side);
        [branch] if(abs(y)>1.9*r+.03 || x< -1.9*r-.03 || x>jet.z+2.25*r+.03) continue;

        // A tapering tongue, a heavier curled tip and a free bead. The neck
        // draws back slightly as the last drops settle onto the porcelain.
        float reach=jet.z*(spread-.09*settle);
        float t=saturate(x/max(.001,reach));
        float s=1-t;
        float bend=.28*r*jet.w;
        float2 neck=v-axis*(reach*t)-side*(bend*t*t);
        float radius=r*(.13+1.11*s*s+.045*jet.w-.072*settle);
        float layer=floor(_FX.y)+pool.w;
        float4 sheet=wallBead(neck,radius,layer);
        float width=.001+.38*r;
        float4 tip=wallBead(v-axis*reach-side*bend,r*(.32+.08*jet.w),layer);
        sheet=mergePaint(sheet,tip,width);
        float2 drop=v-flight*(axis*(jet.z+1.55*pool.z)+side*(2*bend));
        sheet=mergePaint(sheet,wallBead(drop,r*(.19-.054*jet.w),layer),.4*width);
        film=mergePaint(film,sheet,1.49*width);
    }

    // The outer coat races to the edge, exposing the lower color in the
    // thickest pools. Keep the highlight continuous across color seams.
    [branch] if(film.w>pixel+.04) return wall;
    float rim=exp(min(0,film.w)*29);
    float2 n=screenAxis(film.xy,_Mark);
    n=screenAxis(n,float4(0,0,normalize(_ExitFrame.zw)));
    n*=rsqrt(max(1,dot(n,n)));
    float ripple=sin(43*film.w-28*age)*exp(-8*age);
    n*=.50+.48*rim+.12*ripple;
    float layer=film.z-spread*smoothstep(.054,.135,-film.w);
    float3 pigment=tornDye(layer,_FX.y,.12*ripple);
    float3 wet=studioEnamel(pigment,n,rim,.04*ripple,.063+pixel*2);
    wet+=_NeonPanels[3].rgb*(.14*rim*_Neon.w);
    float shadow=.23*(1-smoothstep(0,.04,film.w));
    float mask=1-smoothstep(-pixel,pixel,film.w);
    return lerp(wall,lerp(wall*(1-shadow),wet,mask),cover);
}
