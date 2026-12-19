using UnityEngine;

namespace Gellu
{
    [RequireComponent(typeof(Camera))]
    public sealed class GelluGame : MonoBehaviour
    {
        public Shader fieldShader;
        public TiltInput input=new TiltInput();
        public SplatSettings highScores=new SplatSettings();
        public bool showPose=true;
        public FlightCamera flightCamera=new FlightCamera();
        public TunnelLighting tunnelLighting=new TunnelLighting();
        public ObstacleMaterials obstacleMaterials=new ObstacleMaterials();
        [Tooltip("Point, Spot or Directional light for the raised GELLU wall and its paint. If empty, Play Mode creates a default point light.")]
        public Light finishLight;
        [Tooltip("Size of the source in wall units. Larger lights cast softer shadows when Soft Shadows is enabled.")]
        [InspectorName("Emitter Radius"), Range(0,4)] public float finishLightRadius=1.65f;
        [Tooltip("Indirect illumination in areas hidden from the finish light.")]
        [InspectorName("Indirect Fill"), Range(0,1)] public float finishLightFill=.26f;
        [Range(0,1.5f)] public float bendStrength=1;
        [Tooltip("Zero selects a fresh course every run.")] public int seed;
        [Range(100,400)] public int startingGoop=100;
        [Range(.06f,.45f)] public float poseTime=.16f;
        [Tooltip("Overall movement flex. Zero keeps the pose rigid during travel and braking.")]
        [Range(0,.08f)] public float flexAmount=.035f;
        public MovementResponse movementResponse=new MovementResponse();
        [Tooltip("Use the inspector target indefinitely. Hold both buttons to run the course.")]
        public bool practice=true;
        public Target target=new Target(Gate.Outline,Pose.Straight,1.5f,0,0,.21f,3);

        public BodyShape bodyShape=new BodyShape();
        public GoopLayers goopLayers=new GoopLayers();
        public InnerFlow internalFlow=new InnerFlow();

        [Header("Liquid surface")]
        [ColorUsage(false)] public Color baseInk=new Color(1,.746f,.052f);
        [Tooltip("Strength of the slow currents over the skin.")]
        [Range(0,2)] public float surfaceFlow=1;
        [Tooltip("How far the liquid stretches, pinches off and rebounds on a pose change or cut.")]
        [Range(0,1.5f)] public float bounce=1;
        [Tooltip("Average shedding rate across the whole body. Zero stops new drops. Adjust the rhythm with Shedding Variation under Internal Flow.")]
        [Range(0,3)] public float shedding=1;

        enum Phase { Ready, Calibrating, Play, Print, Empty }
        Phase phase;
        Pose pose;
        readonly Silhouette rig=new Silhouette();
        readonly LiquidMotion liquid=new LiquidMotion();
        Goop goop;
        Material field;
        GameObject surface;
        Light generatedFinishLight;
        TitleScreen title;
        SplatSession splats;
        bool offerFitTest;
        float titleTime;
        bool joining;
        LiquidCanvas canvas;
        readonly BodyMotion bodyMotion=new BodyMotion();
        readonly FlightPath path=new FlightPath();
        PickupCrossing pickup;
        Vector2 position, movement;
        float rotation, clock, lightTime, change, chordTime, regrowDelay, lastPaint, sampleTimer;
        int index, runSeed;
        bool armed, dirty, captured, resuming, paintOnGate, cleanPass;
        float messageTime, scoreChange;
        Vector4 mark;
        Target[] run;
        Camera view;
        GUIStyle label;
        Target Current => practice || run==null ? target : run[index];
        bool Done => phase==Phase.Print || phase==Phase.Empty;
        bool ShowingTitle => !Previewing && (joining || (phase==Phase.Ready && !resuming));
        volatile bool shapeDirty;
        public bool Previewing { get; private set; }
        public bool CanPreviewPose => phase==Phase.Ready && !resuming;

