using UnityEngine;

namespace Steam111
{
    // 공중 카이팅 적, 지면 의존 없음, dest 기반 linearVelocity 이동 모델
    // 프리팹의 Rigidbody2D.gravityScale = 0 전제
    public class FlyingEnemyAI : EnemyAIBase
    {
        [Header("Hover")]
        // 플레이어 머리 위 목표 y 오프셋, sin 호버 중심
        [SerializeField] private float hoverOffset = 1.2f;
        [SerializeField] private float hoverAmplitude = 0.25f;
        [SerializeField] private float hoverFrequency = 2.5f;

        [Header("Chase (Flying)")]
        // y 추격은 x 보다 느리게, 플레이어 점프 즉추격 완화
        [SerializeField] private float verticalChaseSpeed = 1.5f;
        // 플레이어로부터 유지하려는 수평 거리, attackRange 안쪽이어야 공격 트리거됨
        [SerializeField] private float preferredDistance = 0.9f;

        [Header("Attack")]
        [SerializeField] private float attackRange = 1.4f;
        [SerializeField] private float activeDuration = 0.18f;
        [SerializeField] private int attackDamage = 8;
        [SerializeField] private Vector2 attackKnockback = new(4f, 2f);
        [SerializeField] private Vector2 attackHitboxOffset = new(0.6f, 0.3f);
        [SerializeField] private Vector2 attackHitboxSize = new(1.2f, 1f);
        [SerializeField] private LayerMask playerHitMask;
        // Active 진입 시 플레이어 방향 짧은 다이브
        [SerializeField] private float lungeSpeed = 6f;

        [Header("Reposition (kiting)")]
        // 공격 후 플레이어 반대편으로 빠지는 거리
        [SerializeField] private float retreatDistance = 4f;
        // chaseSpeed보다 빨라야 한 대 치고 휙 빠지는 게 낫다
        [SerializeField] private float retreatSpeed = 5.5f;
        // 도달 못 해도 시간 지나면 Chase 복귀, 장애물 락 방지
        [SerializeField] private float repositionMaxDuration = 1.2f;

        private EnemySeparation separation;
        private bool hitFired;
        // -1이면 플레이어 왼쪽으로, 1이면 오른쪽으로 후퇴
        private int retreatSide = 1;
        // 인스턴스별 sin 위상, 떼 출현 시 동기화 방지
        private float hoverPhase;

        protected override void Awake()
        {
            base.Awake();
            separation = GetComponent<EnemySeparation>();
            hoverPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        // 전방위 비행, 수직 가드 X (base는 dy 가드)
        protected override bool TryDetectPlayer(out Transform found)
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

        // gravityScale=0 라서 vy도 함께 0, 잔여 lunge 속도 누수 방지
        protected override void StopMovement()
        {
            rb.linearVelocity = Vector2.zero;
        }

        protected override void HandleDied()
        {
            base.HandleDied();
            // 사망 후 ground 안착 위해 본체 콜라이더 solid 화, 살아있을 때만 Platform 통과
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = false;
        }

        // 카이팅 패턴, Recover 후 곧장 Idle 가지 않고 후퇴
        protected override void TickRecover()
        {
            if (Time.time >= stateEndTime) EnterReposition();
        }

        private void FixedUpdate()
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

        private float HoverY()
        {
            return Mathf.Sin(Time.time * hoverFrequency + hoverPhase) * hoverAmplitude;
        }

        // linearVelocity 모델, dest 근처에서 자연 감속
        private void MoveTowardsDest(Vector2 dest, float horizontalSpeed, float verticalSpeed)
        {
            float dt = Time.fixedDeltaTime;
            Vector2 pos = rb.position;
            float vx = Mathf.Clamp((dest.x - pos.x) / dt, -horizontalSpeed, horizontalSpeed);
            float vy = Mathf.Clamp((dest.y - pos.y) / dt, -verticalSpeed, verticalSpeed);
            rb.linearVelocity = new Vector2(vx, vy);
        }

        private void TickIdle()
        {
            Vector2 dest = new(transform.position.x, wanderHome.y + HoverY());
            MoveTowardsDest(dest, wanderSpeed, wanderSpeed);

            if (TryDetectPlayer(out target)) { EnterChase(); return; }
            if (Time.time >= stateEndTime) EnterWander();
        }

        private void TickWander()
        {
            if (TryDetectPlayer(out target)) { EnterChase(); return; }

            if (transform.position.x > wanderHome.x + wanderRange) wanderDir = -1;
            else if (transform.position.x < wanderHome.x - wanderRange) wanderDir = 1;

            Face(wanderDir);
            Vector2 dest = new(transform.position.x + wanderDir, wanderHome.y + HoverY());
            MoveTowardsDest(dest, wanderSpeed, wanderSpeed);

            if (Time.time >= stateEndTime) EnterIdle();
        }

        private void TickChase()
        {
            if (target == null) { EnterIdle(); return; }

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

        private void TickTelegraph()
        {
            // telegraphClip 끝나면 즉시 Active, 클립 fps만 조정해도 wind-up 길이가 따라옴. 클립 없으면 timer fallback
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
            if (target == null) { EnterIdle(); return; }

            Vector2 sep = separation != null ? separation.Velocity * 0.5f : Vector2.zero;
            Vector2 dest = new(target.position.x + retreatSide * retreatDistance + sep.x, target.position.y + hoverOffset + HoverY() + sep.y);
            MoveTowardsDest(dest, retreatSpeed, verticalChaseSpeed);

            float distSqr = ((Vector2)transform.position - dest).sqrMagnitude;
            if (distSqr <= 0.04f || Time.time >= stateEndTime) EnterChase();
        }

#if UNITY_EDITOR
        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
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
