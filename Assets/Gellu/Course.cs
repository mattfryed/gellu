using System.Collections.Generic;
using UnityEngine;

namespace Gellu
{
    public static class Course
    {
        // Relative to the camera, a bend eases out as the gate reaches the player.
        public static Vector2 Projection(Vector2 bend,float progress)
        {
            float depth=1-Mathf.Clamp01(progress);
            return bend*(depth*depth);
        }

        // Keep the intro predictable, then deal six distinct paths without replacement.
        public static Target[] Create(int seed)
        {
            var random=new System.Random(seed);
            var run=new List<Target>();
            var bends=new[]{new Vector2(2,.4f),new Vector2(-2,-.4f),
                new Vector2(0,1.3f),new Vector2(0,-1.3f),new Vector2(1.5f,-1),new Vector2(-1.5f,1)};
            var bend=Vector2.zero;
            int next=0;
            void Add(Gate kind,Pose pose,float x,float z,float angle,float gap,float time)
                =>run.Add(new Target(kind,pose,x,z,angle,gap,time){bend=bend});
            void Food(float x,float z) => Add(Gate.Pickup,Pose.Spread,x,z,0,0,1.65f);
            Add(Gate.Outline,Pose.Spread,0,0,0,.32f,4);
            Add(Gate.Outline,Pose.Spread,1.8f,.6f,0,.29f,3);
            Add(Gate.Solid,Pose.Straight,1.8f,.6f,0,.34f,4);
            Add(Gate.Outline,Pose.Squat,0,0,0,.28f,3);
            Food(-1,0);
            Food(-2,.6f);
            Add(Gate.Outline,Pose.Squat,-2,.6f,30,.27f,4);
            Add(Gate.Solid,Pose.Spread,0,0,0,.32f,4);
            for(int round=0;round<3;round++)
            {
                int start=random.Next(3);
                int side=random.Next(2)==0 ? -1 : 1;
                for(int j=0;j<2;j++)
                {
                    int pick=random.Next(next,bends.Length);
                    bend=bends[pick];
                    bends[pick]=bends[next++];
                    var pose=(Pose)((start+j)%3);
                    float x=side*(1.5f+.5f*random.Next(4));
                    float z=(random.Next(5)-2)*.48f;
                    float a=side*(15+round*30)*random.Next(2);
                    float gap=.26f-round*.045f;
                    Add(Gate.Echo,pose,x,z,a,gap,4-.3f*round);
                    Add(Gate.Echo,pose,x*.75f,z*.8f,a,gap,1.25f);
                    if(round>0) Add(Gate.Echo,pose,x*.5f,z*.6f,a,gap,1);
                    Add(Gate.Solid,pose,x*.35f,0,a,gap,2);
                    side=-side;
                }
                bend=Vector2.zero;
                Food(0,0);
                Food(side*1.7f,.75f);
                Food(side*2.8f,-.55f);
            }
            Add(Gate.Finish,Pose.Spread,0,0,0,0,2.8f);
            return run.ToArray();
        }
    }
}
