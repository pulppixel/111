using System;
using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 적 공용 체력 / 피격 / 사망, AI 가 OnHurtTaken / OnDied 로 상태 전환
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

        [Header("Knockback")]
        // 1 에 가까울수록 knockback 무시, 보스는 0.85~0.95 권장 (평타로 거의 안 밀림)
        [Range(0f, 1f)] [SerializeField] private float knockbackResistance = 0f;

        [Header("Hurt Anim")]
        // true 면 피격 시 hurtClip 재생 skip, 보스 hyperArmor 와 짝, 진행 중인 attack 클립이 안 끊김
        [SerializeField] private bool suppressHurtAnim = false;

        [Header("Hit Particle")]
        // 피격 시 본체 중심에서 1회 burst, prefab 은 Stop Action=Destroy 로 자가 정리
        [SerializeField] private ParticleSystem hitParticlePrefab;
        [SerializeField] private Vector2 hitParticleOffset = Vector2.zero;

        [Header("SFX")]
        // 프리팹별로 다른 클립 가능, 슬라임/쥐/박쥐 각자 hit 사운드
        [SerializeField] private AudioClip hitSfx;
        [SerializeField] private AudioClip deathSfx;

        [Header("Spawn Intro (optional)")]
        [SerializeField] private bool useSpawnIntro = false;
        [SerializeField] private float spawnPhase1Duration = 0.15f;
        [SerializeField] private float spawnPhase2Duration = 0.08f;
        [Min(1f)] [SerializeField] private float spawnOvershoot = 1.1f;
        // spawn 중 비활성화할 컴포넌트, 보통 AI 와 BodyContactDamage
        [SerializeField] private Behaviour[] disableDuringSpawn;

        [Header("Out-of-bounds Rescue")]
        // 이 Y 아래로 내려가면 spawn 위치로 되돌림, 박쥐 trigger collider 가 ground 통과해 무한 낙하 보호
        [SerializeField] private float rescueBelowY = -20f;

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
        // 보스 페이즈 임계 판정 등에 사용
        public float HpRatio => maxHp > 0 ? (float)hp / maxHp : 0f;

        // 페이즈 전환 후 tint 적용용, flash 복원 색까지 같이 갱신
        public void SetBaseColor(Color color)
        {
            baseColor = color;
            sr.color = color;
        }

        public void SetSuppressHurtAnim(bool value) => suppressHurtAnim = value;

        private int hp;
        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private Color baseColor;
        private Vector3 originalScale;
        private Vector3 spawnPosition;
        private Coroutine reaction;
        private Coroutine flashRoutine;

        private void Awake()
        {
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            // 본체 콜라이더, 자식 hurtbox 제외
            bodyCollider = GetComponent<Collider2D>();
            baseColor = sr.color;
            originalScale = transform.localScale;
            spawnPosition = transform.position;
            hp = maxHp;
        }

        private void FixedUpdate()
        {
            if (hp <= 0) return;
            if (transform.position.y < rescueBelowY)
            {
                // out-of-bounds, spawn 위치로 되돌림, alive 카운트 유지
                transform.position = spawnPosition;
                rb.linearVelocity = Vector2.zero;
            }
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

            SpawnHitParticle();

            // y=0이면 기존 수직 속도 유지 (공중 적이 바닥으로 빨려들지 않게)
            // resistance 만큼 기존 vx 보존, 0 이면 knockback 으로 덮어쓰기 (잡몹), 1 이면 완전 무시 (보스)
            Vector2 v = rb.linearVelocity;
            float kbScale = 1f - knockbackResistance;
            v.x = Mathf.Lerp(v.x, knockback.x, kbScale);
            if (knockback.y != 0f) v.y = Mathf.Lerp(v.y, knockback.y, kbScale);
            rb.linearVelocity = v;

            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());

            if (reaction != null) StopCoroutine(reaction);
            if (hp <= 0)
            {
                Sfx.Play(deathSfx, 0.45f);
                OnDied?.Invoke();
                reaction = StartCoroutine(DieRoutine());
            }
            else
            {
                Sfx.Play(hitSfx, 0.3f, 0.08f);
                OnHurtTaken?.Invoke();
                reaction = StartCoroutine(HurtRoutine());
            }
            return true;
        }

        // 본체 collider 중심에서 ParticleSystem 1회 burst, 정리는 prefab Stop Action=Destroy 담당
        private void SpawnHitParticle()
        {
            if (hitParticlePrefab == null) return;
            Vector2 basePos = bodyCollider != null
                ? (Vector2)bodyCollider.bounds.center
                : (Vector2)transform.position;
            Instantiate(hitParticlePrefab, basePos + hitParticleOffset, Quaternion.identity);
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
            if (suppressHurtAnim || hurtClip == null) yield break;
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
