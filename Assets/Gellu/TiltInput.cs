using UnityEngine;
using UnityEngine.InputSystem;

namespace Gellu
{
    [System.Serializable]
    public sealed class TiltInput
    {
        [Tooltip("Swap which button starts Fit Test or Course on the title screen. Both buttons still work the same during play.")]
        public bool swapButtons;
        [Tooltip("Flip up and down if tipping the box forward moves Gellu the wrong way.")]
        public bool reverseVertical;
        [Tooltip("Flip left and right for both travel and turning.")]
        public bool reverseHorizontal;
        [Tooltip("How far you can tilt around neutral before Gellu moves, in mouse counts per second.\nRaise it to stop drift. Lower it to pick up smaller nudges.")]
        [Range(0,300)] public float deadZone=65;
        [Tooltip("How much to smooth tilt changes, in seconds. Higher values steady shaky hands but slow starts and stops.\nLower values feel quicker. Turning applies this filter twice.")]
        [Range(.01f,.25f)] public float smoothing=.065f;
        [Tooltip("How quickly travel speed builds as you tilt. At 1, half the usable input gives half speed.\nRaise it for finer small moves. Lower it for more speed from a shallow tilt.")]
        [Range(.5f,2)] public float response=1.15f;
        [Tooltip("Top travel speed in game units per second. Raise it to cross the screen faster at the same tilt.\nThe playable width is about 10.7 units.")]
        [Range(1,18)] public float speed=8;
        [Tooltip("Tilt signal needed for full travel speed, in mouse counts per second.\nLower it to reach top speed with less tilt. The stock controller tops out at 1600 per axis.")]
        [Range(300,3200)] public float maxRate=1600;
        [Tooltip("Seconds before a press becomes a turn. Release sooner to change pose.\nRaise it if taps turn by accident. Lower it to start turning sooner.")]
        [Range(.08f,.4f)] public float holdSeconds=.18f;
        [Tooltip("How far Gellu turns for each degree of sideways tilt. At 2, a 15° tilt aims for 30°.\nRaise it for less wrist movement. Lower it for finer aim.")]
        [Range(.5f,4)] public float rotationGain=2;
        [Tooltip("How close Gellu's target angle must be to snap to a 15° step. At 3°, aiming from 42° to 48° selects 45°.\nRaise it for easier alignment. Set it to 0 for free rotation.")]
        [Range(0,6)] public float snapDegrees=3;
        [Tooltip("Fastest Gellu can turn toward the angle you set. Raise it to catch up faster after a sudden tilt.\nLower it for a slower turn. The target angle stays the same.")]
        [Range(60,720)] public float degreesPerSecond=320;
        [Tooltip("Seconds to level the box after releasing a turn, before travel resumes. Raise it if Gellu slides on release.\nA sideways lean can add up to 0.25 s. Set to 0 to skip the pause.")]
        [Range(0,.45f)] public float releaseDelay=.13f;
        [Tooltip("Enable keyboard controls. Arrows move, Space changes pose, Left Shift + arrows turn, Enter switches modes and P switches cameras.")]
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
        float duration, delay, heldTime, rollRate, snappedAngle;
        bool sampling, pressing, chordConsumed, snapped, recentering;

