using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Data/Skill Catalog")]
public class SkillCatalogSO : ScriptableObject
{
    [Tooltip("Список всех SkillSO, которыми может оперировать игра.")]
    public List<SkillSO> skills = new List<SkillSO>();
}
