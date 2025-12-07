#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

public static class ColdShotPrefabCreator
{
    private const string PrefabPath = "Assets/Prefabs/Players/ColdShot.prefab";

    [MenuItem("Tools/Cold Shot/Create Or Update Cold Shot Prefab")]
    public static void CreateOrUpdate()
    {
        // Ensure target folder exists
        var dir = Path.GetDirectoryName(PrefabPath);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir!);
            AssetDatabase.Refresh();
        }

        GameObject root;
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            root = PrefabUtility.InstantiatePrefab(existing) as GameObject;
            if (root == null)
            {
                Debug.LogError("Failed to instantiate existing Cold Shot prefab.");
                return;
            }
        }
        else
        {
            root = new GameObject("ColdShot");
        }

        // Core components
        var sr = root.GetComponent<SpriteRenderer>() ?? root.AddComponent<SpriteRenderer>();
        sr.sprite = null; // Assign a sprite manually later

        var movement = root.GetComponent<MovementBase>() ?? root.AddComponent<MovementBase>();
        // Optionally set default speed if MovementBase exposes it via method (pseudo)
        // movement.SetSpeed(5f); // Uncomment if method exists

        var sniper = root.GetComponent<ColdShotSniper>() ?? root.AddComponent<ColdShotSniper>();
        var mineAbility = root.GetComponent<ColdShotMineAbility>() ?? root.AddComponent<ColdShotMineAbility>();
        var stealth = root.GetComponent<ColdShotStealth>() ?? root.AddComponent<ColdShotStealth>();
        var beam = root.GetComponent<ColdShotBeamUltimate>() ?? root.AddComponent<ColdShotBeamUltimate>();

        // Add an AudioSource if missing (many scripts rely on one)
        if (root.GetComponent<AudioSource>() == null)
        {
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
        }

        // Save / Apply prefab
        if (existing == null)
        {
            var created = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (created != null)
            {
                Debug.Log("Created Cold Shot prefab at " + PrefabPath);
            }
            else
            {
                Debug.LogError("Failed to create Cold Shot prefab.");
            }
        }
        else
        {
            PrefabUtility.ApplyPrefabInstance(root, InteractionMode.AutomatedAction);
            Debug.Log("Updated existing Cold Shot prefab.");
        }

        // Clean up scene instance from creation/update
        Object.DestroyImmediate(root);
    }
}
#endif
