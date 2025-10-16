using Unity.VisualScripting;
using UnityEngine;

public class TileHighlighter : MonoBehaviour
{
    private Material originalMaterial;
    [SerializeField]  private Material moveHighlightMaterial;
    [SerializeField]  private Material attackHighlightMaterial;
    [SerializeField] private Material moveAttackOverlapMaterial;
    [SerializeField] private Material aoeHighlightMaterial;
    [SerializeField] private Material aoeAttackOverlapMaterial;

    private Renderer rend;

    void Start()
    {
        rend = GetComponent<Renderer>();
        if (rend != null)
            originalMaterial = rend.material;
    }

    public void ShowMoveHint()
    {
        rend.material = moveHighlightMaterial;
    }
    
    public void ShowAttackHint()
    {
        rend.material = attackHighlightMaterial;
    }

    public void ShowBothHint()
    {
        if (rend != null)
        {
            rend.material = moveAttackOverlapMaterial;
        }
    }

    public void ShowSkillHint()
    {
        rend.material = aoeHighlightMaterial;
    }

    public void ShowSkillOverlapHint()
    {
        rend.material = aoeAttackOverlapMaterial;
    }

    public void ClearHint()
    {
        if (rend != null)
            rend.material = originalMaterial;
    }
}
