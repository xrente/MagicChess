using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using System.Reflection;
using UnityEngine.VFX;

[RequireComponent(typeof(Animator))]
public class AttackAnimator : MonoBehaviour
{
    public Animator animator;
    public string idleStateName = "Idle";
    public float tileYOffset = 0.05f;

    private Action<GameObject> onHitCallback;
    private Coroutine attackCoroutine;

    // callback для скилла
    private Action onSkillHitCallback;
    private Coroutine skillCoroutine;

    [Header("Facing / rotation")]
    public Transform visualsRoot; // уже был у тебя — если нет — добавь и привяжи в инспекторе

    [Tooltip("Скорость поворота в градусах/сек (для плавного поворота).")]
    public float turnSpeedDegreesPerSec = 540f; // скорость поворота к цели

    [Tooltip("Если угол до цели меньше, считаем поворот мгновенным (в градусах).")]
    public float instantTurnIfAngleLessThan = 5f;

    // restore settings (поведение возврата)
    [Tooltip("Включить возврат поворота в исходное положение после анимации")]
    public bool restoreFacingAfter = true;

    [Tooltip("Скорость поворота при возврате (градусы/с). Если = 0, возврат будет мгновенным.")]
    public float restoreTurnSpeedDegreesPerSec = 180f;

    [Tooltip("Порог (в градусах) для остановки плавного поворота.")]
    public float restoreThresholdDeg = 0.5f;

    // внутренние переменные для сохранения исходного поворота
    private Quaternion originalVisualRotation = Quaternion.identity;
    private bool hasStoredOriginalRotation = false;
    private Coroutine rotateCoroutine = null;
    private Coroutine restoreCoroutine = null;

    // play attack with profile and owner (owner нужен, например для звука или AttackerLocal spawn)
    public void PlayAttack(GameObject target, Action<GameObject> onHit, AttackProfile profile, GameObject owner)
    {
        // stop previous
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        onHitCallback = onHit;

        if (animator == null) animator = GetComponent<Animator>();

        // start animation (we keep Play behaviour for guaranteed restart)
        string stateName = (profile != null && !string.IsNullOrEmpty(profile.attackStateName)) ? profile.attackStateName : null;
        if (!string.IsNullOrEmpty(stateName))
            animator.Play(stateName, 0, 0f);
        else
            animator.Play(idleStateName, 0, 0f); // fallback

        attackCoroutine = StartCoroutine(AttackRoutine(target, profile, owner));
    }

    private IEnumerator AttackRoutine(GameObject target, AttackProfile profile, GameObject owner)
    {
        // determine clip length
        float clipLength = profile != null ? profile.defaultAttackDuration : 0.9f;
        var infos = animator.GetCurrentAnimatorClipInfo(0);
        if (infos != null && infos.Length > 0 && infos[0].clip != null)
            clipLength = infos[0].clip.length;

        // prepare steps list (sorted by time)
        List<AttackProfile.VFXStep> steps = new List<AttackProfile.VFXStep>();
        if (profile != null && profile.steps != null)
        {
            steps.AddRange(profile.steps.Where(s => s.prefab != null));
            steps = steps.OrderBy(s => s.timeNormalized).ToList();
        }

        bool hitApplied = false;
        float fallbackHitTime = (profile != null) ? profile.hitNormalizedTime * clipLength : 0.45f * clipLength;

        // iterate through steps, waiting until each step time
        int idx = 0;
        float t = 0f;
        while (idx < steps.Count)
        {
            var step = steps[idx];
            float targetTime = Mathf.Clamp01(step.timeNormalized) * clipLength;
            // wait until targetTime
            while (t < targetTime)
            {
                if (target == null && step.spawnMode == AttackProfile.VFXSpawnMode.TargetLocal)
                    break; // target disappeared; skip target-local spawn
                t += Time.deltaTime;
                yield return null;
            }

            // spawn step
            SpawnStepVFX(step, target, owner, profile);

            // if this step should trigger hit
            if (step.triggerHit && !hitApplied)
            {
                onHitCallback?.Invoke(target);
                hitApplied = true;
            }

            idx++;
        }

        // if no step triggered hit, call fallback hit at configured time
        if (!hitApplied)
        {
            // wait until fallbackHitTime
            while (t < fallbackHitTime)
            {
                t += Time.deltaTime;
                yield return null;
            }
            onHitCallback?.Invoke(target);
            hitApplied = true;
        }

        // wait for remaining animation time
        float remaining = Mathf.Max(0f, clipLength - t);
        float waited = 0f;
        while (waited < remaining)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        // вернуть поворот, если нужно
        if (restoreFacingAfter)
        {
            RestoreOriginalRotation(false); // false → плавный по настройке restoreTurnSpeedDegreesPerSec
        }

        // done
        attackCoroutine = null;
        onHitCallback = null;
    }

