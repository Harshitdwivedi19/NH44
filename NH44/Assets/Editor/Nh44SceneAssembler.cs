using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NH44.Editor
{
    /// <summary>
    /// One-click Unity Editor menu tool that creates a clean Keshvara vertical slice scene
    /// containing Nh44VerticalSliceBootstrap, a directional sun light, and Main Camera.
    /// </summary>
    public static class Nh44SceneAssembler
    {
        private const string ScenePath = "Assets/Scenes/KeshvaraVerticalSlice.unity";

        [MenuItem("NH44/Assemble Vertical Slice Scene")]
        public static void AssembleVerticalSliceScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure golden-hour directional light
            Light sun = Object.FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.transform.rotation = Quaternion.Euler(28f, -38f, 0f);
                sun.color = new Color(1.0f, 0.90f, 0.74f);
                sun.intensity = 1.9f;
                sun.shadows = LightShadows.Soft;
            }

            // Spawn unified NH44 bootstrap
            var go = new GameObject("NH44_VerticalSlice_Bootstrap");
            go.AddComponent<Nh44VerticalSliceBootstrap>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Selection.activeGameObject = go;
            Debug.Log($"[NH44][SceneAssembler] Saved and opened '{ScenePath}'. Press Play to explore Keshvara.");
        }
    }
}
