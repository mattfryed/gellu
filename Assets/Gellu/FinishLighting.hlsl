// The final panel is the XZ impact plane. Height is world Y, towards
// the camera. All three materials use this same local lighting frame.
float4 _KeyPosition, _KeyColor, _KeyCone, _KeyShadow;
Texture2D _FilmHeight;
static const float2 filmSpan=float2(16,9);

struct FinishLight
{
    float3 L, V, flux;
    float spread, reach;
};

FinishLight finishLightAt(float3 pos)
{
    FinishLight key;
    bool pointSource=_KeyPosition.w>0;
    float3 delta=_KeyPosition.xyz-(pointSource ? pos : 0);
    float d2=max(.00001,dot(delta,delta));
    key.L=delta*rsqrt(d2);
    key.V=normalize(float3(-pos.xy*_Flight.x,1-pos.z*_Flight.x));
    float range=d2*_KeyPosition.w;
    float falloff=saturate(1-range*range);
    // Intensity 1 is exposed for the studio's six-unit working distance.
    float power=pointSource ? 39*falloff*falloff/max(2,d2) : 1;
    if(_KeyCone.w>-1)
    {
        float cone=saturate((dot(-key.L,_KeyCone.xyz)-_KeyCone.w)*_KeyShadow.w);
        power*=cone*cone;
    }
    key.flux=_KeyColor.rgb*power;
    key.reach=pointSource ? sqrt(d2) : 100;
    key.spread=_KeyShadow.x/(pointSource ? max(.5,key.reach) : 8);
    return key;
}

// Trace the light cone towards the emitter. The wordmark distance
// describes the extrusion even where the view ray can't see its sides.
float typeOcclusion(float3 pos,FinishLight key,float aa)
{
    float rise=min(letterHeight-pos.z,key.reach*key.L.z);
    if(rise<=.005) return 0;
    float travel=min(5,rise/max(.035,key.L.z));
    float2 cast=key.L.xy*travel;
    if(any(abs(pos.xy)>float2(5.5,1.48)+abs(cast)+travel*key.spread)) return 0;
    float blocked=0;
    float bevel=clamp(_FinishParams.z*.59,.036,.10);
    [loop] for(int j=1;j<=24;j++)
    {
        float t=j/24.0;
        float z=pos.z+t*rise;
        float roundOff=max(0,z-letterHeight+bevel);
        float dist=typeDistance(pos.xy+t*cast)+bevel-sqrt(max(0,bevel*bevel-roundOff*roundOff));
        float width=min(.40,aa+t*travel*key.spread);
        blocked=max(blocked,1-smoothstep(-width,width,dist+.006));
    }
    return blocked;
}

// R is height above the backing. G is signed distance to wet material.
// Short steps close to contact retain the shadows of tiny, low droplets.
// Broader steps farther up the cone cover paint bridging a raised letter.
float filmOcclusion(float3 pos,FinishLight key,float aa)
{
    float travel=min(min(key.reach,3.4),max(0,1.36-pos.z)/max(.04,key.L.z));
    float blocked=0;
    [loop] for(int i=1;i<=19;i++)
    {
        float t=i/19.0;
        float s=.004+travel*t*(.09+.91*t);
        float3 probe=pos+s*key.L;
        float2 film=_FilmHeight.SampleLevel(sampler_Body,probe.xy/filmSpan+.5,0).rg;
        float dist=max(film.y,probe.z-film.x+.003);
        float width=.9*aa+s*key.spread;
        blocked=max(blocked,1-smoothstep(-width,width,dist));
    }
    return blocked;
}

float3 finishShade(float3 base,float3 pos,float3 n,float gloss,float wet,float contact,float aa)
{
    FinishLight key=finishLightAt(pos);
    // Lift the ray origin from the surface along its local normal.
    float3 start=pos+n*lerp(.005,.024,wet);
    float occlusion=0;
    [branch] if(_KeyShadow.y>0 && key.L.z>0)
    {
        // A draped return is continuous. Test it against the wet surface,
        // which covers the hard step buried inside the bridging film.
        float stamped=wet>0 ? 0 : typeOcclusion(start,key,aa);
        occlusion=stamped;
        [branch] if(_Stage.w>0)
        {
            float wetCast=filmOcclusion(start,key,aa);
            occlusion=lerp(max(stamped,wetCast),.46*wetCast,wet);
        }
    }
    float3 direct=key.flux*(1-_KeyShadow.y*occlusion);
    float incidence=saturate(dot(n,key.L));
    float3 halfDir=normalize(key.L+key.V+float3(0,0,.00001));
    float alignment=saturate(dot(n,halfDir));
    float grazing=1-saturate(dot(n,key.V));
    float2 lobe=1/(float2(.00075,.016)+.16*key.spread*key.spread);
    float2 spec=exp((alignment-1)*lobe);
    float shine=dot(spec,lerp(float2(.075,.085),float2(1.42,.23),wet));
    float3 indirect=_KeyShadow.z*float3(.83,.91,1.15)*(.88+.12*n.y-.21*contact);
    float3 color=base*(indirect+direct*lerp(incidence,.15+.92*incidence,wet));
    color+=gloss*direct*shine*incidence*(1+.96*grazing);
    // Diffuse tunnel fill and sky reflection on the wet rim.
    color+=gloss*indirect*grazing*grazing*lerp(.20,.77,wet)*(.70+.30*n.y);
    // Preserve shape in the hot area of a close lamp.
    float3 excess=max(0,color-.72);
    return min(.72,color)+.28*excess/(.28+excess);
}
