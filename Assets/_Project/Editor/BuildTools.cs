using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LoneWolf.EditorTools
{
    /// <summary>
    /// One-click builds from the menu: Lone Wolf > Build > Web / Windows.
    /// Builds go into the "Builds" folder inside the project (ignored by Git).
    /// </summary>
    public static class BuildTools
    {
        private const string Scene = "Assets/_Project/Scenes/LoneWolf.unity";

        [MenuItem("Lone Wolf/Build/Web (for itch.io)", priority = 20)]
        public static void BuildWeb()
        {
            // Gzip + decompression fallback works on itch.io and most free hosts.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            UseOnlyMobileQualityForWeb();
            Build(BuildTarget.WebGL, "Builds/Web", "Web");
        }

        /// <summary>
        /// The "PC" quality level uses URP features (additional-light shadows, Forward+,
        /// GPU Resident Drawer) that break rendering in WebGL: every lit object fails with
        /// "Mismatch between texture format and sampler type". The web build therefore only
        /// gets the lighter "Mobile" quality level.
        /// </summary>
        private static void UseOnlyMobileQualityForWeb()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[Lone Wolf] Could not open QualitySettings.asset.");
                return;
            }

            var so = new SerializedObject(assets[0]);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                bool isMobile = level.FindPropertyRelative("name").stringValue == "Mobile";
                SerializedProperty excluded = level.FindPropertyRelative("excludedTargetPlatforms");

                int webIndex = -1;
                for (int j = 0; j < excluded.arraySize; j++)
                    if (excluded.GetArrayElementAtIndex(j).stringValue == "WebGL") webIndex = j;

                if (!isMobile && webIndex < 0)
                {
                    excluded.InsertArrayElementAtIndex(excluded.arraySize);
                    excluded.GetArrayElementAtIndex(excluded.arraySize - 1).stringValue = "WebGL";
                }
                else if (isMobile && webIndex >= 0)
                {
                    excluded.DeleteArrayElementAtIndex(webIndex);
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Lone Wolf] Web build will use the Mobile quality level only.");
        }

        [MenuItem("Lone Wolf/Build/Windows", priority = 21)]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Lone Wolf.exe", "Windows");
        }

        private static void Build(BuildTarget target, string path, string label)
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = path,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Lone Wolf] {label} build succeeded: {Path.GetFullPath(path)} " +
                          $"({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalMinutes:0.0} min)");
                EditorUtility.RevealInFinder(path);
            }
            else
            {
                Debug.LogError($"[Lone Wolf] {label} build failed: {summary.result}, {summary.totalErrors} error(s). " +
                               "See the Console for details.");
            }
        }
    }
}
