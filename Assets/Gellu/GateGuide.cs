using System.Collections.Generic;
using UnityEngine;

namespace Gellu
{
    // A local distance map travels with the opening. Only a change to the
    // silhouette or clearance requires tracing the contour again.
    internal sealed class GateGuide
    {
        const int Size=1024, Grid=256, Stride=Grid+1;
        const float Span=8, Step=Span/Grid, Range=.075f;
        const float Radius=.023f, Dash=.135f;
        static readonly int Guide=Shader.PropertyToID("_Guide"), Map=Shader.PropertyToID("_GuideMap");
        internal readonly Texture2D map=new Texture2D(Size,Size,TextureFormat.R8,false,true)
            {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};
        readonly byte[] pixels=new byte[Size*Size];
        readonly float[] samples=new float[Stride*Stride];
        readonly bool[] visited=new bool[Stride*Stride];
        readonly List<Vector2> loop=new List<Vector2>(1536);
        readonly Vector4[] bones=new Vector4[Silhouette.Count], profiles=new Vector4[Silhouette.Count];
        Silhouette opening;
        float clearance=-1;

        public void Bind(Material field,Silhouette shape,Target gate,float progress,bool aligned,float practiceTime)
        {
            if(Changed(shape,gate.clearance))
            {
                opening=shape;
                clearance=gate.clearance;
                shape.bones.CopyTo(bones,0);
                shape.profiles.CopyTo(profiles,0);
                Bake();
                field.SetTexture(Map,map);
            }
            float seconds=Mathf.Max(.001f,gate.seconds);
            float grow=practiceTime>=0 ? practiceTime/.22f : progress/Mathf.Min(.30f,.22f/seconds);
            float shrink=practiceTime>=0 ? 1 : (1-progress)/Mathf.Min(.25f,.17f/seconds);
            float radius=Radius*Mathf.SmoothStep(0,1,Mathf.Min(grow,shrink));
            field.SetVector(Guide,new Vector4(1/Span,Range,radius,aligned ? 1 : 0));
        }

        bool Changed(Silhouette shape,float gap)
        {
            if(opening==null || clearance!=gap) return true;
            for(int i=0;i<Silhouette.Count;i++)
                if(shape.bones[i]!=bones[i] || shape.profiles[i]!=profiles[i]) return true;
            return false;
        }

        static Vector2 Point(int i) => new Vector2(i%Stride-Grid/2,i/Stride-Grid/2)*Step;

        float Sample(int i)
        {
            if(samples[i]==0) samples[i]=opening.Distance(Point(i))-clearance;
            return samples[i];
        }

        void Bake()
        {
            System.Array.Clear(samples,0,samples.Length);
            System.Array.Clear(visited,0,visited.Length);
            System.Array.Clear(pixels,0,pixels.Length);
            // Every closed contour crosses a horizontal edge. Skip the
            // empty part of each row using the opening's distance bound.
            for(int y=1;y<Grid;y++)
            {
                int end=y*Stride+Grid;
                for(int i=y*Stride;i<end;)
                {
                    float d=Sample(i);
                    int skip=(int)(.9f*Mathf.Abs(d)/Step);
                    if(skip>1) { i+=skip; continue; }
                    if(!visited[i] && (d<0)!=(Sample(i+1)<0)) Trace(i);
                    i++;
                }
            }
            map.SetPixelData(pixels,0);
            map.Apply(false,false);
        }

        // March a single closed loop. Edges are bottom, right, top, left.
        // Resolve a saddle by evaluating the actual center of the cell.
        void Trace(int start)
        {
            loop.Clear();
            int cell=start, entry=0;
            do
            {
                if(cell<0 || cell>=Grid*Stride || cell%Stride==Grid) return;
                int a=cell+(entry==2 ? Stride : entry==1 ? 1 : 0);
                int b=a+((entry&1)==0 ? 1 : Stride);
                if((entry&1)==0) visited[a]=true;
                float da=Sample(a);
                loop.Add(Vector2.LerpUnclamped(Point(a),Point(b),da/(da-Sample(b))));
                bool bl=Sample(cell)<0, br=Sample(cell+1)<0;
                bool tl=Sample(cell+Stride)<0, tr=Sample(cell+Stride+1)<0;
                int exit;
                if(bl==tr && br==tl)
                {
                    bool middle=opening.Distance(Point(cell)+Vector2.one*(Step*.5f))<clearance;
                    bool next=(entry&1)==0 ? br : bl;
                    exit=(entry+(middle==next ? 3 : 1))%4;
                }
                else if(entry!=0 && bl!=br) exit=0;
                else if(entry!=1 && br!=tr) exit=1;
                else if(entry!=2 && tr!=tl) exit=2;
                else exit=3;
                cell+=exit==0 ? -Stride : exit==1 ? 1 : exit==2 ? Stride : -1;
                entry=(exit+2)%4;
            } while(cell!=start || entry!=0);
            Stroke();
        }

        void Stroke()
        {
            float length=0;
            int first=0;
            for(int i=0;i<loop.Count;i++)
            {
                length+=Vector2.Distance(loop[i],loop[(i+1)%loop.Count]);
                // Center a dash on the crown to balance the two sides.
                if(Mathf.Abs(loop[i].x)<.0001f && (Mathf.Abs(loop[first].x)>=.0001f || loop[i].y>loop[first].y))
                    first=i;
            }
            // Fit whole repeats to the perimeter. The two round caps
            // count toward the visible third, leaving two thirds empty.
            float pitch=length/Mathf.Max(1,Mathf.RoundToInt(length/(3*Dash)));
            float half=pitch/6-Radius;
            if(half<=0) return;
            float at=0;
            for(int i=0;i<loop.Count;i++)
            {
                Vector2 a=loop[(first+i)%loop.Count], b=loop[(first+i+1)%loop.Count];
                float size=Vector2.Distance(a,b);
                float mid=Mathf.Round((at+size*.5f)/pitch)*pitch;
                float from=Mathf.Max(at,mid-half), to=Mathf.Min(at+size,mid+half);
                if(to>from) Capsule(a+(b-a)*((from-at)/size),a+(b-a)*((to-at)/size));
                at+=size;
            }
        }

        void Capsule(Vector2 a,Vector2 b)
        {
            const float scale=Size/Span, reach=Range*scale;
            a=a*scale+Vector2.one*((Size-1)*.5f);
            b=b*scale+Vector2.one*((Size-1)*.5f);
            Vector2 axis=b-a;
            float inv=1/Mathf.Max(1e-10f,axis.sqrMagnitude);
            int left=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,b.x)-reach));
            int right=Mathf.Min(Size-1,Mathf.FloorToInt(Mathf.Max(a.x,b.x)+reach));
            int bottom=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,b.y)-reach));
            int top=Mathf.Min(Size-1,Mathf.FloorToInt(Mathf.Max(a.y,b.y)+reach));
            for(int y=bottom;y<=top;y++)
            for(int x=left;x<=right;x++)
            {
                float dx=x-a.x, dy=y-a.y;
                float t=Mathf.Clamp01((dx*axis.x+dy*axis.y)*inv);
                dx-=axis.x*t;
                dy-=axis.y*t;
                int value=Mathf.RoundToInt(255*(1-Mathf.Sqrt(dx*dx+dy*dy)/reach));
                int index=y*Size+x;
                if(value>pixels[index]) pixels[index]=(byte)value;
            }
        }
    }
}
