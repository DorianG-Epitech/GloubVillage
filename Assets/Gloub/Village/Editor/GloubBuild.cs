using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gloub.Village.Editor
{
    /// <summary>Batch entry points: GloubBuild.BuildScene / BuildLinux / BuildWindows.</summary>
    public static class GloubBuild
    {
        [MenuItem("Gloub/Build Scene (batch)")]
        public static void BuildScene()
        {
            Settings();
            VillageBuilder.Build();
            Debug.Log("[GLOUB] scene built");
        }

        static void Settings()
        {
            PlayerSettings.productName = "Gloub Village";
            PlayerSettings.companyName = "Dorian Gomes";
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Vulkan });
        }

        static void Build(BuildTarget target, string path)
        {
            Settings();
            if (!File.Exists(VillageBuilder.ScenePath)) VillageBuilder.Build();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var opts = new BuildPlayerOptions { scenes = new[] { VillageBuilder.ScenePath }, locationPathName = path, target = target, options = BuildOptions.None };
            var rep = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[GLOUB] build {target}: {rep.summary.result} {rep.summary.totalSize / 1e6:0.0} MB errors={rep.summary.totalErrors}");
            if (rep.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux/GloubVillage.x86_64");
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/GloubVillage.exe");
        public static void BuildAll() { BuildScene(); BuildLinux(); }
    }
}
