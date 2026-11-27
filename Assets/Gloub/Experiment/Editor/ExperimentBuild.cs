using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Gloub.Experiment.Editor
{
    /// <summary>
    /// Builds the "THE GLOUB EXPERIMENT" scene and players.
    /// Batch: -executeMethod Gloub.Experiment.Editor.ExperimentBuild.BuildLinux / BuildWindows / BuildAll
    /// </summary>
    public static class ExperimentBuild
    {
        public const string ScenePath = "Assets/Scenes/GloubExperiment.unity";
        const string Mats = "Assets/Gloub/Village/Materials/";

        [MenuItem("Gloub/Experiment/Build Experiment Scene")]
        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("GloubExperiment");
            var w = go.AddComponent<ExpWorld>();
            w.GloubPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gloub/Gloub.prefab");
            w.LitTemplate = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Stone.mat");
            w.UnlitTemplate = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Flame.mat");
            if (w.GloubPrefab == null || w.LitTemplate == null || w.UnlitTemplate == null) Debug.LogError("[EXP] missing prefab/material");
            // fog must be on in the saved scene so URP keeps the fog shader variants in the player
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 105f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // a disabled light so the scene template has a directional light reference for URP shadows
            EditorSceneManager.SaveScene(scene, ScenePath);
            WriteDefaultConfig(false);
            AssetDatabase.SaveAssets();
            Debug.Log("[EXP] scene built " + ScenePath);
        }

        static void WriteDefaultConfig(bool overwrite)
        {
            string p = "Assets/StreamingAssets/experiment.json";
            if (File.Exists(p) && !overwrite) return;
            Directory.CreateDirectory("Assets/StreamingAssets");
            File.WriteAllText(p, JsonUtility.ToJson(new ExpConfig(), true));
            AssetDatabase.ImportAsset(p);
        }

        static void Settings()
        {
            PlayerSettings.productName = "The Gloub Experiment";
            PlayerSettings.companyName = "Dorian Gomes";
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 576;
            PlayerSettings.defaultScreenHeight = 1024;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Vulkan });
        }

        static void Build(BuildTarget target, string path)
        {
            BuildScene();
            string oldName = PlayerSettings.productName;
            int oldW = PlayerSettings.defaultScreenWidth, oldH = PlayerSettings.defaultScreenHeight;
            Settings();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = path, target = target, options = BuildOptions.None };
            var rep = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[EXP] build {target}: {rep.summary.result} {rep.summary.totalSize / 1e6:0.0} MB errors={rep.summary.totalErrors}");
            // keep the village's player settings untouched in the repo
            PlayerSettings.productName = oldName;
            PlayerSettings.defaultScreenWidth = oldW; PlayerSettings.defaultScreenHeight = oldH;
            AssetDatabase.SaveAssets();
            if (rep.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, "Builds/Experiment/Linux/GloubExperiment.x86_64");
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Experiment/Windows/GloubExperiment.exe");
        public static void BuildAll() { BuildLinux(); BuildWindows(); }
    }
}
