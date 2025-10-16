using UnityEngine;

[CreateAssetMenu(fileName = "NewUnitStats", menuName = "Units/Unit Stats")]
public class UnitStatsSO : ScriptableObject
{
    [Header("Основные характеристики")]
    public int maxHealth = 10;
    public int damage = 0;
    public int maxMana = 0;

    [Header("Тип базовой атаки")]
    public AttackType attackType = AttackType.Physical; // дефолтный тип атаки юнита

    [Header("Стоимость действий")]
    public int moveCost = 1;
    public int attackCost = 1;

    [Header("Доп. параметры")]
    public int physicalResistance = 0;   // новый параметр (проценты)
    public int magicResistance = 0;      // проценты (0..100+)
}