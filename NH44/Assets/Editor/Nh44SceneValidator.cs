using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NH44.Editor
{
    /// <summary>
    /// Editor validation tool checking missing script references and legacy real-world
    /// names in the active scene hierarchy.
    /// </summary>
    public static class Nh44SceneValidator
    {
        private static readonly string[] BannedLegacyNames =
        {
            "Delhi", "Gurugram", "Noida", "Sonipat", "Murthal", "Panipat",
            "Karnal", "Kurukshetra", "Ambala", "Chandigarh", "Mohali", "Panchkula",
            "Connaught Place", "India Gate", "DLF", "Brahma Sarovar", "Rajiv Gandhi", "NH-44"
        };

        [MenuItem("NH44/Validate Active Scene")]
        public static void ValidateActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            int missingScripts = 0;
            int legacyNameHits = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                    foreach (string banned in BannedLegacyNames)
                    {
                        if (go.name.IndexOf(banned, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Debug.LogWarning($"[NH44][SceneValidator] Legacy name '{banned}' found on GameObject '{go.name}'.", go);
                            legacyNameHits++;
                        }
                    }
                }
            }

            Debug.Log($"[NH44][SceneValidator] Scene '{scene.name}': {missingScripts} missing script(s), {legacyNameHits} legacy name hit(s).");
        }
    }
}