        void Awake()
        {
            view=GetComponent<Camera>();
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=Color.black;
            transform.SetPositionAndRotation(new Vector3(0,10,0),Quaternion.Euler(90,0,0));
            field=new Material(fieldShader);
            if(!finishLight) finishLight=generatedFinishLight=FinishLighting.Create(gameObject.scene);
            surface=GameObject.CreatePrimitive(PrimitiveType.Quad);
            surface.name="Gellu • XZ";
            Destroy(surface.GetComponent<Collider>());
            surface.transform.rotation=Quaternion.Euler(90,0,0);
            surface.GetComponent<MeshRenderer>().sharedMaterial=field;
            title=new TitleScreen(surface);
            offerFitTest=practice;
            splats=new SplatSession(highScores);
            canvas=new LiquidCanvas(field);
            goop=new Goop();
            ApplyShape();
            ResetRun();
            FrameCamera();
        }

        // OnValidate can run off the main thread during scene deserialization.
        public int EditRevision { get; private set; }
        void OnValidate()
        {
            shapeDirty=true;
            EditRevision++;
        }

        void ApplyShape()
        {
            shapeDirty=false;
            liquid.Interior=internalFlow;
            rig.Shape=bodyShape;
            goop.Layers=goopLayers;
            rig.Set(pose,0,bodyMotion.Sample(rotation,flexAmount,movementResponse));
            goop.Reshape(bodyShape);
            path.SetShape(field,bodyShape);
            sampleTimer=0;
            dirty=true;
        }

        void SwitchPose(Pose next)
        {
            pose=next;
            change=poseTime;
            liquid.ChangePose(next);
        }

#if UNITY_EDITOR
        public void PreviewPose(Pose next)
        {
            if(!CanPreviewPose) return;
            Previewing=true;
            SwitchPose(next);
        }

        public void EndPreview()
        {
            Previewing=false;
            pose=Pose.Spread;
            change=0;
            rig.Set(pose);
            liquid.Reset();
            dirty=true;
        }
#endif

        public void ReloadScores() => splats?.Reload();

        void ReturnToTitle()
        {
            Release();
            joining=resuming=false;
            practice=offerFitTest;
            phase=Phase.Ready;
            titleTime=0;
            title??=new TitleScreen(surface);
            ResetRun();
        }

        void ResetRun()
        {
            runSeed=splats.BeginRun(startingGoop,seed);
            run=Course.Create(runSeed);
            goop.Reset(startingGoop);
            liquid.Reset();
            index=0;
            lightTime=clock=change=rotation=regrowDelay=sampleTimer=chordTime=messageTime=0;
            armed=paintOnGate=cleanPass=false;
            pickup=default;
            bodyMotion.Reset();
            path.Reset();
            position=movement=default;
            pose=Pose.Spread;
            rig.Set(pose);
            dirty=true;
            input.Clear();
        }

        bool Perspective => flightCamera.perspective && !Previewing;

        void FrameCamera()
        {
            float height=Previewing ? bodyShape.PreviewSize(view.aspect) : FlightCamera.HalfHeight(view.aspect);
            flightCamera.Apply(view,surface.transform,height,Perspective);
        }

        void Update()
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.075f);
            if(shapeDirty) ApplyShape();
#if UNITY_EDITOR
            if(Previewing)
            {
                if(UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                    EndPreview();
                else
                {
                    if(change>0)
                    {
                        rig.Set(pose,Mathf.Min(1,dt/change));
                        change-=dt;
                        dirty=true;
                    }
                    FrameCamera();
                    DrawField(dt);
                    return;
                }
            }
#endif
            if(Application.isFocused && input.keyboardPreview &&
               UnityEngine.InputSystem.Keyboard.current?.pKey.wasPressedThisFrame==true)
                flightCamera.perspective=!flightCamera.perspective;
            FrameCamera();
            if(Application.isFocused) Tick(dt);
            DrawField(Application.isFocused ? dt : 0);
        }

