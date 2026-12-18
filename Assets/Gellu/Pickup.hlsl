// Size, lobe travel, clock rate and iridescence. Pickup centers and
// collection tests stay on the authored plane.
float4 _PickupLook;
float4 _PickupFlow; // motion variation, ink swirl, active gate, run offset

// Smooth union of signed distances. Carry the gradient along with the
// distance so one trace gives the soft normals across the saddles.
float4 pickupSphere(float3 p,float radius)
{
    float r=length(p);
    return float4(p/max(r,.0001),r-radius);
}

float4 joinPickup(float4 a,float4 b,float width)
{
    float h=saturate(.5+.5*(a.w-b.w)/width);
    float4 surface=lerp(a,b,h);
    surface.w-=width*h*(1-h);
    return surface;
}

// Walk through the cool inks, pink, the core and the first coat. Blend
// in approximate display space to keep the intermediate hues saturated.
float3 pickupPigment(float u)
{
    float3 c=lerp(sqrt(_Ink2.rgb),sqrt(_Ink3.rgb),smoothstep(.05,.31,u));
    c=lerp(c,sqrt(_Ink4.rgb),smoothstep(.27,.53,u));
    c=lerp(c,sqrt(_BaseInk.rgb),smoothstep(.49,.73,u));
    c=lerp(c,sqrt(_Ink1.rgb),smoothstep(.69,.93,u));
    return c*c;
}

float2 pickupAxis(float angle)
{
    return float2(cos(angle),sin(angle));
}

// Bend the gradient around an off-center eddy in the blob's local space.
// The inner paint turns farther than the edges. Leave the lighting normals
// alone so the highlights stay on the lobes as the ink flows under them.
float pickupInkPosition(float3 p,float3 n,float rim,float4 traits,float seconds)
{
    float phase=6.283185*traits.w;
    float2 axis=pickupAxis(6.283185*traits.z);
    float2 uv=localPoint(p.xy,float4(0,0,axis));
    float2 pivot=.24*pickupAxis(phase);
    float2 delta=uv-pivot;
    float reach=exp(-2.4*dot(delta,delta));
    float time=seconds*(.74+.48*traits.x);
    float twist=_PickupFlow.y*(.16*sin(.77*time+phase)+
                .72*reach*sin(time+phase+1.6*p.z));
    uv=pivot+localPoint(delta,float4(0,0,pickupAxis(twist)));
    float drift=phase+_PickupFlow.y*.90*sin(phase+.68*time+1.7*uv.y);
    float2 slope=localPoint(n.xy,float4(0,0,axis));
    float roll=dot(slope,float2(.092,-.10))+.027*n.z+.095*rim;
    return .44+dot(uv,float2(.22,-.365))+.118*p.z+
           .117*sin(3.2*uv.x+2.1*uv.y+drift)+_PickupLook.w*roll;
}

float3 pickupSurface(float3 p,float3 gradient,float3 eye,float4 traits,float seconds)
{
    float magnitude=length(gradient);
    float3 n=gradient/max(.0001,magnitude);
    // The gradient shortens in the small valleys between lobes.
    float valley=1-smoothstep(.58,1,magnitude);
    float sheen=_PickupLook.w;
    float rim=1-saturate(dot(n,eye));
    float u=pickupInkPosition(p,n,rim,traits,seconds);
    float3 dye=pickupPigment(u);
    float3 pearl=pickupPigment(.5+.46*cos(4.6*u));
    float3 key=normalize(float3(-.58,.82,.65));
    float light=saturate(.55+.45*dot(n,key));
    float3 color=dye*(.36+.78*light);
    color+=.068*light*light;
    // Broad satin highlights and a thinner, cool-to-warm grazing reflection.
    float shine=saturate(dot(n,normalize(eye+key)));
    color+=.37*pow(shine,14)*lerp(dye,1,.78);
    color+=sheen*rim*(.16+.43*rim)*(pearl+.28);
    return color*(1-.26*valley);
}

