using UnityEngine;

namespace Steam111
{
    // 근접 적 FSM. EnemyHealth가 발행하는 OnHurtTaken / OnDied에 반응
    [RequireComponent(typeof(EnemyHealth))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class MeleeEnemyAI : MonoBehaviour
    {
        private enum State { Idle, Wander, Chase, Telegraph, Active, Recover, Stunned, Dead }

        [Header("Detection")]
        [SerializeField] private float aggroRange = 6f;
        [SerializeField] private float attackRange = 1.2f;
        // 추격 포기 거리, aggroRange의 배율
        [SerializeField] private float deAggroMultiplier = 1.5f;
        [SerializeField] private LayerMask playerMask;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;

        [Header("Idle / Wander")]
        [SerializeField] private float idleMinHold = 0.5f;
        [SerializeField] private float idleMaxHold = 1.5f;
        [SerializeField] private float wanderSpeed = 1f;
        [SerializeField] private float wanderMinHold = 1f;
        [SerializeField] private float wanderMaxHold = 2f;
        [SerializeField] private float wanderRange = 2f;

        [Header("Chase")]
        [SerializeField] private float chaseSpeed = 3f;

        [Header("Attack")]
        // 같은 층 인정 수직 허용치, 초과 시 chase 만 이어가고 공격 트리거 X
        [SerializeField] private float verticalAttackTolerance = 0.8f;
        [SerializeField] private float telegraphDuration = 0.4f;
        [SerializeField] private float activeDuration = 0.15f;
        [SerializeField] private float recoverDuration = 0.6f;
        [SerializeField] private int attackDamage = 10;
        [SerializeField] private Vector2 attackKnockback = new(5f, 3f);
        // bottom pivot 기준, 발 앞쪽 + 몸통 중간 높이
        [SerializeField] private Vector2 attackHitboxOffset = new(1f, 0.5f);
        [SerializeField] private Vector2 attackHitboxSize = new(1.5f, 1f);
        [SerializeField] private LayerMask playerHitMask;
        // 텔레그래프 시각 강조용 스케일 배율
        [SerializeField] private float telegraphScale = 1.1f;
        // Active 진입 시 facing 방향 돌진 속도, 0이면 제자리 공격
        [SerializeField] private float lungeSpeed = 4f;

        [Header("Stun")]
        [SerializeField] private float hurtStunDuration = 0.3f;

        [Header("Clips")]
        [SerializeField] private SpriteAnimationClip idleClip;
        [SerializeField] private SpriteAnimationClip moveClip;
        [SerializeField] private SpriteAnimationClip telegraphClip;
        [SerializeField] private SpriteAnimationClip attackClip;
        [SerializeField] private SpriteAnimationClip recoverClip;

        private EnemyHealth health;
        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private Rigidbody2D rb;
        private EnemySeparation separation;
        private Transform target;
        private State state;
        private float stateEndTime;
        private Vector2 wanderHome;
        private int wanderDir = 1;
        private int facing = 1;
        private bool grounded;
        private Vector3 baseScale;
        private bool hitFired;
        private int prevFrame;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            separation = GetComponent<EnemySeparation>();
            wanderHome = transform.position;
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            health.OnHurtTaken += HandleHurt;
            health.OnDied += HandleDied;
        }

        private void OnDisable()
        {
            health.OnHurtTaken -= HandleHurt;
            health.OnDied -= HandleDied;
        }

        private void Start()
        {
            EnterIdle();
        }

        private void FixedUpdate()
        {
            if (groundCheck != null)
            {
                grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
            }
        }

        private void Update()
        {
            switch (state)
            {
                case State.Idle: TickIdle(); break;
                case State.Wander: TickWander(); break;
                case State.Chase: TickChase(); break;
                case State.Telegraph: TickTelegraph(); break;
                case State.Active: TickActive(); break;
                case State.Recover: TickRecover(); break;
                case State.Stunned: TickStunned(); break;
            }
        }

        private void HandleHurt()
        {
            if (state == State.Dead) return;
            EnterStunned();
        }

        private void HandleDied()
        {
            state = State.Dead;
            ClearHorizontalVelocity();
            transform.localScale = baseScale;
        }

        private bool TryDetectPlayer(out Transform found)
        {
            Collider2D c = Physics2D.OverlapCircle(transform.position, aggroRange, playerMask);
            if (c != null && c.attachedRigidbody != null)
            {
                // 다른 층 player 는 못 봄, idle <-> chase 토글로 인한 떨림 차단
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

        private void Face(int dir)
        {
            facing = dir >= 0 ? 1 : -1;
            sr.flipX = facing == -1;
        }

        private void ClearHorizontalVelocity()
        {
            Vector2 v = rb.linearVelocity;
            v.x = 0f;
            rb.linearVelocity = v;
        }

        private void EnterIdle()
        {
            state = State.Idle;
            stateEndTime = Time.time + Random.Range(idleMinHold, idleMaxHold);
            ClearHorizontalVelocity();
            if (idleClip != null) anim.Play(idleClip);
        }

        private void TickIdle()
        {
            if (TryDetectPlayer(out target))
            {
                EnterChase();
                return;
            }

            if (Time.time >= stateEndTime)
            {
                EnterWander();
            }
        }

        private void EnterWander()
        {
            state = State.Wander;
            wanderDir = Random.value > 0.5f ? 1 : -1;
            stateEndTime = Time.time + Random.Range(wanderMinHold, wanderMaxHold);
            if (moveClip != null) anim.Play(moveClip);
        }

        private void TickWander()
        {
            if (TryDetectPlayer(out target))
            {
                EnterChase();
                return;
            }

            // home 범위 밖이면 안쪽으로 강제
            if (transform.position.x > wanderHome.x + wanderRange) wanderDir = -1;
            else if (transform.position.x < wanderHome.x - wanderRange) wanderDir = 1;

            Face(wanderDir);
            if (grounded)
            {
                Vector2 v = rb.linearVelocity;
                v.x = wanderDir * wanderSpeed;
                rb.linearVelocity = v;
            }

            if (Time.time >= stateEndTime) EnterIdle();
        }

        private void EnterChase()
        {
            state = State.Chase;
            if (moveClip != null) anim.Play(moveClip);
        }

        private void TickChase()
        {
            if (target == null)
            {
                EnterIdle();
                return;
            }

            float dx = target.position.x - transform.position.x;
            float ax = Mathf.Abs(dx);
            float dy = Mathf.Abs(target.position.y - transform.position.y);

            // 너무 멀거나 다른 층이면 wander 결로 복귀, 점프 못 하는 적이 머리 위 player 따라가며 떨림 방지
            if (ax > aggroRange * deAggroMultiplier || dy > verticalAttackTolerance)
            {
                target = null;
                EnterIdle();
                return;
            }

            if (ax <= attackRange)
            {
                EnterTelegraph();
                return;
            }

            int dir = dx > 0f ? 1 : -1;
            Face(dir);
            if (grounded)
            {
                Vector2 v = rb.linearVelocity;
                v.x = dir * chaseSpeed;
                if (separation != null) v.x += separation.Velocity.x;
                rb.linearVelocity = v;
            }
        }

        private void EnterTelegraph()
        {
            state = State.Telegraph;
            stateEndTime = Time.time + telegraphDuration;
            ClearHorizontalVelocity();
            if (target != null) Face(target.position.x >= transform.position.x ? 1 : -1);
            if (telegraphClip != null) anim.Play(telegraphClip, restart: true);
            transform.localScale = new Vector3(baseScale.x * telegraphScale, baseScale.y * telegraphScale, baseScale.z);
        }

        private void TickTelegraph()
        {
            if (Time.time >= stateEndTime)
            {
                EnterActive();
            }
        }

        private void EnterActive()
        {
            state = State.Active;
            transform.localScale = baseScale;
            hitFired = false;
            prevFrame = -1;

            if (attackClip != null) anim.Play(attackClip, restart: true);
            // 짧은 돌진으로 공격에 시각적 펀치 부여, 스프라이트 없어도 움직임이 보임
            if (grounded && lungeSpeed > 0f)
            {
                Vector2 v = rb.linearVelocity;
                v.x = lungeSpeed * facing;
                rb.linearVelocity = v;
            }

            // 클립 없을 때만 타이머로 종료, 있으면 anim.IsFinished로 종료
            stateEndTime = Time.time + activeDuration;
        }

        private void TickActive()
        {
            // 클립 + hitFrames 있으면 PlayerCombat과 동일하게 프레임 기반, 없으면 단발 발사
            if (attackClip != null && attackClip.hitFrames != null && attackClip.hitFrames.Length > 0)
            {
                int frame = anim.FrameIndex;
                if (frame != prevFrame && attackClip.IsHitFrame(frame))
                {
                    Hitbox.Strike(transform, facing, attackClip.hitBoxOffset, attackClip.hitBoxSize, attackClip.damage, attackClip.knockback, playerHitMask);
                }

                prevFrame = frame;
                if (anim.IsFinished) EnterRecover();
                return;
            }

            if (!hitFired)
            {
                Hitbox.Strike(transform, facing, attackHitboxOffset, attackHitboxSize, attackDamage, attackKnockback, playerHitMask);
                hitFired = true;
            }

            if (Time.time >= stateEndTime) EnterRecover();
        }

        private void EnterRecover()
        {
            state = State.Recover;
            stateEndTime = Time.time + recoverDuration;
            ClearHorizontalVelocity();
            if (recoverClip != null) anim.Play(recoverClip, restart: true);
        }

        private void TickRecover()
        {
            if (Time.time >= stateEndTime)
            {
                EnterIdle();
            }
        }

        private void EnterStunned()
        {
            // 텔레그래프 시 키운 스케일은 복원해야 함, 외 속도는 넉백 유지 위해 안 건드림
            transform.localScale = baseScale;
            state = State.Stunned;
            stateEndTime = Time.time + hurtStunDuration;
        }

        private void TickStunned()
        {
            if (Time.time >= stateEndTime) EnterIdle();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, attackRange);

            int f = Application.isPlaying ? facing : 1;
            Vector2 center = (Vector2)transform.position +
                             new Vector2(attackHitboxOffset.x * f, attackHitboxOffset.y);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(center, attackHitboxSize);
        }
#endif
    }
}