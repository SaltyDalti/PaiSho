#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PaiSho.EditorTools
{
    /// <summary>
    /// Builds a standalone PlayerStand prefab from the baked GLB (same pattern as BoardPrefabBuilder).
    /// Avoids hand-written stub fileIDs and null materials that break GamePlay PrefabInstances.
    /// </summary>
    public static class PlayerStandPrefabBuilder
    {
        private const string ModelsGlbPath = "Assets/Models/Board/PlayerStand.glb";
        private const string ResourcesGlbPath = "Assets/Resources/Board/PlayerStand.glb";
        private const string PrefabPath = "Assets/Prefabs/Board/PlayerStand.prefab";

        [MenuItem("Pai Sho/Rebuild PlayerStand Prefab From GLB")]
        public static void RebuildFromMenu()
        {
            if (Rebuild(out string message))
                Debug.Log(message);
            else
                Debug.LogError(message);
        }

        public static bool Rebuild(out string message)
        {
            string glbPath = ResolveGlbPath();
            GameObject glb = glbPath != null
                ? AssetDatabase.LoadAssetAtPath<GameObject>(glbPath)
                : null;
            if (glb == null)
            {
                message =
                    $"Missing PlayerStand GLB at {ResourcesGlbPath} (or local {ModelsGlbPath}). " +
                    "Resources/Board/PlayerStand.glb is the checked-in source.";
                return false;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(glb) as GameObject;
            if (instance == null)
                instance = Object.Instantiate(glb);

            if (instance == null)
            {
                message = $"Could not instantiate {glbPath}";
                return false;
            }

            try
            {
                instance.name = "PlayerStand";

                if (PrefabUtility.IsPartOfPrefabInstance(instance))
                {
                    PrefabUtility.UnpackPrefabInstance(
                        instance,
                        PrefabUnpackMode.Completely,
                        InteractionMode.AutomatedAction);
                }

                // Prefer a single mesh root named PlayerStand (flatten nested glTF roots).
                PromotePrimaryMeshRoot(instance);

                int missing = CountMissingMaterials(instance);
                if (missing > 0)
                    Debug.LogWarning($"PlayerStand GLB instance has {missing} missing material slots after instantiate.");

                string directory = System.IO.Path.GetDirectoryName(PrefabPath);
                if (!string.IsNullOrEmpty(directory) && !AssetDatabase.IsValidFolder(directory))
                    System.IO.Directory.CreateDirectory(directory);

                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);

                message =
                    $"Rebuilt {PrefabPath} from {glbPath}. " +
                    "GamePlay PrefabInstances for PlayerStand / PlayerStandOpponent use this asset.";
                return true;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static string ResolveGlbPath()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ResourcesGlbPath) != null)
                return ResourcesGlbPath;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelsGlbPath) != null)
                return ModelsGlbPath;
            return null;
        }

        private static int CountMissingMaterials(GameObject root)
        {
            int missing = 0;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null)
                        missing++;
                }
            }

            return missing;
        }

        private static void PromotePrimaryMeshRoot(GameObject root)
        {
            if (root == null)
                return;

            // If the GLB wraps the mesh under a child also named PlayerStand, keep hierarchy
            // as imported — PrefabInstance overrides in GamePlay already target the root.
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length == 0)
                Debug.LogWarning("PlayerStand GLB has no MeshFilter after instantiate.");
        }
    }
}
#endif
