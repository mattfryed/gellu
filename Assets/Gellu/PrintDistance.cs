using UnityEngine;

namespace Gellu
{
    // The density atlas flattens out a few texels from the skin. A print
    // needs a distance in body units well beyond even the longest fingertip.
    sealed class PrintDistance
    {
        const int Size=Goop.Size;
        const float Far=2*Size*Size;
        readonly float[] coverage=new float[Size*Size], across=new float[Size*Size];
        readonly float[] crossings=new float[Size], start=new float[Size], cost=new float[Size];
        readonly int[] rows=new int[Size];
        public readonly Texture2D map=new Texture2D(Size,Size,TextureFormat.RFloat,false,true)
            {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};

        public void Capture(Texture2D cells,bool remnant)
        {
            // Smooth the sample grid before finding fractional edge positions.
            // Like the body shader, keep small flecks after a near-total cut.
            var raw=cells.GetPixelData<Color32>(0);
            float threshold=remnant ? 43 : 109;
            for(int i=0;i<coverage.Length;i++) coverage[i]=raw[i].r-threshold;
            for(int y=0;y<Size;y++)
            {
                int left=y*Size, right=left+Size-1;
                across[left]=coverage[left];
                across[right]=coverage[right];
                for(int i=left+1;i<right;i++)
                    across[i]=.25f*(coverage[i-1]+2*coverage[i]+coverage[i+1]);
            }
            for(int i=Size;i<coverage.Length-Size;i++)
                coverage[i]=.25f*(across[i-Size]+2*across[i]+across[i+Size]);

            // Sample crossings on both axes so near-horizontal and vertical
            // edges have equally dense seeds. Take the nearer contour.
            Transform(1,Size,true);
            Transform(Size,1,false);
            var pixels=map.GetPixelData<float>(0);
            for(int i=0;i<coverage.Length;i++)
                pixels[i]=Mathf.Sqrt(pixels[i])*(coverage[i]>=0 ? -Goop.Span/Size : Goop.Span/Size);
            map.Apply(false);
        }

        void Transform(int dx,int dy,bool first)
        {
            for(int y=0;y<Size;y++)
            {
                int count=0;
                float a=coverage[y*dy];
                for(int x=1;x<Size;x++)
                {
                    float b=coverage[y*dy+x*dx];
                    if((a>=0)!=(b>=0)) crossings[count++]=x-b/(b-a);
                    a=b;
                }
                int nearest=0;
                for(int x=0;x<Size;x++)
                {
                    while(nearest+1<count && crossings[nearest]+crossings[nearest+1]<2*x) nearest++;
                    float offset=x-crossings[nearest];
                    across[x*Size+y]=count>0 ? offset*offset : Far;
                }
            }

            // Each row contributes squared distance across + (y-row)^2.
            // Keep the lower envelope of those parabolas in linear time.
            var pixels=map.GetPixelData<float>(0);
            for(int x=0;x<Size;x++)
            {
                int top=-1;
                for(int y=0;y<Size;y++)
                {
                    float d=across[x*Size+y];
                    if(d==Far) continue;
                    float at=0;
                    while(top>=0)
                    {
                        int r=rows[top];
                        at=(d-cost[top]+y*y-r*r)/(2*(y-r));
                        if(at>start[top]) break;
                        top--;
                    }
                    rows[++top]=y;
                    start[top]=top==0 ? 0 : at;
                    cost[top]=d;
                }
                int k=0;
                for(int y=0;y<Size;y++)
                {
                    while(k<top && start[k+1]<y) k++;
                    int i=x*dx+y*dy;
                    float v=y-rows[k];
                    float d=top<0 ? Far : cost[k]+v*v;
                    if(first || d<pixels[i]) pixels[i]=d;
                }
            }
        }
    }
}
