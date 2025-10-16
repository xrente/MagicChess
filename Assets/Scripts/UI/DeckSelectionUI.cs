using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class PieceDropdown
{
    public PieceType pieceType;
    public TMP_Dropdown dropdown;
}

public class DeckSelectionUI : MonoBehaviour
{
    public List<PieceDropdown> pieceDropdowns;

    [Header("UI Выбор стороны")]
    public Toggle whiteToggle; // true = белые, false = чёрные
    public Button applyButton;

    private Dictionary<PieceType, List<PieceDataSO>> optionsByType = new();
    private Dictionary<PieceType, PieceDataSO> selectedByType = new();

    void Start()
    {
        LoadOptions();
        PopulateDropdowns();

        applyButton.onClick.AddListener(ApplyDeck);
    }

    void LoadOptions()
    {
        PieceDataSO[] allPieces = Resources.LoadAll<PieceDataSO>("Pieces");
        foreach (PieceType type in System.Enum.GetValues(typeof(PieceType)))
        {
            var list = allPieces.Where(p => p.pieceType == type).ToList();
            optionsByType[type] = list;
        }
    }

    void PopulateDropdowns()
    {
        foreach (var pd in pieceDropdowns)
        {
            var options = optionsByType[pd.pieceType];
            pd.dropdown.ClearOptions();

            var dropdownOptions = options.Select(p => new TMP_Dropdown.OptionData(p.pieceName)).ToList();
            pd.dropdown.AddOptions(dropdownOptions);

            pd.dropdown.onValueChanged.AddListener((index) =>
            {
                selectedByType[pd.pieceType] = options[index];
            });

            // Устанавливаем по умолчанию
            if (options.Count > 0)
            {
                pd.dropdown.value = 0;
                selectedByType[pd.pieceType] = options[0];
            }
        }
    }

    public void ApplyDeck()
    {
        bool isWhite = whiteToggle.isOn;

        foreach (var pd in pieceDropdowns)
        {
            var options = optionsByType[pd.pieceType];
            var selected = options[pd.dropdown.value];
            DeckManager.Instance.SetPieceFor(pd.pieceType, selected, isWhite);
            Debug.Log($"Применено: {(isWhite ? "Белые" : "Чёрные")} → {pd.pieceType} = {selected.pieceName}");
        }
    }
}