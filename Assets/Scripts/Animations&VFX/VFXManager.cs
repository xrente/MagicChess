// VFXManager.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX; // optional - only if you use VisualEffect

public class VFXManager : MonoBehaviour
{
    public static VFXManager Instance { get; private set; }

    [Header("Hit FX Prefabs (assign in inspector)")]
    public GameObject impactPrefab;   // small burst (ParticleSystem) or VFX Graph prefab
    public GameObject smokePrefab;    // smoke puff prefab

    [Header("Pooling / lifetime")]
    public float defaultLifeTimeImpact = 1.0f;
    public float defaultLifeTimeSmoke = 2.5f;
    public float returnToPoolDelay = 0.1f; // small delay before returning to pool

    // pool keyed by prefab
    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();

    void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else Instance = this;
        // optional: DontDestroyOnLoad(gameObject);
    }

    // General play method: returns the spawned (or reused) instance
    public GameObject PlayVFX(GameObject prefab, Vector3 pos, Quaternion rot, float life = -1f)
    {
        if (prefab == null) return null;
        if (life <= 0f)
        {
            // pick reasonable default for known prefabs
            if (prefab == impactPrefab) life = defaultLifeTimeImpact;
            else if (prefab == smokePrefab) life = defaultLifeTimeSmoke;
            else life = 2f;
        }

        var instance = GetFromPoolOrInstantiate(prefab, pos, rot);
        // if instance contains VisualEffect, ensure it plays
        var vfx = instance.GetComponent<UnityEngine.VFX.VisualEffect>();
        if (vfx != null) vfx.Play();

        // if ParticleSystem exists and has PlayOnAwake, it's fine; else play manual
        var ps = instance.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            if (!ps.isPlaying) ps.Play();
        }

        StartCoroutine(ReturnToPoolAfter(prefab, instance, life));
        return instance;
    }

    // Convenience for the "hit" FX (burst + smoke)
    public void SpawnHitFX(Vector3 position, Vector3? smokeOffset = null)
    {
        if (impactPrefab != null) PlayVFX(impactPrefab, position, Quaternion.identity, defaultLifeTimeImpact);
        Vector3 sPos = position + (smokeOffset ?? new Vector3(0f, 0.15f, 0f));
        if (smokePrefab != null) PlayVFX(smokePrefab, sPos, Quaternion.identity, defaultLifeTimeSmoke);
    }

    // Internal: get instance from pool if available
    private GameObject GetFromPoolOrInstantiate(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        if (!pools.TryGetValue(prefab, out var q))
        {
            q = new Queue<GameObject>();
            pools[prefab] = q;
        }

        GameObject instance = null;
        while (q.Count > 0)
        {
            var cand = q.Dequeue();
            if (cand != null) { instance = cand; break; }
        }

        if (instance == null)
        {
            instance = Instantiate(prefab, pos, rot);
        }
        else
        {
            instance.transform.position = pos;
            instance.transform.rotation = rot;
            instance.SetActive(true);
        }

        return instance;
    }

    // Return instance to pool (deactivate it)
    private IEnumerator ReturnToPoolAfter(GameObject prefab, GameObject instance, float delay)
    {
        yield return new WaitForSeconds(delay + returnToPoolDelay);

        if (instance == null) yield break;

        // try to stop VFX/particles gracefully
        var vfx = instance.GetComponent<UnityEngine.VFX.VisualEffect>();
        if (vfx != null)
        {
            try { vfx.Stop(); } catch { }
        }
        var ps = instance.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            try { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); } catch { }
        }

        instance.SetActive(false);

        if (!pools.TryGetValue(prefab, out var q))
        {
            q = new Queue<GameObject>();
            pools[prefab] = q;
        }
        q.Enqueue(instance);
    }

    // Optional: force clear pool (for scene unloads / editor cleanup)
    public void ClearPool()
    {
        foreach (var kv in pools)
            foreach (var go in kv.Value)
                if (go != null) Destroy(go);
        pools.Clear();
    }
}
