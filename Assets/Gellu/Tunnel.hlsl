// The active obstacle and the three upcoming planes. Each transform
// contains the screen center and the inverse projected right axis.
float4 _GateFrames[4], _Portals[4], _Panels[4], _FutureBones[3*SEGMENTS];
static const float2 aperture=float2(7.1,3.98);

float lineAt(float d,float width,float aa)
{
    return 1-smoothstep(width-aa,width+aa,abs(d));
}

float frameEdge(float2 p)
{
    float2 edge=abs(p)-aperture;
    return max(edge.x,edge.y);
}

#include "ObstacleMaterials.hlsl"

float tubeDistance(float d,int kind)
{
    return kind==1 ? d-clamp(round(d/_Rules.w),0,3)*_Rules.w : d;
}

// All three authored poses share the same bone profiles. Reject empty
// space before visiting their segments, especially for the smaller gates.
float futureField(float2 q,float4 panel)
{
    if(max(abs(q.x),abs(q.y))>3.2+panel.z+(panel.x==1 ? 3*_Rules.w : 0)) return 10;
    float d=10;
    int first=(int)panel.y*SEGMENTS;
    [loop] for(int i=0;i<SEGMENTS;i++)
        d=gateSegment(d,q,_FutureBones[first+i],_Profiles[i]);
    return d-panel.z;
}

float3 distantGates(float3 c,float2 p,float aa)
{
    [loop] for(int i=2;i>=0;i--)
    {
        float4 panel=_Panels[i];
        int kind=(int)panel.x;
        if(kind<0) continue;
        float4 frame=_GateFrames[1+i];
        float2 local=localPoint(p,frame);
        if((kind>=2 ? porcelainBorder(local) : frameEdge(local))>0) continue;
        float2 q=localPoint(local,_Portals[i]);
        float footprint=aa*length(frame.zw);
        float depth=_Flight.z+i+1;
        float fog=(1-smoothstep(2.8,4,depth))/(1+.69*depth*depth);
        if(kind==3)
        {
            c+=float3(.03,.55,.43)*fog*(1-smoothstep(.18-footprint,.18+footprint,length(q)));
            continue;
        }
        float d=kind==4 ? 10 : futureField(q,panel);
        // A distant solid panel obscures any opening farther away.
        if(kind>=2)
        {
            float trim=smoothstep(-footprint,.18+footprint,d);
            float3 panelColor=lerp(float3(.026,.033,.044),_Enamel.rgb*(.62+.024*local.y)*(.42+.58*trim),
                                   rcp(1+4.7*depth*depth));
            c=lerp(c,panelColor,smoothstep(-footprint,footprint,d)*saturate(4-depth));
        }
        else
        {
            float r=abs(tubeDistance(d,kind));
            float weight=kind==1 && d>.5*_Rules.w ? .35 : 1;
            float rim=lineAt(r,_Rules.z,footprint);
            c+=weight*fog*((.38*_Neon.rgb+.08)*rim+.119*_Neon.rgb*_Neon.w*exp(-8*r));
        }
    }
    return c;
}

