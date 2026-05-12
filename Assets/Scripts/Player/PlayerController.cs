using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 플레이어의 이동, 점프, 대시 등을 담당
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6f;
        [SerializeField] private float jumpForce = 14f;
        [SerializeField, Range(0.1f, 1f)] private float walkMultiplier = 0.45f;
        [SerializeField, Range(0f, 1f)] private float attackMoveMultiplier = 0.3f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;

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

        [Header("Steering")]
        [SerializeField] private float accelRate = 50f;
        [SerializeField] private float decelRate = 40f;
        [SerializeField] private float facingCommitSpeed = 1.0f;

        [Header("Hurt")]
        [SerializeField, Range(0f, 1f)] private float hurtVelocityDecay = 0.85f;

        [Header("Respawn")]
        [SerializeField] private float fallYThreshold = -20f;
        [SerializeField] private Transform respawnPoint;

        private Rigidbody2D rb;
        private SpriteAnimator anim;
        private PlayerHealth health;
        private Vector2 moveInput;
        private int facing = 1;
        private bool grounded;
        private bool dashing;
        private bool iFrameActive;
        private bool walking;
        private InputAction walkAction;
        private float lastDashTime = -999f;
        private float iFrameUntilTime = -999f;
        private readonly PlayerStateMachine sm = new PlayerStateMachine();

        // 외부 (PlayerAnimator, PlayerCombat, CameraLook 등)가 읽는 PlayerState
        public Vector2 Velocity => rb.linearVelocity;
        public bool Grounded => grounded;
        public int Facing => facing;
        public float MoveInputX => moveInput.x;

        // 카메라 룩(W=위, S=아래), Platform 발판 내려갈 때 사용
        public float MoveInputY => moveInput.y;
        public bool IsDashing => dashing;
        public bool IsWalking => walking;
        public ActionState CurrentAction => sm.Current;

        // 대시 active(플래그) 또는 타임드 i-frame(시각 기준) 둘 중 하나라도 켜져 있으면 무적
        public bool IsInvulnerable => iFrameActive || Time.time < iFrameUntilTime;

        // 피격 직후 i-frame 윈도우만, 대시 active 는 제외
        public bool IsHurtIFrameActive => Time.time < iFrameUntilTime;

        // 전투/대시/피격 시스템이 상태 진입을 시도하는 단일 진입점
        public bool TrySetAction(ActionState next) => sm.TrySet(next);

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

        // 외부 (Dive 등) 가 vx/vy 모두 강제, WaitForFixedUpdate 후 호출하여 다음 physics step 에 반영
        public void SetVelocity(Vector2 v)
        {
            rb.linearVelocity = v;
        }

        // 정지 출발 또는 같은 방향 가속은 accelRate, 그 외(반전/감속/정지) 는 decelRate
        private float SteerRate(float currentVx, float targetVx)
        {
            if (Mathf.Approximately(targetVx, 0f)) return decelRate;
            if (Mathf.Approximately(currentVx, 0f)) return accelRate;
            if (!Mathf.Approximately(Mathf.Sign(currentVx), Mathf.Sign(targetVx))) return decelRate;
            return Mathf.Abs(targetVx) > Mathf.Abs(currentVx) ? accelRate : decelRate;
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<SpriteAnimator>();
            health = GetComponent<PlayerHealth>();

            // Walk는 이벤트(OnWalk)가 release를 가끔 흘리는 케이스가 있어 폴링으로 직접 읽음
            var pi = GetComponent<PlayerInput>();
            if (pi != null) walkAction = pi.actions.FindAction("Walk");
        }

        private void FixedUpdate()
        {
            grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            // 낙사 라인 아래로 떨어지면 낙사 데미지 후 리스폰
            if (health != null && health.IsAlive && transform.position.y < fallYThreshold)
            {
                Vector3 spawn = respawnPoint != null ? respawnPoint.position : Vector3.zero;
                health.TakeFallDamage(spawn);
                return;
            }

            // 대시 중엔 코루틴이 속도를 직접 잡고 있으므로 입력 이동 무시
            if (dashing) return;

            // 매 프레임 폴링: Alt 홀드 여부를 현재 입력 상태에서 직접 조회
            walking = walkAction != null && walkAction.IsPressed();

            bool inAttack = sm.Current == ActionState.Attacking;
            bool inHurt = sm.Current == ActionState.Hurt;
            bool facingLocked = inAttack || inHurt;

            // 가속도 모델로 좌우 이동, hurt 는 별도 넉백 감쇠 유지 (MoveTowards 로 덮이지 않게)
            float speed = moveSpeed * (walking ? walkMultiplier : 1f);
            if (inAttack) speed *= attackMoveMultiplier;
            Vector2 v = rb.linearVelocity;
            if (inHurt)
            {
                v.x *= hurtVelocityDecay;
            }
            else
            {
                float targetVx = moveInput.x * speed;
                v.x = Mathf.MoveTowards(v.x, targetVx, SteerRate(v.x, targetVx) * Time.fixedDeltaTime);
            }
            rb.linearVelocity = v;

            // |vx| 가 commit 임계 이상일 때만 vx 부호로 flip, 그 전엔 기존 facing 유지로 slide-backward pivot
            if (!facingLocked && Mathf.Abs(v.x) > facingCommitSpeed)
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
            if (!grounded) return;

            // 아래 입력 + 점프 = 한방향 발판 통과
            if (moveInput.y < -0.5f)
            {
                Collider2D platform = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, platformLayer);
                if (platform != null)
                {
                    StartCoroutine(DropThrough(platform));
                    return;
                }
            }

            Vector2 v = rb.linearVelocity;
            v.y = jumpForce;
            rb.linearVelocity = v;
        }

        private void OnDash(InputValue value)
        {
            if (!value.isPressed) return;
            if (!grounded) return;
            if (Time.time < lastDashTime + dashCooldown) return;
            if (!TrySetAction(ActionState.Dashing)) return;
            FaceInput();
            StartCoroutine(DashRoutine());
        }

        // 발 밑 노멀로 슬로프 접선 방향. 공중이면 false (호출 측이 Y를 중력에 맡김)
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

        private IEnumerator DashRoutine()
        {
            lastDashTime = Time.time;
            dashing = true;
            iFrameActive = true;
            int dashDir = facing;
            if (dashClip != null) anim.Play(dashClip, restart: true);

            // 중력은 켜둔 채로 진행: 지면 위면 슬로프 접선으로 Y까지 강제, 공중이면 X만 갱신 (자연 포물선)
            float t = 0f;
            while (t < dashDuration)
            {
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

            // 일어나는 구간: 행동 잠금 유지, i-frame OFF, X만 감쇠. Y는 중력/지면 콜리전에 맡김.
            iFrameActive = false;
            if (dashRecoveryClip != null) anim.Play(dashRecoveryClip, restart: true);
            float r = 0f;
            while (r < dashRecovery)
            {
                Vector2 v = rb.linearVelocity;
                v.x *= 0.6f;
                rb.linearVelocity = v;
                r += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            dashing = false;
            TrySetAction(ActionState.None);
        }

        // 플랫폼 콜라이더만 짧게 비활성하여 그 한 장만 뚫고 떨어지게 한다. (테스트 완료)
        // 글로벌 IgnoreLayerCollision은 다른 플랫폼까지 영향 가서 회피
        private IEnumerator DropThrough(Collider2D platform)
        {
            platform.enabled = false;
            yield return new WaitForSeconds(dropThroughDuration);
            platform.enabled = true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (groundCheck == null) return;
            Gizmos.color = grounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
#endif
    }
}