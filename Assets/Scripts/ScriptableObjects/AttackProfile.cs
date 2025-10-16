using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/AttackProfile (VFX Steps)", fileName = "NewAttackProfile")]
public class AttackProfile : ScriptableObject
{
    [Header("Fallback animation info (if needed)")]
    public string attackStateName = "Attack";
    public float defaultAttackDuration = 0.9f;
    [Range(0f, 1f)] public float hitNormalizedTime = 0.45f; // fallback if no step marked as triggerHit

    [Header("General audio / options")]
    public AudioClip hitSfx;
    public float sfxVolume = 1f;

    [Header("Animator override (optional)")]
    public AnimatorOverrideController overrideController;

    [Header("VFX Steps")]
    public List<VFXStep> steps = new List<VFXStep>();

    [Serializable]
    public enum VFXSpawnMode
    {
        World,         // spawn at world position (offset applied as world offset)
        AttackerLocal, // spawn relative to attacker (transform.TransformPoint(offset))
        TargetLocal    // spawn relative to target (target.transform.TransformPoint(offset))
    }

    [Serializable]
    public class VFXStep
    {
        [Range(0f, 1f)]
        public float timeNormalized = 0.5f; // when in animation (0..1)

        public GameObject prefab;           // prefab to spawn

        public Vector3 offset = Vector3.zero; // offset applied according to spawnMode
                                              // new rotation controls for VFX
        public bool useRotation = false;                  // включить кастомную ориентацию
        public Vector3 rotationEuler = Vector3.zero;      // дополнительный поворот в градусах (local)
        [HideInInspector] public bool alignToOwner = false;                 // ориентация = owner.rotation
        [HideInInspector] public bool alignToTarget = false;                // ориентация = target.rotation
        [HideInInspector] public bool alignToDirection = false;             // ориентация по направлению owner -> target (LookRotation)
        public float randomRotationDeg = 0f;              // +/- рандомный угол в градусах вокруг forward (опционально)

        public Vector3 scale = Vector3.one;

        public VFXSpawnMode spawnMode = VFXSpawnMode.World;

        public float lifeTime = -1f;        // how long to keep the spawned instance (-1 => manager default)
        public bool triggerHit = false;     // if true -> on this step AttackAnimator will call onHitCallback
        public string note = "";            // optional editor note
    }
}
