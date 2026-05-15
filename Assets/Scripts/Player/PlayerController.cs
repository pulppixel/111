using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace Steam111
{
    // 플레이어의 이동, 점프, 대시 등을 담당
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        // 기본 이동 (Shift 안 누름), 차분한 걷기 페이스
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float runSpeed = 8f;
        [SerializeField] private float jumpForce = 14f;
        [SerializeField, Range(0f, 1f)] private float attackMoveMultiplier = 0.3f;
        [SerializeField] private float runRestartDelay = 0.15f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private float coyoteTime = 0.08f;
        // 발밑 이 거리 안에 지면 있으면 grounded, 언덕/계단에서 표면이 살짝 내려가도 붙어있게
        [SerializeField] private float groundProbeDistance = 0.3f;

        [Header("One-Way Platform Drop")]
        [SerializeField] private LayerMask platformLayer; // One-way Platform 체크용
        [SerializeField] private float dropThroughDuration = 0.3f;

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 12f;
        [SerializeField] private float dashDuration = 0.4f;
        [SerializeField] private float dashRecovery = 0.15f;
        [SerializeField] private float dashCooldown = 0.85f;
        [SerializeField] private AnimationCurve dashCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f);
        [SerializeField] private SpriteAnimationClip dashClip;
        [SerializeField] private SpriteAnimationClip dashRecoveryClip;

        [Header("Steering (Walk)")]
        [SerializeField] private float accelRate = 50f;
        [SerializeField] private float decelRate = 40f;
        [SerializeField] private float facingCommitSpeed = 1.0f;

        [Header("Steering (Run)")]
        // 약한 가속, 발 떼는 듯한 부드러움
        [SerializeField] private float runAccelRate = 25f;
        // 낮은 감속, 반전 시 더 길게 미끄러져 slide-pivot 가시화
        [SerializeField] private float runDecelRate = 20f;
        // 반전 중 facing 잠금 임계 더 높여 미끄러지는 동안 등 보이는 구간 길게
        [SerializeField] private float runFacingCommitSpeed = 3.5f;

        [Header("Wall Cling")]
        [SerializeField] private float wallCheckDistance = 0.4f;
        [SerializeField] private float wallCheckHeadHeight = 1.5f;
        [SerializeField] private float wallCheckFootHeight = 0.2f;
        [SerializeField] private float wallStaticDuration = 0.6f;
        [SerializeField] private float wallSlideRampDuration = 1.0f;
        [SerializeField] private float wallSlideMaxSpeed = 3f;
        [SerializeField] private float wallStickSpeed = 1f;
        [SerializeField] private float wallJumpForce = 12f;
        [SerializeField] private float wallJumpUp = 12f;
        [SerializeField] private float wallReGrabCooldown = 0.2f;
        // wall jump 직후 이 시간 동안 wall 방향 input 무시, away 방향 입력은 정상
        [SerializeField] private float wallJumpInputLock = 0.15f;

        [Header("Hurt")]
        [SerializeField, Range(0f, 1f)] private float hurtVelocityDecay = 0.85f;

        [Header("Respawn")]
        [SerializeField] private float fallYThreshold = -20f;
        [SerializeField] private Transform respawnPoint;
        // 시작 시 바라보는 방향, -1 left / 1 right
        [SerializeField] private int initialFacing = -1;

        [Header("SFX")]
        [SerializeField] private AudioClip jumpSfx;
        [SerializeField] private AudioClip dashSfx;
        [SerializeField] private AudioClip landSfx;
        [SerializeField] private AudioClip wallClingSfx;

        private Rigidbody2D rb;
        private SpriteAnimator anim;
        private PlayerHealth health;
        private InputAction runAction;
        private Vector2 moveInput;
        private int facing;
        private bool grounded;
        // 직전 frame grounded, airborne -> grounded 착지 순간 감지용
        private bool wasGrounded;
        private bool dashing;
        private bool iFrameActive;
        private bool running;
        // 공격/Hurt/Dodge/WallCling 진입으로 run 캔슬되면 latch on, Shift release 까지 재발진 차단
        private bool runCancelLatch;
        // 이 시각 이후에만 run 재시작 허용, 종료 시점 + runRestartDelay 로 세팅
        private float runReadyTime;
        // 마지막으로 지면 접촉한 시각, coyote 윈도우 판정용
        private float lastGroundedTime = -999f;
        private int wallSide;
        private float wallClingStartTime;
        private int lastWallSide;
        private float lastDashTime = -999f;
        public float LastDashEndTime { get; private set; } = -999f;
        // dash 본체는 끝났지만 일어남 모션 진행 중, locomotion lock 유지하고 attack 등 cancel 만 허용
        public bool IsInDashRecovery { get; private set; }
        private float iFrameUntilTime = -999f;
        private float lastWallReleaseTime = -999f;
        private float wallJumpInputLockUntil = -999f;
        private int wallJumpAwayDir;
        private float defaultGravityScale;
        private readonly PlayerStateMachine sm = new PlayerStateMachine();

        // 외부 (PlayerAnimator, PlayerCombat, CameraLook 등)가 읽는 PlayerState
        public Vector2 Velocity => rb.linearVelocity;
        public bool Grounded => grounded;
        public int Facing => facing;
        public float MoveInputX => moveInput.x;

        // 카메라 룩(W=위, S=아래), Platform 발판 내려갈 때 사용
        public float MoveInputY => moveInput.y;
        public bool IsDashing => dashing;
        public bool IsRunning => running;
        public bool IsWallClinging => sm.Current == ActionState.WallClinging;
        public int WallSide => wallSide;
        public ActionState CurrentAction => sm.Current;

        // 대시 active(플래그) 또는 타임드 i-frame(시각 기준) 둘 중 하나라도 켜져 있으면 무적
        public bool IsInvulnerable => iFrameActive || Time.time < iFrameUntilTime;

        // 피격 직후 i-frame 윈도우만, 대시 active 는 제외
        public bool IsHurtIFrameActive => Time.time < iFrameUntilTime;

        // 전투/대시/피격 시스템이 상태 진입을 시도하는 단일 진입점, None 외 진입 시 run 캔슬
        public bool TrySetAction(ActionState next)
        {
            bool ok = sm.TrySet(next);
            if (ok && next != ActionState.None) CancelRun();
            return ok;
        }

        // 외부 또는 내부에서 run 강제 종료, latch 켜서 Shift release 전까진 재시작 막음
        public void CancelRun()
        {
            runCancelLatch = true;
            running = false;
        }

        // 피격 후 일정 시간 무적, 기존 만료시간보다 짧으면 무시
        public void BeginIFrame(float duration)
        {
            iFrameUntilTime = Mathf.Max(iFrameUntilTime, Time.time + duration);
        }

        // 액션 진입 시 호출, steering 으로 vx 가 lag 중에도 input 방향으로 facing 즉시 잠금
        public void FaceInput()
        {
            if (moveInput.x > 0.1f) facing = 1;
            else if (moveInput.x < -0.1f) facing = -1;
        }

        // 외부 (벽-attack3 등) 가 input 무시하고 facing 강제, attack3 가 벽 등진 방향으로 칼질하도록
        public void SetFacing(int dir)
        {
            if (dir == 1) facing = 1;
            else if (dir == -1) facing = -1;
        }

        // 외부 (Dive 등) 가 vx/vy 모두 강제, WaitForFixedUpdate 후 호출하여 다음 physics step 에 반영
        public void SetVelocity(Vector2 v)
        {
            rb.linearVelocity = v;
        }

        // 외부 (Dive 등) 가 active 무적 토글, IsHurtIFrameActive 와 분리되어 시각 블링크 안 켜짐
        public void SetActiveIFrame(bool active)
        {
            iFrameActive = active;
        }

        // 정지 출발 또는 같은 방향 가속은 accel, 그 외(반전/감속/정지) 는 decel, run 모드는 별도 값
        private float SteerRate(float currentVx, float targetVx)
        {
            float accel = running ? runAccelRate : accelRate;
            float decel = running ? runDecelRate : decelRate;
            if (Mathf.Approximately(targetVx, 0f)) return decel;
            if (Mathf.Approximately(currentVx, 0f)) return accel;
            if (!Mathf.Approximately(Mathf.Sign(currentVx), Mathf.Sign(targetVx))) return decel;
            return Mathf.Abs(targetVx) > Mathf.Abs(currentVx) ? accel : decel;
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<SpriteAnimator>();
            health = GetComponent<PlayerHealth>();
            defaultGravityScale = rb.gravityScale;
            facing = initialFacing >= 0 ? 1 : -1;
            // 시작 시 지면 가정, 첫 frame 가짜 착지음 방지
            wasGrounded = true;

            // Run은 이벤트(OnRun)가 release를 가끔 흘리는 케이스가 있어 폴링으로 직접 읽음
            runAction = GetComponent<PlayerInput>().actions.FindAction("Run");
        }

        // dash 코루틴 도중 비활성화되어도 iframe / locomotion lock 이 안 끌리도록 강제 클린업
        private void OnDisable()
        {
            dashing = false;
            iFrameActive = false;
            IsInDashRecovery = false;
            iFrameUntilTime = -999f;
            running = false;
            runCancelLatch = false;
        }

        private void FixedUpdate()
        {
            // 발 원 접촉 또는 (솟는 중 아닐 때) 발밑 probe 거리 내 지면 = rawGrounded, 언덕/계단 표면 이탈 흡수
            // probe 를 vy 가드로 막아 점프 직후 지면이 probe 안에 남아 grounded 되살아나는 (더블점프) 것 차단
            bool touchingGround = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
            bool probeGround = rb.linearVelocity.y <= 0.1f
                && Physics2D.Raycast(groundCheck.position, Vector2.down, groundProbeDistance, groundLayer).collider != null;
            bool rawGrounded = touchingGround || probeGround;
            if (rawGrounded) lastGroundedTime = Time.time;
            // raw 접촉 놓쳐도 coyote 윈도우 안이면 grounded 유지
            grounded = rawGrounded || Time.time < lastGroundedTime + coyoteTime;
            // airborne -> grounded 전환 1회 착지음, coyote 패딩이 작은 턱/계단은 걸러줌
            if (!wasGrounded && grounded) Sfx.Play(landSfx, 0.6f);
            wasGrounded = grounded;

            // Shift 홀드 폴링, 떼면 latch 해제, 홀드 중 + latch 없음 + 재시작 텀 지났을 때만 run
            bool runHeld = runAction != null && runAction.IsPressed();
            if (!runHeld) runCancelLatch = false;
            bool canRun = runHeld && !runCancelLatch && Time.time >= runReadyTime;
            if (running && !canRun) runReadyTime = Time.time + runRestartDelay;
            running = canRun;

            // 낙사 라인 아래로 떨어지면 낙사 데미지 후 리스폰
            if (health.IsAlive && transform.position.y < fallYThreshold)
            {
                health.TakeFallDamage(respawnPoint.position);
                return;
            }

            // 대시/일어남 중엔 코루틴이 속도를 직접 잡고 있으므로 입력 이동 무시
            if (dashing || IsInDashRecovery) return;

            // Dead 상태 입력 이동 차단, vx 만 0 으로 (vy 는 중력에 맡김)
            if (sm.Current == ActionState.Dead)
            {
                Vector2 v0 = rb.linearVelocity;
                v0.x = 0f;
                rb.linearVelocity = v0;
                return;
            }

            // 외부 state 전환 (Hurt/Dead/Attacking 진입) 로 cling 빠져나갔으면 cleanup
            if (wallSide != 0 && sm.Current != ActionState.WallClinging)
            {
                CleanupWallCling();
            }

            // Wall cling tick: gravityScale 0 으로 진짜 정지, vc.y 직접 제어 (static -> ramp -> terminal)
            if (sm.Current == ActionState.WallClinging)
            {
                if (!CheckWallSide(wallSide) || grounded)
                {
                    ReleaseWallCling();
                    return;
                }
                // 입력이 벽 방향 아니면 (떼거나 반대 누르면) 자발적 release, 그대로 자연 fall
                bool inputTowardsWall = (wallSide == 1 && moveInput.x > 0.1f) || (wallSide == -1 && moveInput.x < -0.1f);
                if (!inputTowardsWall)
                {
                    ReleaseWallCling();
                    return;
                }
                Vector2 vc = rb.linearVelocity;
                vc.x = wallSide * wallStickSpeed;
                float clingElapsed = Time.time - wallClingStartTime;
                if (clingElapsed < wallStaticDuration)
                {
                    vc.y = 0f;
                }
                else
                {
                    float ramp = Mathf.Clamp01((clingElapsed - wallStaticDuration) / wallSlideRampDuration);
                    vc.y = -wallSlideMaxSpeed * ramp;
                }
                rb.linearVelocity = vc;
                return;
            }

            // Wall cling 진입: 공중 + None + 입력이 벽 방향 + vy < 0.5 (상승 중엔 X, 지상-벽 접합부 점프 직후 즉시 cling 방지) + 벽 닿음 + cooldown 만료
            if (!grounded && sm.Current == ActionState.None && Mathf.Abs(moveInput.x) > 0.1f && rb.linearVelocity.y < 0.5f)
            {
                int desiredSide = moveInput.x > 0f ? 1 : -1;
                bool cooldownDone = !(desiredSide == lastWallSide && Time.time < lastWallReleaseTime + wallReGrabCooldown);
                if (cooldownDone && CheckWallSide(desiredSide) && TrySetAction(ActionState.WallClinging))
                {
                    wallSide = desiredSide;
                    wallClingStartTime = Time.time;
                    facing = -desiredSide;
                    rb.linearVelocity = Vector2.zero;
                    rb.gravityScale = 0f;
                    Sfx.Play(wallClingSfx, 0.7f);
                    return;
                }
            }

            bool inAttack = sm.Current == ActionState.Attacking;
            bool inHurt = sm.Current == ActionState.Hurt;
            bool facingLocked = inAttack || inHurt;

            // 가속도 모델로 좌우 이동, hurt 는 별도 넉백 감쇠 유지 (MoveTowards 로 덮이지 않게)
            float speed = running ? runSpeed : walkSpeed;
            if (inAttack) speed *= attackMoveMultiplier;
            Vector2 v = rb.linearVelocity;
            if (inHurt)
            {
                v.x *= hurtVelocityDecay;
            }
            else
            {
                // wall jump 직후 wall 방향 input 무시, away 방향만 받음, 사용자가 벽 누르고 있어도 자연 분리
                float effectiveMoveX = moveInput.x;
                if (Time.time < wallJumpInputLockUntil && Mathf.Sign(moveInput.x) != wallJumpAwayDir)
                {
                    effectiveMoveX = 0f;
                }
                float targetVx = effectiveMoveX * speed;
                v.x = Mathf.MoveTowards(v.x, targetVx, SteerRate(v.x, targetVx) * Time.fixedDeltaTime);
            }

            rb.linearVelocity = v;

            // |vx| 가 commit 임계 이상일 때만 vx 부호로 flip, 그 전엔 기존 facing 유지로 slide-backward pivot
            float commitSpeed = running ? runFacingCommitSpeed : facingCommitSpeed;
            if (!facingLocked && Mathf.Abs(v.x) > commitSpeed)
            {
                facing = v.x > 0f ? 1 : -1;
            }
        }

        private void OnMove(InputValue value)
        {
            moveInput = value.Get<Vector2>();
        }

        private void OnJump(InputValue value)
        {
            if (!value.isPressed) return;

            // Wall cling 중 점프: 입력 무관 항상 반대 방향 wall jump (X+Y 임펄스)
            if (sm.Current == ActionState.WallClinging)
            {
                Vector2 wv = rb.linearVelocity;
                wv.x = -wallSide * wallJumpForce;
                wv.y = wallJumpUp;
                facing = -wallSide;
                rb.linearVelocity = wv;
                Sfx.Play(jumpSfx, 0.6f);
                // wall 방향 input 짧게 잠금, away 방향 입력은 정상, 자연스러운 분리 시간
                wallJumpAwayDir = -wallSide;
                wallJumpInputLockUntil = Time.time + wallJumpInputLock;
                ReleaseWallCling();
                return;
            }

            if (!grounded) return;

            // 아래 입력 + 점프 = 한방향 발판 통과
            if (moveInput.y < -0.5f)
            {
                Collider2D platform = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, platformLayer);
                if (platform != null)
                {
                    lastGroundedTime = -999f;
                    StartCoroutine(DropThrough(platform));
                    return;
                }
            }

            Vector2 v = rb.linearVelocity;
            v.y = jumpForce;
            rb.linearVelocity = v;
            Sfx.Play(jumpSfx, 0.6f);
            // coyote 소비, 점프 직후 윈도우 남아 재점프되는 것 차단
            lastGroundedTime = -999f;
        }

        private void OnDash(InputValue value)
        {
            if (!value.isPressed) return;
            if (!grounded) return;
            if (Time.time < lastDashTime + dashCooldown) return;
            if (!TrySetAction(ActionState.Dashing)) return;
            FaceInput();
            Sfx.Play(dashSfx, 0.8f);
            StartCoroutine(DashRoutine());
        }

        // Send Messages 라 같은 GO 의 PlayerInput 에서 받아 PauseMenu 로 위임
        private void OnPause(InputValue value)
        {
            if (!value.isPressed) return;
            GameStatePanel.Instance.TogglePause();
        }

        // 발 밑 노멀로 슬로프 접선 방향 체크, 공중이면 false (호출 측이 Y를 중력에 맡김)
        private bool TryGetSlopeDir(int dir, out Vector2 tangent)
        {
            RaycastHit2D hit = Physics2D.Raycast(groundCheck.position, Vector2.down, 0.5f, groundLayer | platformLayer);
            if (hit.collider != null && hit.normal.y > 0.1f)
            {
                tangent = new Vector2(hit.normal.y, -hit.normal.x) * dir;
                return true;
            }

            tangent = default;
            return false;
        }

        // head/foot 둘 다 dir 방향으로 wallCheckDistance 안에 Ground 닿을 때만 true (모서리 false-positive 방지)
        private bool CheckWallSide(int dir)
        {
            Vector2 origin = (Vector2)transform.position;
            Vector2 head = origin + new Vector2(0f, wallCheckHeadHeight);
            Vector2 foot = origin + new Vector2(0f, wallCheckFootHeight);
            Vector2 dirVec = dir > 0 ? Vector2.right : Vector2.left;
            bool hitHead = Physics2D.Raycast(head, dirVec, wallCheckDistance, groundLayer);
            bool hitFoot = Physics2D.Raycast(foot, dirVec, wallCheckDistance, groundLayer);
            return hitHead && hitFoot;
        }

        // 능동 release (slide off / wall jump): cleanup + None 복귀
        private void ReleaseWallCling()
        {
            CleanupWallCling();
            sm.TrySet(ActionState.None);
        }

        // wallSide 기록 + cooldown 시작 + gravity 복구, 능동 release 와 외부 state 전환 양쪽에서 호출
        private void CleanupWallCling()
        {
            if (wallSide != 0)
            {
                lastWallSide = wallSide;
                lastWallReleaseTime = Time.time;
                wallSide = 0;
            }
            rb.gravityScale = defaultGravityScale;
        }

        private IEnumerator DashRoutine()
        {
            lastDashTime = Time.time;
            dashing = true;
            iFrameActive = true;
            int dashDir = facing;
            if (dashClip != null) anim.Play(dashClip, restart: true);

            try
            {
                // 중력은 켜둔 채로 진행: 지면 위면 슬로프 접선으로 Y까지 강제, 공중이면 X만 갱신 (자연 포물선)
                float t = 0f;
                while (t < dashDuration)
                {
                    if (sm.Current != ActionState.Dashing) yield break;
                    float k = dashCurve.Evaluate(t / dashDuration);
                    if (TryGetSlopeDir(dashDir, out Vector2 tangent))
                    {
                        rb.linearVelocity = tangent * (dashSpeed * k);
                    }
                    else
                    {
                        Vector2 v = rb.linearVelocity;
                        v.x = dashDir * dashSpeed * k;
                        rb.linearVelocity = v;
                    }

                    t += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }

                // 일어나는 구간 진입: state 풀어 attack 등 cancel 허용, dashing flag 는 풀어 locomotion 만 따로 lock
                iFrameActive = false;
                dashing = false;
                LastDashEndTime = Time.time;
                TrySetAction(ActionState.None);
                IsInDashRecovery = true;

                if (dashRecoveryClip != null) anim.Play(dashRecoveryClip, restart: true);
                float r = 0f;
                while (r < dashRecovery)
                {
                    // 다른 액션 진입 시 cleanup 후 양보, vx 잔여는 새 액션이 처리
                    if (sm.Current != ActionState.None) break;
                    Vector2 v = rb.linearVelocity;
                    v.x *= 0.6f;
                    rb.linearVelocity = v;
                    r += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }
            }
            finally
            {
                dashing = false;
                iFrameActive = false;
                IsInDashRecovery = false;
            }
        }

        // 플랫폼 콜라이더만 짧게 비활성, 글로벌 IgnoreLayerCollision 은 다른 플랫폼까지 영향 가서 회피
        private IEnumerator DropThrough(Collider2D platform)
        {
            if (platform == null) yield break;
            platform.enabled = false;
            yield return new WaitForSeconds(dropThroughDuration);
            if (platform != null) platform.enabled = true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (groundCheck != null)
            {
                Gizmos.color = grounded ? Color.green : Color.red;
                Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
                Gizmos.DrawLine(groundCheck.position, groundCheck.position + Vector3.down * groundProbeDistance);
            }

            // Wall raycast 시각화 (head/foot, 좌우 각각)
            Vector2 origin = (Vector2)transform.position;
            Vector2 head = origin + new Vector2(0f, wallCheckHeadHeight);
            Vector2 foot = origin + new Vector2(0f, wallCheckFootHeight);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(head, head + Vector2.right * wallCheckDistance);
            Gizmos.DrawLine(head, head + Vector2.left * wallCheckDistance);
            Gizmos.DrawLine(foot, foot + Vector2.right * wallCheckDistance);
            Gizmos.DrawLine(foot, foot + Vector2.left * wallCheckDistance);
        }
#endif
    }
}