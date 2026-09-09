#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class CombatSimMenus
{
    [MenuItem("Game/Combat/Add CombatSimOpponent To Selected")]
    public static void AddSimToSelected()
    {
        var go = Selection.activeGameObject;
        if (!go)
        {
            EditorUtility.DisplayDialog("Combat Sim", "先选中场景中的 NPC。", "OK");
            return;
        }

        var sim = go.GetComponent<CombatSimOpponent>();
        if (!sim)
            sim = Undo.AddComponent<CombatSimOpponent>(go);

        if (!go.GetComponent<CombatHealth>())
            Undo.AddComponent<CombatHealth>(go);

        sim.LoadDefaultFullCoverQueue();
        sim.sessionMode = CombatSimOpponent.SessionMode.ScriptedQueue;

        EditorUtility.SetDirty(go);
        Debug.Log($"[CombatSim] Added CombatSimOpponent + full-cover queue to '{go.name}'.");
    }

    [MenuItem("Game/Combat/Load Full-Cover Sim Queue On Selected")]
    public static void LoadQueueOnSelected()
    {
        var go = Selection.activeGameObject;
        var sim = go ? go.GetComponent<CombatSimOpponent>() : null;
        if (!sim)
        {
            EditorUtility.DisplayDialog("Combat Sim", "选中带 CombatSimOpponent 的 NPC。", "OK");
            return;
        }

        Undo.RecordObject(sim, "Load Full-Cover Sim Queue");
        sim.LoadDefaultFullCoverQueue();
        EditorUtility.SetDirty(sim);
    }
}
#endif
