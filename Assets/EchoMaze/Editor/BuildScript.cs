using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoMaze.Editor
{
    /// <summary>
    /// Builds Echo Maze for WebGL (GitHub Pages primary target) and Windows Standalone (PC).
    /// Configured per optimize-web guidance: Gzip + Decompression Fallback for GitHub Pages
    /// (GitHub Pages does not serve custom Content-Encoding headers).
    /// </summary>
    public static class BuildScript
    {
        private const string WebGLOutputDir = "Builds/WebGL";
        private const string WindowsOutputPath = "Builds/Windows/EchoMaze.exe";

        [MenuItem("Echo Maze/Build WebGL (GitHub Pages)")]
        public static void BuildWebGLMenu()
        {
            BuildWebGLInternal(exitOnComplete: false);
        }

        [MenuItem("Echo Maze/Build Windows (PC)")]
        public static void BuildWindowsMenu()
        {
            BuildWindowsInternal(exitOnComplete: false);
        }

        public static void BuildWebGL()
        {
            BuildWebGLInternal(exitOnComplete: true);
        }

        public static void BuildWindows()
        {
            BuildWindowsInternal(exitOnComplete: true);
        }

        [MenuItem("Echo Maze/Apply WebGL GitHub Pages Settings")]
        public static void ApplyWebGLSettings()
        {
            NamedBuildTarget webTarget = NamedBuildTarget.WebGL;

            // GitHub Pages serves static files without Content-Encoding headers,
            // so Decompression Fallback is required when compression is enabled.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "PROJECT:EchoMaze";
            PlayerSettings.stripUnusedMeshComponents = true;

            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(webTarget, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCodeGeneration(webTarget, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetApiCompatibilityLevel(webTarget, ApiCompatibilityLevel.NET_Standard);

            // Browser drives frame rate via requestAnimationFrame.
            PlayerSettings.runInBackground = false;
            QualitySettings.vSyncCount = 0;

            // Ensure echo shadow-casting uses the PC URP asset (Additional Light Shadows ON)
            // rather than a shadowless quality tier.
            SetHighestQualityForWebGL();

#if UNITY_WEBGL
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
#endif
            AssetDatabase.SaveAssets();

            Debug.Log($"[EchoMaze] Applied WebGL settings: compression={PlayerSettings.WebGL.compressionFormat}, " +
                      $"decompressionFallback={PlayerSettings.WebGL.decompressionFallback}, " +
                      $"stripEngineCode={PlayerSettings.stripEngineCode}, " +
                      $"managedStripping={PlayerSettings.GetManagedStrippingLevel(webTarget)}, " +
                      $"exceptions={PlayerSettings.WebGL.exceptionSupport}, " +
                      $"dataCaching={PlayerSettings.WebGL.dataCaching}, " +
                      $"memoryGrowth={PlayerSettings.WebGL.memoryGrowthMode}");
        }

        private static void SetHighestQualityForWebGL()
        {
            string[] names = QualitySettings.names;
            if (names == null || names.Length == 0)
            {
                return;
            }

            int pcIndex = Array.FindIndex(names, n => n.Equals("PC", StringComparison.OrdinalIgnoreCase));
            int targetIndex = pcIndex >= 0 ? pcIndex : names.Length - 1;

            // Ensure QualitySettings.asset allows WebGL on the PC tier (with Additional Light Shadows ON)
            // and uses it as WebGL's default quality level; otherwise WebGL falls back to Mobile (shadows OFF).
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets != null && assets.Length > 0)
            {
                SerializedObject so = new SerializedObject(assets[0]);
                SerializedProperty tiers = so.FindProperty("m_QualitySettings");
                if (tiers != null && targetIndex < tiers.arraySize)
                {
                    SerializedProperty pcTier = tiers.GetArrayElementAtIndex(targetIndex);
                    SerializedProperty excluded = pcTier.FindPropertyRelative("excludedTargetPlatforms");
                    if (excluded != null)
                    {
                        for (int i = excluded.arraySize - 1; i >= 0; i--)
                        {
                            if (excluded.GetArrayElementAtIndex(i).stringValue == "WebGL")
                            {
                                excluded.DeleteArrayElementAtIndex(i);
                            }
                        }
                    }
                }

                SerializedProperty defaults = so.FindProperty("m_PerPlatformDefaultQuality");
                if (defaults != null)
                {
                    for (int i = 0; i < defaults.arraySize; i++)
                    {
                        SerializedProperty entry = defaults.GetArrayElementAtIndex(i);
                        SerializedProperty key = entry.FindPropertyRelative("first");
                        if (key != null && key.stringValue == "WebGL")
                        {
                            entry.FindPropertyRelative("second").intValue = targetIndex;
                            break;
                        }
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            QualitySettings.SetQualityLevel(targetIndex, true);
            Debug.Log($"[EchoMaze] Quality level set to '{names[targetIndex]}' (index {targetIndex}) as WebGL default for shadow occlusion.");
        }

        private static string[] GetEnabledScenes()
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");
            }

            return scenes;
        }

        private static void BuildWebGLInternal(bool exitOnComplete)
        {
            try
            {
                ApplyWebGLSettings();

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                {
                    Debug.Log("[EchoMaze] Switching active build target to WebGL...");
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
                    SetHighestQualityForWebGL();
                }

                string outDir = Path.GetFullPath(WebGLOutputDir);
                if (Directory.Exists(outDir))
                {
                    Directory.Delete(outDir, recursive: true);
                }
                Directory.CreateDirectory(outDir);

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = GetEnabledScenes(),
                    locationPathName = outDir,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };

                Debug.Log($"[EchoMaze] Starting WebGL build -> {outDir}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                LogReport("WebGL", report, outDir);

                if (exitOnComplete)
                {
                    EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (exitOnComplete)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void BuildWindowsInternal(bool exitOnComplete)
        {
            try
            {
                string outPath = Path.GetFullPath(WindowsOutputPath);
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = GetEnabledScenes(),
                    locationPathName = outPath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                Debug.Log($"[EchoMaze] Starting Windows build -> {outPath}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                LogReport("Windows", report, outPath);

                if (exitOnComplete)
                {
                    EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (exitOnComplete)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void LogReport(string label, BuildReport report, string outputLocation)
        {
            Debug.Log($"[EchoMaze] {label} build result: {report.summary.result}, " +
                      $"time: {report.summary.totalTime.TotalSeconds:F1}s, " +
                      $"size: {report.summary.totalSize / (1024f * 1024f):F2} MB, " +
                      $"errors: {report.summary.totalErrors}, warnings: {report.summary.totalWarnings}, " +
                      $"output: {outputLocation}");
        }
    }
}
