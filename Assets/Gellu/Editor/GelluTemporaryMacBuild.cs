using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gellu {
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GelluTemporaryMacBuild {
        const string Dir = @"C:\Users\mattf\AppData\Local\Temp\GelluMac_1218";
        static readonly string Trigger = Path.Combine(Dir,"mac.request");
        static readonly string Status = Path.Combine(Dir,"mac.status");
        [InitializeOnLoadMethod]
        static void Prepare() {
            if (!AssetDatabase.IsAssetImportWorkerProcess())
                EditorApplication.delayCall += BuildWhenReady;
        }
        static void Note(string s) {
            File.AppendAllText(Status,DateTime.Now.ToString("HH:mm:ss") + " " + s + "\n");
        }
        [MenuItem("Gellu/Build Mac test package")]
        static void BuildWhenReady() {
            if (!File.Exists(Trigger)) { Debug.Log("Gellu Mac build request is absent"); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) {
                EditorApplication.delayCall += BuildWhenReady;
                return;
            }
            File.Delete(Trigger);
            try {
                var target = BuildTarget.StandaloneOSX;
                Note("Editor " + Application.unityVersion + ", active " + EditorUserBuildSettings.activeBuildTarget);
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Play Mode is active");
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                    throw new Exception("Mac Build Support not loaded");
                GelluChecks.Validate();
                Note("Checks passed");
                string parent = Path.Combine(Dir, "Mac-"+DateTime.UtcNow.ToString("HHmmss"));
                Directory.CreateDirectory(parent);
                string app = Path.Combine(parent, "Gellu.app");
                Note("Building " + app);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[]{"Assets/Scenes/Gellu.unity"},
                    locationPathName = app,
                    targetGroup = BuildTargetGroup.Standalone,
                    target = target, subtarget = (int)StandaloneBuildSubtarget.Player,
                    options = BuildOptions.None
                });
                foreach (var step in report.steps) {
                    foreach (var m in step.messages)
                        if (m.type!=LogType.Log)
                            Note(m.type+" "+m.content);
                }
                var s = report.summary;
                Note(s.platform+" "+s.result+" errors="+s.totalErrors+" warnings="+s.totalWarnings+" bytes="+s.totalSize+" time="+s.totalTime);
                Note("Active platform after build " + EditorUserBuildSettings.activeBuildTarget);
                if (s.result == BuildResult.Succeeded) File.WriteAllText(Path.Combine(Dir,"mac.success"),app);
            } catch(Exception ex) {
                Note("Failed: "+ex.ToString());
            }
        }
    }
}
