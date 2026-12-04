using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BuzzKill.EditorTools
{
    public static class Setup
    {
        const string Root = "Assets/BuzzKill/";

        [MenuItem("BuzzKill/Setup Project")]
        public static void Run()
        {
            Directory.CreateDirectory(Root + "Resources");
            Directory.CreateDirectory(Root + "Settings");
            Directory.CreateDirectory(Root + "Scenes");

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Root + "Settings/URP.asset");
            if (pipeline == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, Root + "Settings/URP-Renderer.asset");
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, Root + "Settings/URP.asset");
            }
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 30;
            var so = new SerializedObject(pipeline);
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1;
            so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }

            MakeMaterial("Surface", "Universal Render Pipeline/Lit", m => m.SetFloat("_Smoothness", 0.18f));
            MakeMaterial("Glow", "Universal Render Pipeline/Unlit", m => { });

            if (AssetDatabase.LoadAssetAtPath<Balance>(Root + "Resources/Balance.asset") == null)
            {
                var balance = ScriptableObject.CreateInstance<Balance>();
                balance.FillDefaults();
                AssetDatabase.CreateAsset(balance, Root + "Resources/Balance.asset");
            }

            const string scenePath = Root + "Scenes/BuzzKill.unity";
            if (!File.Exists(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, scenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

            PlayerSettings.companyName = "BuzzKillTeam";
            PlayerSettings.productName = "BuzzKill";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
        }

        static void MakeMaterial(string name, string shader, System.Action<Material> tune)
        {
            var path = Root + "Resources/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var m = new Material(Shader.Find(shader));
            tune(m);
            AssetDatabase.CreateAsset(m, path);
        }

        [MenuItem("BuzzKill/Build Windows")]
        public static void Build()
        {
            Run();
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "Build/BuzzKill.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"BUZZKILL BUILD {report.summary.result} errors={report.summary.totalErrors}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
