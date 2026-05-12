using UnityEngine;

namespace Steam111
{
    // 원거리 적 FSM. shootRange 도달 시 정지 사격, Active 진입 시 1회 투사체 발사
    [RequireComponent(typeof(EnemyHealth))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class RangedEnemyAI : MonoBehaviour
    {
        public enum State { Idle, Wander, Chase, Telegraph, Active, Recover, Stunned, Dead }

        [Header("Detection")]
        [SerializeField] private float aggroRange = 8f;
        [SerializeField] private float shootRange = 5f;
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
        [SerializeField] private float chaseSpeed = 2.5f;

        [Header("Shoot")]
        // 같은 층 인정 수직 허용치, 초과 시 detect/chase 풀어 wander 결로 복귀
        [SerializeField] private float verticalAttackTolerance = 0.8f;
        [SerializeField] private float telegraphDuration = 0.5f;
        [SerializeField] private float activeDuration = 0.2f;
        [SerializeField] private float recoverDuration = 0.8f;
        [SerializeField] private GameObject projectilePrefab;
        // bottom pivot 기준, 입/입자 위치 (발 위 0.5~0.8 정도)
        [SerializeField] private Vector2 muzzleOffset = new(0.8f, 0.6f);
        [SerializeField] private float telegraphScale = 1.1f;
        // attackClip이 없거나 hitFrames가 비어있을 때 Active 진입 후 이 시간이 지나야 발사
        [SerializeField] private float shootDelay = 0f;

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
        private Transform target;
        private State state;
        private float stateEndTime;
        private float activeStartTime;
        private Vector2 wanderHome;
        private int wanderDir = 1;
        private int facing = 1;
        private bool grounded;
        private Vector3 baseScale;
        private bool projectileFired;
        private int prevFrame;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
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
            if (TryDetectPlayer(out target)) { EnterChase(); return; }
            if (Time.time >= stateEndTime) EnterWander();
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
            if (TryDetectPlayer(out target)) { EnterChase(); return; }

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
            if (target == null) { EnterIdle(); return; }

            float dx = target.position.x - transform.position.x;
            float ax = Mathf.Abs(dx);
            float dy = Mathf.Abs(target.position.y - transform.position.y);

            // 너무 멀거나 다른 층이면 wander 결로 복귀, 다른 층 player 수평 사격 빗나감 방지
            if (ax > aggroRange * deAggroMultiplier || dy > verticalAttackTolerance)
            {
                target = null;
                EnterIdle();
                return;
            }

            // 사격 사거리 안에 들어오면 멈추고 텔레그래프
            if (ax <= shootRange) { EnterTelegraph(); return; }

            int dir = dx > 0f ? 1 : -1;
            Face(dir);
            if (grounded)
            {
                Vector2 v = rb.linearVelocity;
                v.x = dir * chaseSpeed;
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
            if (Time.time >= stateEndTime) EnterActive();
        }

        private void EnterActive()
        {
            state = State.Active;
            activeStartTime = Time.time;
            stateEndTime = Time.time + activeDuration;
            transform.localScale = baseScale;
            projectileFired = false;
            prevFrame = -1;
            if (attackClip != null) anim.Play(attackClip, restart: true);
        }

        private void TickActive()
        {
            // 클립 + hitFrames 있으면 프레임 기반, 없으면 shootDelay 폴백
            if (attackClip != null && attackClip.hitFrames != null && attackClip.hitFrames.Length > 0)
            {
                int frame = anim.FrameIndex;
                if (frame != prevFrame && attackClip.IsHitFrame(frame) && !projectileFired)
                {
                    FireProjectile();
                    projectileFired = true;
                }
                prevFrame = frame;
                if (anim.IsFinished) EnterRecover();
                return;
            }

            if (!projectileFired && Time.time - activeStartTime >= shootDelay)
            {
                FireProjectile();
                projectileFired = true;
            }
            if (Time.time >= stateEndTime) EnterRecover();
        }

        private void FireProjectile()
        {
            if (projectilePrefab == null) return;
            Vector3 spawnPos = transform.position +
                               new Vector3(muzzleOffset.x * facing, muzzleOffset.y, 0f);
            GameObject go = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            if (go.TryGetComponent<Projectile>(out var proj))
            {
                proj.Launch(facing);
            }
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
            if (Time.time >= stateEndTime) EnterIdle();
        }

        private void EnterStunned()
        {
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
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, shootRange);

            int f = Application.isPlaying ? facing : 1;
            Vector3 muzzle = transform.position + new Vector3(muzzleOffset.x * f, muzzleOffset.y, 0f);
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.DrawLine(muzzle, muzzle + new Vector3(f * 3f, 0f, 0f));
            Gizmos.DrawWireSphere(muzzle, 0.1f);
        }
#endif
    }
}
