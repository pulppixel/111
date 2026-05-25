using System.Collections.Generic;
using UnityEngine;

namespace Steam111
{
    // 지면 빙결 라인 스킬, facing 방향 vx로 진행하며 매 fixed Hitbox.Strike 광역, lifetime 후 자기 파괴
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer))]
    public class FrostSpire : MonoBehaviour
    {
        [Header("Visual")]
        [SerializeField] private SpriteAnimationClip clip;

        [Header("Motion")]
        [SerializeField] private float speed = 12f;
        [SerializeField] private float lifetime = 0.8f;

        [Header("Damage")]
        [SerializeField] private int damage = 15;

        // x는 진행 방향 부호로 결정, y는 살짝 띄움
        [SerializeField] private Vector2 knockback = new(4f, 5f);
        [SerializeField] private LayerMask targetMask;

        // spire 본체 기준, x는 facing 부호 적용
        [SerializeField] private Vector2 hitBoxOffset = new(0f, 0.5f);
        [SerializeField] private Vector2 hitBoxSize = new(1.2f, 1.4f);

        private SpriteAnimator anim;
        private SpriteRenderer sr;
        private int dir = 1;

        private float spawnTime;

        // 진행 중 같은 적 중복 히트 차단, 한 적당 1회
        private readonly HashSet<IDamageable> hits = new();

        private void Awake()
        {
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            spawnTime = Time.time;
        }

        // 발사자가 facing 넘겨 진행 방향 결정
        public void Launch(int facing)
        {
            dir = facing >= 0 ? 1 : -1;
            sr.flipX = dir == -1;
            spawnTime = Time.time;
            if (clip != null) anim.Play(clip, restart: true);
        }

        private void FixedUpdate()
        {
            transform.position += new Vector3(speed * dir * Time.fixedDeltaTime, 0f, 0f);
            Hitbox.Strike(transform, dir, hitBoxOffset, hitBoxSize, damage, knockback, targetMask, hits);

            if (Time.time - spawnTime >= lifetime) Destroy(gameObject);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            int facing = Application.isPlaying ? dir : 1;
            Vector2 center = (Vector2)transform.position + new Vector2(hitBoxOffset.x * facing, hitBoxOffset.y);
            Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.7f);
            Gizmos.DrawWireCube(center, hitBoxSize);
        }
#endif
    }
}