        void Tick(float dt)
        {
            if(ShowingTitle) titleTime+=dt;
            if(phase==Phase.Play) lightTime+=dt;
            if(phase==Phase.Ready || Done)
            {
                clock+=dt;
                if(Done)
                {
                    var action=splats.AdvanceResult(dt,input);
                    if(action==SplatSession.Action.ReturnToTitle) { ReturnToTitle(); return; }
                    if(action!=SplatSession.Action.Retry) return;
                }
                else
                {
                    if(!resuming)
                    {
                        bool wasAttracting=splats.Attracting;
                        splats.AdvanceTitle(dt);
                        if(wasAttracting && !splats.Attracting) titleTime=0;
                    }
                    input.Read(dt,false,false);
                    if(!input.AnyClick || clock<=.25f) return;
                }
                joining=ShowingTitle;
                if(!resuming)
                {
                    if(Done || input.StartCourse) practice=false;
                    ResetRun();
                }
                resuming=false;
                captured=true;
                Cursor.lockState=CursorLockMode.Locked;
                Cursor.visible=false;
                phase=Phase.Calibrating;
                clock=0;
                return;
            }

            if(phase==Phase.Calibrating)
            {
                float previous=clock;
                clock+=dt;
                if(clock>=.25f) input.Read(dt,true,previous<.25f);
                if(clock>=TitleSequence.Duration)
                {
                    joining=false;
                    phase=Phase.Play;
                    clock=0;
                    input.Clear();
                }
                return;
            }

            input.Read(dt,false,false,rotation);
            if(!input.Both) { armed=true; chordTime=0; }
            if(input.Both && armed) chordTime+=dt;
            if(chordTime>.85f || input.ToggleCourse)
            {
                practice=!practice;
                ResetRun();
                phase=Phase.Calibrating;
                return;
            }

            if(input.Cycle && !input.Both)
                SwitchPose((Pose)(((int)pose+1)%3));
            var from=position;
            position+=input.Move;
            position.x=Mathf.Clamp(position.x,-5.36f,5.36f);
            position.y=Mathf.Clamp(position.y,-2.22f,2.22f);
            rotation=(rotation+input.Spin)%360;
            // A held input at the edge is a stop, including on just one axis.
            movement=position-from;
            if(bodyMotion.Step(dt,movement,input.speed,movementResponse) || change>0)
            {
                rig.Set(pose,change>0 ? Mathf.Min(1,dt/change) : 1,
                    bodyMotion.Sample(rotation,flexAmount,movementResponse));
                change=Mathf.Max(0,change-dt);
                dirty=true;
            }
            regrowDelay=Mathf.Max(0,regrowDelay-dt);
            messageTime=Mathf.Max(0,messageTime-dt);
            if(regrowDelay==0 && goop.Grow(dt,internalFlow.regrowTime)>0) dirty=true;
            sampleTimer-=dt;
            if(sampleTimer<=0)
            {
                goop.Evaluate(rig,position,rotation,Current);
                sampleTimer=.065f;
            }
            clock+=dt;
            if(!practice && clock>=Current.seconds) Cross();
        }

        void Cross()
        {
            Target gate=Current;
            clock-=gate.seconds;
            if(gate.kind==Gate.Finish)
            {
                // Stamp the last pose, including any movement on the crossing
                // frame. Keep that atlas fixed while the result spreads.
                canvas.Draw(goop,rig,internalFlow,0,dirty);
                canvas.CapturePrint(goop,Frame(position,rotation),runSeed,liquid.Flow);
                phase=Phase.Print;
                splats.Finish(goop.Score,.45f+FinalPrint.ReleaseInterval*goop.VisiblePaint);
                return;
            }
            float before=goop.Score;
            float paint=goop.Coating;
            int cut=goop.Evaluate(rig,position,rotation,gate,true,canvas.cells);
            paintOnGate=cut>0;
            cleanPass=CleanPass.Qualifies(gate.kind,goop.Aligned);
            int award=pickup.Capture(goop,gate,cut);
            if(award>0) goop.Collect(award,true);
            if(cut>0)
            {
                mark=Frame(position,rotation);
                lastPaint=paint;
                canvas.RecordCut();
                if(gate.kind==Gate.Solid) goop.Fragments.BindWallSplat(field);
                liquid.Impact(goop.CutPoint,before-goop.Score);
                dirty=true;
                regrowDelay=.28f;
            }
            scoreChange=goop.Score-before;
            messageTime=Mathf.Abs(scoreChange)>.01f ? .75f : 0;
            if(goop.Score<.01f)
            {
                phase=Phase.Empty;
                splats.Finish(0,0);
            }
            else index++;
            sampleTimer=0;
        }

        static Vector4 Frame(Vector2 pos,float angle)
        {
            var axis=Silhouette.Rotate(Vector2.right,angle);
            return new Vector4(pos.x,pos.y,axis.x,axis.y);
        }

        float Progress => !practice && joining ? 0 :
            practice || phase!=Phase.Play ? 1 : Mathf.Clamp01(clock/Current.seconds);

