using UnityEditor;
using UnityEngine;

namespace Gellu
{
    // The window reads the selected component. All simulation, paint and
    // view state belong to this window and never enter the saved scene.
    public sealed class GelluPreviewWindow : EditorWindow
    {
        [SerializeField] GelluGame source;
        [SerializeField] Vector3 angles;
        [SerializeField] float zoom=1;
        [SerializeField] Pose pose=Pose.Straight;
        [SerializeField] PreviewMotion motion=PreviewMotion.Still;
        [SerializeField] PreviewView view;
        static readonly GUIContent[] views={
            new GUIContent("Body","Isolated body with free rotation and zoom"),
            new GUIContent("Orthographic","Loop the course with the original camera. No automatic cuts or pickups."),
            new GUIContent("Perspective","Loop the same course using Flight Camera settings. Press P to compare lenses.")
        };
        static readonly GUIContent[] motionModes={
            new GUIContent("Still","Center Gellu and stop screen movement"),
            new GUIContent("Drag","Drag Gellu around the view and release to stop"),
            new GUIContent("Auto","Repeat a sequence of starts, turns and stops")
        };
        static readonly string[] poseNames={"Spread","Straight","Squat"};
        static readonly GUIContent slowLabel=new GUIContent("\u00bc\u00d7","Slow motion");
        static readonly GUIContent pickupLabel=new GUIContent("+17 Goop","Collect one pickup. Missing paint regrows first. Right-click Gellu in the front view to choose the contact point.");
        static readonly GUIContent layerLabel=new GUIContent("+100 Goop","Collect enough for a whole layer on an intact body.");
        static readonly GUIContent resetGoopLabel=new GUIContent("Reset Goop","Clear cuts and return to Starting Goop.");
        GelluStudio studio;
        int dragControl;
        Vector2 lastPointer;
        bool paused, slow, pausedBeforeSplat;
        double lastFrame;

        public static void Open(GelluGame game)
        {
            var window=GetWindow<GelluPreviewWindow>("Gellu Preview");
            window.minSize=new Vector2(310,425);
            window.Release();
            window.source=game;
            window.Show();
            window.Focus();
        }

        void Release()
        {
            StopDrag();
            studio?.Dispose();
            studio=null;
        }

        void OnLostFocus() => StopDrag();

        void StopDrag()
        {
            if(dragControl!=0 && GUIUtility.hotControl==dragControl) GUIUtility.hotControl=0;
            dragControl=0;
        }

        void SetMotion(PreviewMotion next)
        {
            if(motion==next) return;
            // A course drag can take over from Still or Auto mid-gesture.
            if(next!=PreviewMotion.Drag) StopDrag();
            motion=next;
            studio.SetMotion(motion);
        }

        void TestPass(Gate kind,bool offset=false)
        {
            StopDrag();
            var gate=studio.TestPass(source,kind,offset);
            motion=PreviewMotion.Drag;
            pose=gate.pose;
            angles.z=gate.angle;
            paused=false;
        }

        void ViewInput(Rect rect)
        {
            int id=GUIUtility.GetControlID(FocusType.Passive,rect);
            var e=Event.current;
            bool move=view!=PreviewView.Body || motion==PreviewMotion.Drag;
            EditorGUIUtility.AddCursorRect(rect,move ? MouseCursor.MoveArrow : MouseCursor.Orbit);
            // Keep the drag if the pointer crosses the toolbar or a slider.
            // Ignore a drag that started outside the canvas.
            if(dragControl!=0 && (e.rawType==EventType.Ignore || GUIUtility.hotControl!=dragControl))
                StopDrag();
            switch(e.GetTypeForControl(id))
            {
                case EventType.ScrollWheel when view==PreviewView.Body && rect.Contains(e.mousePosition):
                    zoom=Mathf.Clamp(zoom*Mathf.Exp(-.04f*e.delta.y),.55f,2.6f);
                    e.Use();
                    break;
                case EventType.MouseDown when e.button==1 && dragControl==0 && rect.Contains(e.mousePosition):
                    var uv=Rect.PointToNormalized(rect,e.mousePosition);
                    uv.y=1-uv.y;
                    if(studio.CollectAt(uv,17)) paused=false;
                    e.Use();
                    break;
                case EventType.MouseDown when e.button==0 && rect.Contains(e.mousePosition):
                    GUIUtility.hotControl=dragControl=id;
                    lastPointer=e.mousePosition;
                    e.Use();
                    break;
                case EventType.MouseDrag when dragControl==id && e.button==0:
                case EventType.MouseUp when dragControl==id && e.button==0:
                    // Include the release position even for fast drags with no intermediate event.
                    var delta=e.mousePosition-lastPointer;
                    lastPointer=e.mousePosition;
                    if(delta!=Vector2.zero && move)
                    {
                        SetMotion(PreviewMotion.Drag);
                        studio.Drag(new Vector2(delta.x,-delta.y)/Mathf.Max(1,rect.height));
                    }
                    else if(!move)
                    {
                        angles.x=Mathf.DeltaAngle(0,angles.x+delta.y*.55f);
                        angles.y=Mathf.DeltaAngle(0,angles.y+delta.x*.55f);
                    }
                    if(e.type==EventType.MouseUp) StopDrag();
                    e.Use();
                    break;
            }
        }

        void OnEnable() => EditorApplication.update+=Animate;
        void OnDisable()
        {
            EditorApplication.update-=Animate;
            Release();
        }

        void Animate()
        {
            if(!source || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Release();
                return;
            }
            if(EditorApplication.timeSinceStartup-lastFrame>=1.0/60) Repaint();
        }

