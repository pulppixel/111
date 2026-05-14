using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace Steam111
{
    // 미믹 보스 전용 FSM, 스폰 직후 변신 인트로 후 추격 + 단일 공격 패턴
    [RequireComponent(typeof(EnemyHealth))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BossAI : MonoBehaviour
    {
        private enum State { Intro, Idle, Chase, Active, Recover, Stunned, Dead }

        [Header("Intro Clips")]
        [SerializeField] private SpriteAnimationClip closedClip;
        [SerializeField] private SpriteAnimationClip openingClip;
        [SerializeField] private SpriteAnimationClip openIdleClip;
        [SerializeField] private SpriteAnimationClip transformClip;
        [SerializeField] private SpriteAnimationClip transformedIdleClip;

        [Header("Intro Holds")]
        // 스폰 직후 닫힌 상자로 멈춰 있는 시간
        [SerializeField] private float closedHold = 1.0f;
        // 열린 채 정지, 변신 직전 정적인 한 호흡
        [SerializeField] private float openIdleHold = 0.6f;
        // 변신 직후 자세 잡는 시간, 끝나면 AI 활성
        [SerializeField] private float transformedIdleHold = 0.8f;

        [Header("Combat Clips")]
        [SerializeField] private SpriteAnimationClip walkClip;
        // windup 구간이 자체 telegraph 역할, hitFrames 가 active 구간 결정
        [SerializeField] private SpriteAnimationClip attackClip;
        // 회전 광역기 등 두 번째 패턴, null 이면 attack1 만 사용
        [SerializeField] private SpriteAnimationClip attack2Clip;
        [SerializeField] private SpriteAnimationClip recoverClip;

        [Header("Detection")]
        // 이 거리 안이면 chaseSpeed, 밖이면 slowChaseSpeed 로 영구 추적
        [SerializeField] private float aggroRange = 8f;
        [SerializeField] private float attackRange = 1.6f;
        // attack 트리거 수직 허용치, 다른 층이면 chase 만 이어가고 공격 안 함
        [SerializeField] private float verticalAttackTolerance = 1.5f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.15f;
        [SerializeField] private LayerMask groundLayer;

        [Header("Idle / Chase")]
        [SerializeField] private float idleMinHold = 0.4f;
        [SerializeField] private float idleMaxHold = 0.9f;
        [SerializeField] private float chaseSpeed = 2.6f;
        // aggroRange 밖, player 가 도망갈 수 없도록 천천히라도 따라감
        [SerializeField] private float slowChaseSpeed = 1.4f;

        [Header("Attack")]
        [SerializeField] private float recoverDuration = 0.7f;
        // attack1 Active 진입 시 facing 방향 돌진 속도, 0 이면 제자리
        [SerializeField] private float lungeSpeed = 3f;
        // attack2 가 선택될 확률, 0 또는 attack2Clip null 이면 attack1 만
        [Range(0f, 1f)] [SerializeField] private float attack2Weight = 0.5f;
        // 회전 광역기는 제자리 공격이 자연스러움, attack1 lunge 와 분리
        [SerializeField] private float attack2LungeSpeed = 0f;
        [SerializeField] private LayerMask playerHitMask;

        [Header("Stun")]
        // true 면 데미지 받아도 stun 안 들어감, 평타 연타로 박제되지 않게 소울라이크 보스 패턴 보장
        [SerializeField] private bool hyperArmor = true;
        [SerializeField] private float hurtStunDuration = 0.15f;

        [Header("Intro Cinematic")]
        // 인트로 동안 카메라 follow 를 미믹으로 swap, 플레이어 입력 + 물리 정지
        [SerializeField] private bool useIntroCinematic = true;

        [Header("Phase 2")]
        // HP 가 이 비율 이하로 떨어진 첫 피격에서 1회 트리거
        [Range(0f, 1f)] [SerializeField] private float phase2HpThreshold = 0.5f;
        // 페이즈 전환 중 transformClip 한 번 더 재생, 그 동안 무적
        [SerializeField] private float phase2ChaseSpeedMultiplier = 1.4f;
        [SerializeField] private float phase2RecoverMultiplier = 0.6f;
        [SerializeField] private float phase2IdleHoldMultiplier = 0.6f;
        // 후반 시그니처, 광적인 회전 광역기 빈도 증가
        [Range(0f, 1f)] [SerializeField] private float phase2Attack2Weight = 0.75f;
        // 페이즈 전환 후 sr 베이스 컬러, 살짝 붉으스름한 톤 권장
        [SerializeField] private Color phase2Tint = new(1f, 0.72f, 0.72f, 1f);
        // 인트로와 동일 패턴, transformClip 재생 동안 카메라 swap + 플레이어 입력/물리 정지
        [SerializeField] private bool usePhase2Cinematic = true;

        [Header("SFX")]
        // 인트로 상자 여는 순간 (openingClip)
        [SerializeField] private AudioClip chestOpenSfx;
        // 변신 순간 (transformClip), 인트로 + 페이즈2 공용
        [SerializeField] private AudioClip transformSfx;

        private EnemyHealth health;
        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private Rigidbody2D rb;
        private EnemySeparation separation;
        private Collider2D[] cachedColliders;
        private Transform target;
        private State state;
        private float stateEndTime;
        private int facing = 1;
        private bool grounded;
        private Vector3 baseScale;
        private int prevFrame;
        // EnterActive 에서 가중치로 선택된 클립, TickActive 가 이걸 기준으로 hitFrames 판정
        private SpriteAnimationClip currentAttackClip;
        private CinemachineCamera vcam;
        private Transform prevCameraTarget;
        private PlayerInput cachedPlayerInput;
        private Rigidbody2D cachedPlayerRb;
        private bool phase2Entered;
        private bool cinematicActive;
        private bool inPhase2Transition;

        // Intro 시퀀스가 끝나 보스가 정상 AI로 진입한 시점, UI 가 보스 체력바 띄울 신호
        public event Action OnIntroComplete;
        // Phase 2 트랜지션 시작 시점, UI 가 PHASE 2 라벨 깜빡임 + 색 변경 트리거
        public event Action OnPhase2Entered;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            separation = GetComponent<EnemySeparation>();
            cachedColliders = GetComponentsInChildren<Collider2D>(includeInactive: true);
            baseScale = transform.localScale;

            // 영구 추적, target 한 번 캐시 후 풀지 않음, 잡몹과 달리 player 가 도망 불가
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                target = pc.transform;
                cachedPlayerInput = pc.GetComponent<PlayerInput>();
                cachedPlayerRb = pc.GetComponent<Rigidbody2D>();
            }

            // Awake 즉시 freeze, Start 까지의 frame 갭으로 인한 중력 강하 차단
            SetPhysicalActive(false);
        }

        private void OnEnable()
        {
            health.OnHurtTaken += HandleHurt;
            health.OnDied += HandleDied;
            // hyperArmor 와 hurt 애니 suppress 짝, 진행 중인 attack 클립이 안 끊기게
            health.SetSuppressHurtAnim(hyperArmor);
        }

        private void OnDisable()
        {
            health.OnHurtTaken -= HandleHurt;
            health.OnDied -= HandleDied;
            EndCinematic();
            inPhase2Transition = false;
        }

        private void Start()
        {
            StartCoroutine(IntroRoutine());
        }

        private IEnumerator IntroRoutine()
        {
            state = State.Intro;
            SetPhysicalActive(false);
            if (useIntroCinematic) BeginCinematic();

            try
            {
                if (closedClip != null) anim.Play(closedClip, restart: true);
                yield return new WaitForSeconds(closedHold);

                if (openingClip != null)
                {
                    Sfx.Play(chestOpenSfx, 0.9f);
                    anim.Play(openingClip, restart: true);
                    yield return new WaitUntil(() => anim.IsFinished);
                }

                if (openIdleClip != null) anim.Play(openIdleClip, restart: true);
                yield return new WaitForSeconds(openIdleHold);

                if (transformClip != null)
                {
                    Sfx.Play(transformSfx, 1f);
                    anim.Play(transformClip, restart: true);
                    yield return new WaitUntil(() => anim.IsFinished);
                }

                if (transformedIdleClip != null) anim.Play(transformedIdleClip, restart: true);
                yield return new WaitForSeconds(transformedIdleHold);
            }
            finally
            {
                if (useIntroCinematic) EndCinematic();
                SetPhysicalActive(true);
            }

            OnIntroComplete?.Invoke();
            EnterIdle();
        }

        private void BeginCinematic()
        {
            if (cinematicActive) return;
            cinematicActive = true;

            vcam = FindAnyObjectByType<CinemachineCamera>();
            if (vcam != null)
            {
                prevCameraTarget = vcam.Follow;
                vcam.Follow = transform;
            }

            if (cachedPlayerInput != null) cachedPlayerInput.enabled = false;
            if (cachedPlayerRb != null)
            {
                cachedPlayerRb.linearVelocity = Vector2.zero;
                cachedPlayerRb.simulated = false;
            }
        }

        private void EndCinematic()
        {
            if (!cinematicActive) return;
            cinematicActive = false;

            if (vcam != null && prevCameraTarget != null) vcam.Follow = prevCameraTarget;
            if (cachedPlayerInput != null) cachedPlayerInput.enabled = true;
            if (cachedPlayerRb != null) cachedPlayerRb.simulated = true;
        }

        // 인트로 동안 피격 / 물리 / 접촉 데미지 일괄 차단
        private void SetPhysicalActive(bool on)
        {
            rb.simulated = on;
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null) cachedColliders[i].enabled = on;
            }
        }

        private void FixedUpdate()
        {
            if (state == State.Intro || state == State.Dead || inPhase2Transition) return;
            grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        }

        private void Update()
        {
            if (inPhase2Transition) return;
            switch (state)
            {
                case State.Idle: TickIdle(); break;
                case State.Chase: TickChase(); break;
                case State.Active: TickActive(); break;
                case State.Recover: TickRecover(); break;
                case State.Stunned: TickStunned(); break;
            }
        }

        private void HandleHurt()
        {
            if (state == State.Intro || state == State.Dead || inPhase2Transition) return;

            if (!phase2Entered && health.HpRatio <= phase2HpThreshold)
            {
                phase2Entered = true;
                StartCoroutine(Phase2TransitionRoutine());
                return;
            }

            if (hyperArmor) return;
            EnterStunned();
        }

        private void HandleDied()
        {
            state = State.Dead;
            ClearHorizontalVelocity();
            transform.localScale = baseScale;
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
            if (transformedIdleClip != null) anim.Play(transformedIdleClip);
        }

        private void TickIdle()
        {
            // 영구 추적, idleHold 끝나면 무조건 chase
            if (target == null) return;
            if (Time.time >= stateEndTime) EnterChase();
        }

        private void EnterChase()
        {
            state = State.Chase;
            if (walkClip != null) anim.Play(walkClip);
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

            // 같은 층 + 사정거리 안일 때만 공격, 다른 층이면 chase 만 이어감
            if (ax <= attackRange && dy <= verticalAttackTolerance)
            {
                EnterActive();
                return;
            }

            int dir = dx > 0f ? 1 : -1;
            Face(dir);
            if (grounded)
            {
                Vector2 v = rb.linearVelocity;
                // 가까우면 본격 추격, 멀면 천천히라도 따라감 (도망 불가)
                float speed = ax <= aggroRange ? chaseSpeed : slowChaseSpeed;
                v.x = dir * speed;
                if (separation != null) v.x += separation.Velocity.x;
                rb.linearVelocity = v;
            }
        }

        private void EnterActive()
        {
            state = State.Active;
            prevFrame = -1;
            if (target != null) Face(target.position.x >= transform.position.x ? 1 : -1);

            bool useSecond = attack2Clip != null && attack2Weight > 0f && Random.value < attack2Weight;
            currentAttackClip = useSecond ? attack2Clip : attackClip;
            float lunge = useSecond ? attack2LungeSpeed : lungeSpeed;

            if (currentAttackClip != null) anim.Play(currentAttackClip, restart: true);

            if (grounded && lunge > 0f)
            {
                Vector2 v = rb.linearVelocity;
                v.x = lunge * facing;
                rb.linearVelocity = v;
            }
        }

        private void TickActive()
        {
            if (currentAttackClip == null || currentAttackClip.hitFrames == null || currentAttackClip.hitFrames.Length == 0)
            {
                EnterRecover();
                return;
            }

            int frame = anim.FrameIndex;
            if (frame != prevFrame && currentAttackClip.IsHitFrame(frame))
            {
                // 임팩트 순간 lunge 정지, 공격 후 player 를 몸으로 밀고 지나가지 않게
                ClearHorizontalVelocity();
                Hitbox.Strike(transform, facing, currentAttackClip.hitBoxOffset, currentAttackClip.hitBoxSize,
                              currentAttackClip.damage, currentAttackClip.knockback, playerHitMask);
            }
            prevFrame = frame;

            if (anim.IsFinished) EnterRecover();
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

        private IEnumerator Phase2TransitionRoutine()
        {
            inPhase2Transition = true;
            ClearHorizontalVelocity();
            SetPhysicalActive(false);
            OnPhase2Entered?.Invoke();
            if (usePhase2Cinematic) BeginCinematic();

            try
            {
                if (transformClip != null)
                {
                    Sfx.Play(transformSfx, 1f);
                    anim.Play(transformClip, restart: true);
                    yield return new WaitUntil(() => anim.IsFinished);
                }

                chaseSpeed *= phase2ChaseSpeedMultiplier;
                slowChaseSpeed *= phase2ChaseSpeedMultiplier;
                recoverDuration *= phase2RecoverMultiplier;
                idleMinHold *= phase2IdleHoldMultiplier;
                idleMaxHold *= phase2IdleHoldMultiplier;
                attack2Weight = phase2Attack2Weight;
                health.SetBaseColor(phase2Tint);
            }
            finally
            {
                if (usePhase2Cinematic) EndCinematic();
                SetPhysicalActive(true);
                inPhase2Transition = false;
            }

            EnterIdle();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, attackRange);

            SpriteAnimationClip displayClip = Application.isPlaying && currentAttackClip != null ? currentAttackClip : attackClip;
            if (displayClip != null)
            {
                int f = Application.isPlaying ? facing : 1;
                Vector2 center = (Vector2)transform.position +
                                 new Vector2(displayClip.hitBoxOffset.x * f, displayClip.hitBoxOffset.y);
                Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
                Gizmos.DrawWireCube(center, displayClip.hitBoxSize);
            }
        }
#endif
    }
}
