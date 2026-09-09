#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Force Synty Fantasy Hero materials onto the working URP Lit color-mask shader.
/// Original Shader Graph cannot compile on this Unity/URP version.
/// </summary>
[InitializeOnLoad]
public static class FixPinkSyntyMaterials
{
    const string HeroLitPath =
        "Assets/Synty/PolygonFantasyHeroCharacters/Shaders/POLYGON_CustomCharacters_URP.shader";
    const string GenericBasicPath =
        "Assets/Synty/PolygonGeneric/Shaders/Generic_Basic.shader";
    const string GenericStandardPath =
        "Assets/Synty/PolygonGeneric/Shaders/Generic_Standard.shader";

    static FixPinkSyntyMaterials()
    {
        EditorApplication.delayCall += () => Repair(false);
    }

    [MenuItem("Tools/Rendering/Fix Pink Synty Materials")]
    public static void FixMenu() => Repair(true);

    static void Repair(bool logAlways)
    {
        var hero = AssetDatabase.LoadAssetAtPath<Shader>(HeroLitPath)
                   ?? Shader.Find("Synty/POLYGON_CustomCharacters_URP");
        var basic = AssetDatabase.LoadAssetAtPath<Shader>(GenericBasicPath)
                    ?? Shader.Find("Synty/Generic_Basic");
        var standard = AssetDatabase.LoadAssetAtPath<Shader>(GenericStandardPath)
                       ?? Shader.Find("Synty/Generic_Standard");
        var lit = Shader.Find("Universal Render Pipeline/Lit");

        var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Synty", "Assets/Game" });
        var fixedCount = 0;

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
                continue;

            var needsHeroFix = path.Contains("PolygonFantasyHeroCharacters") && hero != null &&
                               NeedsHeroReassign(mat, hero);
            var needsGenericFix = !needsHeroFix && IsBroken(mat);

            if (!needsHeroFix && !needsGenericFix)
                continue;

            Shader target;
            if (path.Contains("PolygonFantasyHeroCharacters"))
                target = hero ?? lit;
            else if (path.Contains("/Synty/"))
                target = basic ?? standard ?? lit;
            else
                target = lit;

            if (target == null || mat.shader == target)
                continue;

            mat.shader = target;
            EditorUtility.SetDirty(mat);
            fixedCount++;
        }

        if (fixedCount > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"FixPinkSyntyMaterials: reassigned {fixedCount} materials.");
        }
        else if (logAlways)
        {
            Debug.Log("FixPinkSyntyMaterials: nothing to fix.");
        }
    }

    static bool NeedsHeroReassign(Material mat, Shader heroLit)
    {
        if (mat.shader == null)
            return true;
        if (mat.shader == heroLit)
            return false;

        var name = mat.shader.name ?? string.Empty;
        // Broken graph / Built-in ASE / error / wrong Unlit replacement
        return name == "Hidden/InternalErrorShader" ||
               name.Contains("POLYGON_CustomCharacters") ||
               name.Contains("InternalError") ||
               string.IsNullOrEmpty(name);
    }

    static bool IsBroken(Material mat)
    {
        var s = mat.shader;
        return s == null ||
               s.name == "Hidden/InternalErrorShader" ||
               string.IsNullOrEmpty(s.name);
    }
}
#endif
