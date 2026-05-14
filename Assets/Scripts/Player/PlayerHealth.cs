using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 플레이어 체력, 피격, 사망, IDamageable 진입점
    [RequireComponent(typeof(PlayerController), typeof(SpriteAnimator), typeof(Rigidbody2D))]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private int maxHp = 100;
        [SerializeField] private int fallDamage = 20;

        [Header("Hurt")]
        [SerializeField] private float hurtIFrameDuration = 0.4f;
        [SerializeField] private SpriteAnimationClip hurtClip;

        [Header("Death")]
        // 사망 애니 종료 후 GameOver UI 표출까지 여백
        [SerializeField] private float deathReloadDelay = 1.0f;
        [SerializeField] private SpriteAnimationClip deathClip;

        [Header("Juice")]
        // 피격 시 카메라 셰이크, 강도는 impulse 컴포넌트 쪽에서 설정
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Header("SFX")]
        [SerializeField] private AudioClip hurtSfx;
        [SerializeField] private AudioClip deathSfx;

        private int currentHp;
        private bool dying;
        private PlayerController controller;
        private SpriteAnimator anim;
        private Rigidbody2D rb;
        private PlayerInput playerInput;

        // (current, max) 동시 통보
        public event Action<int, int> OnHpChanged;
        public event Action OnDied;
        public int CurrentHp => currentHp;
        public int MaxHp => maxHp;
        public bool IsAlive => !dying;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            anim = GetComponent<SpriteAnimator>();
            rb = GetComponent<Rigidbody2D>();
            playerInput = GetComponent<PlayerInput>();
            currentHp = maxHp;
        }

        // HpBar 등 구독자가 OnEnable 에 등록한 뒤 첫 갱신 호출, Awake 호출 시 구독자 미정 race 회피
        private void Start()
        {
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        public bool TakeDamage(int damage, Vector2 knockback)
        {
            if (dying || controller.IsInvulnerable) return false;

            ApplyDamage(damage);

            Vector2 v = rb.linearVelocity;
            v.x = knockback.x;
            if (knockback.y != 0f) v.y = knockback.y;
            rb.linearVelocity = v;

            if (impulseSource != null) impulseSource.GenerateImpulse();

            if (currentHp <= 0)
            {
                StartCoroutine(DieRoutine());
            }
            else
            {
                Sfx.Play(hurtSfx, 0.35f);
                StartCoroutine(HurtRoutine());
            }

            return true;
        }

        // 낙사 데미지, i-frame 무시 + 위치 복귀
        public void TakeFallDamage(Vector3 respawnPosition)
        {
            if (dying) return;
            ApplyDamage(fallDamage);
            transform.position = respawnPosition;
            rb.linearVelocity = Vector2.zero;

            if (controller.CurrentAction != ActionState.Dead)
            {
                controller.TrySetAction(ActionState.None);
            }

            if (currentHp <= 0) StartCoroutine(DieRoutine());
        }

        private void ApplyDamage(int damage)
        {
            currentHp = Mathf.Max(0, currentHp - damage);
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        // wave clear 보상, 사망 중에는 무시
        public void HealFull()
        {
            if (dying) return;
            currentHp = maxHp;
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        private IEnumerator HurtRoutine()
        {
            // 진입 실패해도 i-frame은 부여, 연쇄 피격 방지
            bool entered = controller.TrySetAction(ActionState.Hurt);
            controller.BeginIFrame(hurtIFrameDuration);
            if (!entered) yield break;

            if (hurtClip != null)
            {
                anim.Play(hurtClip, restart: true);
                yield return null;
                while (!anim.IsFinished) yield return null;
            }
            else
            {
                yield return new WaitForSeconds(0.2f);
            }

            if (controller.CurrentAction == ActionState.Hurt)
            {
                controller.TrySetAction(ActionState.None);
            }
        }

        private IEnumerator DieRoutine()
        {
            dying = true;
            Sfx.Play(deathSfx);

            // Dead state 진입 — PlayerAnimator 의 locomotion override 차단, deathClip 이 끝까지 재생
            controller.TrySetAction(ActionState.Dead);

            // 입력 차단, 추가 액션 진입 방지
            playerInput.enabled = false;

            if (deathClip != null)
            {
                anim.Play(deathClip, restart: true);
                yield return null;
                while (!anim.IsFinished) yield return null;
            }

            yield return new WaitForSeconds(deathReloadDelay);

            // 사망 시퀀스 완료, GameOver UI 표출 시점
            OnDied?.Invoke();
        }
    }
}
