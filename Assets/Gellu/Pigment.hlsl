// Raw BA stores a coverage-weighted rest point. Gather across a small
// footprint before dividing to keep the color stable at the moving edge.
Texture2D _MaterialCells, _CutCells, _PressureMap;
float4 _DyeFlow, _CutFlow, _Exchange;

float2 restPoint(float2 uv)
{
    float2 d=float2(.023*_AtlasScale,0);
    float4 data=_MaterialCells.SampleLevel(sampler_Body,uv+d,0)+_MaterialCells.SampleLevel(sampler_Body,uv-d,0)
               +_MaterialCells.SampleLevel(sampler_Body,uv+d.yx,0)+_MaterialCells.SampleLevel(sampler_Body,uv-d.yx,0);
    return lerp((uv-.5)/_AtlasScale,4*data.ba/max(.03,data.r)-2,smoothstep(.035,.34,data.r));
}

float2 cutRest(float2 uv)
{
    float4 data=_CutCells.SampleLevel(sampler_Body,uv,0);
    return data.r<.03 ? (uv-.5)/_AtlasScale : 4*data.ba/data.r-2;
}

// Two counter-rotating pools carry color through the torso.
float2 turnPool(float2 p,float2 center,float angle,float falloff)
{
    float2 d=p-center;
    float s,c;
    sincos(angle*exp(-dot(d,d)*falloff),s,c);
    return center+float2(c*d.x-s*d.y,s*d.x+c*d.y);
}

float pigmentWithFlow(float2 rest,float4 flow)
{
    float t=flow.x;
    float fold=_Roll.w;
    float2 p=rest-float2(0,.19)-flow.yz*.44;
    p.x-=flow.w*.26*p.y;
    p=turnPool(p,float2(-.097,.31),fold*(1.34+.82*sin(t*.86)),4.8);
    p=turnPool(p,float2(.13,-.23),fold*(-1.56+.86*cos(t*1.05)),6.4);
    float2 bend=sin(float2(4.6*p.y+2*p.x-.88*t,5.5*p.x-2.7*p.y+.77*t));
    p+=fold*float2(.105,.093)*bend;
    float a=6.1*p.y+3*p.x-1.55*t;
    float b=7.6*p.x-2.2*p.y+.55*t;
    float pool=.62*sin(a+.92*sin(b))+.60*cos(b+.67*sin(a+.3*t));
    float returnFlow=.19*sin(10*p.y-7*p.x+1.05*t+fold*1.8*pool);
    float pigment=.72*pool+.15*sin(3*pool)+returnFlow;

    // Long, denser pockets advect out of one shoulder or hip at a time.
    // Use the rest rig so a moving elbow carries the pocket around the bend.
    bool arm=rest.y>.18;
    float2 axis=arm?float2(.79,.613):float2(.505,-.863);
    float2 v=float2(abs(rest.x),rest.y)-(arm?float2(.325,.65):float2(.105,-.36));
    float lane=(arm?.08:.56)+(rest.x<0?.25:0);
    float age=frac(t*.226+lane);
    float along=dot(v,axis);
    float aside=dot(v,float2(-axis.y,axis.x))+.043*sin(5*along-3*t);
    float2 d=float2((along+.23-1.72*age)*4.15,aside*8.3);
    float pocket=exp(-dot(d,d))*smoothstep(0,.20,age)*(1-smoothstep(.81,1,age));
    pocket*=smoothstep(.015,.15,abs(rest.x))*smoothstep(.04,.29,abs(rest.y-.18));
    return clamp(pigment*(1-.36*smoothstep(.34,1.0,length(rest)))-.67*pocket,-1,1);
}

float pigmentAt(float2 rest) { return pigmentWithFlow(rest,_DyeFlow); }
float tornPigment(float2 rest) { return pigmentWithFlow(rest,_CutFlow); }

// Transmission through the thinner layer mixes light into the ink. Dense
// pools absorb more of the underlying hue. Coverage stays fully opaque.
float3 flownDye(float3 baseColor,float pigment,float thickness)
{
    float density=clamp(pigment+.26*(.72-thickness),-1,1)*_Roll.z;
    float3 rich=baseColor*(.54+.40*baseColor);
    float3 milk=lerp(sqrt(saturate(baseColor)),1,.12);
    float3 dye=lerp(baseColor,rich,saturate(-density*1.3));
    return lerp(dye,milk,saturate(density*.69));
}

// A folded sheet can reveal several coats. The continuous depth blends
// only adjacent inks, retaining distinct colors as a patch rolls over.
float3 tornDye(float level,float amount,float dye)
{
    float depth=clamp(level,0,ceil(amount));
    float layer=floor(depth);
    float3 color=lerp(ink(layer),ink(layer+1),smoothstep(.16,.84,frac(depth)));
    return flownDye(color,dye,.55);
}

float pressureAt(float2 uv)
{
    float2 m=_PressureMap.SampleLevel(sampler_Body,uv,0).rg;
    return dot(float2(m.x-128.0/255.0,m.y),float2(_Exchange.y*2.15,-_Exchange.z));
}

// Height, surface slope and color displacement from the same pressure field.
float4 exchangeResponse(float2 rest)
{
    if(_Exchange.x==0) return 0;
    float2 uv=rest*.25+.5;
    float2 d=float2(1.0/64.0,0);
    float v=pressureAt(uv);
    float2 slope=float2(pressureAt(uv-d)-pressureAt(uv+d),
                        pressureAt(uv-d.yx)-pressureAt(uv+d.yx));
    float h=clamp(v,-1.15,1.15);
    return float4(.031*h,.29*slope,h);
}