        public void Clear()
        {
            filtered=Move=sum=default;
            delay=Spin=duration=heldTime=rollRate=0;
            pressing=chordConsumed=snapped=recentering=false;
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

        // Invert GetTilter's X acceleration -> relative mouse speed curve.
        // The firmware range is fixed, independent of the travel sensitivity.
        static float Roll(float rate)
        {
            if(Mathf.Abs(rate)<1) return 0;
            float acceleration=Mathf.Lerp(.1f,9f,Mathf.Abs(rate)/1600f);
            return Mathf.Sign(rate)*Mathf.Asin(acceleration/9.81f)*Mathf.Rad2Deg;
        }

        float TargetAngle()
        {
            float roll=Roll(Neutral.x+rollRate)-Roll(Neutral.x);
            float angle=roll*(reverseHorizontal ? rotationGain : -rotationGain);
            if(snapDegrees<=0) { snapped=false; return angle; }
            // The slightly wider exit keeps USB report jitter from toggling the snap.
            if(snapped && Mathf.Abs(angle-snappedAngle)<=Mathf.Min(7.5f,snapDegrees+2.5f)) return snappedAngle;
            snappedAngle=15*Mathf.Round(angle/15);
            snapped=Mathf.Abs(angle-snappedAngle)<=snapDegrees;
            return snapped ? snappedAngle : angle;
        }

        void Gesture(float dt,bool held,bool pressed,bool chord,bool keyboardTurn,bool keyboardPose)
        {
            // A two-button command consumes both releases, even if one comes early.
            Both=chord;
            if(chord || chordConsumed)
            {
                chordConsumed=chord || held || keyboardTurn;
                pressing=Turning=false;
                return;
            }

            // Require a fresh down edge after calibration or focus recovery.
            if(pressing) heldTime+=dt;
            else if(pressed) { pressing=true; heldTime=0; }
            bool longPress=pressing && heldTime+1e-6f>=holdSeconds;
            Cycle=keyboardPose || (pressing && !held && !longPress);
            Turning=keyboardTurn || (held && longPress);
            if(!held) pressing=false;
        }

        public void Sample(Vector2 delta,float dt,float rotation,bool held,bool pressed,bool chord,
                           bool keyboardTurn=false,bool keyboardPose=false)
        {
            Move=default;
            Spin=0;
            Cycle=false;
            if(dt<=0) return;
            bool wasTurning=Turning;
            Gesture(dt,held,pressed,chord,keyboardTurn,keyboardPose);
            if(wasTurning && !Turning)
            {
                snapped=false;
                recentering=releaseDelay>0;
                delay=releaseDelay;
            }

            // The first filter handles travel. A second pass over horizontal
            // speed averages uneven batches of USB reports while aiming.
            var rate=delta/dt-Neutral;
            float blend=1-Mathf.Exp(-dt/smoothing);
            filtered=Vector2.Lerp(filtered,rate,blend);
            rollRate=Mathf.Lerp(rollRate,filtered.x,blend);

            if(chordConsumed) return;
            if(Turning)
            {
                recentering=false;
                if(keyboardTurn)
                {
                    float x=reverseHorizontal ? -filtered.x : filtered.x;
                    Spin=-Mathf.Sign(x)*Strength(Mathf.Abs(x))*degreesPerSecond*dt;
                }
                else
                {
                    float step=degreesPerSecond*dt;
                    Spin=Mathf.Clamp(Mathf.DeltaAngle(rotation,TargetAngle()),-step,step);
                }
                return;
            }
            // Steady position from button down so the first tilt cannot move
            // Gellu sideways while the tap/hold decision is still pending.
            if(pressing) return;
            if(recentering)
            {
                delay-=dt;
                // Allow a little extra time to level a deep lean, but never
                // wait indefinitely if the player wants to keep moving.
                if(delay>0 || (delay>-.25f && Mathf.Abs(filtered.x)>Mathf.Max(deadZone,120))) return;
                recentering=false;
                filtered=default;
                return;
            }
            Vector2 v=new Vector2(reverseHorizontal?-filtered.x:filtered.x,
                                  reverseVertical?-filtered.y:filtered.y);
            Move=v.normalized*(Strength(v.magnitude)*speed*dt);
        }

        float Strength(float rate) => Mathf.Pow(Mathf.InverseLerp(deadZone,maxRate,rate),response);

        public void Read(float dt,bool calibrating,bool startCalibration,float rotation=0)
        {
            var m=Mouse.current;
            var k=keyboardPreview ? Keyboard.current : null;
            var delta=m==null ? Vector2.zero : m.delta.ReadValue();
            if(calibrating) { Calibrate(delta,dt,startCalibration); return; }

            bool left=m?.leftButton.isPressed==true, right=m?.rightButton.isPressed==true;
            bool leftDown=m?.leftButton.wasPressedThisFrame==true, rightDown=m?.rightButton.wasPressedThisFrame==true;
            bool shift=k?.leftShiftKey.isPressed==true;
            bool space=k?.spaceKey.wasPressedThisFrame==true;
            ToggleCourse=k?.enterKey.wasPressedThisFrame==true || k?.numpadEnterKey.wasPressedThisFrame==true;
            StartCourse=(swapButtons ? leftDown : rightDown) || ToggleCourse;
            AnyClick=leftDown || rightDown || space || ToggleCourse;
            bool chord=(left && right) || (shift && k.spaceKey.isPressed);
            if(k!=null)
            {
                int x=(k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0);
                int z=(k.upArrowKey.isPressed?1:0)-(k.downArrowKey.isPressed?1:0);
                if(x!=0 || z!=0) delta=(Neutral+new Vector2(x,z)*maxRate*.61f)*dt;
            }
            Sample(delta,dt,rotation,left || right,leftDown || rightDown,chord,shift,space);
        }
    }
}
