#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Relicfall.EditorTools
{
    /// <summary>
    /// Automated mobile build pipeline for Android (.aab / .apk with IL2CPP ARM64)
    /// and Apple iOS/iPadOS (Xcode project ready for Metal & StoreKit 2 signing).
    /// </summary>
    public static class RelicfallBuildPipeline
    {
        [MenuItem("RELICFALL/2. Build Android AAB (IL2CPP ARM64)", false, 20)]
        public static void BuildAndroidAppBundle()
        {
            ConfigureCommonMobilePlayerSettings();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = true;

            string outDir = "Builds/Android";
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = $"{outDir}/RELICFALL.aab",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            ReportResult("Android AAB", BuildPipeline.BuildPlayer(options));
        }

        [MenuItem("RELICFALL/3. Export iOS Xcode Project (Metal + StoreKit 2)", false, 21)]
        public static void ExportIOSXcodeProject()
        {
            ConfigureCommonMobilePlayerSettings();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;

            string outDir = "Builds/iOS";
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = outDir,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            ReportResult("iOS Xcode Export", BuildPipeline.BuildPlayer(options));
        }

        private static void ConfigureCommonMobilePlayerSettings()
        {
            PlayerSettings.companyName = "RelicfallStudios";
            PlayerSettings.productName = "RELICFALL";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.relicfall.frontier");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.relicfall.frontier");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        private static string[] GetEnabledScenes()
        {
            return EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        }

        private static void ReportResult(string label, BuildReport report)
        {
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[RELICFALL Build] {label} SUCCEEDED ({report.summary.totalSize / (1024 * 1024)} MB)");
            }
            else
            {
                Debug.LogError($"[RELICFALL Build] {label} FAILED: {report.summary.result}");
            }
        }
    }
}
#endif
