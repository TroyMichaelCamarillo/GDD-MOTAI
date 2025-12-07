#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Builds or updates the Cold Shot character prefab and its mine prefab with reasonable default wiring.
/// Run via: Tools/Cold Shot/Build Fully Wired Prefabs
/// </summary>
public static class ColdShotPrefabBuilder
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Players/ColdShot.prefab";
    private const string MinePrefabPath = "Assets/Prefabs/Players/ColdShot_Mine.prefab"; // keep near player for now

    [MenuItem("Tools/Cold Shot/Build Fully Wired Prefabs")] 
    public static void BuildPrefabs()
    {
        if (!EnsureFoldersForPath(PlayerPrefabPath) || !EnsureFoldersForPath(MinePrefabPath))
        {
            Debug.LogError("[ColdShotPrefabBuilder] Failed to ensure required folders. Aborting.");
            return;
        }

        // 1. Ensure Mine Prefab
        var minePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MinePrefabPath);
        if (minePrefab == null)
        {
            var mineGo = new GameObject("ColdShot_Mine");
            var sr = mineGo.AddComponent<SpriteRenderer>();
            sr.sprite = null; // Assign a mine sprite later
            sr.sortingOrder = 5;
            var inst = mineGo.AddComponent<ColdShotMineInstance>();
            // Attempt to set enemy mask automatically if 'Enemies' layer exists
            int enemiesLayer = LayerMask.NameToLayer("Enemies");
            if (enemiesLayer >= 0)
            {
                // Set via SerializedObject since field likely private
                var soMine = new SerializedObject(inst);
                var enemyMaskProp = soMine.FindProperty("_enemyMask");
                if (enemyMaskProp != null)
                {
                    enemyMaskProp.intValue = 1 << enemiesLayer;
                    soMine.ApplyModifiedProperties();
                }
            }
            minePrefab = SaveAsPrefab(mineGo, MinePrefabPath);
            Object.DestroyImmediate(mineGo);
        }

        // 2. Build / Update Player Prefab
        GameObject tempPlayer;
        var existingPlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (existingPlayerPrefab != null)
        {
            tempPlayer = (GameObject)PrefabUtility.InstantiatePrefab(existingPlayerPrefab);
        }
        else
        {
            tempPlayer = new GameObject("ColdShot");
        }

        // Ensure a dedicated visual child so scaling visuals doesn't affect logic colliders
        Transform visual = tempPlayer.transform.Find("Visual");
        if (visual == null)
        {
            var visGo = new GameObject("Visual");
            visGo.transform.SetParent(tempPlayer.transform, false);
            visual = visGo.transform;
        }

        // Core visual SpriteRenderer on child
        var srPlayer = visual.GetComponent<SpriteRenderer>() ?? visual.gameObject.AddComponent<SpriteRenderer>();
        // (Sprite left null for user assignment)
        // Provide a consistent default visual scale if currently at 1
        if (Mathf.Approximately(visual.localScale.x, 1f) && Mathf.Approximately(visual.localScale.y, 1f))
        {
            visual.localScale = new Vector3(1.5f, 1.5f, 1f); // enlarge placeholder
        }

        // Movement base (assumes MovementBase class exists in project)
        var movement = tempPlayer.GetComponent<MovementBase>() ?? tempPlayer.AddComponent<MovementBase>();

        // Physics (basic 2D setup)
        var rb = tempPlayer.GetComponent<Rigidbody2D>() ?? tempPlayer.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        var col = tempPlayer.GetComponent<CapsuleCollider2D>();
        if (col == null)
        {
            col = tempPlayer.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.6f, 1.2f);
            col.offset = new Vector2(0f, 0.6f);
        }
        // If MovementBase exposes speed setter, user can tune manually later.

        var sniper = tempPlayer.GetComponent<ColdShotSniper>() ?? tempPlayer.AddComponent<ColdShotSniper>();
        var mineAbility = tempPlayer.GetComponent<ColdShotMineAbility>() ?? tempPlayer.AddComponent<ColdShotMineAbility>();
        var stealth = tempPlayer.GetComponent<ColdShotStealth>() ?? tempPlayer.AddComponent<ColdShotStealth>();
        var beam = tempPlayer.GetComponent<ColdShotBeamUltimate>() ?? tempPlayer.AddComponent<ColdShotBeamUltimate>();

        // Audio source
        var audio = tempPlayer.GetComponent<AudioSource>() ?? tempPlayer.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;

        // Spawn point for mines
        Transform spawnPoint = tempPlayer.transform.Find("MineSpawn");
        if (spawnPoint == null)
        {
            var sp = new GameObject("MineSpawn");
            sp.transform.SetParent(tempPlayer.transform, false);
            sp.transform.localPosition = new Vector3(0.5f, 0f, 0f);
            spawnPoint = sp.transform;
        }

        // Assign private serialized fields via SerializedObject
        // Mine ability: _minePrefab, _spawnPoint
        var soMineAbility = new SerializedObject(mineAbility);
        var minePrefabProp = soMineAbility.FindProperty("_minePrefab");
        if (minePrefabProp != null)
        {
            minePrefabProp.objectReferenceValue = minePrefab;
        }
        var spawnPointProp = soMineAbility.FindProperty("_spawnPoint");
        if (spawnPointProp != null)
        {
            spawnPointProp.objectReferenceValue = spawnPoint;
        }
        soMineAbility.ApplyModifiedProperties();

        // Sniper: attempt to set hit mask (Enemies + CollisionWall) if layers available
        var soSniper = new SerializedObject(sniper);
        var hitMaskProp = soSniper.FindProperty("_hitMask");
        if (hitMaskProp != null)
        {
            int mask = 0;
            int enemies = LayerMask.NameToLayer("Enemies");
            int wall = LayerMask.NameToLayer("CollisionWall");
            if (enemies >= 0) mask |= 1 << enemies;
            if (wall >= 0) mask |= 1 << wall;
            if (mask != 0) hitMaskProp.intValue = mask;
        }
        soSniper.ApplyModifiedProperties();

        // Beam: assign hit mask & projectile mask if layers exist
        var soBeam = new SerializedObject(beam);
        var beamHitMaskProp = soBeam.FindProperty("_hitMask");
        var projMaskProp = soBeam.FindProperty("_projectileMask");
        if (beamHitMaskProp != null)
        {
            int mask = 0;
            int enemies = LayerMask.NameToLayer("Enemies");
            if (enemies >= 0) mask |= 1 << enemies;
            beamHitMaskProp.intValue = mask;
        }
        if (projMaskProp != null)
        {
            int projectileLayer = LayerMask.NameToLayer("Projectiles");
            if (projectileLayer >= 0) projMaskProp.intValue = 1 << projectileLayer;
        }
        soBeam.ApplyModifiedProperties();

        // Assign Player layer if exists
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            tempPlayer.layer = playerLayer;
            visual.gameObject.layer = playerLayer;
        }

        // Tag assignment (if Player tag exists)
        try
        {
            tempPlayer.tag = "Player"; // will only succeed if tag exists
        }
        catch { /* ignore if tag missing */ }

        // Save / Apply prefab
        if (existingPlayerPrefab == null)
        {
            var created = SaveAsPrefab(tempPlayer, PlayerPrefabPath);
            if (created != null)
            {
                Debug.Log("[ColdShotPrefabBuilder] Created Cold Shot prefab: " + PlayerPrefabPath);
            }
            else
            {
                Debug.LogError("[ColdShotPrefabBuilder] Failed to create player prefab at path: " + PlayerPrefabPath);
            }
        }
        else
        {
            PrefabUtility.ApplyPrefabInstance(tempPlayer, InteractionMode.AutomatedAction);
            Debug.Log("[ColdShotPrefabBuilder] Updated Cold Shot prefab.");
        }

        // Verification step
        var verify = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (verify == null)
        {
            Debug.LogError("[ColdShotPrefabBuilder] Verification failed: Player prefab not found after build.");
        }

        Object.DestroyImmediate(tempPlayer);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    // Creates all nested folders for a full asset path (e.g., Assets/Prefabs/Players/ColdShot.prefab)
    private static bool EnsureFoldersForPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return false;
        string folderPath = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
        if (string.IsNullOrEmpty(folderPath)) return false;
        if (!folderPath.StartsWith("Assets"))
        {
            Debug.LogError("[ColdShotPrefabBuilder] Path must start with Assets: " + folderPath);
            return false;
        }
        string[] parts = folderPath.Split('/');
        string cumulative = parts[0]; // Assets
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cumulative + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(cumulative, parts[i]);
            }
            cumulative = next;
        }
        return AssetDatabase.IsValidFolder(folderPath);
    }

    private static GameObject SaveAsPrefab(GameObject go, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        return prefab;
    }
}
#endif