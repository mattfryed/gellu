// Shared local cross-section for the visible tunnel and its reflection in paint.
static const float2 aperture=float2(7.1,3.98);
float4 _TunnelParams, _TunnelShade;

// A ray in cross-section coordinates is a line between projected gates.
// Find its exit through a flat side or the quarter cylinder at a corner.
// a is inside the tunnel and b is on or beyond its perimeter.
float3 wallExit(float3 a,float3 b)
{
    float2 ray=b.xy-a.xy;
    float2 t=(aperture-sign(ray)*a.xy)/max(abs(ray),1e-6);
    float u=min(1,min(t.x,t.y));
    float2 q=a.xy+u*ray;
    float radius=_TunnelParams.x;
    float2 centers=aperture-radius;
    if(all(abs(q)>centers))
    {
        float2 offset=a.xy-sign(q)*centers;
        float A=max(dot(ray,ray),1e-8);
        float B=dot(offset,ray);
        float C=dot(offset,offset)-radius*radius;
        u=saturate((sqrt(max(0,B*B-A*C))-B)/A);
    }
    return lerp(a,b,u);
}

// A rounded inside turn receives less light than the broad surfaces.
// Measure in section coordinates so the four soft shadows run along
// the length of the tunnel, including between widely spaced gates.
float cornerOcclusion(float2 coord)
{
    float2 inset=max(0,aperture-abs(coord));
    float width=.68+.39*_TunnelParams.x;
    return exp(-dot(inset,inset)/(width*width));
}

float wallFacing(float vertical,float floorLight)
{
    return .76+.16*smoothstep(.57,1,abs(vertical))+.12*floorLight;
}

float wallVisibility(float2 coord)
{
    return 1-.36*_TunnelShade.x*cornerOcclusion(coord);
}
