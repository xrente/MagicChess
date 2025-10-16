using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AvailablePieceButton : MonoBehaviour
{
    [Header("UI")]
    public Image icon;
    public TextMeshProUGUI nameText;
    public Button button;

    private PieceDataSO pieceData;

    public System.Action<PieceDataSO> OnClicked;

    public void Init(PieceDataSO data)
    {
        pieceData = data;

        if (icon != null)
        {
            icon.sprite = data != null ? data.icon : null;
            icon.enabled = data != null && data.icon != null;
        }

        if (nameText != null)
        {
            nameText.text = data != null ? (string.IsNullOrEmpty(data.pieceName) ? data.name : data.pieceName) : "Empty";
        }

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OnClicked?.Invoke(pieceData));
        }
    }

    public PieceDataSO GetPieceData() => pieceData;
}
