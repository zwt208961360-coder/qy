using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Qingyun.Game;

namespace Qingyun.EditorTools
{
    public static class QingyunMenu
    {
        [MenuItem("Qingyun/Create Test Scene")]
        public static void CreateTestScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("QingyunBootstrap");
            go.AddComponent<QingyunBootstrap>();
            System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
            const string path = "Assets/Scenes/Arena.unity";
            EditorSceneManager.SaveScene(scene, path);
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool has = false;
            foreach (var s in list) if (s.path == path) has = true;
            if (!has) { list.Insert(0, new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = list.ToArray(); }
            AssetDatabase.SaveAssets();
            Debug.Log("[Qingyun] Scene saved: " + path + ". Press Play.");
        }
    }
}