    private void SpawnStepVFX(AttackProfile.VFXStep step, GameObject target, GameObject owner, AttackProfile profile)
    {
        if (step == null || step.prefab == null) return;

        // prefer visualsRoot (тот, который мы поворачиваем) — fallback на owner.transform
        Transform vRoot = visualsRoot != null ? visualsRoot : (owner != null ? owner.transform : null);

        Vector3 spawnPos = Vector3.zero;
        Quaternion rot = Quaternion.identity;

        // --- compute spawn position/rotation per mode, using visualsRoot for attacker-local ---
        switch (step.spawnMode)
        {
            case AttackProfile.VFXSpawnMode.World:
                spawnPos = (target != null) ? target.transform.position + step.offset
                                           : (vRoot != null ? vRoot.position + step.offset : step.offset);
                rot = Quaternion.Euler(step.rotationEuler);
                break;

            case AttackProfile.VFXSpawnMode.AttackerLocal:
                if (vRoot != null)
                {
                    // compute world pos using visualsRoot local offset (local X right, Z forward)
                    spawnPos = vRoot.TransformPoint(step.offset);
                    // rotation: prefer visualsRoot.rotation as base orientation
                    rot = vRoot.rotation * Quaternion.Euler(step.rotationEuler);
                }
                else if (owner != null)
                {
                    spawnPos = owner.transform.TransformPoint(step.offset);
                    rot = owner.transform.rotation * Quaternion.Euler(step.rotationEuler);
                }
                else
                {
                    spawnPos = step.offset;
                    rot = Quaternion.Euler(step.rotationEuler);
                }
                break;

            case AttackProfile.VFXSpawnMode.TargetLocal:
                if (target != null)
                {
                    // if target is a piece, allow TransformPoint so offset is local to target model
                    spawnPos = target.transform.TransformPoint(step.offset);
                    rot = target.transform.rotation * Quaternion.Euler(step.rotationEuler);
                }
                else
                {
                    // if no target, fallback to tile/world or owner
                    spawnPos = (vRoot != null) ? vRoot.position + step.offset : step.offset;
                    rot = Quaternion.Euler(step.rotationEuler);
                }
                break;
        }

        float life = step.lifeTime;
        Vector3 finalScale = step.scale;

        // spawn via VFXManager if available (it returns / reuses GameObject instance)
        GameObject spawned = null;
        if (VFXManager.Instance != null)
        {
            spawned = VFXManager.Instance.PlayVFX(step.prefab, spawnPos, rot, life);
        }
        else
        {
            spawned = Instantiate(step.prefab, spawnPos, rot);
        }

        if (spawned == null) return;

        // --- If attacker-local AND we have visualsRoot, parent to visualsRoot in local coords ---
        if (step.spawnMode == AttackProfile.VFXSpawnMode.AttackerLocal && vRoot != null)
        {
            // parent with worldPositionStays = false and set local transform to step.offset/rotation
            spawned.transform.SetParent(vRoot, worldPositionStays: false);
            spawned.transform.localPosition = step.offset;
            spawned.transform.localRotation = Quaternion.Euler(step.rotationEuler);
            spawned.transform.localScale = finalScale;

            // Ensure particle systems on the instance simulate in LOCAL space so they follow visualsRoot
            var ps = spawned.GetComponentInChildren<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                if (main.simulationSpace != ParticleSystemSimulationSpace.Local)
                {
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
                ps.Clear(true);
                ps.Play(true);
            }

            // If it's VFX Graph, attempt restart
            var vfx = spawned.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
            if (vfx != null)
            {
                try { vfx.Stop(); vfx.Play(); } catch { }
            }
        }
        else
        {
            // non-attacker-local: just make sure position/rotation/scale are set
            spawned.transform.position = spawnPos;
            spawned.transform.rotation = rot;
            spawned.transform.localScale = finalScale;
        }

        // fallback destroy if no VFXManager pooling
        if (VFXManager.Instance == null)
        {
            Destroy(spawned, (life > 0f) ? life : 3f);
        }
    }

