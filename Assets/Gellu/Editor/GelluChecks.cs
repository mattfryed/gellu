using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
#endif

namespace Gellu
{
    public static class GelluChecks
    {
        static void Check(bool condition,string description)
        {
            if(!condition) throw new InvalidOperationException(description);
        }

#if UNITY_EDITOR
        [MenuItem("Gellu/Open prototype")]
        public static void OpenPrototype()
        {
            var active=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(active.path!="Assets/Scenes/Gellu.unity")
            {
                if(!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Gellu.unity");
            }
            var game=UnityEngine.Object.FindAnyObjectByType<GelluGame>();
            Check(game && game.fieldShader,"Missing Gellu scene references");
            Selection.activeGameObject=game.gameObject;
            Validate();
        }

        [MenuItem("Gellu/Run gameplay checks")]
        public static void Validate()
        {
            Run();
            SplatChecks.Run();
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Gellu/Field.shader");
            Check(shader && !ShaderUtil.ShaderHasError(shader),"Field shader has errors");
            CheckTitle();
            CheckLiquid(shader);
            if(!EditorApplication.isPlayingOrWillChangePlaymode) CheckStudio();
            Debug.Log("Gellu checks passed");
        }

        static void CheckTitle()
        {
            var shader=Resources.Load<Shader>("GelluTitle");
            Check(shader && !ShaderUtil.ShaderHasError(shader),"Missing or invalid title shader");
            var sequence=new TitleSequence();
            var rig=new Silhouette();
            Check(sequence.actors.Length==5 && sequence.frames.Length==5,"Expected five title bodies");
            Vector2[] Sample(float time,float merge=0,bool held=false)
            {
                sequence.Sample(rig,time,merge,16f/9);
                var toes=new Vector2[TitleSequence.Count];
                float edge=-sequence.Screen.x;
                for(int i=0;i<TitleSequence.Count;i++)
                {
                    var actor=sequence.actors[i];
                    var frame=sequence.frames[i];
                    Check(frame.z>0 && frame.sqrMagnitude<float.PositiveInfinity,"Invalid title frame");
                    float scale=1/(frame.z*Goop.Span);
                    float left=float.PositiveInfinity, right=float.NegativeInfinity;
                    Vector2 World(Vector2 local,float radius)
                    {
                        var offset=Silhouette.Rotate(local,frame.w);
                        Check(Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.y))+radius<Goop.Span*.5f &&
                            Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.y))+radius<Goop.Span*.5f,
                            "Title body clips the paint atlas or the rotated image");
                        var p=(Vector2)frame+scale*offset;
                        left=Mathf.Min(left,p.x-scale*radius);
                        right=Mathf.Max(right,p.x+scale*radius);
                        if(held) Check(Mathf.Abs(p.y)+scale*radius<sequence.Screen.y,"Title body off screen");
                        return p;
                    }
                    for(int j=0;j<Silhouette.Count;j++)
                    {
                        var bone=actor.bones[j];
                        var r=actor.profiles[j];
                        Check(bone.sqrMagnitude<float.PositiveInfinity && r.sqrMagnitude<float.PositiveInfinity &&
                            r.x>0 && r.y>0 && r.z>0,"Invalid title bone or profile");
                        Check(r.x==rig.profiles[j].x && r.y==rig.profiles[j].y,"Title lost the player's body profile");
                        var a=World(bone,r.x);
                        var b=World(new Vector2(bone.z,bone.w),r.y);
                        if(j==Silhouette.TipIndex(1)) toes[i]=b;
                        if(merge>=TitleSequence.Duration)
                            Check(Vector4.Distance(new Vector4(a.x,a.y,b.x,b.y),rig.bones[j])<.001f,
                                "Title missed the player's pose at handoff");
                    }
                    if(held) Check(edge<left && left<right && right<sequence.Screen.x,"Title letters overlap or collapse");
                    edge=right;
                }
                return toes;
            }
            Sample(.45f);
            var idle=Sample(2.75f,held:true);
            var slip=Sample(4.17f,held:true);
            Check(slip[3].x-idle[3].x>.2f && Mathf.Abs(slip[2].x-idle[2].x)<.12f,
                "The raised L should tip independently of its neighbor");
            rig.Shape.head.crownRadius=.26f;
            rig.Shape.legs.overallLength=1.15f;
            rig.Set(Pose.Spread);
            for(int step=0;step<=30;step++)
            {
                float merge=TitleSequence.Duration*(step/30f);
                Sample(4.17f+merge,merge);
            }
        }

        static void CheckFinishLight(Shader shader,UnityEngine.SceneManagement.Scene scene)
        {
            var field=new Material(shader);
            var source=EditorUtility.CreateGameObjectWithHideFlags("Light test",HideFlags.HideAndDontSave,typeof(Light));
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(source,scene);
                var light=source.GetComponent<Light>();
                void Bind() => FinishLighting.Bind(field,light,1.2f,.25f);
                Check(field.FindPass("PrintHeight")==2,"Missing preview print height pass");
                light.type=LightType.Point;
                light.shadows=LightShadows.Soft;
                light.shadowStrength=.75f;
                light.range=10;
                light.useColorTemperature=false;
                light.color=Color.red;
                light.intensity=2;
                Bind();
                source.transform.position=new Vector3(-3,5,2);
                Bind();
                Check(field.GetVector("_KeyPosition")==new Vector4(-3,2,5,.01f) &&
                      field.GetVector("_KeyShadow")==new Vector4(1.2f,.75f,.25f,0) &&
                      Mathf.Approximately(field.GetVector("_KeyColor").x,2),"Point light missed its range, movement or color");
                light.type=LightType.Spot;
                light.spotAngle=60;
                light.innerSpotAngle=40;
                source.transform.rotation=Quaternion.Euler(90,0,0);
                Bind();
                Check(field.GetVector("_KeyCone")==new Vector4(0,0,-1,Mathf.Cos(Mathf.PI/6)) &&
                      field.GetVector("_KeyShadow").w>0,"Spot cone missed its target on the wall");
                light.type=LightType.Directional;
                Bind();
                Check(field.GetVector("_KeyPosition")==new Vector4(0,0,1,0),"Sun direction depends on position");
                light.enabled=false;
                Bind();
                Check((Vector3)field.GetVector("_KeyColor")==Vector3.zero && field.GetVector("_KeyShadow").y==0,
                    "Disabled light left direct illumination or shadows");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(field);
            }
        }

        static void CheckStudio()
        {
            var shader=Shader.Find("Hidden/Gellu/Studio");
            Check(shader && !ShaderUtil.ShaderHasError(shader),"Preview shader has errors");
            var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var obj=EditorUtility.CreateGameObjectWithHideFlags("Preview test",HideFlags.HideAndDontSave,
                typeof(Camera),typeof(GelluGame));
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,scene);
                CheckFinishLight(shader,scene);
                var game=obj.GetComponent<GelluGame>();
                SplatChecks.CheckSignature(game);
                var list=new PresetList();
                int slot=list.Add("First",GelluPresets.Capture(game,true));
                game.bodyShape.legs.overallLength=1.3f;
                list[slot].name="Tall";
                list[slot].data=GelluPresets.Capture(game,true);
                var copy=JsonUtility.FromJson<PresetList>(JsonUtility.ToJson(list));
                Check(copy.NameTaken("tall") && !copy.NameTaken("First"),"Preset rename failed");
                game.internalFlow.sheddingVariation=.25f;
                game.internalFlow.strandThickness=1.5f;
                game.internalFlow.strandElasticity=.75f;
                game.internalFlow.pigmentDepth=.125f;
                game.internalFlow.currentFold=.25f;
                game.internalFlow.surfaceTension=.5f;
                game.internalFlow.cutWave=.75f;
                game.internalFlow.regrowthPull=1.25f;
                game.internalFlow.fragmentVariation=1.5f;
                game.internalFlow.satellites=1.75f;
                game.flexAmount=0;
                game.movementResponse=new MovementResponse {
                    armBend=.5f,legBend=.75f,headLag=1.25f,torsoBend=1.5f,followThrough=.625f,damping=1.125f
                };
                game.goopLayers=new GoopLayers {
                    thickness=.75f,growTime=1.25f,edgeRoll=1.5f,drift=.5f,secondInk=Color.cyan,
                    inertia=1.375f,cutCurl=.625f,pickupResponse=1.25f,finalSplatSpread=1.5f
                };
                var fluid=GelluPresets.Capture(game,false);
                game.internalFlow=new InnerFlow();
                game.goopLayers=new GoopLayers {thickness=.5f,inertia=0,cutCurl=0,pickupResponse=0,finalSplatSpread=.25f};
                game.flexAmount=.0625f;
                game.movementResponse=new MovementResponse {armBend=1.25f};
                game.bounce=.4f;
                game.bodyShape.legs.overallLength=1;
                game.obstacleMaterials.glow=.25f;
                game.obstacleMaterials.wallThickness=.75f;
                using(var so=new SerializedObject(game))
                {
                    void Load(bool body,string data)
                    {
                        so.Update();
                        GelluPresets.Apply(so,body,data);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        Check(game.obstacleMaterials.glow==.25f && game.obstacleMaterials.wallThickness==.75f,
                            "Preset changed the obstacle materials");
                    }
                    Load(true,copy[slot].data);
                    Check(game.bounce==.4f && game.bodyShape.legs.overallLength==1.3f,"Body preset changed liquid");
                    Check(game.flexAmount==.0625f && game.movementResponse.armBend==1.25f,"Body preset changed movement");
                    Check(game.goopLayers.thickness==.5f && game.goopLayers.inertia==0 &&
                        game.goopLayers.cutCurl==0 && game.goopLayers.pickupResponse==0 &&
                        game.goopLayers.finalSplatSpread==.25f,"Body preset changed goop layers");
                    Load(false,"{\"internalFlow\":{\"strength\":0.5}}");
                    Check(game.goopLayers.thickness==new GoopLayers().thickness && game.goopLayers.growTime>0,
                        "Legacy liquid preset lost layer defaults");
                    Check(game.flexAmount==.0625f && game.movementResponse.armBend==1,
                        "Legacy liquid preset changed scene flex or lost movement defaults");
                    Check(game.internalFlow.strength==.5f && game.internalFlow.strandThickness==1 &&
                        game.internalFlow.strandElasticity==1 && game.internalFlow.sheddingVariation>0,
                        "Old liquid preset lost its settings or disabled new effects");
                    var old=game.internalFlow;
                    Check(old.pigmentDepth==1 && old.currentFold==1 && old.surfaceTension==1 &&
                        old.cutWave==1 && old.regrowthPull==1 && old.fragmentVariation==1 && old.satellites==1,
                        "Old liquid preset lost the defaults for pigment, pressure or fragments");
                    Load(false,"{\"goopLayers\":{\"thickness\":0.75}}");
                    Check(game.goopLayers.thickness==.75f && game.goopLayers.inertia==1 &&
                        game.goopLayers.cutCurl==1 && game.goopLayers.pickupResponse==1 && game.goopLayers.finalSplatSpread==1,
                        "Existing goop layer preset lost its thickness or disabled new responses");
                    Load(false,fluid);
                    var layers=game.goopLayers;
                    Check(layers.thickness==.75f && layers.growTime==1.25f && layers.edgeRoll==1.5f &&
                        layers.drift==.5f && layers.secondInk==Color.cyan,"Liquid preset lost layer settings");
                    Check(layers.inertia==1.375f && layers.cutCurl==.625f && layers.pickupResponse==1.25f &&
                        layers.finalSplatSpread==1.5f,
                        "Liquid preset lost layer responses");
                    var response=game.movementResponse;
                    Check(game.flexAmount==0 && response.armBend==.5f && response.legBend==.75f &&
                        response.headLag==1.25f && response.torsoBend==1.5f && response.followThrough==.625f &&
                        response.damping==1.125f,"Liquid preset lost disabled flex or movement tuning");
                    Check(game.bounce==1 && game.bodyShape.legs.overallLength==1.3f,"Liquid preset changed body");
                    Check(game.internalFlow.sheddingVariation==.25f && game.internalFlow.strandThickness==1.5f &&
                        game.internalFlow.strandElasticity==.75f,"Lost shedding or strand settings in liquid preset");
                    var loaded=game.internalFlow;
                    Check(loaded.pigmentDepth==.125f && loaded.currentFold==.25f && loaded.surfaceTension==.5f &&
                        loaded.cutWave==.75f && loaded.regrowthPull==1.25f && loaded.fragmentVariation==1.5f &&
                        loaded.satellites==1.75f,"Lost pigment, pressure or fragment settings in liquid preset");
                }
                using(var studio=new GelluStudio(Pose.Straight))
                {
                    game.flexAmount=.035f;
                    RenderTexture Draw(Vector3 angle=default,float dt=.05f) => studio.Draw(game,dt,angle,1,96,96);
                    Check(Draw().IsCreated(),"No Edit Mode preview");
                    Check(!studio.CollectAt(Vector2.zero,17) && studio.Score==100,"A background click added paint");
                    Check(studio.CollectAt(new Vector2(.5f,.5f),17),"Missed a pickup on the torso");
                    Draw();
                    studio.Collect(17);
                    Draw();
                    Check(Mathf.Abs(studio.Score-134)<.001f && game.startingGoop==100,"Preview pickup changed scene data or lost goop");
                    studio.ResetGoop();
                    Draw(dt:0);
                    Check(studio.Score==100 && !studio.CutActive,"Preview reset retained a pickup");
                    studio.SetMotion(PreviewMotion.Drag);
                    studio.Drag(Vector2.right*.1f);
                    Draw();
                    Check(studio.Position.x>0,"Preview drag did not move right");
                    studio.SetMotion(PreviewMotion.Auto);
                    Draw();
                    var position=studio.Position;
                    Draw(dt:0);
                    Check(studio.Position==position,"Paused preview kept moving");
                    Draw();
                    Check(studio.Position!=position,"Automatic preview failed to resume");
                    studio.SetMotion(PreviewMotion.Still);
                    Draw();
                    Check(studio.Position==Vector2.zero,"Still preview did not recenter");
                    studio.Cut();
                    Draw(new Vector3(10,55,15));
                    Check(studio.CutActive,"Test cut did not remove paint");
                    studio.Regrow();
                    for(int i=0;i<30;i++) Draw();
                    Check(!studio.CutActive && game.startingGoop==100,"Preview regrowth failed or changed scene data");
                    studio.SetView(PreviewView.Perspective);
                    studio.SetMotion(PreviewMotion.Auto);
                    Draw();
                    var progress=studio.Progress;
                    var point=studio.Position;
                    var score=studio.Score;
                    studio.SetView(PreviewView.Orthographic);
                    Draw(dt:0);
                    studio.SetView(PreviewView.Perspective);
                    Draw(dt:0);
                    Check(progress>0 && progress==studio.Progress && point==studio.Position && score==studio.Score,
                        "Switching lenses changed the paused flight");
                    studio.SetMotion(PreviewMotion.Drag);
                    Check(studio.Position==point,"Taking over Auto snapped Gellu to the center");
                    var drag=new Vector2(.05f,-.02f);
                    studio.Drag(drag);
                    Draw(dt:0);
                    var dragged=point+drag*(2*FlightCamera.HalfHeight(1));
                    Check(studio.Position==dragged && studio.Progress==progress && studio.Score==score,
                        "Paused drag missed the pointer or advanced the flight");
                    studio.SetView(PreviewView.Orthographic);
                    Draw(dt:0);
                    Check(studio.Position==dragged,"Switching lenses lost or repeated the drag");
                    studio.Drag(-drag);
                    Draw(dt:0);
                    Check(studio.Position==point && studio.Progress==progress,"Paused orthographic drag failed");
                    Draw();
                    Check(studio.Progress>progress && studio.Score==score && studio.Position==point,
                        "Preview did not resume cleanly");
                    progress=studio.Progress;
                    studio.TestSplat();
                    Draw(dt:.32f);
                    Check(studio.Printing && !studio.CanPlacePickup && studio.Position==point &&
                        studio.Progress==progress && studio.Score==score,"Final print changed the run");
                    studio.Collect(17);
                    Draw(dt:.5f);
                    studio.TestSplat();
                    Draw(dt:.5f);
                    Check(Mathf.Abs(studio.Score-score-17)<.001f && studio.Progress==progress,
                        "Replaying a partial coat changed the score or the flight");
                    studio.EndSplat();
                    Draw(dt:0);
                    Check(!studio.Printing && studio.CanPlacePickup && studio.Progress==progress &&
                        studio.Position==point,"Back did not restore the live preview");
                    studio.SetView(PreviewView.Perspective);
                    foreach(var kind in new[]{Gate.Outline,Gate.Solid,Gate.Pickup})
                    {
                        var target=studio.TestPass(game,kind);
                        var angle=Vector3.forward*target.angle;
                        float before=studio.Score;
                        Draw(angle,0);
                        Check(studio.Position==target.center && studio.Progress>.5f,"Pass replay missed its approach");
                        for(int i=0;i<10;i++) Draw(angle);
                        Check(studio.Progress<.1f && studio.Score==before,"Pass replay changed the score or missed contact");
                    }
                    studio.ResetGoop();
                    var hit=studio.TestPass(game,Gate.Solid,true);
                    for(int i=0;i<10;i++) Draw(Vector3.forward*hit.angle);
                    Check(studio.CutActive && studio.Score<game.startingGoop,"Wall hit replay did not leave paint");
                    studio.SetView(PreviewView.Body);
                    Draw(dt:0);
                    Check(studio.Position==Vector2.zero,"Body view kept the flight offset");
                }
                CheckFlightCamera(obj.GetComponent<Camera>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(obj);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void CheckFlightCamera(Camera camera)
        {
            var surface=EditorUtility.CreateGameObjectWithHideFlags("Flight test",HideFlags.HideAndDontSave);
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(surface,camera.gameObject.scene);
                camera.transform.rotation=surface.transform.rotation=Quaternion.Euler(90,0,0);
                var lens=new FlightCamera();
                foreach(float aspect in new[]{16f/9,4f/3,9f/16})
                {
                    camera.aspect=aspect;
                    float half=FlightCamera.HalfHeight(aspect);
                    // The same off-center point should cover the same pixel
                    // at impact, including after switching back to ortho.
                    foreach(float fov in new[]{25f,40f,70f,0f})
                    {
                        bool hybrid=fov>0;
                        if(hybrid) lens.fieldOfView=fov;
                        lens.Apply(camera,surface.transform,half,hybrid);
                        var corner=surface.transform.TransformPoint(new Vector3(.5f,.5f,0));
                        Vector2 edge=camera.WorldToViewportPoint(corner);
                        Check(camera.orthographic!=hybrid && (edge-Vector2.one).sqrMagnitude<1e-8f,
                            "The flight camera cropped or undersized the field");
                        var point=new Vector3(2,0,-1);
                        Vector2 expected=new Vector2(1/aspect,-.5f)/half;
                        Vector2 Project(Vector3 p) => (Vector2)camera.WorldToViewportPoint(p)-Vector2.one*.5f;
                        Check((Project(point)-expected).sqrMagnitude<1e-8f,"Camera changed alignment at impact");
                        if(!hybrid) continue;
                        point.y=-13*lens.tunnelDepth;
                        Check((Project(point)-expected*lens.Scale(half,1)).sqrMagnitude<1e-8f,
                            "The tunnel does not match the camera projection");
                        point.y=13*lens.tunnelDepth*.25f;
                        Check((Project(point)-expected*lens.Scale(half,-.25f)).sqrMagnitude<1e-8f,
                            "The departing plane does not match the camera projection");
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(surface); }
        }

        static void CheckShedding(Material field,Goop goop,Silhouette rig,Texture2D cells)
        {
            var liquid=new LiquidMotion(6392);
            void Tick(float rate)
            {
                liquid.Step(.05f,rig,goop,default,0,default,0,1,rate,true);
                liquid.Bind(field,Color.yellow,1,1,true);
            }
            void Empty()
            {
                Check(field.GetFloat("_DentCount")==0,"Surface dent did not settle");
                foreach(var drop in field.GetVectorArray("_Drops"))
                    Check(drop==Vector4.zero,"Unexpected active drop");
                foreach(var stem in field.GetVectorArray("_Stems"))
                    Check(stem.z==0,"Unexpected active stem");
            }
            goop.Raster(rig,cells);
            liquid.Reset();
            // Follow a single bud through release and contraction regardless of its start time.
            int slot=-1;
            for(int i=0;i<25 && slot<0;i++)
            {
                Tick(1);
                slot=Array.FindIndex(field.GetVectorArray("_Drops"),d=>d.w<0 && d.z>0);
            }
            Check(slot>=0 && Array.Exists(field.GetVectorArray("_Stems"),s=>s.z==slot+1),"Missing attached bud");
            float released=0, releasePhase=0;
            bool shrank=false, pulled=false, rebounded=false;
            for(int i=0;i<45;i++)
            {
                Tick(0);
                var drop=field.GetVectorArray("_Drops")[slot];
                if(field.GetFloat("_DentCount")>0)
                {
                    var height=field.GetVectorArray("_Dents")[0].w;
                    if(drop.w<0 && height<0) pulled=true;
                    if(released>0 && height>0) rebounded=true;
                }
                if(drop.w<0 || drop.z<=0) continue;
                if(released==0)
                {
                    released=drop.z;
                    releasePhase=field.GetVector("_DyeFlow").x;
                }
                Check(releasePhase>0 && field.GetVectorArray("_DropFlow")[slot].x==releasePhase,
                    "Detached drop lost the pigment it carried at release");
                if(drop.z<released*.5f) shrank=true;
            }
            Check(pulled && rebounded,"Growing drop did not draw in and release the local skin");
            Check(shrank,"Drop failed to pinch free and shrink");
            Empty();

            // Count new attachments by drop slot so two overlapping stems count separately.
            var stems=new System.Collections.Generic.List<Vector4>(2);
            foreach(float variation in new[]{0f,1f})
            {
                liquid.Interior.sheddingVariation=variation;
                liquid.Reset();
                int active=0, last=-1, count=0, shortest=int.MaxValue, longest=0;
                bool core=false, limb=false, front=false, edge=false;
                for(int i=0;i<(variation==0 ? 120 : 640);i++)
                {
                    Tick(1);
                    int next=0;
                    field.GetVectorArray("_Stems",stems);
                    foreach(var stem in stems)
                    {
                        if(stem.z==0) continue;
                        int bit=1<<(int)stem.z;
                        next|=bit;
                        if((active&bit)!=0) continue;
                        if(last>=0)
                        {
                            shortest=Math.Min(shortest,i-last);
                            longest=Math.Max(longest,i-last);
                        }
                        last=i;
                        count++;
                        core|=Mathf.Abs(stem.x)<.4f && stem.y>-.35f;
                        limb|=Mathf.Abs(stem.x)>.6f || stem.y<-.65f;
                        front|=stem.w>0;
                        edge|=stem.w==0;
                    }
                    active=next;
                }
                if(variation==0) Check(count>=5 && shortest>=19 && longest<=21,"Uneven fixed shedding rate");
                else
                {
                    Check(count>=12 && longest-shortest>5,"No variation in intervals between drops");
                    Check(core && limb && front && edge,"Shed origins missed the core, limbs, front or edge");
                }
            }
            Check(goop.Score==100 && goop.Lost==0,"Shedding damaged the body");
            liquid.Reset();
            Tick(0);
            Empty();
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.16f,2);
            goop.Evaluate(rig,Vector2.right*6,0,wall,true);
            goop.Raster(rig,cells);
            for(int i=0;i<30;i++) { Tick(3); Empty(); }
            goop.Reset();
        }

        static void CheckLayerContact(Texture2D cells)
        {
            var rig=new Silhouette();
            var paint=new Goop();
            paint.Reset(125);
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.16f,2);
            foreach(int limb in new[]{0,3})
            {
                // Drain the previous coat, then pay the repair cost exactly.
                paint.Evaluate(rig,Vector2.right*6,0,wall,true);
                paint.AdvanceCoating(1);
                paint.Collect(100-paint.Score);
                paint.Regrow(1);
                var tip=rig.bones[Silhouette.TipIndex(limb)];
                var pickup=new Target(Gate.Pickup,Pose.Spread,tip.z,tip.w,0,0,1);
                paint.Evaluate(rig,default,0,pickup,true);
                Check(paint.TouchingPickup,"Missed pickup at a restored tip");
                paint.Collect(25,true);
                paint.AdvanceCoating(.25f);
                paint.Raster(rig,cells);
                var sample=cells.GetPixelBilinear(.5f+tip.z/Goop.Span,.5f+tip.w/Goop.Span);
                Check(sample.r>.2f && sample.g/sample.r<.02f,"Coat failed to start at the new pickup");
            }
            var motion=new LiquidMotion(482);
            motion.Reset();
            float score=paint.Score, reserve=paint.Paint;
            for(int i=0;i<20;i++)
            {
                var step=i<10 ? Vector2.right*.4f : Vector2.zero;
                motion.Step(.05f,rig,paint,default,0,step,0,1,0,false);
            }
            Check(paint.Score==score && paint.Paint==reserve && paint.Lost==0,
                "Layer slosh changed the pickup budget");
        }

        static void CheckObstacleMaterials(Material field)
        {
            var finish=new ObstacleMaterials {
                neonColor=new Color(.5f,.125f,1), glow=1.25f, glassReflection=.75f,
                porcelainColor=new Color(1,.875f,.625f), glaze=.5f, wallThickness=.625f, bevel=.125f
            };
            FlightPath.BindGate(field,new Silhouette(),new Target(Gate.Echo,Pose.Squat,1,0,30,.25f,1),.5f,1);
            var rules=field.GetVector("_Rules");
            var target=field.GetVector("_Hole");
            finish.Bind(field);
            Vector4 gas=finish.neonColor.linear, wall=finish.porcelainColor.linear;
            gas.w=finish.glow;
            wall.w=finish.glaze;
            Check(field.GetVector("_Neon")==gas && field.GetVector("_Enamel")==wall &&
                field.GetVector("_FinishParams")==new Vector4(.75f,.625f,.125f,1),"Incorrect obstacle shader parameters");
            Check(field.GetVector("_PickupLook")==Vector4.one,"Default pickup settings changed");
            var flow=field.GetVector("_PickupFlow");
            Check(flow.x==1 && flow.y==1 && flow.z==0 && flow.w>=0 && flow.w<1,"Incorrect default pickup flow");
            finish.pickupSize=1.25f;
            finish.pickupMotion=.75f;
            finish.pickupSpeed=1.5f;
            finish.iridescence=.625f;
            finish.motionVariation=.375f;
            finish.colorSwirl=1.25f;
            finish.Bind(field,4,37);
            Check(field.GetVector("_PickupLook")==new Vector4(1.25f,.75f,1.5f,.625f),"Incorrect pickup shader parameters");
            flow=field.GetVector("_PickupFlow");
            Check(flow.x==.375f && flow.y==1.25f && flow.z==4 && flow.w>=0 && flow.w<1,"Incorrect pickup flow parameters");
            finish.Bind(field,5,37);
            Check(field.GetVector("_PickupFlow")==new Vector4(.375f,1.25f,5,flow.w),"Pickup seed changed on crossing");
            finish.Bind(field,5,83);
            Check(field.GetVector("_PickupFlow").w!=flow.w,"Pickup flow ignored the course seed");
            finish.pickupSpeed=0;
            finish.motionVariation=finish.colorSwirl=0;
            finish.foregroundBlur=0;
            finish.Bind(field,5,37);
            Check(field.GetVector("_PickupFlow")==new Vector4(0,0,5,flow.w),"Disabling variation or swirl changed pickup identity");
            Check(field.GetVector("_PickupLook")==new Vector4(1.25f,.75f,0,.625f),"Freezing pickups changed their appearance settings");
            Check(field.GetVector("_FinishParams").w==0,"Foreground blur could not be disabled");
            Check(field.GetVector("_Hole")==target,"Obstacle materials moved the pickup target");
            Check(field.GetVector("_Rules")==rules,"Obstacle materials changed the cutting bands");
        }

        static void CheckGuidance(Material field)
        {
            var colors=new ObstacleMaterials();
            var route=Course.Create(37);
            var seen=new System.Collections.Generic.HashSet<Vector4>();
            Vector4 ColorAt(int i)
            {
                colors.Bind(field,i,37,route);
                return field.GetVector("_Neon");
            }
            var previous=ColorAt(0);
            seen.Add(previous);
            for(int i=1;i<route.Length;i++)
            {
                var next=field.GetVectorArray("_NeonPanels")[0];
                var current=ColorAt(i);
                Check(current==next && field.GetVectorArray("_NeonPanels")[3]==previous,
                      "A neon changed color between distant, active and passing slots");
                if(route[i-1].kind==Gate.Solid)
                    Check(seen.Add(current),"Default neon repeated across sections");
                else Check(current==previous,"A non-solid gate changed the section color");
                previous=current;
            }
            var lens=new FlightCamera();
            var contact=CleanPass.Sample(route[3],0,false,true,lens);
            colors.Bind(field,3,37,route,contact);
            var pulse=field.GetVector("_PassLight");
            Check(pulse==field.GetVectorArray("_NeonPanels")[3] && pulse!=field.GetVector("_Neon"),
                "Flash borrowed the new section's neon");
            colors.discharge=colors.passRebound=colors.tunnelWave=0;
            colors.Bind(field,3,37,route,CleanPass.Sample(route[3],.16f,false,true,lens));
            var motion=field.GetVector("_PassMotion");
            Check(field.GetVector("_PassLight").w==0 && motion.x==0 && motion.y==0 && motion.w==0,
                "Pass feedback controls did not switch off");
            colors.neonSectionColors=Array.Empty<Color>();
            Check(ColorAt(1)==ColorAt(8),"Empty section list lost the opening neon");

            using var canvas=new LiquidCanvas(field);
            var shape=new Silhouette();
            var target=route[0];
            Vector4 Bind(float t,bool aligned=false,float practice=-1)
            {
                FlightPath.BindGate(field,shape,target,t,1);
                canvas.BindGuide(shape,target,t,aligned,practice);
                return field.GetVector("_Guide");
            }
            float full=Bind(.5f).z;
            var map=(Texture2D)field.GetTexture("_GuideMap");
            uint revision=map.updateCount;
            Check(full>0 && Bind(0).z==0 && Bind(1).z==0,"Guide must start and finish at zero width");
            Check(Bind(.025f).z>0 && Bind(.025f).z<full && Bind(.98f).z>0 && Bind(.98f).z<full,
                  "Guide skipped the opening or closing stroke animation");
            Check(Bind(1,false,1).z==full && Bind(.5f,true).w==1 && Bind(.5f).w==0,
                  "Stationary or aligned guide lost its feedback");
            target.angle=57;
            target.center=Vector2.one;
            Bind(.5f);
            Check(map.updateCount==revision,"Moving or rotating the guide rebuilt its local contour");
            target.clearance+=.03f;
            Bind(.5f);
            Check(map.updateCount!=revision,"Guide did not follow a clearance edit");
        }

        static void CheckPlaneCrossing(Material field)
        {
            var route=Course.Create(37);
            var lens=new FlightCamera();
            var path=new FlightPath();
            float half=FlightCamera.HalfHeight(16f/9);
            int first=Array.FindIndex(route,g=>g.bend!=Vector2.zero);
            float Departing() => field.GetVectorArray("_Panels")[3].x;
            void Bind(int index,float progress,int start=0) => path.Bind(field,lens,half,route,index,progress,1,start);
            Bind(first,0,first);
            Check(Departing()<0,"Preview started with a wall from before the first bend");
            path.Step(.1f,Vector2.one,Vector2.right,route[first].bend);
            Bind(first,1);
            var contact=field.GetVectorArray("_GateFrames")[0];
            Bind(first+1,0,first);
            Check(Departing()==(int)route[first].kind && field.GetVector("_ExitFrame")==contact,
                "Crossing changed the plane or its transform");

            // Sample the first off-center wall at equal time intervals after
            // its initial stretch and recoil. Only the departing hole grows.
            int wall=Array.FindIndex(route,g=>g.kind==Gate.Solid);
            float Expansion(float seconds)
            {
                Bind(wall+1,seconds/route[wall+1].seconds);
                return field.GetVectorArray("_Panels")[3].w;
            }
            Bind(wall,1);
            var wallFrame=field.GetVectorArray("_GateFrames")[0];
            Check(Expansion(0)==0 && Departing()==(int)Gate.Solid && field.GetVector("_ExitFrame")==wallFrame &&
                  field.GetVectorArray("_Panels")[3].z==route[wall].clearance,"Wall opening changed at contact");
            float stretch=Expansion(.10f), recoil=Expansion(.175f);
            Check(stretch>recoil && recoil>=0,"Wall opening lost its initial elastic rebound");
            float a=Expansion(.28f), b=Expansion(.43f), c=Expansion(.58f), d=Expansion(.73f);
            Check(b>a && c-b>b-a && d-c>c-b,"Wall opening did not accelerate outward");
            Check(Expansion(.90f)>=10,"Wall opening left porcelain at the corners");
            Bind(wall+2,.25f);
            Check(field.GetVectorArray("_Panels")[3].w==0,"Neon inherited the wall expansion");
            Check(Expansion(route[wall+1].seconds)==0 && Departing()<0,"An inactive wall kept expanding");

            // A distant divider has the same depth and bank on the frame
            // it first becomes a fully drawn obstacle.
            int divider=Array.FindIndex(route,first+4,g=>g.kind==Gate.Solid);
            Bind(divider-4,1);
            var horizon=field.GetVector("_TunnelEnd");
            var range=field.GetVector("_TunnelRange");
            Bind(divider-3,0);
            Check(range.x==13*lens.tunnelDepth && range.y==4 &&
                  horizon==field.GetVectorArray("_GateFrames")[3],"Tunnel depth jumped as a divider came into view");
            int pickups=Array.FindIndex(route,first,g=>g.kind==Gate.Pickup);
            Bind(pickups,1);
            var turn=field.GetVectorArray("_GateFrames");
            Check(turn.Length>=6 && field.GetVector("_TunnelRange").y==6,"Missing sections on a long turn");
            Bind(pickups+1,0);
            Check(Departing()==(int)Gate.Pickup && field.GetVector("_ExitFrame")==turn[0] &&
                  field.GetVectorArray("_Panels")[3].w==0,"Pickup lost its plane at contact");
            Check(turn[5]==field.GetVectorArray("_GateFrames")[4],"Tunnel bend changed at a pickup");

            var skin=new Goop();
            var catchPoint=new PickupCrossing();
            var center=route[pickups].center;
            skin.Evaluate(new Silhouette(Pose.Spread),center+Vector2.right*.1f,90,route[pickups]);
            Check(catchPoint.Capture(skin,route[pickups],0)==17,"Missing rotated pickup");
            catchPoint.Bind(field,skin,0,new Vector4(center.x+.1f,center.y,0,1));
            Check(Vector2.Distance((Vector2)field.GetVector("_Intake"),Vector2.up*.1f)<.0001f,
                "Pickup jumped from the center of its plane at contact");

            // Inverse magnification is linear in track distance, even when
            // the times to the next two gates differ or the camera banks.
            foreach(float duration in new[]{1f,4f})
            {
                route[first+1].seconds=duration;
                Bind(first+1,.25f,first);
                var exit=field.GetVector("_ExitFrame");
                var next=field.GetVectorArray("_GateFrames")[0];
                float Inverse(Vector4 frame) => new Vector2(frame.z,frame.w).magnitude;
                float travel=.25f*13*lens.tunnelDepth/lens.Distance(half);
                Check(Mathf.Abs(field.GetVector("_Flight").w-travel)<1e-5f &&
                      Mathf.Abs(Inverse(exit)-(1-travel))<1e-5f && Mathf.Abs(Inverse(next)-(1+3*travel))<1e-5f,
                      "The passed plane moved independently of the next one");
            }
            lens.fieldOfView=70;
            lens.tunnelDepth=2;
            Bind(first+1,.3f);
            Check(Departing()<0,"Rendered a plane behind the eye");
            lens.fieldOfView=25;
            lens.tunnelDepth=.4f;
            Bind(first+1,1);
            Check(Departing()<0,"Kept a foreground plane through a second crossing");
            path.Bind(field,lens,half,null,first,0,1);
            Check(Departing()<0 && field.GetVector("_Flight").w<0,"Practice inherited a moving obstacle");
            Check(field.GetVector("_TunnelRange")==new Vector4(13*lens.tunnelDepth,2.4f,0,0),
                "Practice kept the course depth or ignored the changed plane spacing");
        }

        static void CheckTunnel(Material field)
        {
            var lights=new TunnelLighting {
                cornerRadius=2,brightness=.75f,glowWidth=1.25f,cycleSeconds=5,distanceFog=.375f,
                cornerShadow=.5f,wallBounce=1.25f,jointShadow=.625f,neonSpill=.875f,bodyReflection=.5f,bodyGloss=1.5f
            };
            var route=Course.Create(37);
            int wall=Array.FindIndex(route,g=>g.kind==Gate.Solid);
            Vector4[] At(int index,float seconds,int seed=37)
            {
                lights.Bind(field,route,index,route[index].kind,seed,seconds);
                return field.GetVectorArray("_TunnelColors");
            }
            var rules=field.GetVector("_Rules");
            var ahead=At(wall-1,0);
            Check(field.GetVector("_TunnelParams")==new Vector4(2,.75f,1.25f,.375f) &&
                  field.GetVector("_TunnelShade")==new Vector4(.5f,1.25f,.625f,.875f),
                  "Tunnel controls missed the shader");
            Check(field.GetVector("_Rules")==rules,"Tunnel lighting changed the cutting bands");
            var near=At(wall,0);
            Vector4 Body() => field.GetVector("_TunnelBody");
            Vector4 Rim() => field.GetVector("_TunnelRim");
            Check((Vector3)Body()==(Vector3)near[0] && Body().w==.5f && Rim().w==1.5f,
                  "Gellu missed the current room or the separate surface controls");
            lights.Bind(field,route,wall,Gate.Solid,37,0,1);
            var front=Body();
            var edge=Rim();
            Check(Vector3.Distance(edge,near[1])<Vector3.Distance(front,near[1]) &&
                  (Vector3)edge!=(Vector3)near[1] && (Vector3)front!=(Vector3)near[0],
                  "The wet edge should pick up the next room before the front");
            var past=At(wall+1,0);
            Check(Body()==front && Rim()==edge,"Body lighting popped at a solid divider");
            lights.Bind(field,route,wall+1,route[wall+1].kind,37,0,.5f);
            Check((Vector3)Body()==(Vector3)past[0] && (Vector3)Rim()==(Vector3)past[0],
                  "Previous tunnel light stayed on the player");
            lights.Bind(field,route,wall+1,route[wall+1].kind,37,0,0,wall+1);
            Check((Vector3)Body()==(Vector3)past[0],"Studio began with light from a skipped wall");
            Check(ahead[0]==near[0] && ahead[2]==near[1] && past[5]==near[0] && past[0]==near[1],
                "Tunnel color jumped as a divider moved between camera slots");
            Check(past[0]==past[4],"An outline or pickup split the long tunnel section");
            Check(near[0]!=near[1] && At(wall,lights.cycleSeconds)[0]!=near[0],
                "The tunnel lost its section contrast or palette cycle");
            var paused=At(wall,3);
            At(wall,3,83);
            var replay=At(wall,3);
            Check(replay[0]==paused[0] && replay[1]==paused[1],"Replaying a seed changed the paused tunnel");
            lights.cycleSeconds=0;
            Check(At(wall,15)[0]==near[0],"Zero cycle time failed to hold the initial color");

            lights.palette=new[]{new Color(.5f,.25f,.75f)};
            lights.Bind(field,null,0,Gate.Solid,37,1);
            var practice=field.GetVectorArray("_TunnelColors");
            Vector4 tint=lights.palette[0].linear;
            Check((Vector3)practice[0]==(Vector3)tint && practice[0]==practice[1],
                "Practice ignored a one-color tunnel palette");
            Check((Vector3)Body()==(Vector3)tint && (Vector3)Rim()==(Vector3)tint,
                  "Practice lost the reflected swatch");
            lights.bodyGloss=0;
            lights.Bind(field,null,0,Gate.Outline,37,0);
            Check(Body().w==.5f && Rim().w==0 && (Vector3)Body()==(Vector3)tint,
                  "Disabling the wet highlights changed the diffuse light");
            lights.brightness=0;
            lights.Bind(field,null,0,Gate.Outline,37,0);
            Check(Body().w==.5f && field.GetVector("_TunnelParams").y==0,
                  "Dimming the walls switched Gellu back to studio lighting");
            lights.bodyReflection=0;
            lights.Bind(field,null,0,Gate.Outline,37,0);
            Check(Body().w==0 && field.GetVectorArray("_TunnelColors")[0]==practice[0],
                  "Disabling body reflection changed the room");
            lights.palette=Array.Empty<Color>();
            lights.Bind(field,null,0,Gate.Outline,37,0);
            Check(((Vector3)field.GetVectorArray("_TunnelColors")[0]).sqrMagnitude>0,
                "An empty palette left practice without tunnel lighting");
        }

        static void CheckFinalPrint(Material field)
        {
            var paint=new Goop();
            var rig=new Silhouette();
            var flow=new InnerFlow();
            using var canvas=new LiquidCanvas(field);
            var type=field.GetTexture("_GelluType") as Texture2D;
            Check(type && type.width==2048 && type.height==512 && type.format==TextureFormat.R16 &&
                  type.wrapMode==TextureWrapMode.Clamp && type.filterMode==FilterMode.Bilinear,
                  "Missing finish lettering or invalid distance texture settings");
            Vector4 Print()
            {
                canvas.Draw(paint,rig,flow,0,true);
                canvas.CapturePrint(paint,new Vector4(0,0,1,0),1);
                return field.GetVector("_PrintCore");
            }
            var first=Print();
            Check(first.z>1 && first.w==0,"Base print lost magnification or gained a coat");
            var still=field.GetVectorArray("_PrintJets");
            canvas.CapturePrint(paint,new Vector4(0,0,1,0),1,Vector2.right);
            var moving=field.GetVectorArray("_PrintJets");
            float deflection=0;
            for(int i=0;i<still.Length;i++)
            {
                Check(still[i].x==moving[i].x && still[i].y==moving[i].y,
                    "Moving the print detached its spray from the captured pose");
                deflection+=moving[i].z-still[i].z;
            }
            Check(deflection>0,"Incoming motion did not carry any paint forward");
            var distances=field.GetTexture("_PrintDistance") as Texture2D;
            Check(distances && distances.GetPixelBilinear(.5f,.5f).r<-.1f &&
                distances.GetPixelBilinear(.95f,.95f).r>1,"Missing volume or distance beyond the print");
            int tip=Silhouette.TipIndex(0);
            var hand=rig.bones[tip];
            float AtHand() => distances.GetPixelBilinear(.5f+hand.z/Goop.Span,.5f+hand.w/Goop.Span).r;
            Check(AtHand()<0,"The hand left no impression");
            paint.Evaluate(rig,default,0,new Target(Gate.Solid,Pose.Spread,-.5f,0,0,.1f,1),true);
            int lost=paint.Lost;
            var cut=Print();
            Check(lost>0 && paint.Lost==lost && cut.x<first.x && cut.w==0,
                "Print did not follow the surviving material");
            Check(AtHand()>0,"Severed hand remained in the distance texture");
            paint.Reset(200);
            Check(Print().w==1,"Exact tier added a phantom print");
            float beforeSpread=paint.Score;
            paint.Layers.BindPrint(field,.5f);
            Check(field.GetFloat("_PrintSpread")==1,"Final splat lost its default spread");
            paint.Layers.finalSplatSpread=2;
            paint.Layers.BindPrint(field,.5f);
            Check(field.GetFloat("_PrintSpread")==2,"Paused print did not pick up the new spread");
            Check(field.GetFloat("_PrintTime")==.5f && paint.Score==beforeSpread,
                "Changing spread advanced the clock or changed the paint budget");
            paint.Collect(17);
            Check(Mathf.Abs(Print().w-1.17f)<.0001f,"Print missed an unsettled pickup");
            paint.Reset(707);
            Check(Mathf.Abs(Print().w-6.07f)<.0001f,"Print dropped the last course coat");
        }

        static void CheckLiquid(Shader shader)
        {
            var field=new Material(shader);
            var cells=new Texture2D(Goop.Size,Goop.Size,TextureFormat.RGBA32,false,true);
            try
            {
                Check(field.FindPass("Density")==1 && field.HasProperty("_MainTex"),"Missing liquid filter pass or source");
                Check(field.FindPass("PrintHeight")==2,"Missing game print height pass");
                CheckObstacleMaterials(field);
                CheckGuidance(field);
                CheckPlaneCrossing(field);
                CheckTunnel(field);
                CheckFinalPrint(field);
                CheckLayerContact(cells);
                var goop=new Goop();
                var rig=new Silhouette();
                var liquid=new LiquidMotion();
                void Advance(int frames)
                {
                    for(int i=0;i<frames;i++)
                        liquid.Step(1f/60,rig,goop,Vector2.zero,0,Vector2.zero,0,1,0,true);
                    liquid.Bind(field,Color.yellow,1,1,true);
                }
                CheckShedding(field,goop,rig,cells);
                liquid.Reset();
                goop.Raster(rig,cells);
                Advance(12);
                liquid.ChangePose();
                bool stretched=false, split=false;
                for(int frame=0;frame<10;frame++)
                {
                    rig.Set(Pose.Straight,1f/(10-frame));
                    goop.Raster(rig,cells);
                    Advance(1);
                    var bead=field.GetVectorArray("_Beads")[0];
                    var root=field.GetVectorArray("_Anchors")[0];
                    float gap=Vector2.Distance(bead,root);
                    if(bead.z>0 && gap>.2f && gap<.38f) stretched=true;
                    if(stretched && bead.z>0 && gap>.46f) split=true;
                }
                Advance(36);
                Check(split && field.GetVectorArray("_Beads")[0].w<.1f && goop.Lost==0,
                    "Hand failed to stretch, split and settle without damage");
                rig.Set(Pose.Spread);
                goop.Raster(rig,cells);
                Advance(36);
                var gate=new Target(Gate.Solid,Pose.Spread,-.5f,0,0,.1f,1);
                goop.Evaluate(rig,Vector2.zero,0,gate,true);
                int loss=goop.Lost;
                liquid.Impact(goop.CutPoint,100-goop.Score);
                goop.Raster(rig,cells);
                Advance(3);
                Check(field.GetVectorArray("_Beads")[0].z==0,"Severed hand retained a bead");
                Check(liquid.Rebound>0 && goop.Lost==loss,"Impact did not recoil or changed damage");
                CheckCutRaster(goop,rig,cells);
                using(var canvas=new LiquidCanvas(field))
                {
                    var flow=new InnerFlow();
                    canvas.Draw(goop,rig,flow,.08f,true);
                    var patches=field.GetVectorArray("_Patches");
                    var roots=field.GetVectorArray("_Roots");
                    Check(Array.Exists(roots,r=>r.z>0),"No liquid bridges at impact");
                    var first=Array.Find(roots,r=>r.z>0);
                    Check(Array.Exists(roots,r=>r.z>0 && Mathf.Abs(first.z-r.z)>.002f &&
                        Mathf.Abs(first.w-r.w)>.01f),"Strands have identical widths or pinch times");
                    flow.strandThickness=0;
                    canvas.Draw(goop,rig,flow,0,false);
                    Check(!Array.Exists(field.GetVectorArray("_Roots"),r=>r.z>0),"Zero thickness left a bridge");
                    flow.strandThickness=1;
                    canvas.Draw(goop,rig,flow,.21f,false);
                    var folds=field.GetVectorArray("_Folds");
                    Check(Array.Exists(folds,f=>f.z>.01f) && Array.Exists(folds,f=>f.z<-.01f),
                        "Missing curled or asymmetric fragments");
                    flow.fragmentVariation=0;
                    canvas.Draw(goop,rig,flow,0,false);
                    Check(!Array.Exists(field.GetVectorArray("_Folds"),f=>f.z!=0),"Fragment variation did not turn off");
                    flow.fragmentVariation=1;
                    canvas.Draw(goop,rig,flow,.66f*flow.fragmentLifetime-.21f,false);
                    var smaller=field.GetVectorArray("_Patches");
                    roots=field.GetVectorArray("_Roots");
                    float area=0,remaining=0;
                    for(int i=0;i<goop.Fragments.Count;i++)
                    {
                        Check(roots[i].z==0,"Torn paint still attached after release");
                        // Individual pools can gain area while two fragments merge.
                        area+=patches[i].z*patches[i].z;
                        remaining+=smaller[i].z*smaller[i].z;
                    }
                    Check(remaining>0 && remaining<area,"Detached paint did not shrink");
                }
                liquid.Reset();
                Advance(1);
                foreach(var drop in field.GetVectorArray("_Drops"))
                    Check(drop.z==0,"Drop survived restart");

                // Isolate slosh from the continuing circulation and surface ripples.
                liquid.Interior.circulationSpeed=0;
                liquid.Reset();
                Advance(1);
                var resting=field.GetVectorArray("_Masses")[0];
                float phase=field.GetVector("_DyeFlow").x;
                liquid.ChangePose(Pose.Straight);
                Advance(8);
                Check(field.GetVectorArray("_Masses")[0].y>resting.y+.04f,"No internal pose response");
                Advance(132);
                Check((field.GetVectorArray("_Masses")[0]-resting).magnitude<.002f,"Internal flow did not settle");
                Check(field.GetVector("_DyeFlow").x==phase,"Paused pigment advanced during a pose change");
                liquid.Interior.circulationSpeed=1;
                Advance(30);
                Check(field.GetVector("_DyeFlow").x>phase,"Pigment did not resume with circulation");
                Check(Mathf.Abs(field.GetVectorArray("_Masses")[0].y-resting.y)>.1f &&
                    goop.Lost==loss,"Internal circulation stalled or changed damage");
                CheckPressure(field,goop,rig);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cells);
                UnityEngine.Object.DestroyImmediate(field);
            }
        }

        static void CheckPressure(Material field,Goop goop,Silhouette rig)
        {
            goop.Reset();
            var flow=new InnerFlow {cutWave=.75f,regrowthPull=1.25f};
            var gate=new Target(Gate.Solid,Pose.Spread,-.34f,0,0,.17f,1);
            using(var canvas=new LiquidCanvas(field))
            {
                int lost=goop.Evaluate(rig,default,0,gate,true,canvas.cells);
                canvas.RecordCut();
                goop.Fragments.BindWallSplat(field);
                var pool=field.GetVectorArray("_WallPools")[0];
                canvas.Draw(goop,rig,flow,.06f,true);
                Check(field.GetInt("_WallPoolCount")>0 && pool.z>0 && field.GetVectorArray("_WallPools")[0]==pool,
                    "Porcelain lost its paint as the fragments moved");
                var exchange=field.GetVector("_Exchange");
                var map=field.GetTexture("_PressureMap") as Texture2D;
                Check(map && exchange.x>0 && exchange.y==flow.cutWave && exchange.z==flow.regrowthPull &&
                    Array.Exists(map.GetPixels32(),p=>p.r!=128),"Cut did not excite the pressure map");

                goop.Collect(100-goop.Score+.01f);
                float score=goop.Score;
                int restored=goop.Grow(.25f,1);
                canvas.Draw(goop,rig,flow,.025f,true);
                Check(restored>0 && goop.Lost==lost-restored && Array.Exists(map.GetPixels32(),p=>p.g>0),
                    "Growing paint did not draw from its neighbors");
                goop.Grow(1,1);
                for(int i=0;i<80 && field.GetVector("_Exchange").x>0;i++) canvas.Draw(goop,rig,flow,.05f,i==0);
                Check(field.GetVector("_Exchange").x==0 && goop.Lost==0 && Mathf.Abs(score-goop.Score)<.001f,
                    "Pressure did not settle or consumed gameplay paint");
            }
        }

        static void CheckCutRaster(Goop goop,Silhouette rig,Texture2D cells)
        {
            // Compare the paint coverage itself, independent of lighting and moving pigment.
            var fresh=cells.GetPixels32();
            bool SameCoverage(Color32[] reference)
            {
                goop.Raster(rig,cells);
                var current=cells.GetPixels32();
                for(int i=0;i<current.Length;i++)
                    if(current[i].r!=reference[i].r) return false;
                return true;
            }
            goop.AdvanceCut(.15f,1,.55f);
            Check(!SameCoverage(fresh),"Cut edge did not pull back");
            var pulled=cells.GetPixels32();
            goop.AdvanceCut(.5f,1,.55f);
            Check(!SameCoverage(pulled) && !SameCoverage(fresh),"Cut edge failed to settle into a rounded lip");
            Check(goop.AdvanceCut(0,0,.55f) && SameCoverage(fresh),"Zero recoil changed the cut");
        }

        [MenuItem("Gellu/Build Windows prototype")]
        public static void Build()
        {
            Validate();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{"Assets/Scenes/Gellu.unity"},
                locationPathName="Builds/Windows/Gellu.exe",
                target=BuildTarget.StandaloneWindows64
            });
            Check(report.summary.result==BuildResult.Succeeded,"Windows build failed");
        }
