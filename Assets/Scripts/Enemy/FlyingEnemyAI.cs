using UnityEngine;

namespace Steam111
{
    // 공중 카이팅 적 FSM. EnemyHealth의 OnHurtTaken / OnDied에 반응
    // 지면 의존 없음, 프리팹의 Rigidbody2D.gravityScale = 0 전제
    [RequireComponent(typeof(EnemyHealth))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class FlyingEnemyAI : MonoBehaviour
    {
        private enum State { Idle, Wander, Chase, Reposition, Telegraph, Active, Recover, Stunned, Dead }

        [Header("Detection")]
        [SerializeField] private float aggroRange = 7f;
        [SerializeField] private float attackRange = 1.4f;
        // 추격 포기 거리, aggroRange의 배율
        [SerializeField] private float deAggroMultiplier = 1.8f;
        // 공격 트리거 수직 허용치, 플레이어 머리 위 hoverOffset 기준. sin 호버 + 점프 어긋남 흡수 위해 넉넉히
        [SerializeField] private float verticalAttackTolerance = 1.5f;
        [SerializeField] private LayerMask playerMask;

        [Header("Hover")]
        // 플레이어 머리 위 목표 y 오프셋, sin 호버 중심
        [SerializeField] private float hoverOffset = 1.2f;
        [SerializeField] private float hoverAmplitude = 0.25f;
        [SerializeField] private float hoverFrequency = 2.5f;

        [Header("Idle / Wander")]
        [SerializeField] private float idleMinHold = 0.5f;
        [SerializeField] private float idleMaxHold = 1.5f;
        [SerializeField] private float wanderSpeed = 1.5f;
        [SerializeField] private float wanderMinHold = 1f;
        [SerializeField] private float wanderMaxHold = 2f;
        [SerializeField] private float wanderRange = 2f;

        [Header("Chase")]
        [SerializeField] private float chaseSpeed = 3.5f;
        // y 추격은 x 보다 느리게, 플레이어 점프 즉추격 완화
        [SerializeField] private float verticalChaseSpeed = 1.5f;
        // 플레이어로부터 유지하려는 수평 거리, attackRange 안쪽이어야 공격 트리거됨
        [SerializeField] private float preferredDistance = 0.9f;

        [Header("Attack")]
        [SerializeField] private float telegraphDuration = 0.35f;
        [SerializeField] private float activeDuration = 0.18f;
        [SerializeField] private float recoverDuration = 0.35f;
        [SerializeField] private int attackDamage = 8;
        [SerializeField] private Vector2 attackKnockback = new(4f, 2f);
        [SerializeField] private Vector2 attackHitboxOffset = new(0.6f, 0.3f);
        [SerializeField] private Vector2 attackHitboxSize = new(1.2f, 1f);
        [SerializeField] private LayerMask playerHitMask;
        [SerializeField] private float telegraphScale = 1.1f;
        // Active 진입 시 플레이어 방향 짧은 다이브
        [SerializeField] private float lungeSpeed = 6f;

        [Header("Reposition (kiting)")]
        // 공격 후 플레이어 반대편으로 빠지는 거리
        [SerializeField] private float retreatDistance = 4f;
        // chaseSpeed보다 빨라야 한 대 치고 휙 빠지는 게 낫다
        [SerializeField] private float retreatSpeed = 5.5f;
        // 도달 못 해도 시간 지나면 Chase 복귀, 장애물 락 방지
        [SerializeField] private float repositionMaxDuration = 1.2f;

        [Header("Stun")]
        [SerializeField] private float hurtStunDuration = 0.25f;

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
        private Vector3 baseScale;
        private bool hitFired;
        private int prevFrame;
        // -1이면 플레이어 왼쪽으로, 1이면 오른쪽으로 후퇴
        private int retreatSide = 1;
        // 인스턴스별 sin 위상, 떼 출현 시 동기화 방지
        private float hoverPhase;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            separation = GetComponent<EnemySeparation>();
            wanderHome = transform.position;
            baseScale = transform.localScale;
            hoverPhase = Random.Range(0f, Mathf.PI * 2f);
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

        private void Update()
        {
            switch (state)
            {
                case State.Idle: TickIdle(); break;
                case State.Wander: TickWander(); break;
                case State.Chase: TickChase(); break;
                case State.Reposition: TickReposition(); break;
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
            rb.linearVelocity = Vector2.zero;
            transform.localScale = baseScale;
            // 사망 후 ground 안착 위해 본체 콜라이더 solid 화, 살아있을 때만 Platform 통과
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = false;
        }

        private bool TryDetectPlayer(out Transform found)
        {
            Collider2D c = Physics2D.OverlapCircle(transform.position, aggroRange, playerMask);
            if (c != null && c.attachedRigidbody != null)
            {
                found = c.attachedRigidbody.transform;
                return true;
            }

            found = null;
            return false;
        }

        private void Face(int dir)
        {
            facing = dir >= 0 ? 1 : -1;
            sr.flipX = facing == -1;
        }

        private float HoverY()
        {
            return Mathf.Sin(Time.time * hoverFrequency + hoverPhase) * hoverAmplitude;
        }

        // linearVelocity 모델, dest 근처에서 자연 감속, MovePosition 의 Update-FixedUpdate 지연 회피
        private void MoveTowardsDest(Vector2 dest, float horizontalSpeed, float verticalSpeed)
        {
            Vector2 pos = rb.position;
            float vx = Mathf.Clamp((dest.x - pos.x) / Time.deltaTime, -horizontalSpeed, horizontalSpeed);
            float vy = Mathf.Clamp((dest.y - pos.y) / Time.deltaTime, -verticalSpeed, verticalSpeed);
            rb.linearVelocity = new Vector2(vx, vy);
        }

        private void EnterIdle()
        {
            state = State.Idle;
            stateEndTime = Time.time + Random.Range(idleMinHold, idleMaxHold);
            rb.linearVelocity = Vector2.zero;
            if (idleClip != null) anim.Play(idleClip);
        }

        private void TickIdle()
        {
            Vector2 dest = new(transform.position.x, wanderHome.y + HoverY());
            MoveTowardsDest(dest, wanderSpeed, wanderSpeed);

            if (TryDetectPlayer(out target))
            {
                EnterChase();
                return;
            }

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
            if (TryDetectPlayer(out target))
            {
                EnterChase();
                return;
            }

            if (transform.position.x > wanderHome.x + wanderRange) wanderDir = -1;
            else if (transform.position.x < wanderHome.x - wanderRange) wanderDir = 1;

            Face(wanderDir);
            Vector2 dest = new(transform.position.x + wanderDir, wanderHome.y + HoverY());
            MoveTowardsDest(dest, wanderSpeed, wanderSpeed);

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

            Vector2 toPlayer = (Vector2)(target.position - transform.position);
            float ax = Mathf.Abs(toPlayer.x);

            if (toPlayer.magnitude > aggroRange * deAggroMultiplier)
            {
                target = null;
                EnterIdle();
                return;
            }

            // 머리 위 hoverOffset 정렬 + x가 attackRange 안이면 텔레그래프
            float dyToHover = Mathf.Abs(transform.position.y - (target.position.y + hoverOffset));
            if (ax <= attackRange && dyToHover <= verticalAttackTolerance)
            {
                EnterTelegraph();
                return;
            }

            // 플레이어 가까운 쪽 옆에서 hoverOffset 위에 자리잡기, sep 0.5s lookahead 로 이웃 회피
            int side = toPlayer.x >= 0f ? 1 : -1;
            Vector2 sep = separation != null ? separation.Velocity * 0.5f : Vector2.zero;
            Vector2 dest = new(target.position.x - side * preferredDistance + sep.x, target.position.y + hoverOffset + HoverY() + sep.y);
            Face(side);
            MoveTowardsDest(dest, chaseSpeed, verticalChaseSpeed);
        }

        private void EnterTelegraph()
        {
            state = State.Telegraph;
            stateEndTime = Time.time + telegraphDuration;
            rb.linearVelocity = Vector2.zero;
            if (target != null) Face(target.position.x >= transform.position.x ? 1 : -1);
            if (telegraphClip != null) anim.Play(telegraphClip, restart: true);
            else if (moveClip != null) anim.Play(moveClip);
            transform.localScale = new Vector3(baseScale.x * telegraphScale, baseScale.y * telegraphScale, baseScale.z);
        }

        private void TickTelegraph()
        {
            // telegraphClip 끝나면 즉시 Active, 클립 fps 만 조정해도 wind-up 길이가 따라옴. 클립 없으면 timer fallback
            if (telegraphClip != null && anim.CurrentClip == telegraphClip && anim.IsFinished)
            {
                EnterActive();
                return;
            }
            if (Time.time >= stateEndTime) EnterActive();
        }

        private void EnterActive()
        {
            state = State.Active;
            transform.localScale = baseScale;
            hitFired = false;
            prevFrame = -1;
            if (attackClip != null) anim.Play(attackClip, restart: true);

            // 플레이어 방향 짧은 다이브, 스프라이트 외에도 움직임으로 펀치
            if (target != null && lungeSpeed > 0f)
            {
                Vector2 dir = ((Vector2)target.position - (Vector2)transform.position).normalized;
                rb.linearVelocity = dir * lungeSpeed;
            }

            stateEndTime = Time.time + activeDuration;
        }

        private void TickActive()
        {
            // hitFrames 있으면 프레임 기반, 없으면 단발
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
            rb.linearVelocity = Vector2.zero;
            if (recoverClip != null) anim.Play(recoverClip, restart: true);
        }

        private void TickRecover()
        {
            if (Time.time >= stateEndTime) EnterReposition();
        }

        private void EnterReposition()
        {
            state = State.Reposition;
            stateEndTime = Time.time + repositionMaxDuration;
            // 플레이어 위치 기준 반대편으로
            if (target != null)
            {
                retreatSide = target.position.x >= transform.position.x ? -1 : 1;
                // 빠지면서도 플레이어 응시 유지, 롤 원딜 카이팅
                Face(target.position.x >= transform.position.x ? 1 : -1);
            }
            else
            {
                retreatSide = -facing;
            }
            if (moveClip != null) anim.Play(moveClip);
        }

        private void TickReposition()
        {
            if (target == null)
            {
                EnterIdle();
                return;
            }

            Vector2 sep = separation != null ? separation.Velocity * 0.5f : Vector2.zero;
            Vector2 dest = new(target.position.x + retreatSide * retreatDistance + sep.x, target.position.y + hoverOffset + HoverY() + sep.y);
            MoveTowardsDest(dest, retreatSpeed, verticalChaseSpeed);

            float distSqr = ((Vector2)transform.position - dest).sqrMagnitude;
            if (distSqr <= 0.04f || Time.time >= stateEndTime) EnterChase();
        }

        private void EnterStunned()
        {
            // 텔레그래프 스케일 복원, 속도는 넉백 유지 위해 안 건드림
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
