using System.IO;
using Stralau.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stralau.EditorTools
{
    /// <summary>
    /// One-click project setup: material templates (so Standard shader variants ship in builds),
    /// the main scene, build settings and player settings. Also a macOS build entry point.
    ///   Unity -batchmode -quit -projectPath . -executeMethod Stralau.EditorTools.ProjectSetup.Setup
    ///   Unity -batchmode -quit -projectPath . -executeMethod Stralau.EditorTools.ProjectSetup.BuildMac
    /// </summary>
    public static class ProjectSetup
    {
        const string MatDir = "Assets/Resources/Materials";
        const string ScenePath = "Assets/Scenes/Stralau.unity";

        [MenuItem("Stralau/Setup Project")]
        public static void Setup()
        {
            Directory.CreateDirectory(MatDir);
            MakeMat("Opaque", "Standard", m => { });
            MakeMat("Transparent", "Standard", m =>
            {
                m.SetFloat("_Mode", 3);
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            });
            MakeMat("Cutout", "Standard", m =>
            {
                m.SetFloat("_Mode", 1);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
            });
            MakeMat("Emissive", "Standard", m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            MakeMat("Sky", "Skybox/Procedural", m => { });
            MakeMat("Rain", "Legacy Shaders/Particles/Alpha Blended", m => { m.SetColor("_TintColor", new Color(0.6f, 0.65f, 0.7f, 0.35f)); });
            MakeMat("Terrain", "Nature/Terrain/Standard", m => { });
            AssetDatabase.ImportAsset("Assets/Shaders/Text3D.shader");
            MakeMat("Text", "Stralau/Text3D", m => { });

            ConfigureTextureImports();

            // scene with a single bootstrap object
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Game");
            go.AddComponent<GameBootstrap>();
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "marcusvieira88";
            PlayerSettings.productName = "Stralau 30";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            ApplyIcon();
            AssetDatabase.SaveAssets();
            Debug.Log("[Stralau] project setup complete");
        }

        static void MakeMat(string name, string shader, System.Action<Material> cfg)
        {
            string path = $"{MatDir}/{name}.mat";
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("Missing shader " + shader); return; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                cfg(m);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = sh;
                cfg(m);
                EditorUtility.SetDirty(m);
            }
        }

        static void ConfigureTextureImports()
        {
            var imp = AssetImporter.GetAtPath("Assets/Resources/World/colormap.png") as TextureImporter;
            if (imp != null)
            {
                imp.maxTextureSize = 4096;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
        }

        /// <summary>App icon (Dock, Finder, Cmd-Tab): Assets/Icons/icon.png, generated (dusk skyline, the wave, the 30).</summary>
        static void ApplyIcon()
        {
            const string iconPath = "Assets/Icons/icon.png";
            AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(iconPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (icon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone,
                    System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Repeat(icon, PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Any).Length)), IconKind.Any);
            }
        }

        [MenuItem("Stralau/Build macOS")]
        public static void BuildMac()
        {
            ApplyIcon();
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/macOS/Stralau30.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[Stralau] build result: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
