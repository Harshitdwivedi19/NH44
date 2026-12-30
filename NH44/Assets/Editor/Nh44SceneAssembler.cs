using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NH44.Editor
{
    /// <summary>
    /// One-click Unity Editor menu tool that creates a clean Keshvara city vertical slice scene
    /// containing Nh44VerticalSliceBootstrap with all Blender FBX prefabs wired up,
    /// a golden-hour directional sun light, and Main Camera.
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
                sun.transform.rotation = Quaternion.Euler(24f, -42f, 0f);
                sun.color = new Color(1.0f, 0.86f, 0.66f);
                sun.intensity = 2.0f;
                sun.shadows = LightShadows.Soft;
            }

            // Spawn unified NH44 bootstrap & wire Blender FBX assets
            var go = new GameObject("NH44_VerticalSlice_Bootstrap");
            var bootstrap = go.AddComponent<Nh44VerticalSliceBootstrap>();

            var so = new SerializedObject(bootstrap);
            so.FindProperty("chaiCartPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/prop.keshvara_tea_cart.fbx");
            so.FindProperty("sedanPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/veh.vahan_sedan.fbx");
            so.FindProperty("copperHearthPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/env.keshvara_copper_hearth.fbx");
            so.FindProperty("heroPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/char.arnav_verma.fbx");
            so.FindProperty("asphaltBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/asphalt_Base.jpg");
            so.FindProperty("asphaltNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/asphalt_Normal.png");
            so.FindProperty("paversBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/pavers_Base.jpg");
            so.FindProperty("paversNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/pavers_Normal.png");
            so.FindProperty("brickBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/brick_Base.jpg");
            so.FindProperty("brickNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/brick_Normal.png");
            so.FindProperty("plasterBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/plaster_Base.jpg");
            so.FindProperty("plasterNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/plaster_Normal.png");
            so.FindProperty("woodBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/wood_Base.jpg");
            so.FindProperty("woodNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/wood_Normal.png");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Selection.activeGameObject = go;
            Debug.Log($"[NH44][SceneAssembler] Saved and opened '{ScenePath}' with city layout, minimap, and Blender assets wired.");
        }
    }
}
