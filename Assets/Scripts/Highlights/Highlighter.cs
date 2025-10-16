using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Highlighter : MonoBehaviour
{
    public Material friendHighlightMaterial;
    public Material enemyHighlightMaterial;

    // хранит актуальные рендереры и их исходные материалы
    private List<Renderer> renderers;
    private List<Material[]> originalMaterialsList;

    void Start()
    {
        // Инициализация списков
        var found = GetComponentsInChildren<Renderer>(includeInactive: true);
        renderers = new List<Renderer>(found.Length);
        originalMaterialsList = new List<Material[]>(found.Length);

        for (int i = 0; i < found.Length; i++)
        {
            var r = found[i];
            if (r == null) continue;
            renderers.Add(r);

            // Сохраняем sharedMaterials (не создавая инстансов)
            var shared = r.sharedMaterials;
            // Копируем массив чтобы не держать ссылку на сам sharedMaterials
            var copy = new Material[shared.Length];
            for (int j = 0; j < shared.Length; j++) copy[j] = shared[j];
            originalMaterialsList.Add(copy);
        }
    }

    public void Highlight()
    {
        // если список пуст — ничего не делать
        if (renderers == null || originalMaterialsList == null) return;

        // выбираем материал в зависимости от команды
        var piece = GetComponent<PieceComponent>();
        var highlightMat = (piece != null && piece.team == 0) ? friendHighlightMaterial : enemyHighlightMaterial;
        if (highlightMat == null) return; // нечего ставить

        // Пробегаем по списку; удаляем уничтоженные рендереры
        for (int i = 0; i < renderers.Count; i++)
        {
            var r = renderers[i];
            if (r == null)
            {
                // удаляем соответствующую запись и двигаем индекс назад
                renderers.RemoveAt(i);
                originalMaterialsList.RemoveAt(i);
                i--;
                continue;
            }

            // Меняем все слоты материала на highlightMat
            var mats = r.materials; // это создаст экземпляры материалов для этого рендера, но это нормально для визуального эффекта
            for (int k = 0; k < mats.Length; k++)
            {
                mats[k] = highlightMat;
            }
            r.materials = mats;
        }
    }

    public void Unhighlight()
    {
        if (renderers == null || originalMaterialsList == null) return;

        for (int i = 0; i < renderers.Count; i++)
        {
            var r = renderers[i];
            if (r == null)
            {
                // удаляем уничтоженные элементы
                renderers.RemoveAt(i);
                originalMaterialsList.RemoveAt(i);
                i--;
                continue;
            }

            // защищаемся: originalMaterialsList может быть короче (на всякий случай)
            if (i >= originalMaterialsList.Count || originalMaterialsList[i] == null) continue;

            // Восстанавливаем оригинальные материалы (shared копия)
            try
            {
                r.materials = originalMaterialsList[i];
            }
            catch
            {
                // на случай, если рендерер внезапно уничтожился между проверкой и присвоением
                // просто игнорируем
            }
        }
    }

    private void OnDisable()
    {
        // При отключении объекта — попробуем восстановить материалы
        Unhighlight();
    }

    private void OnDestroy()
    {
        // При уничтожении — очистка списков (без доступа к рендерам)
        if (renderers != null)
        {
            renderers.Clear();
            renderers = null;
        }
        if (originalMaterialsList != null)
        {
            originalMaterialsList.Clear();
            originalMaterialsList = null;
        }
    }
}
