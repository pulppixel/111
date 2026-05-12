using System;
using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 슬라임 체력 / 피격 / 사망. AI가 OnHurtTaken / OnDied로 상태 전이 구동
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer), typeof(Rigidbody2D))]
    public class SlimeDummy : MonoBehaviour, IDamageable
    {
        [SerializeField] private int maxHp = 30;
        [SerializeField] private SpriteAnimationClip idleClip;
        [SerializeField] private SpriteAnimationClip hurtClip;
        [SerializeField] private SpriteAnimationClip deathClip;
        // AI 없는 테스트 모드일 때만 hurt 후 idle로 자동 복귀
        [SerializeField] private bool autoReturnToIdle = true;

        [Header("Hit Flash")]
        [SerializeField] private Color flashColor = new(0.5f, 0f, 0f, 1f);
        [SerializeField] private float flashDuration = 0.05f;

        public event Action OnHurtTaken;
        public event Action OnDied;
        public bool IsDead => hp <= 0;

        private int hp;
        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private Rigidbody2D rb;
        private Color baseColor;
        private Coroutine reaction;
        private Coroutine flashRoutine;

        private void Awake()
        {
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            rb = GetComponent<Rigidbody2D>();
            baseColor = sr.color;
            hp = maxHp;
        }

        private void Start()
        {
            if (idleClip != null) anim.Play(idleClip);
        }

        public bool TakeDamage(int damage, Vector2 knockback)
        {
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
            // AI 구동 모드면 다음 클립을 AI가 선택, 테스트 모드만 idle로 자동 복귀
            if (autoReturnToIdle && idleClip != null) anim.Play(idleClip);
        }

        private IEnumerator DieRoutine()
        {
            // 사망 중 자식 trigger(BodyContactDamage 등) 비활성, 시체 데미지 차단
            foreach (var c in GetComponentsInChildren<Collider2D>())
            {
                if (c.isTrigger) c.enabled = false;
            }

            if (deathClip != null)
            {
                anim.Play(deathClip, restart: true);
                yield return null;
                while (!anim.IsFinished) yield return null;
            }
            Destroy(gameObject);
        }
    }
}
