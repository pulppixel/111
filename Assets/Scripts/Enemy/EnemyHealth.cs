using System;
using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 적 공용 체력 / 피격 / 사망. AI가 OnHurtTaken / OnDied로 상태 전이 구동
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer), typeof(Rigidbody2D))]
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private int maxHp = 30;
        [SerializeField] private SpriteAnimationClip idleClip;
        [SerializeField] private SpriteAnimationClip hurtClip;
        [SerializeField] private SpriteAnimationClip deathClip;

        [Header("Hit Flash")]
        [SerializeField] private Color flashColor = new(0.5f, 0f, 0f, 1f);
        [SerializeField] private float flashDuration = 0.05f;

        [Header("Spawn Intro (optional)")]
        [SerializeField] private bool useSpawnIntro = false;
        [SerializeField] private float spawnPhase1Duration = 0.15f;
        [SerializeField] private float spawnPhase2Duration = 0.08f;
        [Min(1f)] [SerializeField] private float spawnOvershoot = 1.1f;
        // spawn 중 비활성화할 컴포넌트, 보통 AI 와 BodyContactDamage
        [SerializeField] private Behaviour[] disableDuringSpawn;

        [Header("Fall on Death (optional)")]
        // 사망 시 추락 시퀀스, 공중 적 (박쥐 등) 용
        [SerializeField] private bool useFallSequence = false;
        // fly-to-fall (단발 전환) -> fall (낙하 루프) -> 지면 도달 시 deathClip 으로 폭사
        [SerializeField] private SpriteAnimationClip flyToFallClip;
        [SerializeField] private SpriteAnimationClip fallClip;
        [SerializeField] private float fallGravityScale = 2.5f;
        // 접지 감지에 쓸 레이어, Ground/Platform 둘 다 권장
        [SerializeField] private LayerMask fallGroundMask;
        // 무한 낙하 방지 안전망
        [SerializeField] private float maxFallDuration = 3f;

        public event Action OnHurtTaken;
        public event Action OnDied;
        public bool IsDead => hp <= 0;
        public bool IsSpawning { get; private set; }

        private int hp;
        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private Color baseColor;
        private Vector3 originalScale;
        private Coroutine reaction;
        private Coroutine flashRoutine;

        private void Awake()
        {
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            // 접지 감지에 쓸 첫 non-trigger collider, 자식 hurtbox 제외
            foreach (var c in GetComponents<Collider2D>())
            {
                if (!c.isTrigger) { bodyCollider = c; break; }
            }
            baseColor = sr.color;
            originalScale = transform.localScale;
            hp = maxHp;
        }

        private void Start()
        {
            if (idleClip != null) anim.Play(idleClip);
            if (useSpawnIntro) StartCoroutine(SpawnIntroRoutine());
        }

        public bool TakeDamage(int damage, Vector2 knockback)
        {
            if (IsSpawning) return false;
            if (hp <= 0) return false;
            hp -= damage;

            // y=0이면 기존 수직 속도 유지 (공중 적이 바닥으로 빨려들지 않게)
            Vector2 v = rb.linearVelocity;
            v.x = knockback.x;
            if (knockback.y != 0f) v.y = knockback.y;
            rb.linearVelocity = v;

            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());

            if (reaction != null) StopCoroutine(reaction);
            if (hp <= 0)
            {
                OnDied?.Invoke();
                reaction = StartCoroutine(DieRoutine());
            }
            else
            {
                OnHurtTaken?.Invoke();
                reaction = StartCoroutine(HurtRoutine());
            }
            return true;
        }

        // 히트스톱과 겹치도록 unscaled 시간 기준
        private IEnumerator Flash()
        {
            sr.color = flashColor;
            yield return new WaitForSecondsRealtime(flashDuration);
            sr.color = baseColor;
        }

        private IEnumerator HurtRoutine()
        {
            if (hurtClip == null) yield break;
            anim.Play(hurtClip, restart: true);
            yield return null;
            while (!anim.IsFinished) yield return null;
            // 다음 클립 디스패치는 AI (Stunned -> EnterIdle) 담당
        }

        private IEnumerator DieRoutine()
        {
            // 사망 중 자식 trigger(BodyContactDamage 등) 비활성, 시체 데미지 차단
            foreach (var c in GetComponentsInChildren<Collider2D>())
            {
                if (c.isTrigger) c.enabled = false;
            }

            if (useFallSequence) yield return FallToGroundRoutine();

            if (deathClip != null)
            {
                anim.Play(deathClip, restart: true);
                yield return null;
                while (!anim.IsFinished) yield return null;
            }
            Destroy(gameObject);
        }

        // scale 0 -> overshoot (EaseOut) -> 1 (EaseIn)
        private IEnumerator SpawnIntroRoutine()
        {
            IsSpawning = true;
            // AI.Awake 가 baseScale cached 한 후 (모든 Awake 종료 후) Start 에서 진입, 여기서 0 박아야 AI baseScale 보존
            transform.localScale = new Vector3(0f, 0f, originalScale.z);
            bool prevSimulated = rb.simulated;
            rb.simulated = false;
            if (disableDuringSpawn != null)
            {
                foreach (var b in disableDuringSpawn) if (b != null) b.enabled = false;
            }

            float t = 0f;
            while (t < spawnPhase1Duration)
            {
                t += Time.deltaTime;
                float n = Mathf.Clamp01(t / spawnPhase1Duration);
                float eased = 1f - (1f - n) * (1f - n);
                float s = eased * spawnOvershoot;
                transform.localScale = new Vector3(originalScale.x * s, originalScale.y * s, originalScale.z);
                yield return null;
            }

            t = 0f;
            while (t < spawnPhase2Duration)
            {
                t += Time.deltaTime;
                float n = Mathf.Clamp01(t / spawnPhase2Duration);
                float eased = n * n;
                float s = Mathf.Lerp(spawnOvershoot, 1f, eased);
                transform.localScale = new Vector3(originalScale.x * s, originalScale.y * s, originalScale.z);
                yield return null;
            }

            transform.localScale = originalScale;
            rb.simulated = prevSimulated;
            if (disableDuringSpawn != null)
            {
                foreach (var b in disableDuringSpawn) if (b != null) b.enabled = true;
            }
            IsSpawning = false;
        }

        // 공중 적 추락, fly-to-fall (단발) -> fall (루프, 중력 ON) -> 지면 도달
        private IEnumerator FallToGroundRoutine()
        {
            if (flyToFallClip != null)
            {
                anim.Play(flyToFallClip, restart: true);
                yield return null;
                while (!anim.IsFinished) yield return null;
            }

            if (fallClip != null) anim.Play(fallClip);
            rb.gravityScale = fallGravityScale;

            float fallStart = Time.time;
            while (Time.time - fallStart < maxFallDuration)
            {
                if (bodyCollider != null && bodyCollider.IsTouchingLayers(fallGroundMask)) break;
                yield return null;
            }

            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
        }
    }
}
