using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Gellu
{
    // The same renderer as the cabinet, with a separate in-memory sample board.
    public sealed class SplatGalleryWindow : EditorWindow
    {
        [SerializeField] GelluGame source;
        [SerializeField] bool temporary, showEvent;
        SplatScores scores;
        SplatGallery gallery;
        List<SplatEntry> samples;
        double opened;
        string error;

        internal static void Open(GelluGame game,bool previewSamples)
        {
            var window=GetWindow<SplatGalleryWindow>("Splat Gallery");
            window.minSize=new Vector2(560,335);
            window.source=game;
            window.showEvent=!string.IsNullOrEmpty(game.highScores.EventKey);
            window.SelectBoard(previewSamples);
            window.Show();
            window.Focus();
        }

        internal static void RefreshSaved()
        {
            foreach(var window in Resources.FindObjectsOfTypeAll<SplatGalleryWindow>())
                if(!window.temporary) window.SelectBoard(false);
        }

        void Release()
        {
            gallery?.Dispose();
            gallery=null;
            samples=null;
        }

        void OnDisable() => Release();

        void SelectBoard(bool previewSamples)
        {
            Release();
            temporary=previewSamples;
            error=null;
            Repaint();
        }

        void Update()
        {
            if(gallery!=null && EditorApplication.timeSinceStartup-opened<3) Repaint();
        }

        void OnGUI()
        {
            if(!source)
            {
                EditorGUILayout.HelpBox("Open the Splat Gallery from the Gellu Game Inspector.",MessageType.Info);
                return;
            }
            var settings=source.highScores;
            string key=settings.EventKey;
            if(key.Length==0) showEvent=false;
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if(GUILayout.Toggle(!temporary && !showEvent,"All Time",EditorStyles.toolbarButton) &&
                    (temporary || showEvent))
                {
                    showEvent=false;
                    SelectBoard(false);
                }
                using(new EditorGUI.DisabledScope(string.IsNullOrEmpty(key)))
                    if(GUILayout.Toggle(!temporary && showEvent,"Event",EditorStyles.toolbarButton) &&
                        (temporary || !showEvent))
                    {
                        showEvent=true;
                        SelectBoard(false);
                    }
                if(GUILayout.Toggle(temporary,"Sample Scores",EditorStyles.toolbarButton) && !temporary)
                    SelectBoard(true);
                GUILayout.FlexibleSpace();
                if(GUILayout.Button(temporary ? "Regenerate" : "Refresh",EditorStyles.toolbarButton))
                    SelectBoard(temporary);
            }
            if(!string.IsNullOrEmpty(error))
            {
                EditorGUILayout.HelpBox(error,MessageType.Error);
                return;
            }
            var area=GUILayoutUtility.GetRect(0,0,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            if(Event.current.type!=EventType.Repaint) return;
            if(gallery==null)
            {
                try
                {
                    scores=new SplatScores();
                    gallery=new SplatGallery(scores);
                    if(temporary) samples=GenerateSamples(source,gallery);
                    else if(!string.IsNullOrEmpty(scores.Error)) ShowNotification(new GUIContent(scores.Error));
                    opened=EditorApplication.timeSinceStartup;
                }
                catch(Exception e)
                {
                    Release();
                    error=e.Message;
                    Repaint();
                    return;
                }
            }
            if(!showEvent) key="";
            EditorGUI.DrawRect(area,new Color(.04f,.05f,.07f));
            float height=Mathf.Min(area.height,area.width*9/16);
            area=new Rect(area.center.x-height*8/9,area.center.y-height*.5f,height*16/9,height);
            gallery.Draw(area,temporary ? samples : scores.Board(key),key,settings.Capacity,
                (float)(EditorApplication.timeSinceStartup-opened),temporary ? "SAMPLE SCORES    /    PREVIEW ONLY" : "SAVED SCORES",
                temporary ? samples[0].id : null);
        }

        internal static List<SplatEntry> GenerateSamples(GelluGame game,SplatGallery gallery)
        {
            const int width=SplatCapture.CardWidth,height=SplatCapture.CardHeight;
            string[] names={"SPLASH","NEON12","DRIP78","MINT42","GEL456","RUSH90","FLUID3","YUP123","JET789","WAVE88"};
            var list=new List<SplatEntry>();
            using var studio=new GelluStudio(Pose.Spread);
            var signature=new SplatSignature();
            for(int i=0;i<game.highScores.Capacity;i++)
            {
                var angle=Vector3.forward*(i*47-15);
                if(i>0) studio.ResetGoop();
                studio.Switch((Pose)(i%3),0);
                studio.Draw(game,0,angle,1,width,height);
                if(i==9) studio.Cut();
                studio.TestSplat();
                // Collecting in the frozen view advances the full ink layer.
                if(i<9) studio.Collect((407-game.startingGoop)*(.935f-.11f*i));
                var name=names[i].Substring(0,Mathf.Clamp(game.highScores.initialsLength,1,names[i].Length));
                studio.SignSample(game,signature,name);
                var frame=studio.Draw(game,1,angle,1,width,height);
                var entry=SplatEntry.Create(name,studio.Score,game.seed==0 ? 1 : game.seed);
                entry.signedCard=true;
                entry.date=DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                var image=new Texture2D(width,height,TextureFormat.RGB24,true)
                    {hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
                var previous=RenderTexture.active;
                try
                {
                    RenderTexture.active=frame;
                    image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    image.Apply(true,true);
                    gallery.SetPreview(entry.id,image);
                }
                catch
                {
                    DestroyImmediate(image);
                    throw;
                }
                finally { RenderTexture.active=previous; }
                list.Add(entry);
                studio.EndSplat();
            }
            return list;
        }
    }
}