        void ViewToolbar()
        {
            var nextView=(PreviewView)GUILayout.Toolbar((int)view,views,EditorStyles.toolbarButton);
            var e=Event.current;
            if(view!=PreviewView.Body && e.type==EventType.KeyDown && e.keyCode==KeyCode.P &&
               e.modifiers==EventModifiers.None && !EditorGUIUtility.editingTextField)
            {
                nextView=view==PreviewView.Perspective ? PreviewView.Orthographic : PreviewView.Perspective;
                e.Use();
            }
            if(view==nextView) return;
            StopDrag();
            view=nextView;
            studio.SetView(view);
        }

        void OnGUI()
        {
            if(!source || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("In Edit Mode, open the preview from Gellu Game on the Main Camera.",MessageType.Info);
                return;
            }
            if(studio==null)
            {
                studio=new GelluStudio(pose);
                studio.SetMotion(motion);
                studio.SetView(view);
            }
            bool printing=studio.Printing;
            if(!printing) ViewToolbar();
            bool flying=view!=PreviewView.Body;
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                paused=GUILayout.Toggle(paused,paused ? "Resume" : "Pause",EditorStyles.toolbarButton,GUILayout.Width(62));
                slow=GUILayout.Toggle(slow,slowLabel,EditorStyles.toolbarButton,GUILayout.Width(38));
                if(printing)
                {
                    if(GUILayout.Button("Replay Splat",EditorStyles.toolbarButton)) { paused=false; studio.TestSplat(); }
                    if(GUILayout.Button("Back",EditorStyles.toolbarButton)) { paused=pausedBeforeSplat; studio.EndSplat(); }
                }
                else
                {
                    var next=(Pose)GUILayout.Toolbar((int)pose,poseNames,EditorStyles.toolbarButton);
                    if(next!=pose)
                    {
                        pose=next;
                        studio.Switch(next,paused ? 0 : source.poseTime);
                    }
                }
            }

            if(!printing)
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Movement",EditorStyles.miniLabel,GUILayout.Width(68));
                SetMotion((PreviewMotion)GUILayout.Toolbar((int)motion,motionModes,EditorStyles.toolbarButton));
            }

            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"Goop   {studio.Score:0.0}",EditorStyles.miniLabel,GUILayout.Width(78));
                if(GUILayout.Button(pickupLabel,EditorStyles.toolbarButton)) { paused=false; studio.Collect(17); }
                if(GUILayout.Button(layerLabel,EditorStyles.toolbarButton)) { paused=false; studio.Collect(100); }
                if(GUILayout.Button(resetGoopLabel,EditorStyles.toolbarButton))
                {
                    if(printing) paused=false;
                    studio.ResetGoop();
                }
            }

            Rect rect=GUILayoutUtility.GetRect(1,1,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            if(!printing) ViewInput(rect);
            if(Event.current.type==EventType.Repaint && rect.width>1 && rect.height>1)
            {
                double now=EditorApplication.timeSinceStartup;
                float dt=paused ? 0 : Mathf.Min(.075f,(float)(now-lastFrame));
                lastFrame=now;
                float scale=Mathf.Min(EditorGUIUtility.pixelsPerPoint,1100/Mathf.Max(rect.width,rect.height));
                var image=studio.Draw(source,slow ? dt*.25f : dt,angles,zoom,Mathf.RoundToInt(rect.width*scale),Mathf.RoundToInt(rect.height*scale));
                GUI.DrawTexture(rect,image);
            }
            if(printing)
            {
                EditorGUILayout.LabelField("Final splat   \u00b7   Add goop to compare layers",EditorStyles.centeredGreyMiniLabel);
                return;
            }
            string hint=flying ? "Drag to move   \u00b7   P to compare   \u00b7   Right-click for +17"
                : !studio.CanPlacePickup ? "Tilted view   \u00b7   Reset View for right-click pickups"
                : motion!=PreviewMotion.Drag ? "Drag to rotate   \u00b7   Scroll to zoom   \u00b7   Right-click for +17"
                : "Drag to move   \u00b7   Release to stop   \u00b7   Right-click for +17";
            EditorGUILayout.LabelField(hint,EditorStyles.centeredGreyMiniLabel);
            float labelWidth=EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth=42;
            if(flying)
            {
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(),studio.Progress,"Flight demo   \u00b7   Wall Hit cuts preview goop");
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("Neon Pass")) TestPass(Gate.Outline);
                    if(GUILayout.Button("Wall Pass")) TestPass(Gate.Solid);
                    if(GUILayout.Button("Wall Hit")) TestPass(Gate.Solid,true);
                }
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("Catch Pickup")) TestPass(Gate.Pickup);
                    if(GUILayout.Button("Miss Pickup")) TestPass(Gate.Pickup,true);
                }
            }
            else
            {
                angles.x=EditorGUILayout.Slider("X",angles.x,-180,180);
                angles.y=EditorGUILayout.Slider("Y",angles.y,-180,180);
            }
            angles.z=EditorGUILayout.Slider("Z",angles.z,-180,180);
            if(!flying) zoom=EditorGUILayout.Slider("Zoom",zoom,.55f,2.6f);
            EditorGUIUtility.labelWidth=labelWidth;
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Reset View")) {angles=default; zoom=1; SetMotion(PreviewMotion.Still);}
                if(GUILayout.Button(studio.CutActive ? "Replay Cut" : "Test Cut"))
                {
                    paused=false;
                    studio.Cut();
                }
                using(new EditorGUI.DisabledScope(!studio.CutActive))
                    if(GUILayout.Button("Regrow")) { paused=false; studio.Regrow(); }
                if(GUILayout.Button("Test Splat"))
                {
                    StopDrag();
                    pausedBeforeSplat=paused;
                    paused=false;
                    studio.TestSplat();
                }
            }
            EditorGUILayout.Space();
        }
    }
}
