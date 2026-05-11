using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 공격, 스킬1, 스킬2 입력을 받아 전투 액션으로 분배.
    // 같은 GameObject에 PlayerInput(Send Messages 모드)이 붙어 있어야 OnEvents가 호출된다.
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;
        [SerializeField] private SpriteAnimator anim;

        [Header("Attack1")]
        [SerializeField] private SpriteAnimationClip attack1Clip;
        [SerializeField] private LayerMask enemyMask;

        [Header("Juice")]
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private float hitStopDuration = 0.08f;

        // 한 스윙 동안 이미 맞은 대상 추적, 스윙 시작 시 Clear로 재사용
        private readonly HashSet<IDamageable> swingHits = new();

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (anim == null) anim = GetComponent<SpriteAnimator>();
        }

        private void OnAttack(InputValue value)
        {
            if (!value.isPressed) return;
            if (attack1Clip == null) return;
            StartCoroutine(AttackRoutine(attack1Clip));
        }

        private void OnSkill1(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 스킬1 본구현 (현재 후보: 강공격 / 대시공격 / AoE 중 하나)
            Debug.Log($"[Combat] Skill1 (facing={controller.Facing})");
        }

        private void OnSkill2(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 스킬2 본구현 (현재 후보: 투사체 — 페이싱 방향으로 발사)
            Debug.Log($"[Combat] Skill2 (facing={controller.Facing})");
        }

        private IEnumerator AttackRoutine(SpriteAnimationClip clip)
        {
            if (!controller.TrySetAction(ActionState.Attacking)) yield break;

            anim.Play(clip, restart: true);
            swingHits.Clear();
            int prevFrame = -1;

            while (!anim.IsFinished)
            {
                // 외부 상태 전이 시 즉시 종료, 잔여 hit frame 차단
                if (controller.CurrentAction != ActionState.Attacking) yield break;

                int frame = anim.FrameIndex;
                if (frame != prevFrame && IsHitFrame(clip, frame))
                {
                    int hits = Hitbox.Strike(transform, controller.Facing, clip.hitBoxOffset, clip.hitBoxSize,
                        clip.damage, clip.knockback, enemyMask, swingHits);
                    if (hits > 0)
                    {
                        HitStop.Freeze(hitStopDuration);
                        if (impulseSource != null) impulseSource.GenerateImpulse();
                    }
                }

                prevFrame = frame;
                yield return null;
            }

            // Attacking일 때만 None 복귀, 외부 전이 결과 보존
            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }
        }

        private static bool IsHitFrame(SpriteAnimationClip clip, int frame)
        {
            if (clip.hitFrames == null) return false;
            foreach (var f in clip.hitFrames)
            {
                if (f == frame)
                {
                    return true;
                }
            }

            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (attack1Clip == null) return;
            int facing = (controller != null && Application.isPlaying) ? controller.Facing : 1;
            Vector2 center = (Vector2)transform.position +
                             new Vector2(attack1Clip.hitBoxOffset.x * facing, attack1Clip.hitBoxOffset.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(center, attack1Clip.hitBoxSize);
        }
#endif
    }
}