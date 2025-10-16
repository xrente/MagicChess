// Assets/Scripts/Editor/SkillSOEditor.cs
using UnityEngine;
using UnityEditor;
using System;
using System.Linq;

[CustomEditor(typeof(SkillSO), true)]
public class SkillSOEditor : Editor
{
    private SerializedProperty effectsProp;

    private void OnEnable()
    {
        effectsProp = serializedObject.FindProperty("effects");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // Рисуем всё остальное стандартно
        DrawPropertiesExcluding(serializedObject, "effects");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Effects", EditorStyles.boldLabel);

        // Кнопка “Добавить эффект”
        if (GUILayout.Button("Add Effect"))
        {
            ShowAddEffectMenu();
        }

        // Список эффектов
        for (int i = 0; i < effectsProp.arraySize; i++)
        {
            var elem = effectsProp.GetArrayElementAtIndex(i);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(elem, new GUIContent($"Element {i}"), true);

            if (GUILayout.Button("–", GUILayout.Width(20)))
            {
                effectsProp.DeleteArrayElementAtIndex(i);
                break; // Чтобы избежать проблем со сдвигом индексов
            }
            EditorGUILayout.EndHorizontal();
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void ShowAddEffectMenu()
    {
        var menu = new GenericMenu();

        // Находим все не-абстрактные подклассы SkillEffect
        var types = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.GetName().Name == "Assembly-CSharp")  // или весь домен, если эффекты в других сборках
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(SkillEffect).IsAssignableFrom(t)
                        && !t.IsAbstract);

        foreach (var t in types.OrderBy(t => t.Name))
        {
            menu.AddItem(
                new GUIContent(t.Name),
                false,
                () =>
                {
                    effectsProp.arraySize++;
                    var newElem = effectsProp.GetArrayElementAtIndex(effectsProp.arraySize - 1);
                    newElem.managedReferenceValue = Activator.CreateInstance(t);
                    serializedObject.ApplyModifiedProperties();
                });
        }

        menu.ShowAsContext();
    }
}