using UnityEngine;
using UnityEngine.InputSystem;

namespace Gellu
{
    // Name entry shares the run's neutral position but owns its gestures.
    // Releasing a turn after impact must never sign a score.
    public sealed class SplatInitials
    {
        internal const string Letters="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-!?";
        const float Hold=.55f, Start=.12f, Stop=.055f;
        readonly int count;
        readonly float timeout;
        string confirmed="";
        float buttonTime=-1, repeat, rate;
        int cursor, direction;
        bool centered, waitForRelease, sampled;
        readonly float[] launched;
        float scroll;

        public int Index => confirmed.Length;
        public bool Complete => Index==count;
        internal float Age { get; private set; }
        internal float Scroll => scroll;
        internal float FlightAge(int index) => Age-launched[index];
        internal char Choice(int offset) => Letters[Wrap(offset)];
        public char Previous => Choice(-1);
        public char Next => Choice(1);
        public string Text { get; private set; }
        public string Result => confirmed.PadRight(count,'-');
        public float Remaining { get; private set; }
        public float SinceConfirm { get; private set; }=1;

        public SplatInitials(int count,float timeout)
        {
            this.count=Mathf.Clamp(count,1,6);
            launched=new float[this.count];
            this.timeout=Remaining=Mathf.Max(.1f,timeout);
            Refresh();
        }

        // Gallery previews have no live selector or throw in progress.
        public static SplatInitials Settled(string text)
        {
            if(string.IsNullOrEmpty(text) || text.Length>6)
                throw new System.ArgumentException("Expected one to six initials.",nameof(text));
            return new SplatInitials(text.Length,1) {
                confirmed=text, Text=text, Age=SplatSignature.LandingDuration
            };
        }

        // Timeout leaves the confirmed letters and their ink phases intact.
        // Stamp the missing positions directly onto the wall as dashes.
        internal void StampBlanks()
        {
            for(int i=Index;i<count;i++) launched[i]=Age-SplatSignature.LandingDuration;
            confirmed=Result;
            Refresh();
        }

        int Wrap(int step) => (cursor+step+Letters.Length)%Letters.Length;
        void Refresh() => Text=Index==count || Remaining<=0 ? Result :
            (confirmed+Letters[cursor]).PadRight(count,'-');

        public void Suspend()
        {
            buttonTime=-1;
            waitForRelease=true;
            rate=repeat=direction=0;
            centered=sampled=false;
        }

        public bool Read(TiltInput input,float dt)
        {
            if(dt<=0) return Sample(0,0);
            var mouse=Mouse.current;
            var keys=input.keyboardPreview ? Keyboard.current : null;
            float raw=mouse==null ? 0 : mouse.delta.ReadValue().x/dt-input.Neutral.x;
            float blend=1-Mathf.Exp(-dt/Mathf.Clamp(input.smoothing,.02f,.07f));
            // Starting a filter at zero would briefly simulate neutral
            // even when the player is still leaning after the last gate.
            rate=sampled ? Mathf.Lerp(rate,raw,blend) : raw;
            sampled=true;
            float strength=Mathf.InverseLerp(input.deadZone,Mathf.Max(input.deadZone+1,input.maxRate),Mathf.Abs(rate));
            float tilt=Mathf.Sign(rate)*Mathf.Pow(strength,input.response);
            bool held=mouse?.leftButton.isPressed==true || mouse?.rightButton.isPressed==true;
            bool pressed=mouse?.leftButton.wasPressedThisFrame==true || mouse?.rightButton.wasPressedThisFrame==true;
            if(keys!=null)
            {
                int arrows=(keys.rightArrowKey.isPressed?1:0)-(keys.leftArrowKey.isPressed?1:0);
                if(arrows!=0) tilt=arrows*.62f;
                held|=keys.spaceKey.isPressed || keys.enterKey.isPressed || keys.numpadEnterKey.isPressed;
                pressed|=keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                         keys.numpadEnterKey.wasPressedThisFrame;
            }
            return Sample(dt,input.reverseHorizontal ? -tilt : tilt,held,pressed,keys?.backspaceKey.wasPressedThisFrame==true);
        }

        // Tilt is signed travel strength in [-1,1]. A press and release can
        // both land between frames, in which case pressed=true and held=false.
        public bool Sample(float dt,float tilt,bool held=false,bool pressed=false,bool back=false)
        {
            if(dt<=0) return false;
            Age+=dt;
            scroll=Mathf.MoveTowards(scroll,0,dt*10);
            SinceConfirm+=dt;
            if(Complete || Remaining<=0) return true;
            Remaining=Mathf.Max(0,Remaining-dt);
            if(Remaining<=0) { Refresh(); return true; }
            if(waitForRelease)
            {
                waitForRelease=held;
                if(held) return false;
                pressed=false;
            }

            float strength=Mathf.Abs(tilt);
            if(pressed && buttonTime<0)
            {
                buttonTime=0;
                Remaining=timeout;
            }
            if(buttonTime>=0) buttonTime+=dt;
            if(back || held || buttonTime>=0)
            {
                // Freeze the selected letter on button down. After a long
                // press consume the release, even at the first character.
                direction=0;
                centered=strength<=Stop;
                if(back || buttonTime>=Hold)
                {
                    if(Index>0)
                    {
                        cursor=Letters.IndexOf(confirmed[Index-1]);
                        confirmed=confirmed.Substring(0,Index-1);
                        scroll=0;
                    }
                    waitForRelease=held;
                }
                else if(held) return false;
                else
                {
                    launched[Index]=Age;
                    confirmed+=Letters[cursor];
                    cursor=0;
                    scroll=0;
                    SinceConfirm=0;
                }
                buttonTime=-1;
                Remaining=timeout;
                Refresh();
                return Index==count;
            }

            if(strength<=Stop)
            {
                centered=true;
                direction=0;
            }
            else if(centered)
            {
                int sign=tilt>0 ? 1 : -1;
                if(direction!=sign)
                {
                    if(strength<Start) return false;
                    direction=sign;
                    repeat=.32f;
                    // Only a new gesture extends the timer. An abandoned
                    // controller resting on its side eventually times out.
                    Remaining=timeout;
                }
                else
                {
                    repeat-=dt;
                    if(repeat>0) return false;
                    repeat+=1/Mathf.Lerp(3,13,strength);
                }
                cursor=Wrap(direction);
                scroll=direction;
                Refresh();
            }
            return false;
        }
    }
}
