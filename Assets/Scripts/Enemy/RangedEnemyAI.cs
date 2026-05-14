using UnityEngine;

namespace Steam111
{
    // 원거리 적, 지면 의존, shootRange 도달 시 정지 사격
    public class RangedEnemyAI : EnemyAIBase
    {
        [Header("Shoot")]
        [SerializeField] private float shootRange = 5f;
        [SerializeField] private float activeDuration = 0.2f;
        [SerializeField] private GameObject projectilePrefab;
        // bottom pivot 기준, 입/입자 위치 (발 위 0.5~0.8 정도)
        [SerializeField] private Vector2 muzzleOffset = new(0.8f, 0.6f);
        // attackClip이 없거나 hitFrames가 비어있을 때 Active 진입 후 이 시간이 지나야 발사
        [SerializeField] private float shootDelay = 0f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;

        private bool grounded;
        private bool projectileFired;
        private float activeStartTime;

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
            if (TryDetectPlayer(out target)) { EnterChase(); return; }
            if (Time.time >= stateEndTime) EnterWander();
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

        private void TickChase()
        {
            if (target == null) { EnterIdle(); return; }

            float dx = target.position.x - transform.position.x;
            float ax = Mathf.Abs(dx);
            float dy = Mathf.Abs(target.position.y - transform.position.y);

            // 너무 멀거나 다른 층이면 wander로 복귀, 다른 층 player 수평 사격 빗나감 방지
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

#if UNITY_EDITOR
        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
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