    public void PlaySkill(TileComponent targetTile, Action onEffect, SkillProfile profile, GameObject owner)
    {
        if (skillCoroutine != null)
        {
            StopCoroutine(skillCoroutine);
            skillCoroutine = null;
        }

        onSkillHitCallback = onEffect;

        if (animator == null) animator = GetComponent<Animator>();

        // если профиль имеет overrideController — применим копию (без изменения asset)
        if (profile != null && profile.overrideController != null && animator != null)
        {
            animator.runtimeAnimatorController = new AnimatorOverrideController(profile.overrideController);
        }

        string stateName = (profile != null && !string.IsNullOrEmpty(profile.skillStateName)) ? profile.skillStateName : null;
        if (!string.IsNullOrEmpty(stateName))
            animator.Play(stateName, 0, 0f);

        skillCoroutine = StartCoroutine(SkillRoutine(targetTile, profile, owner));
    }

    private IEnumerator SkillRoutine(TileComponent targetTile, SkillProfile profile, GameObject owner)
    {
        float clipLength = (profile != null) ? profile.defaultDuration : 1f;
        var infos = animator.GetCurrentAnimatorClipInfo(0);
        if (infos != null && infos.Length > 0 && infos[0].clip != null)
            clipLength = infos[0].clip.length;

        // prepare steps
        List<SkillProfile.VFXStep> steps = new List<SkillProfile.VFXStep>();
        if (profile != null && profile.steps != null)
        {
            steps.AddRange(profile.steps.Where(s => s.prefab != null));
            steps = steps.OrderBy(s => s.timeNormalized).ToList();
        }

        bool hitApplied = false;
        float fallbackHitTime = (profile != null) ? profile.hitNormalizedTime * clipLength : 0.5f * clipLength;

        int idx = 0;
        float t = 0f;
        while (idx < steps.Count)
        {
            var step = steps[idx];
            float targetTime = Mathf.Clamp01(step.timeNormalized) * clipLength;
            while (t < targetTime)
            {
                t += Time.deltaTime;
                yield return null;
            }

            SpawnSkillStepVFX(step, targetTile, owner, profile);

            if (step.triggerHit && !hitApplied)
            {
                onSkillHitCallback?.Invoke();
                hitApplied = true;
            }

            idx++;
        }

        if (!hitApplied)
        {
            while (t < fallbackHitTime)
            {
                t += Time.deltaTime;
                yield return null;
            }
            onSkillHitCallback?.Invoke();
            hitApplied = true;
        }

        // wait remaining
        float remaining = Mathf.Max(0f, clipLength - t);
        float waited = 0f;
        while (waited < remaining)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        // restore owner's base controller if present
        if (owner != null)
        {
            var pc = owner.GetComponent<PieceComponent>();
            if (pc != null && pc.baseController != null)
            {
                animator.runtimeAnimatorController = pc.baseController;
            }
        }

        if (restoreFacingAfter)
        {
            RestoreOriginalRotation(false); // false → плавный по настройке restoreTurnSpeedDegreesPerSec
        }
        skillCoroutine = null;
        onSkillHitCallback = null;
    }

