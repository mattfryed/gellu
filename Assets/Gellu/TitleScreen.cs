using UnityEngine;

namespace Gellu
{
    // Shares the course quad's projection. Only the end of the merge needs
    // both draws, with the stationary first gate already visible underneath.
    internal sealed class TitleScreen
    {
        readonly TitleSequence sequence=new TitleSequence();
        readonly MeshRenderer course, overlay;
        readonly Material title, paint;
        // The uncut cast can share one scratch atlas. Only the motion and
        // the shaded image survive between draws, never the player's score.
        const int Count=TitleSequence.Count;
        readonly Goop goop=new Goop();
        readonly LiquidCanvas canvas;
        readonly RenderTexture[] images=new RenderTexture[Count];
        readonly LiquidMotion[] motions=new LiquidMotion[Count];
        readonly Vector4[] previous=new Vector4[Count], colors=new Vector4[Count];
        readonly Goop.Projection[] projections=new Goop.Projection[Count];
        int revision=-1;
        float lastAspect;
        readonly Texture2D triangle, hexagon;
        GUIStyle prompt, hint;
        float promptAlpha;

        public TitleScreen(GameObject surface)
        {
            course=surface.GetComponent<MeshRenderer>();
            title=new Material(Resources.Load<Shader>("GelluTitle"));
            paint=new Material(title.shader);
            canvas=new LiquidCanvas(paint);
            goop.Reset();
            paint.SetVector("_FX",new Vector4(0,0,100,1));
            string[] slots={"_Orange","_Yellow","_Mint","_Blue","_Pink"};
            for(int i=0;i<Count;i++)
            {
                projections[i]=new Goop.Projection();
                motions[i]=new LiquidMotion(8124+i*631);
                images[i]=new RenderTexture(640,640,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                    {filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                title.SetTexture(slots[i],images[i]);
            }
            var plane=new GameObject("Gellu title");
            plane.transform.SetParent(surface.transform,false);
            plane.AddComponent<MeshFilter>().sharedMesh=surface.GetComponent<MeshFilter>().sharedMesh;
            overlay=plane.AddComponent<MeshRenderer>();
            overlay.sharedMaterial=title;
            overlay.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            triangle=Icon(true);
            hexagon=Icon(false);
        }

        public void Hide()
        {
            if(course) course.enabled=true;
            if(overlay) overlay.enabled=false;
        }

        public void Release()
        {
            Hide();
            void Free(Object resource)
            {
                if(!resource) return;
                if(Application.isPlaying) Object.Destroy(resource);
                else Object.DestroyImmediate(resource);
            }
            if(overlay) Free(overlay.gameObject);
            canvas.Dispose();
            foreach(var image in images) Free(image);
            Free(paint);
            Free(title);
            Free(triangle);
            Free(hexagon);
        }

        public void Draw(GelluGame game,Silhouette rig,float time,float merge,float aspect,float coating,float dt)
        {
            overlay.enabled=true;
            course.enabled=merge>.57f;
            if(dt==0 && revision==game.EditRevision && sequence.Stage.x==time &&
               sequence.Stage.y==merge && lastAspect==aspect &&
               images[0].IsCreated()) return;
            lastAspect=aspect;
            sequence.Sample(rig,time,merge,aspect);
            title.SetVectorArray("_Frames",sequence.frames);
            title.SetVector("_TitleScreen",sequence.Screen);
            title.SetVector("_TitleStage",sequence.Stage);
            var layers=game.goopLayers;
            colors[0]=game.baseInk.linear;
            colors[1]=layers.firstInk.linear;
            colors[2]=layers.secondInk.linear;
            colors[3]=layers.thirdInk.linear;
            colors[4]=layers.fourthInk.linear;
            title.SetVectorArray("_Colors",colors);
            layers.Bind(paint,0);
            bool reshaped=revision!=game.EditRevision;
            if(reshaped)
            {
                goop.Reshape(game.bodyShape);
                revision=game.EditRevision;
            }
            var camera=game.flightCamera;
            float distance=camera.Distance(sequence.Screen.y);
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.80f,merge));
            Color starter=colors[Mathf.Clamp(Mathf.FloorToInt(coating),0,Count-1)];
            var saved=RenderTexture.active;
            try
            {
                for(int i=0;i<Count;i++)
                {
                    if(i>0 && sequence.Stage.w>=1) break;
                    var actor=sequence.actors[i];
                    var frame=sequence.frames[i];
                    float scale=1/(frame.z*Goop.Span);
                    Vector2 pos=(Vector2)frame/scale;
                    var axis=Silhouette.Rotate(Vector2.right,frame.w);
                    paint.SetVector("_Player",new Vector4(pos.x,pos.y,axis.x,axis.y));
                    paint.SetVector("_Flight",camera.perspective ?
                        new Vector4(scale/distance,camera.dropletDepth,0,0) : Vector4.zero);
                    var motion=motions[i];
                    motion.Interior=game.internalFlow;
                    if(previous[i].z==0)
                    {
                        motion.Reset();
                        motion.OffsetIdle(i*1.83f);
                        previous[i]=frame;
                    }
                    Vector2 travel=(Vector2)(frame-previous[i])/scale;
                    float spin=dt>0 ? Mathf.DeltaAngle(previous[i].w,frame.w)/dt : 0;
                    previous[i]=frame;
                    // Raster first so the beads and shedding sites sample
                    // this pose, never the previous performer's paint.
                    canvas.DrawProjection(goop,actor,projections[i],reshaped);
                    motion.Step(dt,actor,goop,pos,frame.w,travel,spin,game.bounce,
                        game.shedding*.3f,time>1.45f && merge==0);
                    if(merge>0) motion.RetractDrops(Mathf.SmoothStep(1,0,merge/.30f));
                    var ink=Color.Lerp(colors[i],starter,settle).gamma;
                    motion.Bind(paint,ink,game.surfaceFlow,game.bounce,true);
                    Graphics.Blit(null,images[i],paint,2);
                }
            }
            finally { RenderTexture.active=saved; }
            promptAlpha=Mathf.SmoothStep(0,1,(time-.77f)/.48f);
        }

