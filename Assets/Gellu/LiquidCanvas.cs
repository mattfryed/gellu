using UnityEngine;

namespace Gellu
{
    // Each viewer owns its atlas and scratch buffers. The Editor never
    // needs a live scene camera or a running GelluGame to draw the paint.
    public sealed class LiquidCanvas : System.IDisposable
    {
        static readonly int BlurAxis=Shader.PropertyToID("_BlurAxis"), Exchange=Shader.PropertyToID("_Exchange");
        readonly Material field;
        readonly RenderTexture body=Buffer(), debris=Buffer(), horizontal=Buffer();
        public readonly Texture2D cells=Map(Goop.Size);
        readonly Texture2D cutCopy=Map(Goop.Size), pressure=Map(PaintWaves.Size);
        readonly Texture2D sections=Map(Goop.Size);
        static readonly int FilmHeight=Shader.PropertyToID("_FilmHeight");
        RenderTexture film;
        float heightTime=-1, heightSpread;
        int heightRevision;
        FinalPrint print;
        PrintDistance printDistance;
        GateGuide guide;

        static Texture2D Map(int size) => new Texture2D(size,size,TextureFormat.RGBA32,false,true)
            {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};

        static RenderTexture Buffer() => new RenderTexture(Goop.Size,Goop.Size,0,
            RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};

        public LiquidCanvas(Material field)
        {
            this.field=field;
            field.SetTexture("_GelluType",Resources.Load<Texture2D>("GelluType"));
            field.SetTexture("_Body",body);
            field.SetTexture("_Debris",debris);
            field.SetTexture("_MaterialCells",cells);
            field.SetTexture("_CutCells",cutCopy);
            field.SetTexture("_PressureMap",pressure);
            field.SetTexture("_Sections",sections);
            field.SetFloat("_AtlasScale",1/Goop.Span);
        }

        // Bind after FlightPath sets the opening for the current gate.
        public void BindGuide(Silhouette opening,Target gate,float progress,bool aligned,float practiceTime=-1)
        {
            if(gate.kind>=Gate.Pickup) return;
            guide??=new GateGuide();
            guide.Bind(field,opening,gate,progress,aligned,practiceTime);
        }

        public void CapturePrint(Goop goop,Vector4 player,int seed,Vector2 flow=default)
        {
            heightTime=-1;
            printDistance??=new PrintDistance();
            printDistance.Capture(cells,goop.Score<10);
            field.SetTexture("_PrintDistance",printDistance.map);
            print??=new FinalPrint();
            print.Capture(field,goop,player,seed,flow);
        }

        // The wall and paint live in one procedural draw. The camera depth
        // buffer sees only the quad, so capture the wet relief in wall space.
        public void DrawPrintHeight(float time,float spread,int revision)
        {
            // After the last strand has gathered, only the highlights move.
            // Moving the lamp never invalidates a wall-space height map.
            time=Mathf.Min(3,time);
            if(film && film.IsCreated() && heightTime==time && heightSpread==spread && heightRevision==revision)
                return;
            if(!film)
                film=new RenderTexture(1024,576,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear)
                    {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};
            var saved=RenderTexture.active;
            try
            {
                field.SetTexture(FilmHeight,null);
                Graphics.Blit(null,film,field,2);
                field.SetTexture(FilmHeight,film);
                heightTime=time;
                heightSpread=spread;
                heightRevision=revision;
            }
            finally { RenderTexture.active=saved; }
        }

        public void RecordCut()
        {
            // The atlas is reused immediately for the survivors. Freeze the
            // departing sheet and pigment phase before that overwrite.
            Graphics.CopyTexture(cells,cutCopy);
            field.SetVector("_CutFlow",field.GetVector("_DyeFlow"));
            Filter(debris);
        }

        public void Draw(Goop goop,Silhouette rig,InnerFlow flow,float dt,bool dirty)
        {
            dirty |= goop.AdvanceCoating(dt);
            goop.Layers.Bind(field,goop.CoatSpeed);
            bool active=goop.waves.Step(dt,flow.viscosity,pressure);
            field.SetVector(Exchange,new Vector4(active ? 1 : 0,flow.cutWave,flow.regrowthPull,0));
            goop.Fragments.Step(dt,flow);
            goop.Fragments.Bind(field,flow);
            dirty |= goop.AdvanceCut(dt,flow.cutRecoil,flow.cutSettleTime);
            field.SetVector("_SectionState",new Vector4(goop.ShowingSections ? 1 : 0,goop.PeelTime,0,0));
            if(dirty || !body.IsCreated()) DrawBody(goop,rig);
            goop.pickups.Bind(field,goop);
        }

        // A bare, uncut actor has no queued pickups or damage to advance.
        internal void DrawProjection(Goop goop,Silhouette rig,Goop.Projection projection,bool dirty)
        {
            projection.Raster(goop,rig,cells,dirty);
            Filter(body);
            field.SetFloat("_Crease",rig.Shape.torso.limbCrease);
        }

        void DrawBody(Goop goop,Silhouette rig)
        {
            goop.Raster(rig,cells,sections);
            Filter(body);
            field.SetFloat("_HasCuts",goop.Lost>0 ? 1 : 0);
            field.SetFloat("_Crease",rig.Shape.torso.limbCrease);
        }

        void Filter(RenderTexture target)
        {
            var previous=RenderTexture.active;
            try
            {
                field.SetVector(BlurAxis,Vector2.right);
                Graphics.Blit(cells,horizontal,field,1);
                field.SetVector(BlurAxis,Vector2.up);
                Graphics.Blit(horizontal,target,field,1);
            }
            finally { RenderTexture.active=previous; }
        }

        public void Dispose()
        {
            void Release(Object resource)
            {
                if(!resource) return;
                if(Application.isPlaying) Object.Destroy(resource);
                else Object.DestroyImmediate(resource);
            }
            Release(cells);
            Release(cutCopy);
            Release(pressure);
            Release(sections);
            Release(printDistance?.map);
            Release(guide?.map);
            Release(film);
            Release(horizontal);
            Release(body);
            Release(debris);
        }
    }
}
