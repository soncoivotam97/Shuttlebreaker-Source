using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildScript
{
    public static void MakeScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Game");
        go.AddComponent<Game>();
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        PlayerSettings.companyName = "DangSon";
        PlayerSettings.productName = "Shuttlebreaker";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.shuttlebreaker.game");
        // Không ghi đè bundleVersion/bundleVersionCode ở đây: lấy từ
        // ProjectSettings.asset để Application.version trong game khớp
        // bản build (trước đây ép 1.9.0/52 nên menu luôn hiện v1.9.0).
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        // real game logo as app icon (not Unity default)
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/app-icon.png");
        if (icon != null)
        {
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android,
                new[] { icon, icon, icon, icon, icon, icon });
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            try
            {
                var platformIcons = PlayerSettings.GetPlatformIcons(
                    BuildTargetGroup.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
                foreach (var pi in platformIcons) pi.SetTextures(icon, icon);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android,
                    UnityEditor.Android.AndroidPlatformIconKind.Adaptive, platformIcons);
                var legacy = PlayerSettings.GetPlatformIcons(
                    BuildTargetGroup.Android, UnityEditor.Android.AndroidPlatformIconKind.Legacy);
                foreach (var pi in legacy) pi.SetTextures(icon);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android,
                    UnityEditor.Android.AndroidPlatformIconKind.Legacy, legacy);
                var round = PlayerSettings.GetPlatformIcons(
                    BuildTargetGroup.Android, UnityEditor.Android.AndroidPlatformIconKind.Round);
                foreach (var pi in round) pi.SetTextures(icon);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android,
                    UnityEditor.Android.AndroidPlatformIconKind.Round, round);
            }
            catch (System.Exception e) { Debug.Log("ICON adaptive failed: " + e.Message); }
        }
        QualitySettings.antiAliasing = 4;
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.Android.splitApplicationBinary =
            System.Environment.GetEnvironmentVariable("UNITY_SPLIT_OBB") == "1";
        // ensure runtime Shader.Find shaders are included in player builds
        var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.GraphicsSettings>(
            "ProjectSettings/GraphicsSettings.asset");
        if (gs != null)
        {
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            string[] names = { "Standard", "Particles/Standard Unlit", "Unlit/Color", "Unlit/Texture", "Unlit/Transparent", "Sprites/Default" };
            foreach (var n in names)
            {
                var sh = Shader.Find(n);
                if (sh == null) continue;
                bool exists = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) exists = true;
                if (!exists)
                {
                    arr.InsertArrayElementAtIndex(arr.arraySize);
                    arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
                }
            }
            so.ApplyModifiedProperties();
        }
        AssetDatabase.SaveAssets();
    }
    public static void BuildAndroid()
    {
        MakeScene();
        string outPath = System.Environment.GetEnvironmentVariable("UNITY_APK_OUT");
        if (string.IsNullOrEmpty(outPath)) outPath = "Build/Shuttlebreaker.apk";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        // Fixed test keystore so every CI build has the same signature and installs over the previous build.
        string ks = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "shuttlebreaker-test.keystore"));
        Debug.Log("KEYSTORE_PATH " + ks + " exists=" + File.Exists(ks));
        if (File.Exists(ks))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks;
            PlayerSettings.Android.keystorePass = "shuttlebreaker";
            PlayerSettings.Android.keyaliasName = "shuttlebreaker";
            PlayerSettings.Android.keyaliasPass = "shuttlebreaker";
            Debug.Log("KEYSTORE_APPLIED fixed test keystore");
        }
        else Debug.LogWarning("KEYSTORE_MISSING fixed test keystore not found, APK will use debug signing");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = outPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD_RESULT " + report.summary.result + " size=" + report.summary.totalSize +
                  " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(2);
    }
    public static void BuildLinux()
    {
        MakeScene();
        string outPath = System.Environment.GetEnvironmentVariable("UNITY_LINUX_OUT");
        if (string.IsNullOrEmpty(outPath)) outPath = "BuildLinux/Shuttlebreaker";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = outPath,
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD_RESULT " + report.summary.result + " size=" + report.summary.totalSize +
                  " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(2);
    }
    public static void TestMaps()
    {
        for (int ti = 0; ti < 5; ti++)
        {
            var root = World.BuildMap(ti);
            int renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            int textured = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) textured++;
            Debug.Log("MAPTEST ti=" + ti + " renderers=" + renderers + " textured=" + textured);
            Object.DestroyImmediate(root);
        }
    }
    public static void Shot()
    {
        MakeScene();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.EnterPlaymode();
    }
}