        // Match the physical blue triangle and red hexagon even on a cabinet
        // whose two mouse switches have been swapped.
        static Texture2D Icon(bool triangle)
        {
            const int size=64;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=Mathf.Abs(x+.5f-size*.5f), v=y+.5f-size*.5f;
                float d=triangle ? Mathf.Max(-v-23,(1.732f*u+v-30)*.5f)
                    : Mathf.Max(Mathf.Abs(v)-26,.866f*u+.5f*Mathf.Abs(v)-26);
                pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(.5f-d));
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        public void Prompts(TiltInput input,bool practice,bool joining,float scale)
        {
            if(promptAlpha<=0 && !joining) return;
            prompt??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            hint??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
            prompt.fontSize=Mathf.Max(10,Mathf.RoundToInt(20*scale));
            hint.fontSize=Mathf.Max(9,Mathf.RoundToInt(14*scale));
            prompt.normal.textColor=hint.normal.textColor=Color.white;
            float mid=Screen.width*.5f, y=Screen.height*.765f;
            var saved=GUI.color;
            void Option(bool courseButton)
            {
                bool left=courseButton==input.swapButtons;
                float x=mid+(left ? -141 : 141)*scale;
                GUI.color=new Color(1,1,1,promptAlpha);
                GUI.Label(new Rect(x-94*scale,y,216*scale,32*scale),
                    courseButton ? "START COURSE" : "FIT TEST",prompt);
                GUI.color=courseButton ? new Color(1,.26f,.33f,promptAlpha) : new Color(.27f,.63f,1,promptAlpha);
                GUI.DrawTexture(new Rect(x-(courseButton?93:60)*scale,y+3*scale,25*scale,25*scale),
                    courseButton ? hexagon : triangle);
                string button=left ? "Left click" : "Right click";
                GUI.color=new Color(.73f,.76f,.93f,promptAlpha);
                GUI.Label(new Rect(x-123*scale,y+32*scale,246*scale,24*scale),input.keyboardPreview ?
                    button+(courseButton ? "  /  Enter" : "  /  Space") : button,hint);
            }
            if(practice && !joining)
            {
                Option(false);
                Option(true);
            }
            else
            {
                GUI.color=new Color(1,1,1,joining ? 1 : promptAlpha);
                GUI.Label(new Rect(0,y,Screen.width,36*scale),joining ?
                    "HOLD STILL    /    CALIBRATING" : "PRESS EITHER BUTTON TO START",prompt);
            }
            GUI.color=saved;
        }
    }
}
