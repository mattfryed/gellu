// Art/gellu-type.svg, baked in wall units by Tools/bake_gellu_type.py.
// The 12 x 3 field includes padding around the 10.65-wide wordmark.
Texture2D _GelluType;
static const float letterHeight=14.2*.05;

float typeDistance(float2 p)
{
    return _GelluType.SampleLevel(sampler_Body,p/float2(12,3)+.5,0).r-.5;
}

float2 typeNormal(float2 p)
{
    float2 h=float2(.012,0);
    float2 n=float2(typeDistance(p+h)-typeDistance(p-h),
                    typeDistance(p+h.yx)-typeDistance(p-h.yx));
    return n*rsqrt(max(.000001,dot(n,n)));
}

struct FinishSurface
{
    float2 position;  // point on the visible face, side or backing
    float height;
    float2 slope;     // XY of the surface normal
    float coverage;
    float shadow;
    float foot;       // contact with the base of the extrusion
};

// The same view ray is used in the flight, on the last frame of the
// approach and after impact. Ray is the XY shift per unit of depth.
FinishSurface finishSurface(float2 local,float2 ray,float pixel)
{
    FinishSurface hit=(FinishSurface)0;
    hit.position=local;
    float2 front=local-letterHeight*ray;
    [branch] if(any(min(abs(local),abs(front))>float2(6,1.57))) return hit;
    float bevel=clamp(_FinishParams.z*.59,.036,.10);
    float shoulder=letterHeight-bevel;
    float2 start=local-shoulder*ray;
    float d=typeDistance(start);
    float backing=typeDistance(local);

    // Soft occlusion on the porcelain beneath the letters. The distance
    // to the casting edge is sampled at increasing heights over the slab.
    float cast=0;
    [unroll] for(int tap=1;tap<=5;tap++)
    {
        float h=tap*.2;
        float penumbra=.048+.092*h+pixel;
        float dist=typeDistance(local+float2(-.185,.265)*h);
        cast+=(tap==5 ? .56 : .11)*(1-smoothstep(-penumbra,penumbra,dist));
    }
    float contact=1-smoothstep(0,.136,max(0,backing));
    hit.shadow=.30*cast+.22*contact;
    hit.foot=contact;

    // Sweep back from the shoulder to find the first visible return.
    // Sampling the interval also catches strokes between two clear ends.
    float nearest=d;
    float z=shoulder;
    [branch] if(d>0 && d<length(ray)*shoulder+pixel+.05)
    {
        float previous=d;
        [unroll] for(int j=1;j<=8;j++)
        {
            float next=typeDistance(lerp(start,local,j*.125));
            if(nearest>0 && next<=0)
                z=shoulder*(1-(j-1+previous/max(.00001,previous-next))*.125);
            nearest=min(nearest,next);
            previous=next;
        }
    }
    if(nearest>pixel+.05) return hit;

    // Intersect the quarter-round lip in its local normal section. The
    // near face lies a full 6 inches ahead of a 10-foot-wide panel.
    float2 normal=typeNormal(start);
    float k=dot(normal,ray);
    float silhouette=d-bevel*(sqrt(1+max(0,k)*max(0,k))-1);
    float cover=1-smoothstep(-pixel,pixel,min(nearest,silhouette));
    if(cover<=0) return hit;
    float edge=1;
    if(typeDistance(front)<=-bevel)
    {
        z=letterHeight;
        edge=0;
    }
    else if(silhouette<=pixel)
    {
        float a=d+bevel;
        float b=1+k*k;
        float rise=clamp((a*k+sqrt(max(0,b*bevel*bevel-a*a)))/b,0,bevel);
        z=shoulder+rise;
        edge=saturate((a-k*rise)/bevel);
    }
    else normal=typeNormal(local-z*ray);
    hit.height=cover*z;
    hit.position=local-hit.height*ray;
    hit.coverage=cover;
    hit.slope=normal*edge;
    hit.foot=lerp(hit.foot,1-smoothstep(0,.14,z),cover);
    return hit;
}
