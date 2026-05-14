using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace Steam111
{
    // 직선 이동 투사체, 충돌 시 비행 정지 후 explosionClip 재생 (이후 소멸)
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(SpriteAnimator))]
    public class Projectile : MonoBehaviour
    {
        [Header("Motion")]
        [SerializeField] private float speed = 8f;
        [SerializeField] private float lifetime = 3f;

        [Header("Damage")]
        [SerializeField] private int damage = 8;
        // x는 진행 방향으로 부호 결정, y는 그대로
        [SerializeField] private Vector2 knockback = new(4f, 2f);

        [Header("Collision")]
        [SerializeField] private LayerMask targetMask;
        [SerializeField] private LayerMask wallMask;

        [Header("Visual")]
        // 비행 중 재생 클립, loop 이면 회전/번쩍, null 이면 정적 sprite 유지
        [SerializeField] private SpriteAnimationClip flightClip;

        [Header("Impact")]
        [SerializeField] private SpriteAnimationClip explosionClip;
        [SerializeField] private CinemachineImpulseSource impulseSource;

        private Rigidbody2D rb;
        private SpriteRenderer sr;
        private SpriteAnimator anim;
        private Collider2D col;
        private int dir = 1;
        private float spawnTime;
        private bool exploded;

        // 발사자가 facing을 넘겨서 진행 방향 결정
        public void Launch(int facingDir)
        {
            dir = facingDir >= 0 ? 1 : -1;
            sr.flipX = dir == -1;
            rb.linearVelocity = new Vector2(speed * dir, 0f);
            if (flightClip != null) anim.Play(flightClip, restart: true);
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<SpriteAnimator>();
            col = GetComponent<Collider2D>();
            spawnTime = Time.time;
        }

        private void Update()
        {
            if (!exploded && Time.time - spawnTime >= lifetime)
            {
                Explode();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (exploded) return;
            int layerBit = 1 << other.gameObject.layer;

            if ((wallMask.value & layerBit) != 0)
            {
                Explode();
                return;
            }

            if ((targetMask.value & layerBit) != 0)
            {
                if (TryFindDamageable(other, out var d))
                {
                    Vector2 kb = new Vector2(knockback.x * dir, knockback.y);
                    // i-frame 일 때는 투사체 통과
                    if (!d.TakeDamage(damage, kb)) return;
                }

                Explode();
            }
        }

        // 충돌/시간 만료 공통 종료, 클립 없으면 즉시 파괴
        private void Explode()
        {
            exploded = true;
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
            col.enabled = false;
            if (impulseSource != null) impulseSource.GenerateImpulse();

            if (explosionClip != null)
            {
                anim.Play(explosionClip, restart: true);
                StartCoroutine(DestroyAfterClip());
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private IEnumerator DestroyAfterClip()
        {
            yield return null;
            while (!anim.IsFinished) yield return null;
            Destroy(gameObject);
        }

        private static bool TryFindDamageable(Collider2D c, out IDamageable d)
        {
            if (c.TryGetComponent(out d)) return true;
            var rb = c.attachedRigidbody;
            return rb != null && rb.TryGetComponent(out d);
        }
    }
}