        void DrawField(float dt)
        {
            if(title!=null)
            {
                if(ShowingTitle)
                {
                    if(splats.Attracting && !joining) return;
                    title.Draw(this,rig,titleTime,joining ? clock : 0,view.aspect,goop.Coating,dt);
                    if(!joining) return;
                }
                else if(Previewing) title.Hide();
                else
                {
                    title.Release();
                    title=null;
                }
            }
            if(phase==Phase.Print) goopLayers.BindPrint(field,clock);
            else canvas.Draw(goop,rig,internalFlow,dt,dirty);
            dirty=false;
            bool playing=phase==Phase.Play;
            if(!Done && !resuming)
                liquid.Step(dt,rig,goop,position,rotation,playing ? movement : default,
                    playing && dt>0 ? input.Spin/dt : 0,bounce,shedding,playing || Previewing);
            // The tunnel opens behind the expanding pool before the two
            // silhouettes align. Keep the live body out of that overlap.
            liquid.Bind(field,baseInk,surfaceFlow,bounce,!Done && (!joining || clock>=.905f));
            field.SetFloat("_Preview",Previewing ? 1 : 0);
            var gate=Current;
            // At contact Evaluate still describes the preceding gate until
            // the first sample of the new opening.
            bool aligned=playing && sampleTimer>0 && goop.Aligned;
            var pass=playing && !practice ? CleanPass.Sample(gate,clock,aligned,cleanPass,flightCamera) : default;
            obstacleMaterials.Bind(field,index,runSeed,practice ? null : run,pass);
            var player=Frame(position,rotation);
            pickup.Bind(field,goop,clock,player);
            tunnelLighting.Bind(field,practice ? null : run,index,gate.kind,runSeed,lightTime,Progress);
            field.SetVector("_Player",player);
            FlightPath.BindGate(field,goop.hole,gate,Progress,bendStrength);
            if(!Previewing)
            {
                canvas.BindGuide(goop.hole,gate,Progress,aligned,practice ? (playing ? clock : 0) : -1);
            }
            // Track motion in both modes so a mid-turn switch stays in phase.
            if(playing) path.Step(dt,position,movement,gate.bend*bendStrength);
            if(!Previewing)
                path.Bind(field,flightCamera,FlightCamera.HalfHeight(view.aspect),
                    practice || (!playing && !joining) ? null : run,index,Progress,bendStrength,orthographic:!Perspective);
            else field.SetVector("_Flight",Vector4.zero);
            field.SetVector("_Mark",mark);
            field.SetVector("_FX",new Vector4(goop.Fragments.Active?1:0,lastPaint,goop.Score,goop.Fit));
            field.SetVector("_Stage",new Vector4(Progress,goop.Coating,paintOnGate ? 1 : 0,phase==Phase.Print?1:0));
            FinishLighting.Bind(field,finishLight,finishLightRadius,finishLightFill);
            if(phase==Phase.Print)
            {
                canvas.DrawPrintHeight(clock,goopLayers.finalSplatSpread,EditRevision);
                splats.BindWall(view,surface.transform,field,this,clock);
            }
        }

