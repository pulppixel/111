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
        [SerializeField] private SpriteAnimationClip attack3Clip;
        [SerializeField] private LayerMask enemyMask;
        // chain 종료 후 다음 attack 입력까지 cooldown, chain (1->2) 사이는 영향 없음
        [SerializeField] private float attackCooldown = 0.25f;

        [Header("Air Attack")]
        [SerializeField] private SpriteAnimationClip airAttackForwardClip;
        [SerializeField] private SpriteAnimationClip airAttackUpClip;
        [SerializeField] private SpriteAnimationClip diveReadyClip;
        [SerializeField] private SpriteAnimationClip diveLoopClip;
        [SerializeField] private SpriteAnimationClip diveEndClip;
        [SerializeField] private float diveSpeed = 25f;
        [SerializeField] private float wallAttackPushAway = 4f;

        [Header("Skill1: Knife Throw")]
        // startup, 던지는 모션 (Cast)
        [SerializeField] private SpriteAnimationClip knifeCastClip;
        // recovery, 등에서 새 칼 꺼내기
        [SerializeField] private SpriteAnimationClip knifeRedrawClip;
        [SerializeField] private GameObject knifeProjectilePrefab;
        // bottom pivot 기준, 칼이 출발하는 손 위치
        [SerializeField] private Vector2 knifeMuzzleOffset = new(0.6f, 1.0f);
        [SerializeField] private float skill1Cooldown = 4f;

        [Header("Skill2: Frost Slam")]
        // windup Cast 모션 (그 자리)
        [SerializeField] private SpriteAnimationClip frostCastClip;
        // hop/slam 동안 유지할 캐스트 자세 loop
        [SerializeField] private SpriteAnimationClip frostCastLoopClip;
        // hop 시작 시 vy 양수 1회, hop 지속 시간은 rdy 클립 길이로 자동
        [SerializeField] private float frostHopSpeed = 14f;
        // 강하 속도 (음수 vy 강제)
        [SerializeField] private float frostSlamSpeed = 22f;
        // 공중 시전 시 지면 위치 찾기용, 미지정 시 발동 시점 y 사용
        [SerializeField] private LayerMask frostSpireGroundMask;
        // rdy 망치 뒤로 가는 VFX, hop 중 spawn (FrostKnight VFX1 1~6)
        [SerializeField] private SpriteAnimationClip frostRdyVfxClip;
        [SerializeField] private Vector2 frostRdyVfxOffset = new(0.5f, 1.0f);
        [SerializeField] private float frostRdyVfxScale = 1.2f;
        // slam 망치 내려찍기 VFX, 강하 시작 시 spawn (FrostKnight VFX1 7~14)
        [SerializeField] private SpriteAnimationClip frostSlamVfxClip;
        [SerializeField] private Vector2 frostSlamVfxOffset = new(0.5f, 1.0f);
        [SerializeField] private float frostSlamVfxScale = 1.2f;
        // 강하 시작 시 지면에 spawn 되는 빙결 가시 라인
        [SerializeField] private GameObject frostSpirePrefab;
        [SerializeField] private Vector2 frostSpireMuzzleOffset = new(0.4f, 0.1f);
        [SerializeField] private float skill2Cooldown = 6f;
        // 슬램 시작 시 망치 위치 single Strike, 한 적당 1회 (단발)
        [SerializeField] private int frostSlamDamage = 18;
        [SerializeField] private Vector2 frostSlamKnockback = new(4f, 6f);
        [SerializeField] private Vector2 frostSlamHitBoxOffset = new(0.5f, 1.0f);
        [SerializeField] private Vector2 frostSlamHitBoxSize = new(2.5f, 2.0f);
        // landing 임팩트, 두꺼운 hit-stop + 발치 폭발 VFX
        [SerializeField] private float frostLandingHitStop = 0.18f;
        [SerializeField] private SpriteAnimationClip frostLandingVfxClip;
        [SerializeField] private Vector2 frostLandingVfxOffset = new(0f, 0.5f);
        [SerializeField] private float frostLandingVfxScale = 1.5f;

        [Header("Dash Attack (post-dash window)")]
        // dash 종료 후 이 시간 안에 Attack 입력 시 일반 attack1 대신 dash attack 발동
        [SerializeField] private SpriteAnimationClip dashAttackClip;
        [SerializeField] private float dashAttackWindow = 0.4f;
        // 진입 frames 동안 vx 유지
        [SerializeField] private float dashAttackLunge = 12f;
        [SerializeField] private float dashAttackLungeDuration = 0.1f;

        [Header("Juice")]
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private float hitStopDuration = 0.08f;
        // slash/impact 공용 VFX prefab, 클립별 slashVfx/impactVfx 슬롯이 비어있으면 skip
        [SerializeField] private OneShotVfx vfxPrefab;

        // 한 스윙 동안 이미 맞은 대상 추적, 스윙 시작 시 Clear로 재사용
        private readonly HashSet<IDamageable> swingHits = new();

        // attack1 도중 Attack 입력이 들어오면 큐, attack1 종료 시 attack2 자동 발사
        private bool chainQueued;

        // 스킬1 마지막 사용 시각, skill1Cooldown 비교용
        private float lastSkill1Time = -999f;
        private float lastSkill2Time = -999f;
        // dashing 도중 Attack 입력 buffer, dash 종료 시 dash attack 으로 발동
        private bool dashAttackQueued;
        // attackCooldown 종료 시각, 그 전 OnAttack 입력은 무시 (스킬은 별도 cooldown 사용)
        private float nextAttackAllowedTime;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (anim == null) anim = GetComponent<SpriteAnimator>();
        }

        private void OnAttack(InputValue value)
        {
            if (!value.isPressed) return;
            if (Time.time < nextAttackAllowedTime) return;

            // Wall cling 중: attack3 으로 cling 끊고 공중 공격, fall 자연 전환 (FSM 가 WallClinging->Attacking 허용)
            // facing 은 -wallSide 로 강제 (입력은 보통 벽 쪽이라 FaceInput 쓰면 칼이 벽 쪽으로 휘둘러짐)
            // 벽에서 살짝 밀어내는 X 임펄스로 수직 강하 방지, 다음 FixedUpdate 에서 gravity 복구
            if (controller.IsWallClinging)
            {
                if (attack3Clip == null) return;
                int side = controller.WallSide;
                controller.SetVelocity(new Vector2(-side * wallAttackPushAway, 0f));
                StartCoroutine(AttackRoutine(attack3Clip, isChainStep: false, facingOverride: -side));
                return;
            }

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

                SpriteAnimationClip airClip = y > 0.5f && airAttackUpClip != null
                    ? airAttackUpClip
                    : airAttackForwardClip;
                if (airClip == null) return;
                StartCoroutine(AttackRoutine(airClip, isChainStep: false));
                return;
            }

            // dashing 중 입력은 buffer, dash 종료 직후 dash attack 으로 발동
            if (controller.IsDashing)
            {
                if (dashAttackClip != null) dashAttackQueued = true;
                return;
            }

            // dash 종료 직후 윈도우 안이면 attack1 대신 dash attack
            if (dashAttackClip != null
                && controller.CurrentAction == ActionState.None
                && Time.time - controller.LastDashEndTime <= dashAttackWindow)
            {
                StartCoroutine(AttackRoutine(dashAttackClip, isChainStep: false));
                StartCoroutine(DashAttackLungeBoost());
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

        private void Update()
        {
            // 피격 시 dash attack buffer 즉시 cancel
            if (controller.CurrentAction == ActionState.Hurt) dashAttackQueued = false;

            // dashing 중 buffer 된 입력, dash 종료 + None 진입 시 dash attack 발동
            if (dashAttackQueued && !controller.IsDashing && controller.CurrentAction == ActionState.None)
            {
                dashAttackQueued = false;
                if (dashAttackClip != null && Time.time - controller.LastDashEndTime <= dashAttackWindow)
                {
                    StartCoroutine(AttackRoutine(dashAttackClip, isChainStep: false));
                    StartCoroutine(DashAttackLungeBoost());
                }
            }
        }

        private void OnSkill1(InputValue value)
        {
            if (!value.isPressed) return;
            if (Time.time < lastSkill1Time + skill1Cooldown) return;
            // 공중/지상 양쪽 허용, 캐스팅 도중 캔슬 불가
            if (controller.IsWallClinging) return;
            if (controller.CurrentAction != ActionState.None) return;
            if (knifeCastClip == null || knifeProjectilePrefab == null) return;

            StartCoroutine(KnifeThrowRoutine());
        }

        private void OnSkill2(InputValue value)
        {
            if (!value.isPressed) return;
            if (Time.time < lastSkill2Time + skill2Cooldown) return;
            // 공중 시전 허용 (Skill1 과 동일), 벽 클링만 금지
            if (controller.IsWallClinging) return;
            if (controller.CurrentAction != ActionState.None) return;
            if (frostCastClip == null || frostSpirePrefab == null) return;

            StartCoroutine(FrostSlamRoutine());
        }

        private IEnumerator AttackRoutine(SpriteAnimationClip clip, bool isChainStep, int facingOverride = 0)
        {
            // 첫 swing 만 state 진입과 facing 잠금
            // facingOverride != 0 이면 입력 무시하고 강제 (attack3 같이 컨텍스트가 facing 결정해야 할 때)
            if (!isChainStep)
            {
                if (!controller.TrySetAction(ActionState.Attacking)) yield break;
                if (facingOverride == 1 || facingOverride == -1) controller.SetFacing(facingOverride);
                else controller.FaceInput();
            }

            try
            {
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
                        int facing = controller.Facing;
                        Vector2 slashPos = (Vector2)transform.position + new Vector2(
                            (clip.hitBoxOffset.x + clip.slashOffset.x) * facing,
                            clip.hitBoxOffset.y + clip.slashOffset.y);
                        SpawnVfx(clip.slashVfx, slashPos, clip.vfxScale);
                        int hits = Hitbox.Strike(transform, facing, clip.hitBoxOffset, clip.hitBoxSize, clip.damage,
                            clip.knockback, enemyMask, swingHits,
                            onHit: pos => SpawnVfx(clip.impactVfx,
                                pos + new Vector2(clip.impactOffset.x * facing, clip.impactOffset.y), clip.vfxScale));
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
            }
            finally
            {
                // 정상 종료, 외부 cancel, chain 연속 모두에서 cooldown 보장
                chainQueued = false;
                nextAttackAllowedTime = Time.time + attackCooldown;
            }
        }

        private IEnumerator DiveAttackRoutine()
        {
            if (!controller.TrySetAction(ActionState.Attacking)) yield break;
            controller.FaceInput();
            chainQueued = false;

            // 다이브 전 구간 무적, finally 로 yield break / 외부 전이 시에도 cleanup 보장 (영구 무적 방지)
            controller.SetActiveIFrame(true);
            try
            {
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
                        int facing = controller.Facing;
                        Vector2 slashPos = (Vector2)transform.position + new Vector2(
                            (diveLoopClip.hitBoxOffset.x + diveLoopClip.slashOffset.x) * facing,
                            diveLoopClip.hitBoxOffset.y + diveLoopClip.slashOffset.y);
                        SpawnVfx(diveLoopClip.slashVfx, slashPos, diveLoopClip.vfxScale);
                        int hits = Hitbox.Strike(transform, facing, diveLoopClip.hitBoxOffset, diveLoopClip.hitBoxSize,
                            diveLoopClip.damage, diveLoopClip.knockback, enemyMask, swingHits,
                            onHit: pos => SpawnVfx(diveLoopClip.impactVfx,
                                pos + new Vector2(diveLoopClip.impactOffset.x * facing, diveLoopClip.impactOffset.y),
                                diveLoopClip.vfxScale));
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
                            int facing = controller.Facing;
                            Vector2 slashPos = (Vector2)transform.position + new Vector2(
                                (diveEndClip.hitBoxOffset.x + diveEndClip.slashOffset.x) * facing,
                                diveEndClip.hitBoxOffset.y + diveEndClip.slashOffset.y);
                            SpawnVfx(diveEndClip.slashVfx, slashPos, diveEndClip.vfxScale);
                            int hits = Hitbox.Strike(transform, facing, diveEndClip.hitBoxOffset,
                                diveEndClip.hitBoxSize, diveEndClip.damage, diveEndClip.knockback, enemyMask, swingHits,
                                onHit: pos => SpawnVfx(diveEndClip.impactVfx,
                                    pos + new Vector2(diveEndClip.impactOffset.x * facing, diveEndClip.impactOffset.y),
                                    diveEndClip.vfxScale));
                            if (hits > 0)
                            {
                                HitStop.Freeze(hitStopDuration);
                            }
                        }

                        prevFrame = frame;
                        yield return null;
                    }
                }
            }
            finally
            {
                controller.SetActiveIFrame(false);
            }

            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }

            chainQueued = false;
        }

        private IEnumerator KnifeThrowRoutine()
        {
            if (!controller.TrySetAction(ActionState.Attacking)) yield break;
            controller.FaceInput();
            chainQueued = false;
            lastSkill1Time = Time.time;

            // Phase 1 startup, Cast 모션, 이동 lock 은 Attacking state 가 처리
            anim.Play(knifeCastClip, restart: true);
            while (!anim.IsFinished)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                yield return null;
            }

            // Phase 2 active, facing 방향 머즐에서 투사체 1발 발사
            Vector3 spawnPos = transform.position + new Vector3(knifeMuzzleOffset.x * controller.Facing, knifeMuzzleOffset.y, 0f);
            GameObject go = Instantiate(knifeProjectilePrefab, spawnPos, Quaternion.identity);
            if (go.TryGetComponent<Projectile>(out var proj))
            {
                proj.Launch(controller.Facing);
            }

            // Phase 3 recovery, 등에서 새 칼 꺼내기, 여전히 lock 상태로 punish window 유지
            if (knifeRedrawClip != null)
            {
                anim.Play(knifeRedrawClip, restart: true);
                while (!anim.IsFinished)
                {
                    if (controller.CurrentAction != ActionState.Attacking) yield break;
                    yield return null;
                }
            }

            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }
        }

        private IEnumerator FrostSlamRoutine()
        {
            if (!controller.TrySetAction(ActionState.Attacking)) yield break;
            controller.FaceInput();
            chainQueued = false;
            lastSkill2Time = Time.time;
            int facing = controller.Facing;
            // 발동 시점 Grounded 캐싱, 공중 시전이면 rdy 동안 hover 유지 + hop 없음
            bool airCast = !controller.Grounded;
            // spire 가 지면에 spawn 되도록 발 아래로 raycast, 못 잡으면 현재 y 사용
            float groundY = transform.position.y;
            RaycastHit2D groundHit = Physics2D.Raycast(transform.position + Vector3.up * 0.1f, Vector2.down, 50f, frostSpireGroundMask);
            if (groundHit.collider != null) groundY = groundHit.point.y;

            // Phase 1 windup, Cast 1회 그 자리
            anim.Play(frostCastClip, restart: true);
            while (!anim.IsFinished)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                yield return null;
            }

            // Phase 2 rdy/hop, 망치 뒤로 + (지상) 캐릭터 위로 / (공중) hover, rdy 클립 길이만큼 유지
            if (frostCastLoopClip != null) anim.Play(frostCastLoopClip, restart: true);
            if (!airCast) controller.SetVelocity(new Vector2(0f, frostHopSpeed));
            Vector2 rdyPos = (Vector2)transform.position + new Vector2(frostRdyVfxOffset.x * facing, frostRdyVfxOffset.y);
            SpawnVfx(frostRdyVfxClip, rdyPos, frostRdyVfxScale, transform);

            float rdyDuration = frostRdyVfxClip != null && frostRdyVfxClip.fps > 0 && frostRdyVfxClip.frames != null
                ? frostRdyVfxClip.frames.Length / frostRdyVfxClip.fps
                : 0.4f;
            float rdyEnd = Time.time + rdyDuration;
            while (Time.time < rdyEnd)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                // 공중 시전이면 매 frame vy = 0 강제로 hover, 자연 중력으로 떨어지지 않게
                if (airCast) controller.SetVelocity(new Vector2(0f, 0f));
                yield return null;
            }

            // Phase 3 slam, 망치 내려찍기 VFX + 지면 빙결 라인 동시 발사
            Vector2 slamPos = (Vector2)transform.position + new Vector2(frostSlamVfxOffset.x * facing, frostSlamVfxOffset.y);
            SpawnVfx(frostSlamVfxClip, slamPos, frostSlamVfxScale, transform);

            Vector3 spireSpawnPos = new Vector3(
                transform.position.x + frostSpireMuzzleOffset.x * facing,
                groundY + frostSpireMuzzleOffset.y,
                0f);
            GameObject spireGo = Instantiate(frostSpirePrefab, spireSpawnPos, Quaternion.identity);
            if (spireGo.TryGetComponent<FrostSpire>(out var spire))
            {
                spire.Launch(facing);
            }

            // 망치 single Strike, 셰이크는 사용 안 함
            Hitbox.Strike(transform, facing, frostSlamHitBoxOffset, frostSlamHitBoxSize,
                frostSlamDamage, frostSlamKnockback, enemyMask);

            // 강하, Grounded 까지 vy 음수 강제
            while (!controller.Grounded)
            {
                if (controller.CurrentAction != ActionState.Attacking) yield break;
                controller.SetVelocity(new Vector2(0f, -frostSlamSpeed));
                yield return new WaitForFixedUpdate();
            }

            // Phase 4 landing, 두꺼운 hit-stop + 얼음 폭발 VFX
            HitStop.Freeze(frostLandingHitStop);
            Vector2 landingPos = (Vector2)transform.position + new Vector2(frostLandingVfxOffset.x * facing, frostLandingVfxOffset.y);
            SpawnVfx(frostLandingVfxClip, landingPos, frostLandingVfxScale);

            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.TrySetAction(ActionState.None);
            }
        }

        // vfxClip 또는 prefab null 이면 spawn skip, facing 으로 좌우 flipX, scale 은 호출자가 결정
        // parent 넘기면 child 로 attach 되어 같이 이동 (슬램 망치처럼 캐릭터 따라 떨어진다)
        private void SpawnVfx(SpriteAnimationClip vfxClip, Vector2 worldPos, float scale, Transform parent = null)
        {
            if (vfxClip == null || vfxPrefab == null) return;
            OneShotVfx vfx = Instantiate(vfxPrefab, worldPos, Quaternion.identity, parent);
            vfx.Play(vfxClip, flipX: controller.Facing == -1, scale: scale);
        }

        private IEnumerator DashAttackLungeBoost()
        {
            float endTime = Time.time + dashAttackLungeDuration;
            while (Time.time < endTime && controller.CurrentAction == ActionState.Attacking)
            {
                controller.SetVelocity(new Vector2(controller.Facing * dashAttackLunge, controller.Velocity.y));
                yield return new WaitForFixedUpdate();
            }

            // lunge 잔여 vx 정리
            if (controller.CurrentAction == ActionState.Attacking)
            {
                controller.SetVelocity(new Vector2(controller.Velocity.x * 0.3f, controller.Velocity.y));
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (attack1Clip == null) return;
            int facing = controller != null && Application.isPlaying ? controller.Facing : 1;
            Vector2 center = (Vector2)transform.position +
                             new Vector2(attack1Clip.hitBoxOffset.x * facing, attack1Clip.hitBoxOffset.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(center, attack1Clip.hitBoxSize);
        }
#endif
    }
}