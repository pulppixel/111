using UnityEngine;

namespace Steam111
{
    // 근접 적, 지면 의존, vx 직접 셋 이동 모델
    public class MeleeEnemyAI : EnemyAIBase
    {
        [Header("Attack")]
        [SerializeField] private float attackRange = 1.2f;
        [SerializeField] private float activeDuration = 0.15f;
        [SerializeField] private int attackDamage = 10;
        [SerializeField] private Vector2 attackKnockback = new(5f, 3f);
        // bottom pivot 기준, 발 앞쪽 + 몸통 중간 높이
        [SerializeField] private Vector2 attackHitboxOffset = new(1f, 0.5f);
        [SerializeField] private Vector2 attackHitboxSize = new(1.5f, 1f);
        [SerializeField] private LayerMask playerHitMask;
        // Active 진입 시 facing 방향 돌진 속도, 0이면 제자리 공격
        [SerializeField] private float lungeSpeed = 4f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;

        private EnemySeparation separation;
        private bool grounded;
        private bool hitFired;

        protected override void Awake()
        {
            base.Awake();
            separation = GetComponent<EnemySeparation>();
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

        private void TickIdle()
        {
            if (TryDetectPlayer(out target))
            {
                EnterChase();
                return;
            }

            if (Time.time >= stateEndTime) EnterWander();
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

            // 너무 멀거나 다른 층이면 wander로 복귀, 점프 못 하는 적이 머리 위 player 따라가며 떨림 방지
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

        private void TickTelegraph()
        {
            if (Time.time >= stateEndTime) EnterActive();
        }

        private void EnterActive()
        {
            state = State.Active;
            transform.localScale = baseScale;
            hitFired = false;
            prevFrame = -1;

            if (attackClip != null) anim.Play(attackClip, restart: true);
            // 짧은 돌진으로 공격에 시각적 펀치, 스프라이트 없어도 움직임이 보임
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
