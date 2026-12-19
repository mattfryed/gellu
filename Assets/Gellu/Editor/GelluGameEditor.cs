using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gellu
{
    [CustomEditor(typeof(GelluGame)), CanEditMultipleObjects]
    public sealed class GelluGameEditor : Editor
    {
        readonly PresetControls shapes=new PresetControls(true,"Original","Compact","Long-limbed");
        readonly PresetControls liquids=new PresetControls(false,"Original");
        SplatScores scores;
        string scoreStatus;

        // Keep the geometry studies out of the player. Selecting a preset
        // replaces only proportions and leaves the user's liquid settings alone.
        internal static BodyShape Preset(int index)
        {
            var shape=new BodyShape();
            var torso=shape.torso;
            var head=shape.head;
            var arms=shape.arms;
            var legs=shape.legs;
            if(index==2)
            {
                torso.chestRadius=.455f; torso.hipRadius=.26f; torso.length=.87f; torso.legSpread=.60f;
                head.crownRadius=.305f; head.baseRadius=.29f; head.length=.19f; head.rise=.34f;
                arms.upperLength=.48f; arms.lowerLength=.435f; arms.rootRadius=.16f;
                arms.jointRadius=.122f; arms.tipRadius=.102f;
                legs.upperLength=.455f; legs.lowerLength=.42f; legs.rootRadius=.156f;
                legs.jointRadius=.127f; legs.tipLength=.183f; legs.tipRadius=.107f;
            }
            else if(index==3)
            {
                torso.chestRadius=.332f; torso.hipRadius=.165f; torso.length=1.145f; torso.legSpread=.59f;
                head.crownRadius=.185f; head.baseRadius=.157f; head.length=.29f; head.rise=.425f;
                arms.upperLength=.66f; arms.lowerLength=.648f; arms.rootRadius=.102f;
                arms.jointRadius=.078f; arms.tipRadius=.068f; arms.endRadius=.057f;
                legs.upperLength=.63f; legs.lowerLength=.555f; legs.rootRadius=.101f;
                legs.jointRadius=.085f; legs.endRadius=.058f; legs.tipLength=.175f; legs.tipRadius=.076f;
            }
            return shape;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var field=serializedObject.GetIterator();
            if(field.NextVisible(true))
            {
                using(new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(field); // Script
                var game=(GelluGame)target;
                if(!serializedObject.isEditingMultipleObjects) DrawPreview(game);
                DrawHighScores(game);
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var lens=serializedObject.FindProperty(nameof(game.flightCamera));
                    EditorGUILayout.PropertyField(lens,true);
                    if(lens.isExpanded)
                        EditorGUILayout.LabelField("P switches lenses in Play Mode with Keyboard Preview enabled.",EditorStyles.wordWrappedMiniLabel);
                }
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.tunnelLighting)),true);
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.obstacleMaterials)),true);
                DrawFinishLight(game);
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    shapes.Draw(serializedObject,game);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.bodyShape)),true);
                }
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    liquids.Draw(serializedObject,game);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.flexAmount)));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.movementResponse)),true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.goopLayers)),true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.internalFlow)),true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.baseInk)));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.surfaceFlow)));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.bounce)));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.shedding)));
                }
                EditorGUILayout.Space();
                while(field.NextVisible(false))
                {
                    if(field.name==nameof(game.highScores) || field.name==nameof(game.flightCamera) ||
                       field.name==nameof(game.obstacleMaterials) ||
                       field.name==nameof(game.tunnelLighting) ||
                       field.name==nameof(game.finishLight) || field.name==nameof(game.finishLightRadius) ||
                       field.name==nameof(game.finishLightFill) ||
                       field.name==nameof(game.bodyShape) || field.name==nameof(game.internalFlow) ||
                       field.name==nameof(game.goopLayers) ||
                       field.name==nameof(game.flexAmount) || field.name==nameof(game.movementResponse) ||
                       field.name==nameof(game.baseInk) || field.name==nameof(game.surfaceFlow) ||
                       field.name==nameof(game.bounce) || field.name==nameof(game.shedding)) continue;
                    EditorGUILayout.PropertyField(field,true);
                }
            }
            serializedObject.ApplyModifiedProperties();
        }

        void DrawHighScores(GelluGame game)
        {
            using var box=new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            var settings=serializedObject.FindProperty(nameof(game.highScores));
            EditorGUILayout.PropertyField(settings,true);
            if(!settings.isExpanded || serializedObject.isEditingMultipleObjects) return;
            if(game.startingGoop!=100)
                EditorGUILayout.HelpBox("Only courses starting with 100 goop can set a high score.",MessageType.Info);

            if(GUILayout.Button("Preview Splat Gallery")) SplatGalleryWindow.Open(game,false);
            if(GUILayout.Button(new GUIContent("Generate Sample Scores","Show temporary splats in the preview. Saved scores stay untouched.")))
                SplatGalleryWindow.Open(game,true);

            scores??=new SplatScores();
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Saved scores",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(scores.Root,EditorStyles.wordWrappedMiniLabel);
            BoardActions(game,"");
            string key=game.highScores.EventKey;
            if(!string.IsNullOrEmpty(key)) BoardActions(game,key);
            if(!string.IsNullOrEmpty(scores.Error)) EditorGUILayout.HelpBox(scores.Error,MessageType.Warning);
            else if(!string.IsNullOrEmpty(scoreStatus)) EditorGUILayout.LabelField(scoreStatus,EditorStyles.wordWrappedMiniLabel);
        }

        void BoardActions(GelluGame game,string key)
        {
            bool all=key.Length==0;
            string label=all ? "All Time" : "Event";
            string board=all ? label : $"Event / {key}";
            if(!all) EditorGUILayout.LabelField(board,EditorStyles.miniBoldLabel);
            using var row=new EditorGUILayout.HorizontalScope();
            if(GUILayout.Button($"Export {label} CSV"))
            {
                string path=EditorUtility.SaveFilePanel($"Export {board}","","Gellu-"+(all ? "All-Time" : "Event"),"csv");
                if(path.Length==0) return;
                scores.Reload();
                scoreStatus=scores.Export(path,key) ? "Exported to "+path : null;
            }
            if(GUILayout.Button($"Clear {label}") &&
                EditorUtility.DisplayDialog("Clear saved scores?",
                    $"Remove every saved splat from {board}? Other boards will stay intact. This cannot be undone.",
                    $"Clear {label}","Cancel"))
            {
                scores.Reload();
                scoreStatus=null;
                if(!scores.Clear(key)) return;
                scoreStatus=$"Cleared {board}.";
                if(Application.isPlaying) game.ReloadScores();
                SplatGalleryWindow.RefreshSaved();
            }
        }

        void DrawFinishLight(GelluGame game)
        {
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Finish lighting",EditorStyles.boldLabel);
                var source=serializedObject.FindProperty(nameof(game.finishLight));
                EditorGUILayout.PropertyField(source);
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.finishLightRadius)));
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(game.finishLightFill)));
                if(serializedObject.isEditingMultipleObjects) return;
                var light=source.objectReferenceValue as Light;
                if(light)
                {
                    if(!FinishLighting.Supported(light.type))
                        EditorGUILayout.HelpBox("Use a Point, Spot or Directional light.",MessageType.Warning);
                    return;
                }
                var scene=game.gameObject.scene;
                if(!EditorApplication.isPlayingOrWillChangePlaymode && scene.IsValid() &&
                   scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene) &&
                   GUILayout.Button("Create Finish Light"))
                {
                    serializedObject.ApplyModifiedProperties();
                    CreateFinishLight(game);
                    serializedObject.Update();
                }
            }
        }

        public static Light CreateFinishLight(GelluGame game)
        {
            if(game.finishLight) return game.finishLight;
            const string command="Create Finish Light";
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(command);
            var light=FinishLighting.Create(game.gameObject.scene);
            SetFinishResolution(light);
            Undo.RegisterCreatedObjectUndo(light.gameObject,command);
            Undo.RecordObject(game,command);
            game.finishLight=light;
            if(PrefabUtility.IsPartOfPrefabInstance(game))
                PrefabUtility.RecordPrefabInstancePropertyModifications(game);
            Undo.CollapseUndoOperations(group);
            return light;
        }

        internal static void SetFinishResolution(Light light)
        {
            // URP only exposes the property setter in Play Mode.
            using var data=new SerializedObject(light.GetUniversalAdditionalLightData());
            var tier=data.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if(tier==null) return;
            tier.intValue=UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        void DrawPreview(GelluGame game)
        {
            if(!Application.isPlaying)
            {
                if(GUILayout.Button("Open Animated Preview",GUILayout.Height(26))) GelluPreviewWindow.Open(game);
                var scene=game.gameObject.scene;
                if(scene.IsValid() && scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene))
                {
                    using(new EditorGUI.DisabledScope(!scene.isDirty))
                        if(GUILayout.Button(scene.isDirty ? "Save Scene" : "Scene Saved"))
                        {
                            serializedObject.ApplyModifiedProperties();
                            EditorSceneManager.SaveScene(scene);
                        }
                }
            }
            else
            {
                if(game.CanPreviewPose)
                {
                    EditorGUILayout.LabelField("Pose preview",EditorStyles.boldLabel);
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        if(GUILayout.Button("Spread",EditorStyles.miniButtonLeft)) game.PreviewPose(Pose.Spread);
                        if(GUILayout.Button("Straight",EditorStyles.miniButtonMid)) game.PreviewPose(Pose.Straight);
                        if(GUILayout.Button("Squat",EditorStyles.miniButtonRight)) game.PreviewPose(Pose.Squat);
                    }
                    if(game.Previewing && GUILayout.Button("Exit Preview  (Esc)",EditorStyles.miniButton))
                        game.EndPreview();
                }
                EditorGUILayout.LabelField("Play Mode edits revert on stop. Save a preset here, then load it in Edit Mode and save the scene.",
                    EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.Space();
        }

        sealed class PresetControls
        {
            readonly bool body;
            readonly string[] defaults;
            int selected;
            string draft;
            bool renaming;

            internal PresetControls(bool body,params string[] defaults)
            {
                this.body=body;
                this.defaults=defaults;
            }

            internal void Draw(SerializedObject obj,GelluGame game)
            {
                if(obj.isEditingMultipleObjects) return;
                var library=GelluPresets.instance;
                var list=library.List(body);
                string[] names=new string[defaults.Length+1+list.Count];
                names[0]="Load preset…";
                defaults.CopyTo(names,1);
                for(int i=0;i<list.Count;i++) names[i+defaults.Length+1]=list[i].name;
                if(selected>=names.Length) {selected=0;draft=null;}
                using(new EditorGUI.DisabledScope(draft!=null))
                using(new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(body ? "Body" : "Liquid",EditorStyles.boldLabel,GUILayout.Width(48));
                    int choice=EditorGUILayout.Popup(selected,names);
                    bool reload;
                    using(new EditorGUI.DisabledScope(selected==0))
                        reload=GUILayout.Button("Reload",EditorStyles.miniButton,GUILayout.Width(54));
                    if((choice!=selected || reload) && choice!=0)
                    {
                        int custom=choice-defaults.Length-1;
                        if(custom>=0) GelluPresets.Apply(obj,body,list[custom].data);
                        else if(body) obj.FindProperty(nameof(game.bodyShape)).boxedValue=Preset(choice);
                        else GelluPresets.Apply(obj,false,null);
                    }
                    selected=choice;
                }
                int index=selected-defaults.Length-1;
                if(draft==null)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        if(GUILayout.Button("Add Preset",EditorStyles.miniButtonLeft))
                        {
                            draft="";
                            renaming=false;
                        }
                        using(new EditorGUI.DisabledScope(index<0))
                        {
                            bool saved=index>=0 && list[index].data==GelluPresets.Capture(game,body);
                            using(new EditorGUI.DisabledScope(saved))
                                if(GUILayout.Button(saved ? "Preset Saved" : "Save Changes",EditorStyles.miniButtonMid))
                                {
                                    obj.ApplyModifiedProperties();
                                    list[index].data=GelluPresets.Capture(game,body);
                                    library.Persist();
                                }
                            if(GUILayout.Button("Rename",EditorStyles.miniButtonRight))
                            {
                                draft=list[index].name;
                                renaming=true;
                            }
                        }
                    }
                    return;
                }
                draft=EditorGUILayout.TextField("Preset name",draft);
                string name=draft.Trim();
                bool conflict=list.NameTaken(name,renaming ? index : -1) ||
                    System.Array.Exists(defaults,n=>string.Equals(n,name,System.StringComparison.OrdinalIgnoreCase));
                bool invalid=name.Length==0 || name.Contains("/") || conflict;
                if(conflict || name.Contains("/"))
                    EditorGUILayout.HelpBox(conflict ? "This preset name is taken." : "Choose a name without a slash.",MessageType.Info);
                using(new EditorGUILayout.HorizontalScope())
                {
                    using(new EditorGUI.DisabledScope(invalid))
                        if(GUILayout.Button(renaming ? "Rename" : "Save Preset",EditorStyles.miniButtonLeft))
                        {
                            obj.ApplyModifiedProperties();
                            if(renaming) list[index].name=name;
                            else selected=defaults.Length+1+list.Add(name,GelluPresets.Capture(game,body));
                            library.Persist();
                            draft=null;
                        }
                    if(GUILayout.Button("Cancel",EditorStyles.miniButtonRight)) draft=null;
                }
            }
        }
    }
}
