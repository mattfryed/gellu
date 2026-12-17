using System;
using UnityEngine;

namespace Gellu
{
    // A damped shallow wave on the connected, surviving paint in the rest pose.
    // The grid only carries surface pressure. No gameplay material is exchanged.
    internal sealed class PaintWaves
    {
        internal const int Size=64;
        const int Area=Size*Size;
        readonly int[] full=new int[Area], live=new int[Area];
        readonly float[] lost=new float[Area], height=new float[Area], speed=new float[Area], feed=new float[Area];
        readonly Color32[] map=new Color32[Area];
        readonly int[] occupied=new int[Area];
        int count;
        float remaining;
        bool pending;

        internal int Register(Vector2 rest)
        {
            // Same four-unit span as the pigment coordinates. The rest shape
            // is fixed, even when the player stretches a limb in the Inspector.
            int x=Mathf.Clamp((int)((rest.x*.25f+.5f)*Size),4,Size-5);
            int y=Mathf.Clamp((int)((rest.y*.25f+.5f)*Size),4,Size-5);
            int k=y*Size+x;
            if(full[k]++==0) occupied[count++]=k;
            live[k]++;
            return k;
        }

        internal void Reset()
        {
            Array.Copy(full,live,Area);
            Clear();
        }

        void Clear()
        {
            Array.Clear(lost,0,Area);
            Array.Clear(height,0,Area);
            Array.Clear(speed,0,Area);
            Array.Clear(feed,0,Area);
            remaining=0;
            pending=false;
        }

        internal void Remove(int k)
        {
            live[k]--;
            lost[k]+=1f/full[k];
            pending=true;
        }

        internal void Restore(int k)
        {
            live[k]++;
            // Borrow from the area around the moving growth front. The
            // reservoir fills again gradually as replacement paint arrives.
            for(int y=-4;y<=4;y++)
            for(int x=-4;x<=4;x++)
            {
                float w=1-(x*x+y*y)/18f;
                if(w<=0) continue;
                int j=k+y*Size+x;
                if(live[j]>0) feed[j]=Mathf.Min(1,feed[j]+w*w*.015f);
            }
            remaining=1.35f;
        }

        void Strike()
        {
            // A fresh cut launches a wave from each newly exposed edge.
            for(int i=0;i<count;i++)
            {
                int k=occupied[i];
                if(live[k]==0) { height[k]=speed[k]=feed[k]=0; continue; }
                float strength=lost[k]*.48f+.13f*(lost[k-1]+lost[k+1]+lost[k-Size]+lost[k+Size]);
                speed[k]-=Mathf.Min(64,65*strength);
            }
            Array.Clear(lost,0,Area);
            pending=false;
            remaining=1.35f;
        }

        float Difference(int i,int j) => live[j]>0 ? height[j]-height[i] : 0;

        // Integrate only occupied bins, and only for the life of a disturbance.
        internal bool Step(float dt,float viscosity,Texture2D texture)
        {
            if(pending) Strike();
            if(remaining<=0) return false;
            remaining-=dt;
            if(remaining<=0) { Clear(); return false; }
            int steps=Mathf.CeilToInt(dt*120);
            float h=dt/Mathf.Max(1,steps);
            float decay=Mathf.Exp(-dt*5.2f);
            float drag=6+viscosity*2;
            for(int s=0;s<steps;s++)
            {
                for(int i=0;i<count;i++)
                {
                    int k=occupied[i];
                    if(live[k]==0) continue;
                    float laplacian=Difference(k,k-1)+Difference(k,k+1)+Difference(k,k-Size)+Difference(k,k+Size);
                    speed[k]+=(1850*laplacian-98*height[k]-drag*speed[k])*h;
                }
                for(int i=0;i<count;i++)
                {
                    int k=occupied[i];
                    height[k]+=speed[k]*h;
                }
            }
            for(int j=0;j<Area;j++) map[j]=new Color32(128,0,0,0);
            for(int i=0;i<count;i++)
            {
                int k=occupied[i];
                feed[k]*=decay;
                if(live[k]==0) continue;
                map[k]=new Color32((byte)Mathf.Clamp(128+height[k]*86,1,255),(byte)(255*feed[k]),0,255);
            }
            texture.SetPixels32(map);
            texture.Apply(false);
            return true;
        }
    }
}
