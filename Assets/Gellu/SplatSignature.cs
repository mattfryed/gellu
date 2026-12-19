using UnityEngine;

namespace Gellu
{
    // All poses are in finish-wall coordinates. Six stamps can be in flight
    // together. Four more volumes cover the sliding three-letter selector.
    public sealed class SplatSignature
    {
        public const float Flight=.40f, LandingDuration=Flight+.66f;
        const float Hero=1.75f;
        const int Jets=6;
        readonly Vector4[] frames=new Vector4[10], glyphs=new Vector4[10], spray=new Vector4[6*Jets];
        readonly char[] imprints=new char[6];
        static readonly int State=Shader.PropertyToID("_Signing"), Frames=Shader.PropertyToID("_SignFrames"),
            Glyphs=Shader.PropertyToID("_SignGlyphs"), Strokes=Shader.PropertyToID("_SignStrokes"),
            Spray=Shader.PropertyToID("_SignSpray"), Digits=Shader.PropertyToID("_SplatDigits");
        Material target;
        float lastScore=-1;
        int count;
        bool newSpray;

        public static Vector4 ScoreDigits(float score)
        {
            if(score<.05f) return new Vector4(-1,-1,0,1);
            int n=Mathf.RoundToInt(SplatScores.Points(score)*10);
            return new Vector4(n/1000,n/100%10,n/10%10,n%10);
        }

        void Add(char letter,int slot,Vector2 pos,float scale,float angle,float impact)
        {
            var range=SplatAlphabet.Range(letter);
            frames[count]=new Vector4(pos.x,pos.y,scale,angle);
            // Key the swirl to the character and its place in the name so
            // the pattern stays attached through a scroll, throw and landing.
            float phase=Mathf.Repeat(letter*.618034f+slot*.37f,1);
            glyphs[count++]=new Vector4(range.x,range.y,phase,impact);
        }

        // Launch from the outermost point in each direction. Spray never
        // originates in a counter (the empty middle of a B, O, etc.).
        void Rim(char letter,int slot)
        {
            if(imprints[slot]==letter) return;
            imprints[slot]=letter;
            newSpray=true;
            var range=SplatAlphabet.Range(letter);
            for(int i=0;i<Jets;i++)
            {
                float a=i*(2*Mathf.PI/Jets)+slot*.42f+.22f+.17f*Mathf.Sin(i*37+letter);
                var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                Vector2 rim=default;
                float best=float.NegativeInfinity;
                void TryPoint(Vector2 p)
                {
                    float d=Vector2.Dot(p,dir);
                    if(d>best) { best=d; rim=p; }
                }
                for(int k=range.x;k<range.y;k++)
                {
                    var s=SplatAlphabet.Strokes[k];
                    TryPoint(new Vector2(s.x,s.y));
                    TryPoint(new Vector2(s.z,s.w));
                }
                spray[slot*Jets+i]=new Vector4(rim.x,rim.y,dir.x,dir.y);
            }
        }

        static float Ease(float t) => Mathf.SmoothStep(0,1,t);

        void Throw(SplatInitials entry,int slot,float bounce)
        {
            float age=entry.FlightAge(slot), contact=age-Flight;
            float t=Mathf.Clamp01(age/Flight);
            float spacing=Mathf.Min(1.49f,6.36f/entry.Text.Length);
            var wall=new Vector2(-5.83f+spacing*slot,2.74f);
            char letter=entry.Text[slot];
            // Reserve a little room for spray between two broad capitals.
            float radius=spacing*(letter=='W' || letter=='M' ? .397f : .466f);
            // Perspective along a ballistic arc. Rotation settles on contact.
            float u=t*Hero/Mathf.Lerp(radius,Hero,t);
            float arc=4*t*(1-t);
            var pos=wall*u+Vector2.up*(arc*.58f);
            float scale=Mathf.Lerp(Hero,radius,u);
            float angle=arc*(.125f+.06f*slot);
            if(contact>=0)
            {
                float pulse=Mathf.Sin(32*contact)*Mathf.Exp(-contact*9);
                scale*=1+.075f*Ease(contact/.13f)+.17f*bounce*pulse;
            }
            Rim(letter,slot);
            Add(letter,slot,pos,scale,angle,contact);
        }

        void Choose(SplatInitials entry,float bounce)
        {
            // Incoming and outgoing neighbors trade depth as the wheel moves.
            float scroll=Mathf.Sign(entry.Scroll)*Ease(Mathf.Abs(entry.Scroll));
            float fresh=Mathf.Min(entry.Age,entry.SinceConfirm-.08f);
            float show=Ease(fresh/.22f);
            float recoil=fresh>0 ? .13f*bounce*Mathf.Sin(21*fresh)*Mathf.Exp(-fresh*6) : 0;
            for(int i=-2;i<=2;i++)
            {
                float x=i+scroll;
                if(Mathf.Abs(x)>=1.98f) continue;
                float near=1-Ease(Mathf.Abs(x));
                float reveal=1-Ease(Mathf.Abs(x)-1);
                float scale=Mathf.Lerp(.78f,Hero,near)*(show+recoil)*reveal;
                if(scale<.045f) continue;
                float y=.045f*Mathf.Sin(entry.Age*2.7f+i)-.10f*(1-near);
                Add(entry.Choice(i),entry.Index,new Vector2(3.75f*x,y),scale,
                    -.095f*x+.021f*Mathf.Sin(entry.Age*1.8f+i),-2-(1-near));
            }
        }

        public void Bind(Material field,SplatInitials entry,float score,GelluGame game)
        {
            if(entry==null)
            {
                field.SetVector(State,Vector4.zero);
                return;
            }
            if(target!=field)
            {
                target=field;
                field.SetVectorArray(Strokes,SplatAlphabet.Strokes);
                lastScore=-1;
                newSpray=true;
            }
            if(score!=lastScore)
            {
                field.SetVector(Digits,ScoreDigits(score));
                lastScore=score;
            }
            count=0;
            for(int i=0;i<entry.Index;i++) Throw(entry,i,game.bounce);
            if(!entry.Complete) Choose(entry,game.bounce);
            if(newSpray)
            {
                field.SetVectorArray(Spray,spray);
                newSpray=false;
            }
            field.SetVectorArray(Frames,frames);
            field.SetVectorArray(Glyphs,glyphs);
            field.SetVector(State,new Vector4(entry.Age,0,0,count));
        }
    }
}
