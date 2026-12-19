using System.Collections.Generic;
using UnityEngine;

namespace Gellu
{
    // Round-ended strokes in a 10 x 14 design space. The same centrelines
    // generate both the suspended volumes and their smaller wet impressions.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    static class SplatAlphabet
    {
        public static readonly Vector4[] Strokes;
        static readonly Dictionary<char,Vector2Int> ranges=new Dictionary<char,Vector2Int>();
        public static Vector2Int Range(char letter) => ranges[letter];

        static SplatAlphabet()
        {
            var paths=new List<Vector4>();
            Vector2 pen=default;
            char current=' ';
            int start=0;
            void Finish()
            {
                if(paths.Count>start) ranges.Add(current,new Vector2Int(start,paths.Count));
                start=paths.Count;
            }
            void Begin(char c) { Finish(); current=c; }
            Vector2 Point(float x,float y) => new Vector2(x-5,y-7)*.1f;
            void Move(float x,float y) => pen=Point(x,y);
            void To(Vector2 p)
            {
                paths.Add(new Vector4(pen.x,pen.y,p.x,p.y));
                pen=p;
            }
            void Line(float x,float y) => To(Point(x,y));
            void Stroke(float x,float y,float u,float v) { Move(x,y); Line(u,v); }
            void Curve(float x,float y,float u,float v,int steps=5)
            {
                var a=pen;
                var b=Point(x,y);
                var c=Point(u,v);
                for(int i=1;i<=steps;i++)
                {
                    float t=(float)i/steps;
                    To((1-t)*(1-t)*a+2*t*(1-t)*b+t*t*c);
                }
            }
            void Oval(float y,float ry,float rx)
            {
                Move(5+rx,y);
                for(int i=1;i<=24;i++)
                {
                    float t=Mathf.PI*i/12;
                    Line(5+rx*Mathf.Cos(t),y+ry*Mathf.Sin(t));
                }
            }
            void OpenC()
            {
                Move(9.7f,12);
                Curve(8.2f,14,5,14); Curve(0,14,0,7,8);
                Curve(0,0,5,0,8); Curve(8.4f,0,10,2.4f);
            }
            void Bowl()
            {
                Stroke(0,0,0,14); Line(5.7f,14);
                Curve(10,14,10,10.4f); Curve(10,6.8f,5.7f,6.8f); Line(0,6.8f);
            }

            Begin('A'); Stroke(-.5f,0,5,14); Line(10.5f,0); Stroke(1.4f,4.4f,8.6f,4.4f);
            Begin('B'); Stroke(0,0,0,14); Line(5.6f,14); Curve(9.6f,14,9.6f,10.5f);
            Curve(9.6f,7.1f,5.6f,7.1f); Line(0,7.1f); Line(6,7.1f);
            Curve(10.3f,7.1f,10.3f,3.55f); Curve(10.3f,0,6,0); Line(0,0);
            Begin('C'); OpenC();
            Begin('D'); Stroke(0,0,0,14); Line(3.7f,14); Curve(10,14,10,7,8); Curve(10,0,3.7f,0,8); Line(0,0);
            Begin('E'); Stroke(9.5f,14,.5f,14); Line(.5f,0); Line(9.5f,0); Stroke(.5f,7.1f,8,7.1f);
            Begin('F'); Stroke(9.5f,14,.5f,14); Line(.5f,0); Stroke(.5f,7.1f,8,7.1f);
            Begin('G'); OpenC(); Line(10,6.6f); Line(5.9f,6.6f);
            Begin('H'); Stroke(0,0,0,14); Stroke(10,0,10,14); Stroke(0,7,10,7);
            Begin('I'); Stroke(1.5f,14,8.5f,14); Stroke(5,14,5,0); Stroke(1.5f,0,8.5f,0);
            Begin('J'); Stroke(3,14,10,14); Stroke(9,14,9,4.5f); Curve(9,0,4.7f,0); Curve(.6f,0,.6f,3.5f);
            Begin('K'); Stroke(0,0,0,14); Stroke(0,5.8f,9.7f,14); Stroke(3.9f,9.1f,10,0);
            Begin('L'); Stroke(.6f,14,.6f,0); Line(9.5f,0);
            Begin('M'); Stroke(-1.6f,0,-1.6f,14); Line(5,5); Line(11.6f,14); Line(11.6f,0);
            Begin('N'); Stroke(0,0,0,14); Line(10,0); Line(10,14);
            Begin('O'); Oval(7,7,5.7f);
            Begin('P'); Bowl();
            Begin('Q'); Oval(7,7,5.7f); Stroke(6.8f,4,11,-.6f);
            Begin('R'); Bowl(); Stroke(5.4f,6.8f,10.4f,0);
            Begin('S'); Move(9.3f,12.6f); Curve(7.8f,14,4.9f,14); Curve(.2f,14,.2f,10.5f);
            Curve(.2f,8,5,7); Curve(9.8f,6,9.8f,3.55f); Curve(9.8f,0,5,0); Curve(1.5f,0,0,1.8f);
            Begin('T'); Stroke(-.4f,14,10.4f,14); Stroke(5,14,5,0);
            Begin('U'); Stroke(0,14,0,5.5f); Curve(0,0,5,0); Curve(10,0,10,5.5f); Line(10,14);
            Begin('V'); Stroke(-.5f,14,5,0); Line(10.5f,14);
            Begin('W'); Stroke(-2.4f,14,1.2f,0); Line(5,8.4f); Line(8.8f,0); Line(12.4f,14);
            Begin('X'); Stroke(0,0,10,14); Stroke(0,14,10,0);
            Begin('Y'); Stroke(-.4f,14,5,7); Line(10.4f,14); Stroke(5,7,5,0);
            Begin('Z'); Stroke(0,14,10,14); Line(0,0); Line(10,0);

            Begin('0'); Oval(7,7,4.8f); Stroke(1,3,9,11);
            Begin('1'); Stroke(1.8f,10.7f,6,14); Line(6,0); Stroke(1.8f,0,9.5f,0);
            Begin('2'); Move(.3f,10.6f); Curve(1,14,5,14); Curve(9.7f,14,9.7f,10.5f);
            Curve(9.7f,8.3f,6.1f,5.3f); Line(0,0); Line(10,0);
            Begin('3'); Move(.6f,12.6f); Curve(2,14,5,14); Curve(9.5f,14,9.5f,10.6f);
            Curve(9.5f,7.1f,4.4f,7.1f); Curve(10,7.1f,10,3.65f); Curve(10,0,5,0); Curve(1.5f,0,0,2);
            Begin('4'); Stroke(8,0,8,14); Line(-.3f,4.4f); Line(10.5f,4.4f);
            Begin('5'); Stroke(9.3f,14,1.2f,14); Line(.7f,7.5f); Curve(10,10.3f,10,4.3f);
            Curve(10,0,5,0); Curve(1.7f,0,.4f,1.8f);
            Begin('6'); Oval(4,4,4.8f); Move(.2f,4); Curve(.2f,13,8.6f,14,8);
            Begin('7'); Stroke(0,14,10,14); Line(3,0);
            Begin('8'); Oval(10.55f,3.45f,4.2f); Oval(3.55f,3.55f,4.9f);
            Begin('9'); Oval(10,4,4.8f); Move(9.8f,10); Curve(9.8f,1,1.4f,0,8);
            Begin('.'); Stroke(5,7,5,7);
            Begin('-'); Stroke(1.3f,7,8.7f,7);
            Begin('!'); Stroke(5,14,5,5.4f); Stroke(5,0,5,0);
            Begin('?'); Move(.7f,11.2f); Curve(1.3f,14,5.2f,14); Curve(9.6f,14,9.6f,10.7f);
            Curve(9.6f,8.6f,7,7.4f); Curve(5,6.6f,5,5.2f); Stroke(5,0,5,0);
            Finish();
            if(paths.Count>512 || ranges.Count!=SplatInitials.Letters.Length)
                throw new System.InvalidOperationException("Splat alphabet does not match the shader or selector.");
            Strokes=paths.ToArray();
        }
    }
}
