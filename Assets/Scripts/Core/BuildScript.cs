// Assets/Scripts/Core/BuildScript.cs
// Called by game-ci/unity-builder via -buildMethod BuildScript.BuildAndroid
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;

public static class BuildScript
{
    static string[] GetScenes()
    {
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var s in EditorBuildSettings.scenes)
            if (s.enabled) scenes.Add(s.path);
        return scenes.ToArray();
    }

    public static void BuildAndroid()
    {
        // Read signing from env (set by game-ci)
        string keystorePath    = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_NAME") ?? "";
        string keystorePass    = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS") ?? "";
        string keyAliasName    = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS_NAME") ?? "";
        string keyAliasPass    = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS_PASS") ?? "";
        string versionStr      = System.Environment.GetEnvironmentVariable("BUILD_VERSION") ?? "1.0.0";

        // Signing
        PlayerSettings.Android.keystoreName = keystorePath;
        PlayerSettings.Android.keystorePass = keystorePass;
        PlayerSettings.Android.keyaliasName = keyAliasName;
        PlayerSettings.Android.keyaliasPass = keyAliasPass;

        // Version
        PlayerSettings.bundleVersion = versionStr;
        PlayerSettings.Android.bundleVersionCode = GetBuildNumber();

        // Player settings
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.pixelfarm.survival");
        PlayerSettings.productName = "PixelFarm";
        PlayerSettings.companyName = "PixelFarm Studios";
        EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

        // Output
        string outputDir = "build/Android";
        if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);
        string outputPath = Path.Combine(outputDir, "PixelFarm.apk");

        var options = new BuildPlayerOptions
        {
            scenes = GetScenes(),
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] ✓ Android APK built: {outputPath} ({summary.totalSize / 1024}KB)");
        }
        else
        {
            Debug.LogError($"[Build] ✗ Build failed: {summary.result}");
            System.Environment.Exit(1);
        }
    }

    static int GetBuildNumber()
    {
        string s = System.Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER") ?? "1";
        return int.TryParse(s, out int n) ? n : 1;
    }
}
#endif
