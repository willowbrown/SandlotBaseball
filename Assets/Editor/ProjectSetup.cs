using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public class PortraitImporter : AssetPostprocessor
{
    // Raise this after changing the settings so Unity imports the portraits again.
    public override uint GetVersion() { return 2; }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Portraits/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = false;
        importer.isReadable = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }
}

public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Baseball/Create Main Scene")]
    public static void CreateScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "Baseball Game";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        CreateSurfaceMaterial();
        AssetDatabase.SaveAssets();
    }

    static void ApplyIcon()
    {
        const string path = "Assets/Icon/AppIcon.png";
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (icon == null) { Debug.LogWarning("No icon at " + path); return; }
        var target = UnityEditor.Build.NamedBuildTarget.Standalone;
        var icons = new Texture2D[PlayerSettings.GetIconSizes(target, IconKind.Any).Length];
        for (int i = 0; i < icons.Length; i++) icons[i] = icon;
        PlayerSettings.SetIcons(target, icons, IconKind.Any);
        AssetDatabase.SaveAssets();
    }

    static void CreateSurfaceMaterial()
    {
        const string path = "Assets/Resources/Surface.mat";
        if (!File.Exists(path)) AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")), path);
    }

    [MenuItem("Baseball/Build Windows Player")]
    public static void Build()
    {
        if (!File.Exists(ScenePath)) CreateScene();
        CreateSurfaceMaterial();
        ApplyIcon();
        var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "Build/BaseballGame.exe",
                                               BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log("BUILD " + report.summary.result);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Baseball/Regenerate Visual Studio Solution")]
    public static void SyncSolution()
    {
        Unity.CodeEditor.CodeEditor.CurrentEditor.SyncAll();
    }
}
