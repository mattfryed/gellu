using UnityEngine;

namespace Gellu
{
    sealed class FinalPrint
    {
        // 400 starting goop + 307 in a perfect run. Match FinalPrint.hlsl.
        const int Tiers=8, Jets=28;
        public const float ReleaseInterval=.036f;
        readonly Vector2[] rim=new Vector2[Jets];
        readonly Vector4[] jets=new Vector4[Tiers*Jets], beads=new Vector4[Tiers*Jets];

        public void Capture(Material field,Goop paint,Vector4 player,int seed,Vector2 wind)
        {
            Vector2 center=default;
            for(int i=0;i<paint.SampleCount;i++)
                if(paint.TrySurfacePoint(i,out var p,out _)) center+=p;
            center/=Mathf.Max(1,paint.SampleCount-paint.Lost);
            System.Array.Clear(rim,0,Jets);
            float radius=0;
            for(int i=0;i<paint.SampleCount;i++)
            {
                if(!paint.TrySurfacePoint(i,out var p,out _)) continue;
                var v=p-center;
                int slot=Mathf.RoundToInt(Mathf.Atan2(v.y,v.x)*(Jets/(2*Mathf.PI)));
                if(slot<0) slot+=Jets;
                if(v.sqrMagnitude<=rim[slot].sqrMagnitude) continue;
                rim[slot]=v;
                radius=Mathf.Max(radius,v.magnitude);
            }

            var rng=new System.Random(seed);
            float Unit() => (float)rng.NextDouble();
            float coats=Mathf.Min(Tiers-1,paint.VisiblePaint);
            if(Mathf.Abs(coats-Mathf.Round(coats))<.00001f) coats=Mathf.Round(coats);
            int top=Mathf.CeilToInt(coats);
            float mass=Mathf.Sqrt(Mathf.Clamp01(paint.Score*.01f));
            float scale=Mathf.Min(1.62f,2.47f/Mathf.Max(.1f,radius+.15f*coats));
            var right=new Vector2(player.z,-player.w);
            var up=new Vector2(player.w,player.z);
            // Keep centered impacts still. Reframe near an edge while the
            // body flattens, before the tips of the spray stick to the wall.
            float x=Mathf.Clamp(player.x+Vector2.Dot(center,right),-2,2);
            float y=Mathf.Clamp(player.y+Vector2.Dot(center,up),-.72f,0);
            float phase=Unit()*2*Mathf.PI;
            field.SetVector("_PrintCore",new Vector4(center.x,center.y,scale,coats));
            field.SetVector("_PrintFrame",new Vector4(x,y,mass,phase));
            field.SetFloat("_PrintStep",ReleaseInterval);

            // A few sectors carry most of the impulse through all the coats.
            // The incoming lateral flow deflects both the sheet and its spray.
            for(int tier=0;tier<=top;tier++)
            {
                float level=Mathf.Min(tier,coats);
                float wet=tier==0 ? mass : Mathf.Sqrt(Mathf.Clamp01(coats-tier+1));
                for(int j=0;j<Jets;j++)
                {
                    int k=tier*Jets+j;
                    if(rim[j]==Vector2.zero) { jets[k]=beads[k]=default; continue; }
                    var root=rim[j]*.96f;
                    float a=(j+.94f*(Unit()-.5f))*(2*Mathf.PI/Jets);
                    float fan=.43f+.32f*Mathf.Cos(3*a+phase)+.25f*Mathf.Cos(5*a-phase);
                    var axis=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    float power=Mathf.Clamp01(.69f*fan+.49f*Unit()+.24f*Vector2.Dot(axis,wind));
                    axis=(axis+wind*.30f).normalized;
                    float width=(.059f+.067f*Unit())*(1+.29f*level);
                    float tip=.24f+.58f*Mathf.Pow(Unit(),1.3f), variation=Unit();
                    float reach=.18f+.81f*power*power+level*(.17f+.77f*power*power);
                    float lateral=Vector2.Dot(axis,right);
                    reach*=1+.70f*lateral*lateral*lateral*Mathf.Sin(phase);
                    // Only a substantial tongue can carry a long throw. The
                    // thinner streaks collect near the edge of the sheet.
                    reach*=Mathf.SmoothStep(.46f,1,variation*2.3f);
                    reach=Mathf.Min(reach*(.61f+.41f*tip),width*(6+10*power)*wet);
                    float flight=(.38f+1.78f*Unit())*(.65f+power)*(.82f+.16f*level);
                    float Room(Vector2 screen,float offset,float limit)
                    {
                        float speed=Vector2.Dot(axis,screen);
                        float start=offset/scale+Vector2.Dot(root,screen);
                        return Mathf.Max(.01f,limit/scale-Mathf.Sign(speed)*start)/Mathf.Max(.001f,Mathf.Abs(speed));
                    }
                    float room=Mathf.Min(Room(right,x,6.78f),Room(up,y,3.59f));
                    reach=Mathf.Min(reach,room*(.54f+.29f*power));
                    flight=Mathf.Min(flight,(room-reach)*(.60f+.36f*Unit()));
                    jets[k]=new Vector4(root.x,root.y,axis.x*reach,axis.y*reach);
                    beads[k]=new Vector4(flight,width*wet,tip,variation);
                }
            }
            field.SetVectorArray("_PrintJets",jets);
            field.SetVectorArray("_PrintBeads",beads);
        }
    }
}
