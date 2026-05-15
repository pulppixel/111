using UnityEngine;

namespace Steam111
{
    // 공용 적 FSM 인프라, 자식이 이동 모델과 Active 동작을 채움
    [RequireComponent(typeof(EnemyHealth))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public abstract class EnemyAIBase : MonoBehaviour
    {
        protected enum State { Idle, Wander, Chase, Telegraph, Active, Recover, Reposition, Stunned, Dead }

        [Header("Detection")]
        [SerializeField] protected float aggroRange = 6f;
        // 추격 포기 거리, aggroRange의 배율
        [SerializeField] protected float deAggroMultiplier = 2.5f;
        // 다른 층 player 무시 수직 허용치
        [SerializeField] protected float verticalAttackTolerance = 1.5f;
        [SerializeField] protected LayerMask playerMask;

        [Header("Idle / Wander")]
        [SerializeField] protected float idleMinHold = 0.5f;
        [SerializeField] protected float idleMaxHold = 1.5f;
        [SerializeField] protected float wanderSpeed = 1f;
        [SerializeField] protected float wanderMinHold = 1f;
        [SerializeField] protected float wanderMaxHold = 2f;
        [SerializeField] protected float wanderRange = 2f;

        [Header("Chase")]
        [SerializeField] protected float chaseSpeed = 3f;

        [Header("Telegraph / Recover")]
        [SerializeField] protected float telegraphDuration = 0.4f;
        [SerializeField] protected float recoverDuration = 0.6f;
        // 텔레그래프 시각 강조용 스케일 배율
        [SerializeField] protected float telegraphScale = 1.1f;

        [Header("Stun")]
        [SerializeField] protected float hurtStunDuration = 0.3f;

        [Header("Ground Check")]
        // 자식이 필요할 때 UpdateGrounded() 호출, Flying 처럼 안 쓰는 자식은 그냥 무시
        [SerializeField] protected Transform groundCheck;
        [SerializeField] protected float groundCheckRadius = 0.12f;
        [SerializeField] protected LayerMask groundLayer;

        [Header("Clips")]
        [SerializeField] protected SpriteAnimationClip idleClip;
        [SerializeField] protected SpriteAnimationClip moveClip;
        [SerializeField] protected SpriteAnimationClip telegraphClip;
        [SerializeField] protected SpriteAnimationClip attackClip;
        [SerializeField] protected SpriteAnimationClip recoverClip;

        protected EnemyHealth health;
        protected SpriteAnimator anim;
        protected SpriteRenderer sr;
        protected Rigidbody2D rb;
        protected Transform target;
        protected State state;
        protected float stateEndTime;
        protected Vector2 wanderHome;
        protected int wanderDir = 1;
        protected int facing = 1;
        protected Vector3 baseScale;
        protected int prevFrame;
        protected bool grounded;

        // 지면 접촉 갱신, 자식이 FixedUpdate 에서 1회 호출
        protected void UpdateGrounded()
        {
            grounded = groundCheck != null && Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        }

        protected virtual void Awake()
        {
            health = GetComponent<EnemyHealth>();
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            wanderHome = transform.position;
            baseScale = transform.localScale;
        }

        protected virtual void OnEnable()
        {
            health.OnHurtTaken += HandleHurt;
            health.OnDied += HandleDied;
        }

        protected virtual void OnDisable()
        {
            health.OnHurtTaken -= HandleHurt;
            health.OnDied -= HandleDied;
        }

        protected virtual void Start()
        {
            EnterIdle();
        }

        protected virtual void HandleHurt()
        {
            if (state == State.Dead) return;
            EnterStunned();
        }

        protected virtual void HandleDied()
        {
            state = State.Dead;
            StopMovement();
            transform.localScale = baseScale;
        }

        // 다른 층 player 는 못 봄, idle <-> chase 토글로 인한 떨림 차단
        protected virtual bool TryDetectPlayer(out Transform found)
        {
            Collider2D c = Physics2D.OverlapCircle(transform.position, aggroRange, playerMask);
            if (c != null && c.attachedRigidbody != null)
            {
                float dy = Mathf.Abs(c.transform.position.y - transform.position.y);
                if (dy <= verticalAttackTolerance)
                {
                    found = c.attachedRigidbody.transform;
                    return true;
                }
            }

            found = null;
            return false;
        }

        protected void Face(int dir)
        {
            facing = dir >= 0 ? 1 : -1;
            sr.flipX = facing == -1;
        }

        // 자식이 이동 모델에 맞게 override, 기본은 vx만 0 (vy는 중력/넉백 보존)
        protected virtual void StopMovement()
        {
            Vector2 v = rb.linearVelocity;
            v.x = 0f;
            rb.linearVelocity = v;
        }

        protected virtual void EnterIdle()
        {
            state = State.Idle;
            stateEndTime = Time.time + Random.Range(idleMinHold, idleMaxHold);
            StopMovement();
            if (idleClip != null) anim.Play(idleClip);
        }

        protected virtual void EnterWander()
        {
            state = State.Wander;
            wanderDir = Random.value > 0.5f ? 1 : -1;
            stateEndTime = Time.time + Random.Range(wanderMinHold, wanderMaxHold);
            if (moveClip != null) anim.Play(moveClip);
        }

        protected virtual void EnterChase()
        {
            state = State.Chase;
            if (moveClip != null) anim.Play(moveClip);
        }

        protected virtual void EnterTelegraph()
        {
            state = State.Telegraph;
            stateEndTime = Time.time + telegraphDuration;
            StopMovement();
            if (target != null) Face(target.position.x >= transform.position.x ? 1 : -1);
            if (telegraphClip != null) anim.Play(telegraphClip, restart: true);
            transform.localScale = new Vector3(baseScale.x * telegraphScale, baseScale.y * telegraphScale, baseScale.z);
        }

        protected virtual void EnterRecover()
        {
            state = State.Recover;
            stateEndTime = Time.time + recoverDuration;
            StopMovement();
            if (recoverClip != null) anim.Play(recoverClip, restart: true);
        }

        // Flying만 EnterReposition으로 분기, 기본은 Idle 복귀
        protected virtual void TickRecover()
        {
            if (Time.time >= stateEndTime) EnterIdle();
        }

        protected virtual void EnterStunned()
        {
            // 텔레그래프 스케일 복원, 속도는 넉백 유지 위해 안 건드림
            transform.localScale = baseScale;
            state = State.Stunned;
            stateEndTime = Time.time + hurtStunDuration;
        }

        protected void TickStunned()
        {
            if (Time.time >= stateEndTime) EnterIdle();
        }

#if UNITY_EDITOR
        // 자식이 attackRange / shootRange / muzzle 등 추가
        protected virtual void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
        }
#endif
    }
}