        void OnGUI()
        {
            if(Previewing) return;
            if(Event.current.type!=EventType.Repaint || goop==null) return;
            float w=Screen.width, h=Screen.height;
            float s=Mathf.Min(w/1280,h/720);
            var area=new Rect(0,0,w,h);
            if(ShowingTitle && title!=null)
            {
                if(splats.Attracting && !joining) splats.DrawAttract(area,practice);
                else title.Prompts(input,practice,joining,s);
                return;
            }
            if(Done && (splats.Placed || splats.Qualified))
            {
                splats.DrawResult(area,this,goop.VisiblePaint);
                return;
            }
            label??=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,clipping=TextClipping.Clip};
            void Text(float x,float y,float width,string str,int size,TextAnchor align,Color color)
            {
                label.fontSize=Mathf.Max(9,Mathf.RoundToInt(s*size));
                label.alignment=align;
                label.normal.textColor=color;
                GUI.Label(new Rect(x,y,width,42*s),str,label);
            }
            void Bar(float y,float height,float width,Color color)
            {
                GUI.color=color;
                GUI.DrawTexture(new Rect(0,y,width,height),Texture2D.whiteTexture);
                GUI.color=Color.white;
            }
            Color dark=new Color(.045f,.055f,.08f), mint=new Color(.46f,1,.78f);
            Bar(0,44*s,w,dark);
            Bar(h-45*s,45*s,w,dark);
            if(!practice && phase==Phase.Play) Bar(43*s,4*s,w*Progress,mint);
            var gate=Current;
            string name=practice ? "FIT TEST" : $"{index+1:00} / {run.Length:00}";
            Text(20*s,0,w*.33f,$"GELLU    /    {name}",18,TextAnchor.MiddleLeft,Color.white);
            string goal=gate.kind==Gate.Pickup ? "COLLECT" : gate.kind==Gate.Finish ? "IMPACT" :
                $"{gate.kind}   /   {gate.pose}    {gate.angle:0}\u00B0".ToUpperInvariant();
            Text(0,0,w,Done ? "RESULT" : goal,17,TextAnchor.MiddleCenter,mint);
            string amount=goop.Score>0 && goop.Score<.05f && phase!=Phase.Empty ? "< 0.1" : goop.Score.ToString("000.0");
            Text(0,0,w-20*s,$"GOOP   {amount}",19,TextAnchor.MiddleRight,Color.white);
            string help=phase==Phase.Ready ? "CLICK EITHER BUTTON TO RECALIBRATE AND RESUME" :
                phase==Phase.Calibrating ? "HOLD STILL    /    CALIBRATING" :
                Done ? "CLICK EITHER BUTTON TO PLAY AGAIN" :
                input.Saturated ? "NEUTRAL NEAR LIMIT    /    LOWER THE BOX AND HOLD BOTH TO RECALIBRATE" :
                input.Both ? (practice ? "HOLD BOTH TO START THE COURSE" : "HOLD BOTH FOR FIT TEST") :
                input.Turning ? "TILT SIDEWAYS TO TURN    /    RELEASE TO LOCK" :
                practice ? "TAP EITHER TO POSE    /    HOLD + TILT TO TURN    /    BOTH TO START" :
                "TAP EITHER TO POSE    /    HOLD + TILT TO TURN    /    BOTH FOR FIT TEST";
            Text(0,h-44*s,w,help,15,TextAnchor.MiddleCenter,Color.white);
            if(phase==Phase.Play && showPose)
            {
                Text(18*s,h-44*s,w*.21f,$"{pose}   {Mathf.DeltaAngle(0,rotation):0}\u00B0".ToUpperInvariant(),15,TextAnchor.MiddleLeft,mint);
                if(gate.kind!=Gate.Pickup && gate.kind!=Gate.Finish)
                    Text(0,h-44*s,w-18*s,$"FIT   {goop.Fit:P0}",15,TextAnchor.MiddleRight,mint);
            }
            if(messageTime>0 && !Done)
            {
                Text(0,0,w-184*s,$"{scoreChange:+0.0;-0.0}",17,TextAnchor.MiddleRight,
                    scoreChange>0?mint:new Color(1,.42f,.3f));
            }
            if(phase==Phase.Empty || (phase==Phase.Print && clock>.45f+FinalPrint.ReleaseInterval*goop.VisiblePaint))
            {
                Bar(h*.15f-26*s,52*s,w,dark);
                Text(0,h*.15f-21*s,w,phase==Phase.Empty ? "OUT OF GOOP" : $"FINAL SPLAT     /     {goop.Score:000.0}",28,TextAnchor.MiddleCenter,Color.white);
            }
            if(phase==Phase.Print) splats.DrawResult(area,this,goop.VisiblePaint);
        }

        void OnApplicationFocus(bool focus)
        {
            if(!focus) splats?.Initials?.Suspend();
            if(!focus && captured)
            {
                Release();
                input.Clear();
                if(!Done)
                {
                    joining=false;
                    resuming=true;
                    pickup=default;
                    paintOnGate=false;
                    cleanPass=false;
                    phase=Phase.Ready;
                    bodyMotion.Reset();
                    movement=default;
                    rig.Set(pose,0);
                    dirty=true;
                }
            }
        }
        void Release()
        {
            if(!captured) return;
            captured=false;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
        void OnDisable()=>Release();
        void OnDestroy()
        {
            if(generatedFinishLight) Destroy(generatedFinishLight.gameObject);
            title?.Release();
            splats?.Dispose();
            Destroy(surface);
            Destroy(field);
            canvas?.Dispose();
        }
    }
}
