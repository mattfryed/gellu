using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Gellu
{
    // Both the cabinet and the Inspector use the same 1280 x 720 layout.
    // Only the photographs and the ceramic backing persist between repaints.
    public sealed class SplatGallery : IDisposable
    {
        readonly SplatScores scores;
        readonly Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>();
        readonly GUIContent content=new GUIContent();
        GUIStyle label;
        Texture2D ceramic,halo;
        float scale;
        Vector2 origin;
        static readonly Color Night=new Color32(15,19,35,255), Ink=new Color32(26,34,54,255),
            Soft=new Color32(83,99,122,255), Mint=new Color32(95,255,208,255), White=Color.white,
            Aqua=new Color32(0,103,112,255), Rule=new Color32(56,83,113,48);
        static readonly Color[] Palette={new Color32(255,102,42,255),new Color32(255,210,26,255),
            new Color32(14,212,186,255),new Color32(74,128,255,255),new Color32(245,58,157,255)};

        public SplatGallery(SplatScores scores) => this.scores=scores;

        static void Free(Texture2D t)
        {
            if(!t) return;
            if(Application.isPlaying) UnityEngine.Object.Destroy(t);
            else UnityEngine.Object.DestroyImmediate(t);
        }

        public void Clear()
        {
            foreach(var texture in images.Values) Free(texture);
            images.Clear();
        }

        public void Dispose() { Clear(); Free(ceramic); Free(halo); }

        public void SetPreview(string id,Texture2D image)
        {
            if(images.TryGetValue(id,out var old) && image!=old) Free(old);
            images[id]=image;
        }

        Texture2D Photo(SplatEntry entry,bool replay=false)
        {
            string key=entry.id+(replay ? "-replay" : "");
            if(images.TryGetValue(key,out var cached)) return cached;
            var png=scores.ReadImage(entry.id,replay);
            Texture2D t=null;
            if(png!=null && png.Length>8 && png[0]==137 && png[1]==80 && png[2]==78 && png[3]==71)
            {
                t=new Texture2D(2,2,TextureFormat.RGBA32,!replay){hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
                if(!t.LoadImage(png,true)) { Free(t); t=null; }
            }
            return images[key]=t;
        }

        static Texture2D Surface(bool glow)
        {
            int w=glow ? 96 : 384, h=glow ? 96 : 216;
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false)
                {hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%w+.5f)/w,y=(i/w+.5f)/h;
                if(glow)
                {
                    float a=Mathf.Clamp01(1-4*((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)));
                    pixels[i]=new Color(1,1,1,a*a*a);
                    continue;
                }
                float light=.32f+.48f*y+.17f*Mathf.Cos(3.3f*x-1.3f)+.024f*((i*7919)%139)/139;
                var c=Color.Lerp(new Color32(192,207,224,255),new Color32(255,250,242,255),light);
                c+=new Color(.045f,-.018f,.045f)*Mathf.Pow(1-y,3)*x;
                c+=new Color(-.07f,.04f,.08f)*Mathf.Pow(x,4)*y;
                c.a=1;
                pixels[i]=c;
            }
            t.SetPixels32(pixels);
            t.Apply(false,true);
            return t;
        }

        static Color Fade(Color c,float a) { c.a*=Mathf.Clamp01(a); return c; }
        static string Name(string key) => key=="" ? "ALL TIME" : key.ToUpperInvariant();
        static string Value(float n) => n<.05f ? "< 0.1" : n.ToString("000.0",CultureInfo.InvariantCulture);
        static string Date(string text) => DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var date) ? date.ToString("MMM dd",CultureInfo.InvariantCulture).ToUpperInvariant() : "";
        static float Ease(float t) => Mathf.SmoothStep(0,1,t);

        void Begin(Rect area,bool fill=false)
        {
            scale=Mathf.Min(area.width/1280,area.height/720);
            origin=area.center-new Vector2(640,360)*scale;
            label??=new GUIStyle {alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip,richText=false};
            if(!halo) halo=Surface(true);
            if(fill)
            {
                if(!ceramic) ceramic=Surface(false);
                GUI.DrawTexture(area,ceramic);
            }
        }

        Rect Box(float x,float y,float w,float h) => new Rect(origin.x+scale*x,origin.y+scale*y,scale*w,scale*h);

        void Line(float x,float y,float w,float h,Color color,float radius=0)
        {
            GUI.DrawTexture(Box(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius*scale);
        }

        void Glow(float x,float y,float w,float h,Color color) =>
            GUI.DrawTexture(Box(x-w*.5f,y-h*.5f,w,h),halo,ScaleMode.StretchToFill,true,0,color,0,0);

        // Align -1 / 0 / 1 for left, center and right. Cap long event names
        // at the width of their column, including user-supplied names.
        void Text(float x,float y,float width,string str,int size,Color color,int align=0,bool bold=true)
        {
            if(string.IsNullOrEmpty(str)) return;
            content.text=str;
            label.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            label.fontSize=Mathf.Max(5,Mathf.RoundToInt(size*scale));
            label.alignment=align==0 ? TextAnchor.MiddleCenter : align<0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            label.normal.textColor=color;
            var area=Box(x,y-size*.85f,width,size*1.7f);
            float need=label.CalcSize(content).x;
            if(need>area.width) label.fontSize=Mathf.Max(5,Mathf.FloorToInt(label.fontSize*area.width/need));
            label.Draw(area,content,false,false,false,false);
        }

        void Relief(float x,float y,float width,string str,int size,int align=0)
        {
            Text(x,y+1.5f,width,str,size,White,align);
            Text(x,y-.75f,width,str,size,Fade(Night,.18f),align);
            Text(x,y,width,str,size,Ink,align);
        }

        void Footer(string prompt)
        {
            Line(0,664,1280,56,Night);
            Line(0,664,1280,1,Fade(White,.36f));
            Text(30,692,1220,prompt,18,Mint);
        }

        // The card is the entire 16:9 finish. Keep its proportions even as it
        // flies into a smaller slot, and keep all labels outside the artwork.
        const float RowX=610, RowWidth=620;
        static float Band(int i) => i==0 ? 46 : 36;

        static Rect Card(int i,float x,float center,float width)
        {
            float h=4+(width-4)*9/16+Band(i);
            return new Rect(x,center-h*.5f,width,h);
        }

        static Rect Slot(int i,int capacity)
        {
            if(capacity==1) return Card(i,218,374,844);
            if(capacity==2) return i==0 ? Card(i,50,374,634) : Card(i,712,374,518);
            if(capacity==3) return i==0 ? Card(i,50,374,757) : Card(i,842,238+(i-1)*272,388);
            if(capacity<=5)
            {
                if(i==0) return Card(i,50,374,610);
                float x=capacity==4 && i==3 ? 830 : 690+((i-1)%2)*280;
                return Card(i,x,i<3 ? 272 : 476,260);
            }
            if(i==0) return Card(i,50,278,512);
            if(i<3) return Card(i,50+(i-1)*264,550,248);
            return new Rect(RowX,106+(i-3)*76,RowWidth,76);
        }

        static Rect Artwork(Rect r,int i,bool plaque) => plaque ?
            new Rect(r.x+2,r.y+4,r.width-4,r.height-4-Band(i)) :
            new Rect(r.x+60,r.center.y-27,96,54);

        void Picture(Rect r,SplatEntry entry)
        {
            var area=Box(r.x,r.y,r.width,r.height);
            var texture=Photo(entry);
            if(texture)
            {
                GUI.DrawTexture(area,texture,ScaleMode.ScaleToFit);
                return;
            }
            GUI.DrawTexture(area,ceramic);
            Relief(r.x,r.center.y,r.width,"GELLU",Mathf.RoundToInt(.14f*r.width));
        }

        void Plaque(Rect r,int i,SplatEntry e,bool selected,float time)
        {
            float x=r.x,y=r.y,w=r.width,h=r.height;
            bool large=i==0;
            float band=Band(i);
            float margin=large ? 16 : 9;
            float center=y+h-band*.5f;
            Color stripe=selected ? Mint : Palette[i];
            Line(x-2,y-2,w+4,h+6,Fade(White,.86f),7);
            Line(x-2,y-3,w+4,h+5,Fade(Night,.23f),7);
            Line(x,y,w,h,Night,5);
            var image=Artwork(r,i,true);
            if(e!=null) Picture(image,e);
            else Line(image.x,image.y,image.width,image.height,new Color(.85f,.88f,.9f));
            Line(x,y,w,4,stripe);
            float rankWidth=large ? 32 : 22;
            Text(x+margin,center,rankWidth,(i+1).ToString("00"),large ? 24 : 17,stripe,-1);
            float divider=x+2*margin+rankWidth;
            Line(divider,center-band*.22f,1,band*.44f,Fade(White,.32f));
            if(e==null)
            {
                Text(x,center,w,"OPEN",16,Fade(White,.7f));
                return;
            }
            if(selected)
            {
                Line(x,y+h-4,w,4,Mint);
                Glow(x+w*.78f,center,w*.42f,band*1.5f,Fade(Mint,.15f+.08f*Mathf.Sin(time*4)));
            }
            float name=divider+margin;
            Text(name,center,x+w*.51f-name,e.initials,large ? 25 : 18,White,-1);
            Text(x+w*.52f,center,w*.20f,Date(e.date),large ? 17 : 12,new Color(.72f,.78f,.88f));
            Text(x+w*.73f,center,w*.27f-margin,Value(e.score),large ? 30 : 21,Mint,1);
        }

        void Row(Rect r,int i,SplatEntry entry,bool selected)
        {
            float x=r.x,y=r.center.y;
            if(selected) Line(x-5,y-32,r.width+10,64,Night,5);
            Color color=selected ? White : Ink;
            Text(x+6,y,40,(i+1).ToString("00"),22,selected ? Mint : Soft,-1);
            if(entry==null)
            {
                Text(x+58,y,236,"OPEN",16,Soft,-1);
                return;
            }
            var image=Artwork(r,i,false);
            Line(image.x-1,image.y-1,image.width+2,image.height+4,Fade(White,.8f),3);
            Line(image.x-1,image.y-2,image.width+2,image.height+3,Fade(Night,.32f),3);
            Picture(image,entry);
            Text(x+192,y,133,entry.initials,24,color,-1);
            Text(x+338,y,110,Date(entry.date),16,selected ? White : Soft);
            Text(x+467,y,142,Value(entry.score),29,selected ? Mint : Aqua,1);
        }

        public void Draw(Rect area,IReadOnlyList<SplatEntry> board,string key,int capacity,float time,string prompt,string highlightId=null)
        {
            Begin(area,true);
            for(int i=0;i<5;i++)
            {
                float height=28+12*Mathf.Sin(.9f*i+.7f);
                Line(50+i*11,57-height*.5f,8,height,Palette[i],4);
            }
            Relief(121,55,550,"BEST SPLATS",46,-1);
            Text(702,35,524,"GELLU    /    SPLAT GALLERY",15,Soft,1);
            Text(702,66,524,Name(key),27,Ink,1);
            int count=Mathf.Min(board.Count,capacity);
            if(count==0)
            {
                Relief(40,330,1200,"NO SPLATS YET",52);
                Text(50,392,1180,"FINISH THE COURSE TO TAKE FIRST PLACE",20,Aqua);
                Footer(prompt);
                return;
            }
            int winner=-1;
            for(int i=0;i<count;i++) if(board[i].id==highlightId) winner=i;
            int plaques=capacity<=5 ? capacity : 3;
            for(int i=3;capacity>5 && i<=capacity;i++)
            {
                float y=Slot(i,capacity).y;
                Line(RowX,y,RowWidth,1.5f,Rule);
                Line(RowX,y+1.5f,RowWidth,1,Fade(White,.65f));
            }
            // Move the previous occupants down one slot before the newly
            // signed splat settles into the opening.
            for(int i=capacity-1;i>=0;i--)
            {
                if(i==winner) continue;
                var target=Slot(i,capacity);
                if(winner>=0 && i>winner && i<count && time<.54f)
                {
                    float t=Ease((time-.018f*(i-winner))/.34f);
                    var start=Slot(i-1,capacity);
                    target.position=Vector2.Lerp(start.position,target.position,t);
                }
                var e=i<count ? board[i] : null;
                if(i<plaques) Plaque(target,i,e,false,time);
                else Row(target,i,e,false);
            }
            Footer(prompt);
            if(winner>=0)
            {
                var r=Slot(winner,capacity);
                float u=Ease((time-.1f)/.58f);
                if(u<1)
                {
                    var destination=Artwork(r,winner,winner<plaques);
                    // Start on the same full frame the player just signed.
                    var start=new Rect(0,0,1280,720);
                    var photo=new Rect(Vector2.Lerp(start.position,destination.position,u),Vector2.Lerp(start.size,destination.size,u));
                    Line(0,0,1280,720,Fade(Night,.55f*(1-u)));
                    Line(photo.x-4,photo.y-4,photo.width+8,photo.height+8,Mint,5);
                    Picture(photo,board[winner]);
                }
                else if(winner<plaques) Plaque(r,winner,board[winner],true,time);
                else Row(r,winner,board[winner],true);
            }
        }

        public void Champion(Rect area,SplatEntry winner,string key,float time,string prompt)
        {
            Begin(area,true);
            var replay=Photo(winner,true);
            bool hasSignature=false;
            if(replay && time<1.5f)
            {
                const int count=SplatCapture.Columns;
                const float step=1f/count;
                int i=Mathf.Clamp(Mathf.FloorToInt(time*SplatCapture.Frames/1.5f),0,SplatCapture.Frames-1);
                const float inset=.001f;
                GUI.DrawTextureWithTexCoords(Box(0,0,1280,720),replay,
                    new Rect(i%count*step+inset,(count-1-i/count)*step+inset,step-2*inset,step-2*inset));
            }
            else
            {
                var still=Photo(winner);
                hasSignature=still && winner.signedCard;
                if(still) GUI.DrawTexture(Box(0,0,1280,720),still);
                else Relief(80,330,1120,winner.initials,110);
            }
            Line(0,0,1280,56,Night);
            Text(44,28,360,"BEST SPLATS    /    01",24,Mint,-1);
            Text(410,28,458,Name(key),21,White);
            Text(884,28,346,Date(winner.date),20,White,1);
            if(!hasSignature)
            {
                Line(340,560,600,77,Night,8);
                Text(369,598,243,winner.initials,40,White,-1);
                Text(616,598,292,Value(winner.score)+"   GOOP",34,Mint,1);
            }
            Footer(prompt);
        }

        public void Standings(Rect area,IReadOnlyList<SplatEntry> board,string key,int capacity,float points)
        {
            Begin(area);
            int n=Mathf.Min(board.Count,capacity);
            const int x=999;
            Line(x,151,254,123+n*33,Fade(Night,.94f),8);
            Text(x+15,177,224,"BEST SPLATS",21,Mint);
            Text(x+15,203,224,Name(key),15,White);
            for(int i=0;i<n;i++)
            {
                float y=233+i*33;
                Text(x+14,y,35,(i+1).ToString("00"),16,Mint,-1);
                Text(x+53,y,95,board[i].initials,17,White,-1);
                Text(x+148,y,91,Value(board[i].score),19,White,1);
            }
            float end=222+n*33;
            Line(x+12,end,230,1,Fade(White,.32f));
            Text(x+15,end+23,118,"YOUR SPLAT",16,Mint,-1);
            Text(x+134,end+23,105,Value(points),20,Mint,1);
        }

        public void Announce(Rect area,int rank,string key,float time,GelluGame game,float coats)
        {
            Begin(area);
            float flash=1-Ease(time/.74f);
            if(flash>0)
            {
                int outer=Mathf.CeilToInt(coats);
                for(int i=0;i<=outer;i++)
                {
                    var layers=game.goopLayers;
                    Color dye=i==0 ? game.baseInk : i==1 ? layers.firstInk : i==2 ? layers.secondInk :
                              i==3 ? layers.thirdInk : layers.fourthInk;
                    float mid=1280f*(i+.5f)/(outer+1);
                    Glow(mid,360,3300f/(outer+1)+760,1500,Fade(dye,flash*(rank==1 ? .66f : .34f)));
                }
                if(rank==1) Line(0,0,1280,720,Fade(White,.55f*(1-Ease(time/.26f))));
            }
            float rise=Ease(time/.32f);
            Line(0,0,1280,66,Night);
            Text(35,33,418,"FINAL SPLAT",23,White,-1);
            Text(446,33,388,"NEW HIGH SCORE",26,Mint);
            Text(865,33,378,Name(key),21,White,1);
            float y=66+rise*38;
            Line(522,y-28,236,56,Night,28);
            Glow(640,y,248,82,Fade(Mint,.19f));
            Text(538,y,204,"RANK   "+rank.ToString("00"),30,Mint);
        }
    }
}
