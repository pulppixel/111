using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 공격 테스트용 정지 허수아비 (AI 없음, HP 0 시 제거)
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer), typeof(Rigidbody2D))]
    public class SlimeDummy : MonoBehaviour, IDamageable
    {
        [SerializeField] private int maxHp = 30;
        [SerializeField] private SpriteAnimationClip idleClip;
        [SerializeField] private SpriteAnimationClip hurtClip;
        [SerializeField] private SpriteAnimationClip deathClip;

        [Header("Hit Flash")]
        [SerializeField] private Color flashColor = new Color(0.5f, 0f, 0f, 1f);
        [SerializeField] private float flashDuration = 0.05f;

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
            reaction = StartCoroutine(hp <= 0 ? DieRoutine() : HurtRoutine());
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
            if (idleClip != null) anim.Play(idleClip);
        }

        private IEnumerator DieRoutine()
        {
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