#endif
        static void CheckShape()
        {
            var rig=new Silhouette(Pose.Squat);
            float chest=rig.Distance(new Vector2(0,.55f));
            Check(chest<rig.Distance(new Vector2(0,1.15f)) && chest<rig.Distance(new Vector2(0,-.26f)),
                "Chest should be broader than head and hips");

            // Follow the full pose cycle, including the outswing between poses.
            const float limit=Goop.Span*(.5f-3f/Goop.Size); // Leave space for the raster stamp.
            foreach(Pose pose in new[]{Pose.Spread,Pose.Straight,Pose.Squat})
            for(int steps=10;steps>0;steps--)
            {
                rig.Set(pose,1f/steps);
                for(int limb=0;limb<2;limb++)
                {
                    var right=rig.bones[Silhouette.TipIndex(limb)];
                    var left=rig.bones[Silhouette.TipIndex(limb+2)];
                    Check(right.z>0 && Mathf.Abs(right.z+left.z)<.0001f && Mathf.Abs(right.w-left.w)<.0001f,
                        "Asymmetric or crossed tips");
                    float radius=-rig.Distance(new Vector2(right.z,right.w));
                    Check(radius>0 && Mathf.Max(right.z,Mathf.Abs(right.w))+radius<limit,"Tip outside paint atlas");
                }
            }
        }

        static void CheckProportions()
        {
            var rig=new Silhouette(Pose.Straight);
            var shape=rig.Shape;
            int hand=Silhouette.TipIndex(0), foot=Silhouette.TipIndex(1);
            var arm=rig.bones[hand];
            var leg=rig.bones[foot];
            shape.legs.overallLength=1.3f;
            rig.Set(Pose.Straight);
            Check(rig.bones[foot].w<leg.w-.25f && rig.bones[hand]==arm,"Leg length should extend the legs alone");
            float low=rig.bones[foot].w;
            shape.torso.hipLift=.2f;
            rig.Set(Pose.Straight);
            Check(Mathf.Abs(rig.bones[foot].w-low-.2f)<.0001f && rig.bones[hand]==arm,"Hip lift moved the shoulders or changed leg length");

            var wrist=rig.profiles[hand];
            var ankle=rig.profiles[foot];
            shape.arms.taper=shape.legs.taper=1;
            shape.arms.camber=shape.legs.camber=12;
            rig.Set(Pose.Straight);
            Check(rig.bones[hand].z>arm.z+.1f && rig.bones[foot].z>leg.z+.1f,"Positive camber should open both limbs");
            Check(rig.profiles[hand].x<wrist.x && rig.profiles[foot].x<ankle.x,"Taper did not narrow the wrists and ankles");
            shape.arms.tipTaper=shape.legs.tipTaper=1;
            rig.Set(Pose.Straight);
            Check(rig.profiles[hand].y<wrist.y && rig.profiles[foot].y<ankle.y,"Tip taper did not narrow the hands and feet");

            rig.Shape=shape=new BodyShape();
            rig.Set(Pose.Squat);
            var belly=new Vector2(0,shape.torso.chestHeight-shape.torso.length-.12f);
            float tucked=rig.Distance(belly);
            leg=rig.bones[foot];
            shape.torso.bottomProtrusion=.18f;
            rig.Set(Pose.Squat);
            Check(rig.Distance(belly)<tucked-.05f && rig.bones[foot]==leg,"Torso bottom should extend independently of the legs");
            float hipRoot=rig.profiles[hand+1].x;
            shape.torso.limbCrease=1;
            rig.Set(Pose.Squat);
            Check(rig.profiles[hand+1].x<hipRoot,"Crease did not trim the leg join");
            var waist=new Vector2(.32f,.16f);
            float untapered=rig.Distance(waist);
            shape.torso.taper=1;
            rig.Set(Pose.Squat);
            Check(rig.Distance(waist)>untapered+.025f,"Torso taper did not pull in the waist");
        }

        static void CheckBodyMotion()
        {
            var settings=new MovementResponse();
            var motion=new BodyMotion();
            var rig=new Silhouette(Pose.Straight);
            var rest=new Silhouette(Pose.Straight);
            void CheckNeutral(string message)
            {
                for(int i=0;i<Silhouette.Count;i++)
                    Check(rig.bones[i]==rest.bones[i] && rig.profiles[i]==rest.profiles[i],message);
            }
            void CheckDirection(int sign,string message)
            {
                float chest=sign*(rig.bones[2].x-rest.bones[2].x);
                float crown=sign*(rig.bones[0].x-rest.bones[0].x);
                Check(chest>0 && crown>chest,message+" (torso and head)");
                for(int limb=0;limb<4;limb++)
                {
                    int tip=Silhouette.TipIndex(limb);
                    Check(sign*(rig.bones[tip].z-rest.bones[tip].z)>chest,message+" (limb "+limb+")");
                }
            }

            foreach(int fps in new[]{20,60,120})
            {
                void Move(Vector2 direction,float duration=.1f)
                {
                    for(int i=0;i<Mathf.RoundToInt(duration*fps);i++)
                        motion.Step(1f/fps,direction*(8f/fps),8,settings);
                    rig.Set(Pose.Straight,1,motion.Sample(0,.035f,settings));
                }
                motion.Reset();
                Move(Vector2.right);
                CheckDirection(-1,"Missing acceleration lag");
                int hand=Silhouette.TipIndex(0);
                float launch=rig.bones[hand].z;
                rig.Set(Pose.Straight,1,motion.Sample(0,0,settings));
                CheckNeutral("Zero flex changed the pose");
                Move(Vector2.right,.9f);
                Check(launch<rig.bones[hand].z && rig.bones[2].x<0,"Launch should pull harder than steady travel");
                Move(Vector2.zero);
                CheckDirection(1,"Missing braking follow-through");
                Move(Vector2.zero,1.9f);
                CheckNeutral("Movement failed to settle");
                Move(Vector2.right);
                Move(Vector2.left);
                CheckDirection(1,"Movement failed to reverse");
                motion.Reset();
                Move(Vector2.up);
                Check(rig.bones[0].y<rest.bones[0].y && rig.bones[hand].w<rest.bones[hand].w,
                    "Head or hand did not trail upward motion");
                rig.Set(Pose.Straight,1,motion.Sample(90,.035f,settings));
                CheckDirection(-1,"Lag did not stay in screen space after a quarter turn");
            }

            var longest=ShapeLimit(true);
            longest.torso.chestHeight=.49f;
            longest.torso.hipLift=-.08f;
            longest.legs.tipTaper=-1;
            longest.legs.camber=0;
            longest.legs.tipCurl=-35;
            foreach(var shape in new[]{ShapeLimit(false),ShapeLimit(true),longest})
            foreach(Pose pose in Enum.GetValues(typeof(Pose)))
            for(int angle=0;angle<360;angle+=45)
            {
                rig.Shape=shape;
                rig.Set(pose,1,motion.Sample(angle,.08f,settings));
                for(int i=0;i<Silhouette.Count;i++)
                {
                    var b=rig.bones[i];
                    var r=rig.profiles[i];
                    const float limit=Goop.Span*(.5f-3f/Goop.Size);
                    Check(r.sqrMagnitude<float.PositiveInfinity &&
                        Mathf.Max(Mathf.Abs(b.x),Mathf.Abs(b.y))+r.x<limit &&
                        Mathf.Max(Mathf.Abs(b.z),Mathf.Abs(b.w))+r.y<limit,"Invalid or clipped flexed segment at slider limit");
                }
            }
        }

        static BodyShape ShapeLimit(bool maximum)
        {
            // Derive test values from the actual Inspector sliders.
            var shape=new BodyShape();
            foreach(var group in typeof(BodyShape).GetFields())
            foreach(var field in group.FieldType.GetFields())
            {
                var range=(RangeAttribute)Attribute.GetCustomAttribute(field,typeof(RangeAttribute));
                if(range!=null) field.SetValue(group.GetValue(shape),maximum ? range.max : range.min);
            }
            return shape;
        }

        static void CheckReshape()
        {
            var rig=new Silhouette();
            var g=new Goop();
            void Apply(BodyShape shape)
            {
                rig.Shape=shape;
                rig.Set(Pose.Spread);
                g.Reshape(shape);
            }

            var steep=ShapeLimit(true);
            steep.head=ShapeLimit(false).head; // Change in radius exceeds the head rise.
            var shapes=new[]{ShapeLimit(false),ShapeLimit(true),steep};
            foreach(var shape in shapes)
            {
                Apply(shape);
                foreach(Pose pose in Enum.GetValues(typeof(Pose)))
                {
                    rig.Set(pose);
                    for(int i=0;i<Silhouette.Count;i++)
                    {
                        var b=rig.bones[i];
                        var r=rig.profiles[i];
                        const float limit=Goop.Span*(.5f-3f/Goop.Size);
                        Check(r.sqrMagnitude<float.PositiveInfinity &&
                            Mathf.Max(Mathf.Abs(b.x),Mathf.Abs(b.y))+r.x<limit &&
                            Mathf.Max(Mathf.Abs(b.z),Mathf.Abs(b.w))+r.y<limit,"Invalid or clipped segment at slider limit");
                    }
                    var gate=new Target(Gate.Solid,pose,1,-1,35,.03f,3);
                    Check(g.Evaluate(rig,gate.center,gate.angle,gate)==0 && g.Fit==1,"Reshaped body missed matching gate");
                }
            }

            Apply(new BodyShape());
            g.Reset(200);
            var wall=new Target(Gate.Solid,Pose.Spread,-.48f,0,0,.16f,2);
            int cut=g.Evaluate(rig,default,0,wall,true);
            float score=g.Score, paint=g.Paint;
            foreach(var shape in shapes)
            {
                Apply(shape);
                Check(g.Lost==cut && Mathf.Abs(g.Score-score)<.0001f && g.Paint==paint,"Shape edit changed damage or paint");
            }
            Apply(new BodyShape());
            Check(cut>0 && g.Evaluate(rig,default,0,wall)==0,"Restoring proportions moved the cut");
            Check(g.Regrow(1)==cut && g.Evaluate(rig,default,0,wall)==cut,"Shape edit changed regrowth");
        }

        static void CheckRecovery()
        {
            var rig=new Silhouette();
            var g=new Goop();
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.16f,2);
            var flow=new InnerFlow();
            g.Reset(150);
            int lost=g.Evaluate(rig,Vector2.right*6,0,wall,true);
            var pieces=g.Fragments;
            Check(pieces.Active && pieces.Count>1,"Impact failed to dislodge separate pieces");
            for(int i=0;i<15;i++) pieces.Step(1f/60,flow);
            Check(pieces.Active && g.Lost==lost && g.Paint==.5f,"Flying paint changed damage or reserve");
            for(int i=0;i<75;i++) pieces.Step(1f/60,flow);
            Check(!pieces.Active && pieces.Count==0,"Detached paint outlived its lifetime");

            Check(g.Grow(0,1)==0 && g.Lost==lost,"Paused repair consumed paint");
            for(int i=0;i<30;i++) g.Grow(1f/60,1);
            Check(Mathf.Abs(g.Paint-.25f)<.001f && Mathf.Abs(g.Score-50)<.01f,"Repair budget or score drifted");
            // Probe the growing body with the pickup at the waist, then at a fingertip.
            var waist=rig.bones[2];
            var tip=rig.bones[Silhouette.TipIndex(0)];
            g.Evaluate(rig,-new Vector2(waist.z,waist.w),0,wall);
            Check(g.TouchingPickup,"Regrowth missed the core");
            g.Evaluate(rig,-new Vector2(tip.z,tip.w),0,wall);
            Check(!g.TouchingPickup,"Fingertip grew before the core filled");
            for(int i=0;i<30;i++) g.Grow(1f/60,1);
            Check(g.Lost>0 && g.Paint<.001f && g.Grow(1,1)==0 && Mathf.Abs(g.Score-50)<.01f,
                "Partial repair grew beyond its reserve");
            g.Collect(60);
            for(int i=0;i<30;i++) g.Grow(1f/30,1);
            Check(g.Lost==0 && Mathf.Abs(g.Paint-.1f)<.001f,"Full repair lost surplus paint");
        }

        static void CheckLayers()
        {
            var g=new Goop();
            void Advance(int frames,int fps=60)
            {
                for(int i=0;i<frames;i++) g.AdvanceCoating(1f/fps);
            }
            float sample=-1;
            foreach(int fps in new[]{20,60,120})
            {
                g.Reset(195);
                Check(Mathf.Abs(g.Coating-.95f)<.0001f,"Starting layer did not reset");
                float before=g.Coating;
                g.Collect(17);
                Check(Mathf.Abs(g.Score-212)<.001f && g.Coating==before,"Pickup failed to separate score and growth");
                Advance(fps/5,fps);
                float growing=g.Coating;
                Check(growing>before && growing<g.VisiblePaint,"Layer failed to spread gradually");
                if(sample>=0) Check(Mathf.Abs(growing-sample)<.001f,"Layer timing depends on frame rate");
                sample=growing;
                g.Collect(6);
                g.AdvanceCoating(0);
                Check(g.Coating==growing,"Chained pickup or pause jumped the layer");
                Advance(3*fps,fps);
                Check(Mathf.Abs(g.Coating-1.18f)<.0001f && Mathf.Abs(g.Score-218)<.001f,
                    "Layer rollover lost paint or changed the score");
            }

            // A cut during growth cancels the pending coat. Only surplus after repair can return.
            g.Reset();
            g.Collect(17);
            Advance(12);
            Check(g.Coating>0 && g.Coating<.17f,"No intermediate pickup coverage");
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.16f,2);
            g.Evaluate(new Silhouette(),Vector2.right*6,0,wall,true);
            Advance(180);
            Check(g.Lost>0 && g.Coating<.0001f && Mathf.Abs(g.Score-17)<.001f,"Cut left a stale growing layer");
            g.Collect(93);
            Check(g.Coating<.0001f && Mathf.Abs(g.VisiblePaint-.1f)<.0001f,"Repair debt counted toward the layer");
            g.Grow(1,1);
            Advance(180);
            Check(g.Lost==0 && Mathf.Abs(g.Coating-.1f)<.0001f && Mathf.Abs(g.Score-110)<.001f,
                "Regrowth spent the surplus layer or changed the score");
        }

        static void CheckLayerDepth()
        {
            var g=new Goop();
            var rig=new Silhouette(Pose.Spread);
            // Put the base just inside the same opening on every pass.
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.03f,2);
            var offset=Vector2.right*.028f;
            int previous=-1;
            float fit=2;
            for(int coats=0;coats<=3;coats++)
            {
                float score=100*(1+coats);
                g.Reset(score);
                int clipped=g.Evaluate(rig,offset,0,wall);
                Check(clipped>previous && g.Fit<fit,"An additional coat did not increase physical thickness");
                Check(coats!=0 || (clipped==0 && g.Fit==1),"Bare body missed the clearance");
                Check(g.Lost==0 && Mathf.Abs(g.Score-score)<.001f && g.Paint==coats,
                    "Testing the coated silhouette spent paint");
                previous=clipped;
                fit=g.Fit;
            }
            Check(g.Evaluate(rig,offset,0,wall,true)==previous && g.Lost==previous,
                "Impact disagreed with coated fit preview");
            float damaged=g.Score;
            Check(g.Regrow(1)==previous && g.Lost==0 && Mathf.Abs(damaged-g.Score)<.001f && g.Paint<3,
                "Repairing a coated edge spent the wrong reserve");
            g.Layers.thickness=0;
            g.Reset(400);
            Check(g.Evaluate(rig,offset,0,wall,true)==0 && g.Fit==1 && g.Lost==0,
                "Zero thickness changed bare-body fit or damage");
        }

        static void CheckLayerMotion()
        {
            var lag=new LayerMotion();
            var rig=new Silhouette();
            foreach(int fps in new[]{20,60,120})
            {
                float dt=1f/fps;
                lag.Reset();
                rig.Set(Pose.Spread);
                lag.Step(dt,default,0,0,rig);
                for(int i=0;i<fps;i++) lag.Step(dt,Vector2.right*(8*dt),0,0,rig);
                Check(lag[0].x<0 && lag[1].x<lag[0].x && lag[2].x<lag[1].x && lag[3].x<lag[2].x,
                    "Outer coats should trail the inner ones");
                var paused=lag[3];
                lag.Step(0,default,0,0,rig);
                Check(lag[3]==paused,"Paused layer drifted");
                bool overshot=false;
                for(int i=0;i<3*fps;i++)
                {
                    lag.Step(dt,default,0,0,rig);
                    if(lag[3].x>0) overshot=true;
                }
                Check(overshot && lag[3].sqrMagnitude<.00001f,"Coat failed to overshoot or settle on braking");
                rig.Set(Pose.Squat);
                float peak=0;
                for(int i=0;i<fps/2;i++)
                {
                    lag.Step(dt,default,0,0,rig);
                    peak=Mathf.Max(peak,lag[3].w);
                }
                Check(peak>0 && peak<=1,"Pose switch failed to stretch the coat");
                lag.Reset();
                Check(lag[0]==Vector4.zero && lag[3]==Vector4.zero,"Layer motion survived reset");
            }
        }

        static void CheckFlightMotion()
        {
            var lens=new FlightCamera();
            float half=FlightCamera.HalfHeight(16f/9);
            Check(half==4.6f && FlightCamera.HalfHeight(1)==7.6f,"Changed field framing");
            Check(lens.Scale(half,0)==1 && lens.Scale(half,1)<1 && lens.Scale(half,2)<lens.Scale(half,1),
                "Flight depth should recede from a fixed impact plane");
            var route=Course.Create(37);
            for(int i=0;i<route.Length-1;i++)
            {
                var aim=FlightPath.Project(lens,half,0,route[i].bend,Vector2.one,1);
                Check(aim==new Vector4(0,0,1,0),"A bank or bend displaced the impact plane");
                for(int k=1;k<=3;k++)
                {
                    var before=FlightPath.Curve(route,i,0,k);
                    var after=FlightPath.Curve(route,i+1,1,k);
                    Check(before==after,"An upcoming opening jumped on crossing a gate");
                }
            }

            var motion=new FlightMotion();
            Vector2 reference=default;
            foreach(int fps in new[]{20,60,120})
            {
                float dt=1f/fps;
                motion.Reset();
                for(int i=1;i<=fps/2;i++) motion.Step(dt,Vector2.right*(i*6*dt),Vector2.right*(6*dt),default);
                var held=motion.Offset;
                float bank=motion.Bank;
                Check(held.x>0 && bank>0 && bank<=1,"Flight camera did not follow movement");
                if(fps==20) reference=held;
                else Check((held-reference).magnitude<.002f,"Camera follow depends on frame rate");
                motion.Step(0,default,default,default);
                Check(motion.Offset==held && motion.Bank==bank,"Flight moved while paused");
                for(int i=0;i<fps;i++) motion.Step(dt,default,default,Vector2.left*4);
                Check(motion.Bank<0 && motion.Bank>=-1 && motion.Offset.x<0,"Camera did not follow a bend");
                for(int i=0;i<fps;i++) motion.Step(dt,default,default,default);
                Check(motion.Offset.magnitude<.001f && Mathf.Abs(motion.Bank)<.001f,"Flight failed to settle");
                motion.Reset();
                Check(motion.Offset==Vector2.zero && motion.Bank==0,"Camera drift survived reset");
            }
        }

        static void CheckPickupCrossing()
        {
            var rig=new Silhouette(Pose.Spread);
            var skin=new Goop();
            skin.Reset(100);
            var pickup=new PickupCrossing();
            var gate=new Target(Gate.Pickup,Pose.Spread,0,0,0,.32f,2);
            skin.Evaluate(rig,default,0,gate);
            Check(pickup.Capture(skin,gate,0)==17,"Centered pickup did not attach");
            skin.Evaluate(rig,Vector2.right*5,0,gate);
            Check(pickup.Capture(skin,gate,0)==0,"Missed pickup attached to the player");
            foreach(var kind in new[]{Gate.Outline,Gate.Echo,Gate.Solid})
            {
                gate.kind=kind;
                skin.Evaluate(rig,default,0,gate);
                Check(pickup.Capture(skin,gate,0)==(kind==Gate.Solid ? 0 : 6),"Wrong bonus pickup");
                Check(pickup.Capture(skin,gate,1)==0,"A cut awarded a bonus pickup");
            }
            Check(skin.Score==100,"Recording pickup feedback changed the score");
        }

        static void CheckCleanPass()
        {
            var rig=new Silhouette();
            var paint=new Goop();
            paint.Reset(100);
            var gate=new Target(Gate.Outline,Pose.Spread,0,0,0,.32f,3);
            foreach(Gate kind in Enum.GetValues(typeof(Gate)))
            {
                gate.kind=kind;
                paint.Evaluate(rig,default,0,gate);
                Check(CleanPass.Qualifies(kind,paint.Aligned)==(kind<Gate.Pickup),"Unexpected clean pass gate");
            }
            gate.kind=Gate.Outline;
            Check(paint.Evaluate(rig,Vector2.right*5,0,gate)==0 && !CleanPass.Qualifies(gate.kind,paint.Aligned),
                "Flying around the glass counted as going through it");
            Check(paint.Evaluate(rig,Vector2.right*.55f,0,gate,true)>0 && !CleanPass.Qualifies(gate.kind,paint.Aligned),
                "Clipped glass triggered a clean pass");
            var lens=new FlightCamera();
            CleanPass At(float seconds) => CleanPass.Sample(gate,seconds,false,true,lens);
            var approach=CleanPass.Sample(gate,gate.seconds-.02f,true,false,lens);
            Check(approach.core<0 && approach.flash==0 && approach.wave==0,"Reward lit before contact");
            Check(At(0).flash==1 && At(.065f).core>At(.065f).tips && At(.175f).core<0,"Missing delayed elastic response");
            Check(At(.065f).wave==0 && At(.2f).wave>0 && At(.4f).depth>At(.2f).depth && At(.31f).flash==0,
                "Discharge and traveling light are out of sequence");
            Check(At(.6f).Equals(default(CleanPass)) && CleanPass.Sample(gate,.1f,false,false,lens).Equals(default(CleanPass)),
                "Feedback leaked into a later gate or a miss");
        }

        public static void Run()
        {
            CheckPickupCrossing();
            CheckCleanPass();
            CheckFlightMotion();
            CheckShape();
            CheckProportions();
            CheckBodyMotion();
            CheckReshape();
            CheckRecovery();
            CheckLayers();
            CheckLayerDepth();
            CheckLayerMotion();
            var g = new Goop();
            var body = new Silhouette();
            foreach(float dt in new []{1f/120,1f/60,.075f})
            {
                var liquid=new LiquidMotion();
                liquid.Reset();
                liquid.ChangePose();
                bool overshot=false;
                for(float t=0;t<1;t+=dt)
                {
                    liquid.Step(dt,body,g,default,0,default,0,1,0,false);
                    Check(Mathf.Abs(liquid.Rebound)<.25f,"Unstable pose rebound");
                    if(liquid.Rebound<0) overshot=true;
                }
                Check(overshot && Mathf.Abs(liquid.Rebound)<.001f,"Rebound failed to settle");
            }
            foreach(Pose pose in Enum.GetValues(typeof(Pose)))
            {
                body.Set(pose);
                foreach(float a in new[]{-180f,0f,35f,90f,270f})
                {
                    var t=new Target(Gate.Solid,pose,2,-1,a,.03f,3);
                    Check(g.Evaluate(body,t.center,a,t)==0 && g.Fit==1 && g.Aligned,"Matching silhouette clipped");
                    Check(g.Evaluate(body,t.center,a+360,t)==0,"Wrapping angle clipped");
                    t.kind=Gate.Outline;
                    Check(g.Evaluate(body,t.center,a,t)>0 && g.Fit==1 && !g.Aligned,
                          "The guide brightened while touching the inside of a tube");
                }
            }
            var wall=new Target(Gate.Solid,Pose.Spread,0,0,0,.16f,2);
            body.Set(Pose.Spread);
            int cut=g.Evaluate(body,Vector2.right*.48f,0,wall);
            Check(cut>0 && g.Score==100,"Preview modified material or missed cut");
            g.Evaluate(body,Vector2.right*.48f,0,wall,true);
            float score=g.Score;
            Check(g.Lost==cut && score<100 && score>0,"Partial cut");
            Check(g.AdvanceCut(.15f,1,.55f) && g.AdvanceCut(.5f,1,.55f) && !g.AdvanceCut(.01f,1,.55f),
                "Cut recoil should finish within the settle time");
            Check(g.Lost==cut && Mathf.Abs(g.Score-score)<.0001f && g.Paint==0,"Cut recoil changed damage, score or paint");
            body.Set(Pose.Squat);
            Check(g.Regrow(1)==0 && g.Lost==cut && Mathf.Abs(g.Score-score)<.0001f,"Base damage healed without paint");
            body.Set(Pose.Spread);
            Check(g.Evaluate(body,Vector2.right*.48f,0,wall,true)==0,"Removed material counted twice");
            g.Collect(100);
            Check(g.Regrow(1)==cut && g.Lost==0 && Mathf.Abs(g.Score-score-100)<.001f,"Regeneration changed score");
            Check(!g.AdvanceCut(.01f,1,.55f),"Cut motion remained after full regrowth");
            g.Reset(150);
            Check(Mathf.Abs(g.Paint-.5f)<.001f,"Partial paint tier");
            g.Evaluate(body,Vector2.right*6,0,wall,true);
            g.Regrow(1);
            Check(g.Lost>0 && Mathf.Abs(g.Score-50)<.01f && g.Paint<.001f,"Partial reserve");
            g.Reset();
            g.Evaluate(body,Vector2.right*6,0,wall,true);
            Check(g.Score==0,"Full miss on base tier");
            g.Reset();
            Check(Goop.Cuts(Gate.Echo,Goop.Spacing*3) && !Goop.Cuts(Gate.Outline,Goop.Spacing)
                && !Goop.Cuts(Gate.Echo,4*Goop.Spacing) && !Goop.Cuts(Gate.Echo,-Goop.Spacing),"Echo contour logic");
            for(int seed=0;seed<64;seed++)
            {
                var run=Course.Create(seed);
                var replay=Course.Create(seed);
                Check(run[run.Length-1].kind==Gate.Finish,"No finish");
                float duration=0;
                var paths=new System.Collections.Generic.HashSet<Vector2>();
                for(int i=0;i<run.Length;i++)
                {
                    var t=run[i];
                    duration+=t.seconds;
                    if(t.bend!=Vector2.zero) paths.Add(t.bend);
                    Check(Course.Projection(t.bend,1)==Vector2.zero,"Impact guide mismatch");
                    Check(Course.Projection(t.bend,0)==t.bend,"Incorrect rail entry");
                    Check(t.Equals(replay[i]),"Seed replay mismatch");
                    Check(Mathf.Abs(t.center.x)<=5.36f && Mathf.Abs(t.center.y)<=2.22f,"Unreachable target");
                    if(seed>1 || t.kind==Gate.Finish) continue;
                    body.Set(t.pose);
                    Check(g.Evaluate(body,t.center,t.angle,t)==0 && g.TouchingPickup,"Perfect route failed");
                }
                Check(paths.Count==6,"Missing rail section");
                Check(run.Length==40 && Mathf.Abs(duration-88.65f)<.01f,"Course length "+duration);
            }

            CheckTiltInput();
        }

        static void CheckTiltInput()
        {
            const float dt=1f/60;
            var input=new TiltInput();
            float angle=0;
            void Frame(float dx=0,bool held=false,bool pressed=false,bool chord=false)
            {
                input.Sample(new Vector2(dx,2),dt,angle,held,pressed,chord);
                angle+=input.Spin;
            }

            for(int i=0;i<60;i++) input.Calibrate(Vector2.up*2,dt,i==0);
            Check((input.Neutral-Vector2.up*120).magnitude<1,"Neutral sample");
            Frame();
            Check(input.Move.sqrMagnitude==0,"Rest drift");
            for(int i=0;i<10;i++)
            {
                Frame(0,true,i==0);
                Check(!input.Cycle && !input.Turning,"Tap acted before release");
            }
            Frame();
            Check(input.Cycle,"Short tap missed");
            Frame();
            Check(!input.Cycle,"Tap repeated");
            Frame(pressed:true);
            Check(input.Cycle,"Tap within one frame missed");

            // A steady 37.5 degree roll sends about 1056 counts/s in 10 ms USB reports.
            int sent=0;
            for(int i=1;i<=60;i++)
            {
                int total=(i*100/60)*1056/100;
                Frame(total-sent,true,i==1);
                sent=total;
                if(i>=13) Check(input.Turning && !input.Cycle && input.Move.sqrMagnitude==0,"Turn lock");
                if(i>=40) Check(Mathf.Abs(angle+75)<.01f,"Steady tilt drifted off the gate angle");
            }
            for(int i=0;i<32;i++)
            {
                Frame(18);
                Check(!input.Cycle && !input.Turning && input.Spin==0,"Release lost the pose or angle");
                if(i<7) Check(input.Move.sqrMagnitude==0,"Recentering moved Gellu");
            }
            Check(input.Move.x>0,"Translation did not resume");
            for(int i=0;i<60;i++) Frame(0,true,i==0);
            Check(Mathf.Abs(angle)<.01f,"Holding at neutral did not return upright");

            input.Clear();
            for(int i=0;i<20;i++) Frame(0,true);
            Check(!input.Turning,"Held button carried through calibration");
            Frame();
            Check(!input.Cycle,"Stale release changed pose");
            Frame(0,true,true);
            Frame(0,true,true,true);
            Check(input.Both && !input.Cycle && !input.Turning,"Both-button command lost");
            Frame(0,true);
            Frame();
            Check(!input.Cycle && !input.Turning,"Staggered chord release changed pose");

            // A small, steady off-axis tilt should stay continuous between snaps.
            input.Clear();
            input.reverseHorizontal=true;
            input.rotationGain=1.5f;
            for(int i=0;i<60;i++) Frame(7,true,i==0);
            Check(Mathf.Abs(angle-21.6f)<.2f,"Reverse roll and gain");
        }
    }
}
