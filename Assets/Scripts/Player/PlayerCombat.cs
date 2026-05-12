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

        [Header("Attack")]
        [SerializeField] private SpriteAnimationClip attack1Clip;
        [SerializeField] private SpriteAnimationClip attack2Clip;
        [SerializeField] private LayerMask enemyMask;

        [Header("Air Attack")]
        [SerializeField] private SpriteAnimationClip airAttackForwardClip;
        [SerializeField] private SpriteAnimationClip airAttackUpClip;
        [SerializeField] private SpriteAnimationClip diveReadyClip;
        [SerializeField] private SpriteAnimationClip diveLoopClip;
        [SerializeField] private SpriteAnimationClip diveEndClip;
        [SerializeField] private float diveSpeed = 25f;

        [Header("Juice")]
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private float hitStopDuration = 0.08f;

        // 한 스윙 동안 이미 맞은 대상 추적, 스윙 시작 시 Clear로 재사용
        private readonly HashSet<IDamageable> swingHits = new();

        // attack1 도중 Attack 입력이 들어오면 큐, attack1 종료 시 attack2 자동 발사
        private bool chainQueued;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (anim == null) anim = GetComponent<SpriteAnimator>();
        }

        private void OnAttack(InputValue value)
        {
            if (!value.isPressed) return;

            // 공중: vy 입력 따라 정면/상단/다이브 분기, 체인 없음
            if (!controller.Grounded)
            {
                if (controller.CurrentAction == ActionState.Attacking) return;

                float y = controller.MoveInputY;
                if (y < -0.5f && diveReadyClip != null && diveLoopClip != null)
                {
                    StartCoroutine(DiveAttackRoutine());
                    return;
                }

                SpriteAnimationClip airClip = (y > 0.5f && airAttackUpClip != null)
                    ? airAttackUpClip
                    : airAttackForwardClip;
                if (airClip == null) return;
                StartCoroutine(AttackRoutine(airClip, isChainStep: false));
                return;
            }

            // 지상: 1->2 체인
            if (attack1Clip == null) return;

            // Attacking 중이면 체인 큐만 세팅, 아니면 첫 swing 시작
            if (controller.CurrentAction == ActionState.Attacking)
            {
                chainQueued = true;
                return;
            }

            chainQueued = false;
            StartCoroutine(AttackRoutine(attack1Clip, isChainStep: false));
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

        private IEnumerator AttackRoutine(SpriteAnimationClip clip, bool isChainStep)
        {
            // 첫 swing 만 state 진입과 facing 잠금, 체인 step 은 Attacking 유지하며 이어감
            if (!isChainStep)
            {
                if (!controller.TrySetAction(ActionState.Attacking)) yield break;
                controller.FaceInput();
            }

            anim.Play(clip, restart: true);
            swingHits.Clear();
            int prevFrame = -1;

            while (!anim.IsFinished)
            {
                // 외부 상태 전이 시 즉시 종료, 잔여 hit frame 차단
                if (controller.CurrentAction != ActionState.Attacking) yield break;

                int frame = anim.FrameIndex;
                if (frame != prevFrame && clip.IsHitFrame(frame))
                {
                    int hits = Hitbox.Strike(transform, controller.Facing, clip.hitBoxOffset, clip.hitBoxSize, clip.damage, clip.knockback, enemyMask, swingHits);
                    if (hits > 0)
                    {
                        HitStop.Freeze(hitStopDuration);
                        if (impulseSource != null) impulseSource.GenerateImpulse();
                    }
                }

                prevFrame = frame;
                yield return null;
            }

            // attack1 종료 시 큐 있으면 attack2 로 잇기, air swing 은 체인 X (clip == attack1Clip 가드)
            if (!isChainStep && clip == attack1Clip && chainQueued && attack2Clip != null
                && controller.CurrentAction == ActionState.Attacking)
            {
                chainQueued = false;
                StartCoroutine(AttackRoutine(attack2Clip, isChainStep: true));
                yield break;
            }

            // Attacking일 때만 None 복귀, 외부 전이 결과 보존
            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }

            chainQueued = false;
        }

        private IEnumerator DiveAttackRoutine()
        {
            if (!controller.TrySetAction(ActionState.Attacking)) yield break;
            controller.FaceInput();
            chainQueued = false;

            // Phase 1: rdy windup, vy 거의 정지로 hover
            anim.Play(diveReadyClip, restart: true);
            while (!anim.IsFinished)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                controller.SetVelocity(new Vector2(0f, -0.5f));
                yield return new WaitForFixedUpdate();
            }

            // Phase 2: loop 강제 낙하, hitFrame 마다 hitbox, grounded 까지
            anim.Play(diveLoopClip, restart: true);
            swingHits.Clear();
            int prevFrame = -1;
            while (!controller.Grounded)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                controller.SetVelocity(new Vector2(0f, -diveSpeed));

                int frame = anim.FrameIndex;
                if (frame != prevFrame && diveLoopClip.IsHitFrame(frame))
                {
                    int hits = Hitbox.Strike(transform, controller.Facing, diveLoopClip.hitBoxOffset, diveLoopClip.hitBoxSize, diveLoopClip.damage, diveLoopClip.knockback, enemyMask, swingHits);
                    if (hits > 0)
                    {
                        HitStop.Freeze(hitStopDuration);
                        if (impulseSource != null) impulseSource.GenerateImpulse();
                    }
                }
                prevFrame = frame;
                yield return new WaitForFixedUpdate();
            }

            // Phase 3: End 착지 임팩트, 카메라 임펄스 + End hitFrame 으로 충격파
            if (impulseSource != null) impulseSource.GenerateImpulse();
            if (diveEndClip != null)
            {
                anim.Play(diveEndClip, restart: true);
                swingHits.Clear();
                prevFrame = -1;
                while (!anim.IsFinished)
                {
                    if (controller.CurrentAction != ActionState.Attacking) yield break;
                    int frame = anim.FrameIndex;
                    if (frame != prevFrame && diveEndClip.IsHitFrame(frame))
                    {
                        int hits = Hitbox.Strike(transform, controller.Facing, diveEndClip.hitBoxOffset, diveEndClip.hitBoxSize, diveEndClip.damage, diveEndClip.knockback, enemyMask, swingHits);
                        if (hits > 0)
                        {
                            HitStop.Freeze(hitStopDuration);
                        }
                    }
                    prevFrame = frame;
                    yield return null;
                }
            }

            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }
            chainQueued = false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (attack1Clip == null) return;
            int facing = (controller != null && Application.isPlaying) ? controller.Facing : 1;
            Vector2 center = (Vector2)transform.position + new Vector2(attack1Clip.hitBoxOffset.x * facing, attack1Clip.hitBoxOffset.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(center, attack1Clip.hitBoxSize);
        }
#endif
    }
}