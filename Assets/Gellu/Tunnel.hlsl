// Each frame contains the screen center and inverse projected right axis.
// Frame 4 is the active wall. The far three use the actual upcoming poses.
float4 _Tunnel[17], _Portals[4], _Panels[4], _FutureBones[3*SEGMENTS];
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

float echoDistance(float d)
{
    return abs(d-min(3,max(0,round(d/_Rules.w)))*_Rules.w);
}

// Unlit tunnel hoops get closer together toward the vanishing point.
// Interpolate the four longitudinal seams between adjacent cross-sections.
float3 tunnelWalls(float2 p,float aa)
{
    float3 c=float3(.003,.006,.013);
    float2 previous=0;
    float before=1;
    [loop] for(int i=0;i<17;i++)
    {
        float4 frame=_Tunnel[i];
        float scale=rsqrt(dot(frame.zw,frame.zw));
        float2 q=localPoint(p,frame);
        float edge=frameEdge(q);
        float depth=_Flight.z+(i-4)*.25;
        float fog=(1-smoothstep(1.3,4,depth))*smoothstep(-.99,-.15,depth);
        float d=abs(edge)*scale;
        float beam=lineAt(d,.006+.003*scale,aa)+.075*exp(-26*d);
        float strength=(i&3)==0 ? .26 : .09;
        float2 nearCorner=aperture-abs(q);
        float corner=1-smoothstep(.06,.37,max(nearCorner.x,nearCorner.y));
        c+=float3(.16,.46,.68)*fog*(strength+.23*corner)*beam;
        if(i>0 && before<=0 && edge>0)
        {
            float2 at=lerp(previous,q,-before/max(.0001,edge-before));
            float2 delta=aperture-abs(at);
            float seam=abs(max(delta.x,delta.y))*scale;
            float rail=abs(max(delta.x,delta.y)-1.46)*scale;
            float along=before/(before-edge);
            float near=depth-.25*(1-along);
            float light=1-smoothstep(-.1,3.5,near);
            // Longer seams and short passing lights make speed legible
            // without adding another outline near the center of the gate.
            float tick=smoothstep(.60,.98,along)*((i&1)==0 ? 1 : .18);
            float beamLight=lineAt(rail,.006+tick*.014,aa);
            float shade=.5+.5*abs(at.y)/aperture.y;
            c+=float3(.018,.045,.073)*light*shade*(.6+.4*along);
            c+=float3(.12,.34,.53)*fog*(.55*lineAt(seam,.009,aa)+.12*exp(-3*seam));
            c+=float3(.18,.58,.86)*fog*((.075+tick*.82)*beamLight+tick*.20*exp(-rail*19));
        }
        previous=q;
        before=edge;
    }
    return c;
}

// All three authored poses share the same bone profiles. Reject empty
// space before visiting their segments, especially for the smaller gates.
float futureField(float2 q,float4 panel)
{
    if(max(abs(q.x),abs(q.y))>3.2+panel.z) return 10;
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
        float4 frame=_Tunnel[8+i*4];
        float2 local=localPoint(p,frame);
        if(frameEdge(local)>0) continue;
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
            c=lerp(c,float3(.062,.145,.221)*fog,smoothstep(-footprint,footprint,d)*saturate(4-depth));
        float rim=lineAt(d,max(.032,footprint),footprint);
        c+=float3(.13,.42,.64)*fog*(rim+.13*exp(-9*abs(d)));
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
    float r=(kind==1 ? echoDistance(d) : abs(d))/inv;
    float streak=lineAt(r,.031,aa)+.18*exp(-r*13);
    float periphery=smoothstep(.16,1,max(abs(p.x)/aperture.x,abs(p.y)/aperture.y));
    float strength=abs(d)>.5*_Rules.w ? .32 : 1;
    return c+float3(.26,.53,.68)*streak*(1-u)*(1-u)*strength*(.14+.86*periphery);
}

float3 tunnelField(float2 p,float aa)
{
    float3 c=distantGates(tunnelWalls(p,aa),p,aa);
    int kind=(int)_Rules.x;
    float4 frame=_Tunnel[4];
    float scale=rsqrt(dot(frame.zw,frame.zw));
    float2 local=localPoint(p,frame);
    float2 q=localPoint(local,_Hole);
    float box=frameEdge(local)*scale;
    float inside=1-smoothstep(-aa,aa,box);
    float t=_Stage.x;
    float light=.34+.66*t;
    float3 white=float3(.83,.93,.98);
    float wallD=kind>=3 ? 10 : field(q);
    if(kind==2 || kind==4)
    {
        float wall=kind==4 ? 1 : smoothstep(-aa,aa,wallD*scale);
        float3 plate=lerp(float3(.38,.58,.7),white,.38+.49*t+.12*local.y/aperture.y);
        plate*=.85+.15*smoothstep(0,.13,wallD);
        c=lerp(c,plate*light,inside*wall);
    }
    c+=float3(.24,.56,.72)*lineAt(box,.014,aa)*light;
    if(kind<3)
    {
        float dist=kind==1 ? echoDistance(wallD) : abs(wallD);
        float band=kind==2 ? .018 : _Rules.z;
        float primary=abs(wallD)<_Rules.w*.5 ? 1 : .33;
        float coverage=lineAt(dist*scale,band*scale,aa);
        c+=white*(.14*exp(-dist*scale*12)*inside*primary*light);
        c=lerp(c,white*primary*(.55+.45*t),inside*coverage);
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
        c=lerp(c,float3(.002,.014,.022),.86*lineAt(d,max(.030,2.35*aa),aa));
        c=lerp(c,guide,lineAt(d,max(.013,aa),aa));
    }
    return c;
}
