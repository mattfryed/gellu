using UnityEngine;
using UnityEngine.InputSystem;

namespace Gellu
{
    [System.Serializable]
    public sealed class TiltInput
    {
        public bool swapButtons, reverseVertical, reverseHorizontal;
        [Range(0,300)] public float deadZone=65;
        [Range(.01f,.25f)] public float smoothing=.065f;
        [Range(.5f,2)] public float response=1.15f;
        [Range(1,18)] public float speed=8;
        [Range(60,720)] public float degreesPerSecond=320;
        [Range(300,3200)] public float maxRate=1600;
        [Range(0,.45f)] public float releaseDelay=.13f;
        public bool keyboardPreview=true;
        public Vector2 Neutral {get; private set;}
        public bool Saturated => Mathf.Max(Mathf.Abs(Neutral.x),Mathf.Abs(Neutral.y))>maxRate*.78f;
        public bool Turning {get; private set;}
        public bool Cycle {get; private set;}
        public bool Both {get; private set;}
        public bool AnyClick {get; private set;}
        public bool StartCourse {get; private set;}
        public bool ToggleCourse {get; private set;}
        public Vector2 Move {get; private set;}
        public float Spin {get; private set;}
        Vector2 filtered, sum;
        float duration, delay;
        bool sampling;

        public void Clear()
        {
            filtered=Move=sum=default;
            delay=Spin=duration=0;
            sampling=Turning=Cycle=Both=AnyClick=StartCourse=ToggleCourse=false;
        }

        public void Calibrate(Vector2 delta,float dt,bool start)
        {
            if(start) {sum=default; duration=0; sampling=true;}
            if(!sampling) return;
            sum+=delta;
            duration+=dt;
            if(duration<.65f) return;
            Neutral=sum/duration;
            filtered=default;
            sampling=false;
        }

        public void Sample(Vector2 delta,float dt,bool turn,bool poseDown,bool chord)
        {
            Move=default;
            Spin=0;
            Cycle=poseDown;
            Both=chord;
            if(dt<=0) return;
            if(turn!=Turning)
            {
                filtered=default;
                delay=turn ? 0 : releaseDelay;
            }
            Turning=turn;
            delay-=dt;
            if(delay>0) { filtered=default; return; }
            // Firmware already integrates rate to relative motion on the USB side.
            var rate=delta/dt-Neutral;
            filtered=Vector2.Lerp(filtered,rate,1-Mathf.Exp(-dt/smoothing));
            Vector2 v=new Vector2(reverseHorizontal?-filtered.x:filtered.x,
                                  reverseVertical?-filtered.y:filtered.y);
            if(turn) v.y=0;
            float strength=Mathf.Pow(Mathf.InverseLerp(deadZone,maxRate,v.magnitude),response);
            v=v.normalized*strength;
            if(turn) Spin=-v.x*degreesPerSecond*dt;
            else Move=v*(speed*dt);
        }

        public void Read(float dt,bool calibrating,bool startCalibration)
        {
            var m=Mouse.current;
            var k=keyboardPreview ? Keyboard.current : null;
            var delta=m==null ? Vector2.zero : m.delta.ReadValue();
            var turn=m==null ? null : swapButtons ? m.leftButton : m.rightButton;
            var pose=m==null ? null : swapButtons ? m.rightButton : m.leftButton;
            bool rotate=turn?.isPressed==true || k?.leftShiftKey.isPressed==true;
            bool down=pose?.wasPressedThisFrame==true || k?.spaceKey.wasPressedThisFrame==true;
            ToggleCourse=k?.enterKey.wasPressedThisFrame==true || k?.numpadEnterKey.wasPressedThisFrame==true;
            StartCourse=turn?.wasPressedThisFrame==true || ToggleCourse;
            AnyClick=down || StartCourse;
            bool chord=rotate && (pose?.isPressed==true || k?.spaceKey.isPressed==true);
            if(calibrating) Calibrate(delta,dt,startCalibration);
            if(k!=null)
            {
                int x=(k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0);
                int z=(k.upArrowKey.isPressed?1:0)-(k.downArrowKey.isPressed?1:0);
                if(x!=0 || z!=0) delta=(Neutral+new Vector2(x,z)*maxRate*.61f)*dt;
            }
            Sample(delta,dt,rotate,down,chord);
        }
    }
}