    private void SpawnSkillStepVFX(SkillProfile.VFXStep step, TileComponent targetTile, GameObject owner, SkillProfile profile)
    {
        if (step == null || step.prefab == null) return;

        // visuals root (тот, что мы вращаем)
        Transform vRoot = visualsRoot ?? (owner != null ? owner.transform : null);

        // compute a relevant target world position (tile center preferred)
        Vector3 targetWorldPos = Vector3.zero;
        bool haveTargetPos = false;
        if (targetTile != null)
        {
            targetWorldPos = targetTile.transform.position + Vector3.up * tileYOffset;
            haveTargetPos = true;
        }
        else if (owner != null)
        {
            // fallback: use owner forward point (owner position)
            targetWorldPos = owner.transform.position;
            haveTargetPos = true;
        }

        Vector3 spawnPos;
        Quaternion spawnRot;

        // ---------- ATTACKER LOCAL: use predicted rotation ----------
        if (step.spawnMode == SkillProfile.VFXSpawnMode.AttackerLocal)
        {
            // predicted rotation: look from visualsRoot.position to targetWorldPos (Y-only)
            Quaternion predictedRot = (vRoot != null && haveTargetPos)
                ? Quaternion.LookRotation(Vector3.ProjectOnPlane((targetWorldPos - vRoot.position), Vector3.up).normalized, Vector3.up)
                : (vRoot != null ? vRoot.rotation : Quaternion.identity);

            // compute world pos as if visualsRoot already had predictedRot
            if (vRoot != null)
                spawnPos = vRoot.position + predictedRot * step.offset;
            else
                spawnPos = (haveTargetPos ? targetWorldPos + step.offset : step.offset);

            spawnRot = predictedRot * Quaternion.Euler(step.rotationEuler);
        }
        // ---------- TARGET LOCAL: spawn above tile center (unchanged behaviour) ----------
        else if (step.spawnMode == SkillProfile.VFXSpawnMode.TargetLocal)
        {
            if (targetTile != null)
            {
                spawnPos = targetTile.transform.position + Vector3.up * tileYOffset + step.offset;
                spawnRot = Quaternion.Euler(step.rotationEuler);
            }
            else if (vRoot != null)
            {
                // fallback to attacker local if no tile
                Quaternion predictedRot = vRoot.rotation;
                spawnPos = vRoot.position + predictedRot * step.offset;
                spawnRot = predictedRot * Quaternion.Euler(step.rotationEuler);
            }
            else
            {
                spawnPos = step.offset;
                spawnRot = Quaternion.Euler(step.rotationEuler);
            }
        }
        // ---------- WORLD ----------
        else // World
        {
            if (haveTargetPos)
                spawnPos = targetWorldPos + step.offset;
            else if (vRoot != null)
                spawnPos = vRoot.position + step.offset;
            else
                spawnPos = step.offset;
            spawnRot = Quaternion.Euler(step.rotationEuler);
        }

        float life = step.lifeTime;
        Vector3 finalScale = step.scale;

        // spawn via VFXManager if available (it usually returns the instance)
        GameObject spawned = null;
        if (VFXManager.Instance != null)
        {
            spawned = VFXManager.Instance.PlayVFX(step.prefab, spawnPos, spawnRot, life);
        }
        else
        {
            spawned = Instantiate(step.prefab, spawnPos, spawnRot);
        }

        if (spawned == null) return;

        // Если хотим, чтобы эффект потом следовал за моделью — прикрепим к visualsRoot,
        // но сохраняем мировую позицию, чтобы не сместить его.
        if (step.spawnMode == SkillProfile.VFXSpawnMode.AttackerLocal && vRoot != null)
        {
            spawned.transform.SetParent(vRoot, worldPositionStays: true);

            // Обновим локальные трансформы аккуратно (поддерживаем заданный локальный offset):
            // Выставляем локальную позицию так, чтобы world pos оставался (на случай округлений)
            spawned.transform.localPosition = vRoot.InverseTransformPoint(spawned.transform.position);
            spawned.transform.localRotation = Quaternion.Inverse(vRoot.rotation) * spawned.transform.rotation;
            spawned.transform.localScale = finalScale;

            // Если есть ParticleSystem — переключим instance на Local и рестартуем эмит
            var ps = spawned.GetComponentInChildren<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                if (main.simulationSpace != ParticleSystemSimulationSpace.Local)
                {
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
                ps.Clear(true);
                ps.Play(true);
            }

            // VFX Graph: перезапуск (если есть)
            var vfx = spawned.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
            if (vfx != null)
            {
                try { vfx.Stop(); vfx.Play(); } catch { }
            }
        }
        else
        {
            // обычная настройка, не parent'им
            spawned.transform.position = spawnPos;
            spawned.transform.rotation = spawnRot;
            spawned.transform.localScale = finalScale;
        }

        // если нет VFXManager (мы инстанцировали), уничтожим по таймауту
        if (VFXManager.Instance == null)
        {
            Destroy(spawned, (life > 0f) ? life : 3f);
        }
    }

    public void CancelAttack()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        //CleanupSpawnedVfx();
        onHitCallback = null;
        if (animator != null) animator.Play("Idle", 0, 0f);

