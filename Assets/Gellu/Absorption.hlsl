float _PickupCount;
float4 _PickupSites[4]; // anchor, nominal radius, incoming ink
float4 _PickupBeads[4]; // axis, footprint, height
float4 _PickupWaves[4]; // dent, wave radius, amplitude, inverse width

// Return height, its outward slope and a small lighting response. The
// separate pool carries the normal and color of the incoming wet paint.
float4 absorption(float2 local,out float4 pool)
{
    pool=0;
    float3 relief=0;
    float strength=_LayerResponse.z;
    [branch] if(_PickupCount>0 && strength>0)
    {
        [loop] for(int i=0;i<(int)_PickupCount;i++)
        {
            float4 site=_PickupSites[i];
            float2 d=local-site.xy;
            float d2=dot(d,d);
            if(d2>1.21) continue;
            float4 wave=_PickupWaves[i];
            float inv=1/(2.56*site.z*site.z);
            float dent=saturate(1-d2*inv);
            relief-=wave.x*dent*dent*float3(dent,6*inv*d);

            // A narrow crest and two shallow troughs move together. The
            // profile and its derivative both vanish at the outer boundary.
            float radius=sqrt(d2);
            float u=clamp((radius-wave.y)*wave.w,-1,1);
            float a=1-u*u;
            float slope=2*u*(5.5-10.5*u*u)*wave.w;
            relief+=wave.z*a*float3(a*(1-3.5*u*u),slope*d/max(.001,radius));

            float4 bead=_PickupBeads[i];
            float reach=bead.z*sqrt(strength);
            if(reach<.0001 || d2>4*reach*reach) continue;
            float2 side=float2(-bead.y,bead.x);
            float2 q=float2(dot(d,bead.xy),dot(d,side))/reach;
            // Sweep one side of the pool into a short tongue. Apply the
            // same warp to the gradient so the highlight follows the crest.
            float2 v=float2(.87*q.x+.16*q.y*q.y,q.y*(1.055+.15*q.x));
            float2 grad=bead.xy*(.87*v.x+.15*q.y*v.y)
                       +side*(.32*q.y*v.x+(1.055+.15*q.x)*v.y);
            float width=dot(v,v);
            float cap=saturate(1-.72*width);
            float2 normal=2.88*bead.w*cap*grad/reach;
            relief+=float3(bead.w*cap*cap,normal);
            // Only soften the contour. As the coat takes over, the raised
            // volume flattens and its remaining patch contracts to a point.
            float coverage=1-smoothstep(0,.012,(sqrt(width)-.965)*reach+.006);
            if(coverage>0 && coverage>=pool.w)
                pool=float4(normal*strength,site.w,coverage);
        }
    }
    relief*=strength;
    return float4(clamp(relief.x,-.042,.079),relief.yz,clamp(relief.x*1.45,-.04,.06));
}