// Let a crossed contour sweep past the lens. The face is gone and only
// the receding rim remains, so the approaching target stays readable.
float3 exitRim(float3 c,float2 p,float aa)
{
    float u=_Flight.w;
    int kind=(int)_Panels[3].x;
    if(u>=1 || kind<0 || kind>=3) return c;
    float inv=1-.84*u;
    float d=futureField(localPoint(p*inv,_Portals[3]),_Panels[3]);
    float r=abs(tubeDistance(d,kind));
    float periphery=smoothstep(.16,1,max(abs(p.x)/aperture.x,abs(p.y)/aperture.y));
    float strength=kind==1 && d>.5*_Rules.w ? .43 : 1;
    float3 tint=kind==2 ? _Enamel.rgb : _Neon.rgb;
    float width=kind==2 ? _FinishParams.z*.47 : _Rules.z;
    float streak=lineAt(r,width,aa*inv)+.25*exp(-r*9);
    c+=(.1+tint)*streak*(1-u)*(1-u)*strength*(.17+.74*periphery);
    // Only the last actual cut leaves residue. Reproject the frozen atlas
    // in the departing gate's frame, independently of Gellu's next move.
    [branch] if(_Stage.z>0 && (kind==2 ? d>0 : r<width+aa*inv))
    {
        float2 uv=localPoint(p*inv,_Mark)*_AtlasScale+.5;
        float4 mark=_Debris.SampleLevel(sampler_Body,uv,0);
        float wet=smoothstep(.046,.42,mark.b);
        float edge=kind==2 ? 1-smoothstep(.075,.48,d) : lineAt(r,width,aa*inv);
        float3 pigment=paint(mark.g,_FX.y)*(.65+.35*wet)+.46*lineAt(mark.b-.30,.09,.08);
        c=lerp(c,pigment,wet*edge*(1-smoothstep(.28,.95,u)));
    }
    return c;
}

float3 perspectiveField(float2 p,float aa,out float3 tubeLight)
{
    tubeLight=0;
    float3 c=distantGates(float3(.004,.005,.009),p,aa);
    int kind=(int)_Rules.x;
    float4 frame=_GateFrames[0];
    float scale=rsqrt(dot(frame.zw,frame.zw));
    float2 local=localPoint(p,frame);
    float2 q=localPoint(local,_Hole);
    float box=frameEdge(local)*scale;
    float inside=1-smoothstep(-aa,aa,box);
    float wallD=kind>=3 ? 10 : field(q);
    float pixel=aa/scale;
    if(kind==2 || kind==4)
    {
        // Intersect the same camera ray with the front and rear surfaces.
        // Only a solid cutout needs a second sample of the opening.
        float2 nearPoint=p*(1-_FinishParams.y*_Flight.x*scale);
        float frontD=kind==2 ? field(localPoint(localPoint(nearPoint,frame),_Hole)) : 10;
        c=porcelain(c,p,local,wallD,frontD,pixel,_Flight.z);
    }
    else if(kind<2)
    {
        float dist=tubeDistance(wallD,kind);
        float primary=kind==1 && wallD>.5*_Rules.w ? .52 : 1;
        float power=primary/(1+1.85*_Flight.z*_Flight.z);
        float3 tube=glassTube(c,p,dist,gateNormal(p,wallD),pixel,power);
        c=lerp(c,tube,inside);
        float separation=1+7*dist*dist+65*_Flight.z*_Flight.z;
        tubeLight=_Neon.rgb*(_Neon.w*power*inside/separation);
    }
    if(kind==3 || kind<2)
    {
        float r=length(q);
        c+=float3(.04,.44,.28)*exp(-r*6);
        c=lerp(c,float3(.12,1,.63),1-smoothstep(-aa,aa,(r-.18)*scale));
        c+=float3(.12,.55,.38)*lineAt((r-.25-.045*sin(_Time.y*5))*scale,.008,aa);
    }
    c=exitRim(c,p,aa);
    if(kind<3)
    {
        // This guide stays exactly on the CPU opening through every bend.
        float d=field(localPoint(p,_Hole));
        float3 guide=_FX.w>=.99999 ? float3(.06,1,.47) : float3(.17,.69,.86);
        // A fine dark keyline preserves the impact silhouette against
        // white walls and across the echo bands.
        // As the guide meets the neon, keep fit feedback in the core but
        // drop the keyline so it cannot black out the glowing tube.
        float visibility=kind==2 ? 1 : smoothstep(.006,.075,_Flight.z);
        c=lerp(c,float3(.002,.014,.022),.86*visibility*lineAt(d,max(.030,2.35*aa),aa));
        c=lerp(c,guide,lerp(.46,1,visibility)*lineAt(d,max(.013,aa),aa));
    }
    return c;
}