float3 drawPickup(float3 bg,float2 p,float2 local,float2 center,float2 axis,
                  int kind,float pixel,float depth,int slot)
{
    // Small bonuses nest inside the tubes. The larger standalone pickup
    // has the same bright center. Reject the rest of the screen up front.
    float size=(kind==3 ? .435 : .287)*_PickupLook.x;
    float2 q=(local-center)/size;
    float aa=pixel/size;
    [branch] if(dot(q,q)>4 || depth>=4) return bg;

    // Different strides spread adjacent pickups across travel, tempo,
    // ink direction and phase. The absolute gate survives a slot change.
    float gate=_PickupFlow.z+slot;
    float4 traits=frac(gate*float4(.414214,.292893,.381966,.732051)+
                       _PickupFlow.w*float4(2.81,4.53,1.21,7.73));
    float phase=6.283185*traits.w;
    float2 variation=1+.64*_PickupFlow.x*(traits.xy-.5);
    float seconds=_Liquid.x*_PickupLook.z;
    float t=2.31*seconds*variation.y;
    float travel=min(1.6,_PickupLook.y*variation.x);
    float4 wave=sin(t*float4(1,.79,.96,1.13)+phase+float4(0,1.46,3.04,4.5))*travel;
    float sway=.42*sin(phase)+.17*wave.y;
    float2 right=pickupAxis(sway);
    float2 slope=localPoint(p,float4(0,0,normalize(axis)))*_Flight.x;
    // March in the local frame from the near surface towards the course.
    float3 ray=normalize(float3(localPoint(slope,float4(0,0,right)),-1));
    float3 pos=float3(localPoint(q,float4(0,0,right)),0)+ray*(1.34/ray.z);
    pos.xy-=float2(.041*wave.x,.068*wave.y);

    // Off-axis bulges trade mass in pairs. The little front bead rolls
    // up from the shoulder, then sinks back into the common surface.
    float3 top=float3(.095+.12*wave.y,.46+.11*wave.x,-.04);
    float3 side=float3(.54+.095*wave.y,.15+.14*wave.z,.16+.10*wave.w);
    float3 base=float3(.26+.14*wave.w,-.555+.10*wave.x,-.04);
    float3 left=float3(-.47+.09*wave.y,-.21+.14*wave.z,.21+.09*wave.x);
    float3 bead=float3(-.31+.13*wave.z,.39+.10*wave.w,.47+.14*wave.y);
    float best=10;
    float3 normal=0,hit=0;
    [loop] for(int i=0;i<36;i++)
    {
        float4 f=pickupSphere(pos,.56);
        f=joinPickup(f,pickupSphere(pos-top,.433-.038*wave.x),.30);
        f=joinPickup(f,pickupSphere(pos-side,.383-.045*wave.y),.23);
        f=joinPickup(f,pickupSphere(pos-base,.367+.038*wave.x),.25);
        f=joinPickup(f,pickupSphere(pos-left,.477+.045*wave.y),.275);
        f=joinPickup(f,pickupSphere(pos-bead,.275+.026*wave.w),.185);
        if(f.w<best)
        {
            best=f.w;
            hit=pos;
            normal=f.xyz;
        }
        if(best<.0005 || pos.z< -1.15) break;
        // A ray grazing the bead can still hit another lobe behind it.
        // Keep it moving through tangencies instead of stalling there.
        float stride=dot(f.xyz,ray)>-.22 ? max(.03,f.w) : f.w;
        pos+=ray*stride;
    }
    float coverage=(1-smoothstep(.001,.001+aa*1.3,best))*(1-smoothstep(2.8,4,depth));
    [branch] if(coverage<=0) return bg;
    float3 color=pickupSurface(hit,normal,-ray,traits,seconds);
    if(_Flight.x>0) color=throughAir(color,_TunnelColors[slot].rgb,depth*_TunnelRange.x);
    return lerp(bg,color,coverage);
}
