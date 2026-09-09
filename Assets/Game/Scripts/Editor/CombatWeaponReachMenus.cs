#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CombatWeaponReachMenus
{
    const string AssetDir = "Assets/Game/Resources/Combat";
    const string AssetPath = AssetDir + "/CombatWeaponReachConfig.asset";

    [MenuItem("Game/Combat/Create Or Open Weapon Reach Config")]
    public static void CreateOrOpen()
    {
        EnsureFolder("Assets/Game");
        EnsureFolder("Assets/Game/Resources");
        EnsureFolder(AssetDir);

        var cfg = AssetDatabase.LoadAssetAtPath<CombatWeaponReachConfig>(AssetPath);
        if (!cfg)
        {
            cfg = CombatWeaponReachConfig.CreateDefault();
            AssetDatabase.CreateAsset(cfg, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CombatWeaponReach] Created {AssetPath}");
        }

        CombatWeaponReachConfig.ClearCache();
        Selection.activeObject = cfg;
        EditorGUIUtility.PingObject(cfg);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var name = Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
#endif
