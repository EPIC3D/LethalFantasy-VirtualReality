using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

// Builds an empty Windows player with the OpenXR loader enabled, so the exact
// 2022.3.62f1-matching XR runtime files can be copied into the mod.
public static class Harvest
{
    static string MakeScene()
    {
        const string p = "Assets/Scenes/Empty.unity";
        var sc = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(sc, p);
        return p;
    }

    public static void Build()
    {
        const string settingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        Directory.CreateDirectory("Assets/XR");
        var perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(settingsPath);
        if (perTarget == null)
        {
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, settingsPath);
        }
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Standalone))
            perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Standalone);
        var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone);
        XRPackageMetadataStore.AssignLoader(general.AssignedSettings, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Standalone);
        EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);

        var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        if (oxr != null) oxr.renderMode = OpenXRSettings.RenderMode.MultiPass;
        AssetDatabase.SaveAssets();

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { MakeScene() },
            locationPathName = "../.harvest/build/Harvest.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport r = BuildPipeline.BuildPlayer(opts);
        Debug.Log("HARVEST RESULT: " + r.summary.result);
        EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
