using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PoolVip.EditorTools
{
    /// <summary>
    /// One-click setup: creates the (empty) main scene, adds it to the build and applies the
    /// Android / iOS player settings. Runs automatically the first time the project is opened,
    /// and from the menu "8 Ball Pool VIP > Setup Project".
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string DoneKey = "PoolVip.SetupDone.v1";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                if (!File.Exists(ScenePath) || !EditorPrefs.GetBool(DoneKey, false)) Setup();
            };
        }

        [MenuItem("8 Ball Pool VIP/Setup Project")]
        public static void Setup()
        {
            EnsureScene();
            ApplyPlayerSettings();
            EditorPrefs.SetBool(DoneKey, true);
            AssetDatabase.SaveAssets();
            Debug.Log("8 Ball Pool VIP: project set up. Open Assets/_Project/Scenes/Main.unity and press Play.");
        }

        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                // The game builds itself at runtime (GameBootstrap), so the scene stays empty.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Saqr";
            PlayerSettings.productName = "8 Ball Pool VIP";
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.saqr.eightballvip");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.saqr.eightballvip");

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Android
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.Android.bundleVersionCode = 2;

            // iOS
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            // Facebook / Google sign-in comes back to the game through saqrpool://login
            PlayerSettings.iOS.iOSUrlSchemes = new[] { "saqrpool" };

            // Shadows and MSAA for the "ultra" look; mobile GPUs handle 2x MSAA fine.
            QualitySettings.antiAliasing = 2;
        }
    }
}