        // мгновенно вернуть поворот
        if (restoreFacingAfter) RestoreOriginalRotation(true);
    }

    /// <summary>
    /// Мгновенно повернуть visualsRoot к worldPos (по Y only).
    /// </summary>
    public void FaceTargetInstant(Vector3 worldPos)
    {
        if (visualsRoot == null) return;
        Vector3 dir = worldPos - visualsRoot.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        visualsRoot.rotation = targetRot;
    }

    /// <summary>
    /// Начать плавный поворот visualsRoot к worldPos. Если instant==true или угол очень мал - сделает мгновенно.
    /// Возвращает IEnumerator если нужно дождаться (StartCoroutine(...)).
    /// </summary>
    public void FaceTarget(Vector3 worldPos, bool instant = false, float overrideSpeed = -1f)
    {
        if (visualsRoot == null) return;

        // Сохраним исходный поворот только если ещё не сохранён
        if (!hasStoredOriginalRotation)
        {
            originalVisualRotation = visualsRoot.rotation;
            hasStoredOriginalRotation = true;
            // если был запущен корутин восстановления — остановим его, т.к. мы начинаем новый поворот/атака
            if (restoreCoroutine != null)
            {
                StopCoroutine(restoreCoroutine);
                restoreCoroutine = null;
            }
        }

        // отменяем предыдущий поворот
        if (rotateCoroutine != null)
        {
            StopCoroutine(rotateCoroutine);
            rotateCoroutine = null;
        }

        Vector3 dir = worldPos - visualsRoot.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.000001f) return;

        float angle = Vector3.Angle(visualsRoot.forward, dir.normalized);
        if (instant || angle <= instantTurnIfAngleLessThan)
        {
            FaceTargetInstant(worldPos);
            return;
        }

        float speed = (overrideSpeed > 0f) ? overrideSpeed : turnSpeedDegreesPerSec;
        rotateCoroutine = StartCoroutine(RotateRoutine(worldPos, speed));
    }

    private IEnumerator RotateRoutine(Vector3 worldPos, float speedDegreesPerSec)
    {
        if (visualsRoot == null) yield break;

        // recompute target while rotating (in case owner or target moves)
        while (true)
        {
            Vector3 dir = worldPos - visualsRoot.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.000001f) yield break;

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            // smooth rotate
            float step = speedDegreesPerSec * Time.deltaTime;
            visualsRoot.rotation = Quaternion.RotateTowards(visualsRoot.rotation, targetRot, step);

            // stop condition: close enough
            float angleLeft = Quaternion.Angle(visualsRoot.rotation, targetRot);
            if (angleLeft <= 0.5f) break;

            yield return null;
        }

        rotateCoroutine = null;
    }

    private void RestoreOriginalRotation(bool instant = false)
    {
        if (!hasStoredOriginalRotation || visualsRoot == null) return;

        // отменяем текущий restore-корутин, если есть
        if (restoreCoroutine != null)
        {
            StopCoroutine(restoreCoroutine);
            restoreCoroutine = null;
        }

        // если instant или скорость возврата 0 — делаем мгновенно
        if (instant || restoreTurnSpeedDegreesPerSec <= 0f)
        {
            visualsRoot.rotation = originalVisualRotation;
            hasStoredOriginalRotation = false;
            return;
        }

        // иначе запускаем плавный возврат
        restoreCoroutine = StartCoroutine(RotateToRotationRoutine(originalVisualRotation, restoreTurnSpeedDegreesPerSec));
    }

    private IEnumerator RotateToRotationRoutine(Quaternion targetRot, float speedDegPerSec)
    {
        if (visualsRoot == null)
        {
            hasStoredOriginalRotation = false;
            restoreCoroutine = null;
            yield break;
        }

        while (true)
        {
            float step = speedDegPerSec * Time.deltaTime;
            visualsRoot.rotation = Quaternion.RotateTowards(visualsRoot.rotation, targetRot, step);

            float angleLeft = Quaternion.Angle(visualsRoot.rotation, targetRot);
            if (angleLeft <= restoreThresholdDeg) break;

            yield return null;
        }

        visualsRoot.rotation = targetRot; // окончательно выставим
        hasStoredOriginalRotation = false;
        restoreCoroutine = null;
    }
}
