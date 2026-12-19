// Hundreds, tens, units and tenths in display order. The special reading
// below one tenth is sent as (-1, -1, 0, 1) and drawn as < 0.1.
float4 _SplatDigits;

float scoreStroke(float2 p,float2 a,float2 b)
{
    float2 axis=b-a;
    return length(p-a-axis*saturate(dot(p-a,axis)/dot(axis,axis)));
}

// Round counter, with either one or two straight sides between the bends.
float scoreLoop(float2 p,float halfHeight)
{
    float2 q=abs(p)-float2(.055,halfHeight-.21);
    return abs(length(max(q,0))+min(max(q.x,q.y),0)-.21);
}

// Right-hand semicircle joining the two ends of a horizontal U. Each
// cut end is capped by the distance to its last point along the tube.
float scoreBend(float2 p,float upperEnd,float lowerEnd)
{
    if(p.x>=.04) return abs(length(p-float2(.04,0))-.225);
    // Either end can be closer when the two arms differ in length (3).
    float2 x=min(0,p.x-float2(upperEnd,lowerEnd));
    float2 y=p.y-float2(.225,-.225);
    float2 d=x*x+y*y;
    return sqrt(min(d.x,d.y));
}

// The quarter bend at the upper left of 2, 6 and the inverted 9.
float scoreShoulder(float2 p,float bottom)
{
    if(p.y>0 && p.x<=-.04) return abs(length(p+float2(.04,0))-.225);
    float stem=length(float2(p.x+.265,p.y-clamp(p.y,bottom,0)));
    return min(stem,length(p-float2(-.04,.225)));
}

float scoreDigit(float2 p,float n)
{
    if(n<0) return scoreStroke(float2(p.x,abs(p.y)),float2(-.22,0),float2(.22,.23));
    if(n==0) return scoreLoop(p,.45);
    if(n==1)
    {
        float stem=scoreStroke(p,float2(.04,.45),float2(.04,-.45));
        float cap=scoreStroke(p,float2(-.19,.26),float2(.04,.45));
        return min(min(stem,cap),scoreStroke(p,float2(-.18,-.45),float2(.25,-.45)));
    }
    if(n==2)
    {
        float2 upper=p-float2(0,.225);
        float top=min(scoreBend(upper,-.04,-.04),scoreShoulder(upper,0));
        float foot=scoreStroke(p,float2(-.265,-.45),float2(.265,-.45));
        return min(min(top,foot),scoreShoulder(p+float2(0,.225),-.225));
    }
    if(n==3) return scoreBend(float2(p.x,abs(p.y)-.225),-.23,-.085);
    if(n==4)
    {
        float d=scoreStroke(p,float2(.125,-.45),float2(.125,.45));
        d=min(d,scoreStroke(p,float2(.125,.45),float2(-.285,-.135)));
        return min(d,scoreStroke(p,float2(-.285,-.135),float2(.285,-.135)));
    }
    if(n==5)
    {
        float d=scoreBend(p+float2(0,.225),-.245,-.245);
        d=min(d,scoreStroke(p,float2(-.245,0),float2(-.245,.45)));
        return min(d,scoreStroke(p,float2(-.245,.45),float2(.24,.45)));
    }
    if(n==6 || n==9)
    {
        if(n==9) p=-p;
        float d=scoreLoop(p+float2(0,.225),.225);
        float cap=scoreStroke(p,float2(-.04,.45),float2(.16,.45));
        return min(min(d,cap),scoreShoulder(p-float2(0,.225),-.45));
    }
    if(n==7)
        return min(scoreStroke(p,float2(-.265,.45),float2(.265,.45)),
                   scoreStroke(p,float2(.265,.45),float2(-.165,-.45)));
    return scoreLoop(float2(p.x,abs(p.y)-.225),.225);
}

float3 splatScore(float3 bg,float2 p,float aa)
{
    float2 q=p-float2(4.35,-2.65);
    [branch] if(any(abs(q)>float2(2.45,1.18))) return bg;

    // One continuous distance field lets the glow cross the spaces between
    // characters. Include the decimal and skip the empty slot for < 0.1.
    const float4 centers=float4(-1.43,-.57,.29,1.43);
    float d=length(q-float2(.86,-.424))*.70;
    [loop] for(int i=_SplatDigits.x<0 ? 1 : 0;i<4;i++)
        d=min(d,scoreDigit(q-float2(centers[i],0),_SplatDigits[i]));

    // Use the wall opening's glass, softbox highlights and gas color.
    // Shade a shallow groove under it so the clear casing stays distinct
    // even on the brightest part of the porcelain.
    float2 radial=gateNormal(p,d);
    float radius=_Rules.z;
    float groove=lineAt(d,1.46*radius,aa+.009);
    float contact=lineAt(d,1.68*radius,aa+.040);
    float3 wall=bg*(1-.28*contact)*(1-.84*groove);
    float4 tube=glassTube(p,d,radial,aa,1,_Neon.rgb);
    // Even the wider decimal reaches zero spill inside the early-out bounds.
    float fade=1-smoothstep(.23,.44,d);
    return lerp(bg,throughGlass(wall,tube),fade);
}
