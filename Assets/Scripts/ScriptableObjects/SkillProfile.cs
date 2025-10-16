using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/SkillProfile (VFX Steps)", fileName = "NewSkillProfile")]
public class SkillProfile : ScriptableObject
{
    [Header("Fallback animation info (if needed)")]
    [Tooltip("Имя состояния в Animator (например 'Skill_Heal'). Если пусто, можно использовать overrideController или триггеры.")]
    public string skillStateName = "Skill_1";

    public float defaultDuration = 1.0f;
    [Range(0f, 1f)] public float hitNormalizedTime = 0.5f; // fallback если нет triggerHit

    [Header("General audio / options")]
    public AudioClip sfx;
    public float sfxVolume = 1f;

    [Header("Animator override (optional)")]
    public AnimatorOverrideController overrideController;

    [Header("VFX Steps")]
    public List<VFXStep> steps = new List<VFXStep>();

    [Serializable]
    public enum VFXSpawnMode
    {
        World,
        AttackerLocal,
        TargetLocal
    }

    [Serializable]
    public class VFXStep
    {
        [Range(0f, 1f)]
        public float timeNormalized = 0.5f;

        public GameObject prefab;
        public Vector3 offset = Vector3.zero;

        // rotation / alignment controls (как попросил — аналогично AttackProfile)
        public bool useRotation = false;
        public Vector3 rotationEuler = Vector3.zero;
        [HideInInspector] public bool alignToOwner = false;
        [HideInInspector] public bool alignToTarget = false;
        [HideInInspector] public bool alignToDirection = false;
        public float randomRotationDeg = 0f;

        public Vector3 scale = Vector3.one;

        public VFXSpawnMode spawnMode = VFXSpawnMode.World;

        public float lifeTime = -1f;
        public bool triggerHit = false;
        public string note = "";
    }
}
