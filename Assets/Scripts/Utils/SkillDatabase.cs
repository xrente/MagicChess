using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime-индекс: skillID -> SkillSO.
/// —начала пытаетс€ загрузить SkillCatalog (Resources/SkillCatalog), затем fallback на Resources.LoadAll("Skills").
/// ¬ызов BuildIndex() можно делать в Awake DeckManager, либо использовать ленивую инициализацию в GetSkillByID.
/// </summary>
public static class SkillDatabase
{
    private static Dictionary<string, SkillSO> map;
    private static bool initialized = false;

    public static void BuildIndex()
    {
        if (initialized) return;
        map = new Dictionary<string, SkillSO>();

        // 1) Try load SkillCatalog from Resources
        var catalog = Resources.Load<SkillCatalogSO>("SkillCatalog");
        if (catalog != null && catalog.skills != null)
        {
            foreach (var s in catalog.skills)
            {
                if (s == null) continue;
                if (string.IsNullOrEmpty(s.skillID))
                    Debug.LogWarning($"Skill '{s.name}' has empty skillID. Fill skillID in inspector.");
                else
                    map[s.skillID] = s;
            }
        }

        // 2) Fallback: load all SkillSO from Resources/Skills
        if (map.Count == 0)
        {
            var arr = Resources.LoadAll<SkillSO>("Skills");
            foreach (var s in arr)
            {
                if (s == null) continue;
                if (string.IsNullOrEmpty(s.skillID))
                    Debug.LogWarning($"Skill '{s.name}' has empty skillID. Fill skillID in inspector.");
                else
                    map[s.skillID] = s;
            }
        }

        initialized = true;
    }

    public static SkillSO GetSkillByID(string skillID)
    {
        if (!initialized) BuildIndex();
        if (string.IsNullOrEmpty(skillID)) return null;
        map.TryGetValue(skillID, out var so);
        return so;
    }
}
