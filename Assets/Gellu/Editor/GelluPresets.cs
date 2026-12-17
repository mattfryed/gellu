using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gellu
{
    // Each entry holds one independent snapshot. Applying a preset always
    // deserializes a new copy so moving a slider cannot edit the saved entry.
    [Serializable]
    internal sealed class PresetList
    {
        [Serializable]
        internal sealed class Entry
        {
            public string name, data;
        }

        [SerializeField] List<Entry> entries=new List<Entry>();
        internal int Count => entries.Count;
        internal Entry this[int index] => entries[index];

        internal bool NameTaken(string name,int except=-1)
        {
            for(int i=0;i<Count;i++)
                if(i!=except && string.Equals(name,entries[i].name,StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal int Add(string name,string data)
        {
            entries.Add(new Entry {name=name,data=data});
            return Count-1;
        }

        internal void Recover(string data)
        {
            const string label="Recovered look";
            string name=label;
            for(int i=2;NameTaken(name);i++) name=label+" "+i;
            Add(name,data);
        }
    }

    [FilePath("ProjectSettings/GelluPresets.asset",FilePathAttribute.Location.ProjectFolder)]
    internal sealed class GelluPresets : ScriptableSingleton<GelluPresets>
    {
        [SerializeField] PresetList shapes=new PresetList(), liquids=new PresetList();
        internal PresetList List(bool body) => body ? shapes : liquids;
        internal void Persist() => Save(true);

        [Serializable]
        sealed class Liquid
        {
            // Older snapshots left Flex Amount on the scene. Preserve that
            // distinction through Store Look recovery, including a saved zero.
            public float flexAmount=-1;
            public MovementResponse movementResponse=new MovementResponse();
            public GoopLayers goopLayers=new GoopLayers();
            public InnerFlow internalFlow=new InnerFlow();
            public Color baseInk=new Color(1,.746f,.052f);
            public float surfaceFlow=1, bounce=1, shedding=1;
        }

        internal static string Capture(GelluGame game,bool body)
        {
            if(body) return JsonUtility.ToJson(game.bodyShape);
            return JsonUtility.ToJson(new Liquid {
                flexAmount=game.flexAmount, movementResponse=game.movementResponse,
                goopLayers=game.goopLayers,
                internalFlow=game.internalFlow, baseInk=game.baseInk,
                surfaceFlow=game.surfaceFlow, bounce=game.bounce, shedding=game.shedding
            });
        }

        // Read into initialized defaults for sliders added after the preset was made.
        internal static void Apply(SerializedObject obj,bool body,string data)
        {
            if(body)
            {
                var shape=new BodyShape();
                JsonUtility.FromJsonOverwrite(data,shape);
                obj.FindProperty(nameof(GelluGame.bodyShape)).boxedValue=shape;
                return;
            }
            var liquid=new Liquid();
            if(string.IsNullOrEmpty(data)) liquid.flexAmount=.035f; // Original
            else JsonUtility.FromJsonOverwrite(data,liquid);
            if(liquid.flexAmount>=0) obj.FindProperty(nameof(GelluGame.flexAmount)).floatValue=liquid.flexAmount;
            obj.FindProperty(nameof(GelluGame.movementResponse)).boxedValue=liquid.movementResponse;
            obj.FindProperty(nameof(GelluGame.goopLayers)).boxedValue=liquid.goopLayers;
            obj.FindProperty(nameof(GelluGame.internalFlow)).boxedValue=liquid.internalFlow;
            obj.FindProperty(nameof(GelluGame.baseInk)).colorValue=liquid.baseInk;
            obj.FindProperty(nameof(GelluGame.surfaceFlow)).floatValue=liquid.surfaceFlow;
            obj.FindProperty(nameof(GelluGame.bounce)).floatValue=liquid.bounce;
            obj.FindProperty(nameof(GelluGame.shedding)).floatValue=liquid.shedding;
        }

        [Serializable]
        sealed class LegacyBody
        {
            public BodyShape bodyShape=new BodyShape();
        }

        [InitializeOnLoadMethod]
        static void RecoverStoredLook()
        {
            const string key="Gellu.StoredLook";
            if(AssetDatabase.IsAssetImportWorkerProcess()) return;
            string stored=SessionState.GetString(key,"");
            if(string.IsNullOrEmpty(stored)) return;
            var body=new LegacyBody();
            var liquid=new Liquid();
            JsonUtility.FromJsonOverwrite(stored,body);
            JsonUtility.FromJsonOverwrite(stored,liquid);
            instance.shapes.Recover(JsonUtility.ToJson(body.bodyShape));
            instance.liquids.Recover(JsonUtility.ToJson(liquid));
            instance.Persist();
            SessionState.EraseString(key);
            Debug.Log("Gellu saved the previous Store Look snapshot as separate Recovered look presets.");
        }
    }
}
