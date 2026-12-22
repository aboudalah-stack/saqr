using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SaqrRoyal.EditorTools
{
    /// <summary>
    /// One-click setup: creates the (empty) main scene, adds it to the build and applies the
    /// Android / iOS player settings. Runs automatically the first time the project is opened,
    /// and from the menu "Saqr Royal > Setup Project".
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string DoneKey = "SaqrRoyal.SetupDone.v1";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                if (!File.Exists(ScenePath) || !EditorPrefs.GetBool(DoneKey, false)) Setup();
            };
        }

        [MenuItem("Saqr Royal/Setup Project")]
        public static void Setup()
        {
            EnsureScene();
            ApplyPlayerSettings();
            EditorPrefs.SetBool(DoneKey, true);
            AssetDatabase.SaveAssets();
            Debug.Log("Saqr Royal: project set up. Open Assets/_Project/Scenes/Main.unity and press Play.");
        }

        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                // The game builds itself at runtime (App), so the scene stays empty.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>The CI build number from Assets/Resources/build.txt (1 when building by hand).</summary>
        public static int BuildNumber()
        {
            try { return int.Parse(System.IO.File.ReadAllText("Assets/Resources/build.txt").Trim()); } catch { return 1; }
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Saqr";
            PlayerSettings.productName = "Saqr Royal";
            int build = BuildNumber();
            PlayerSettings.bundleVersion = "0.1." + build;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.saqr.royal");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.saqr.royal");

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
            PlayerSettings.Android.bundleVersionCode = build;
            // the same signing key on every build, so a new APK installs over the old one (in-app updates)
            if (System.IO.File.Exists("Keys/saqr-royal.keystore"))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = System.IO.Path.GetFullPath("Keys/saqr-royal.keystore");
                PlayerSettings.Android.keystorePass = "JWcsCDQHHkhHSGwXRAbyPti2";
                PlayerSettings.Android.keyaliasName = "saqrroyal";
                PlayerSettings.Android.keyaliasPass = "JWcsCDQHHkhHSGwXRAbyPti2";
            }

            // iOS
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            // Facebook / Google sign-in comes back to the game through saqrroyal://login
            PlayerSettings.iOS.iOSUrlSchemes = new[] { "saqrroyal" };

            ApplyIcon();
        }

        /// <summary>App icon for every platform, from Assets/_Project/Brand/icon.png (replace the file to change it).</summary>
        private static void ApplyIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Brand/icon.png");
            if (icon == null) { Debug.LogWarning("Saqr Royal: Assets/_Project/Brand/icon.png not found, using the default icon."); return; }
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
        }
    }
}
