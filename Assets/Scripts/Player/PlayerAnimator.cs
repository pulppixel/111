using UnityEngine;
using UnityEngine.Serialization;

namespace Steam111
{
    // 플레이어 컨트롤러의 상태에 맞는 애니메이션 클립을 재생
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer))]
    public class PlayerAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;

        [Header("Locomotion Clips")]
        [SerializeField] private SpriteAnimationClip idle;
        [SerializeField] private SpriteAnimationClip walk;
        [SerializeField] private SpriteAnimationClip run;
        [SerializeField] private SpriteAnimationClip jump;
        [SerializeField] private SpriteAnimationClip fall;
        [SerializeField] private SpriteAnimationClip wallSlide;

        [Header("I-Frame Blink")]
        [SerializeField] private float blinkRate = 12f;
        [SerializeField, Range(0f, 1f)] private float blinkAlpha = 0.3f;

        private SpriteAnimator anim;
        private SpriteRenderer sr;

        private void Awake()
        {
            anim = GetComponent<SpriteAnimator>();
            sr = GetComponent<SpriteRenderer>();
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        private void Update()
        {
            sr.flipX = controller.Facing == -1;

            // 피격 i-frame 알파 토글, hitStop 중에도 멈추도록 Time.time 사용
            float targetAlpha = 1f;
            if (controller.IsHurtIFrameActive)
            {
                bool on = Mathf.FloorToInt(Time.time * blinkRate) % 2 == 0;
                targetAlpha = on ? 1f : blinkAlpha;
            }
            if (!Mathf.Approximately(sr.color.a, targetAlpha))
            {
                Color c = sr.color;
                c.a = targetAlpha;
                sr.color = c;
            }

            // Wall cling 중엔 wall-slide 클립 재생, sprite 는 facing flip 으로 이미 벽 등진 상태
            if (controller.CurrentAction == ActionState.WallClinging)
            {
                if (wallSlide != null) anim.Play(wallSlide);
                return;
            }

            // 액션 중에는 locomotion 클립으로 덮지 않음 (액션 클립은 호출 측에서 재생)
            if (controller.CurrentAction != ActionState.None) return;
            // dashRecovery 클립 비주얼 유지, state 는 None 이지만 locomotion 으로 덮지 않음
            if (controller.IsInDashRecovery) return;

            // 공중이면 vy 부호로 jump / fall, 정점 vy = 0 도 fall 로 잡아 idle 폴스루 차단
            if (!controller.Grounded)
            {
                anim.Play(controller.Velocity.y > 0f ? jump : fall);
                return;
            }

            // 지상: 입력 없으면 idle, 있으면 run/walk 분기 (run 미지정 시 walk 로 폴백)
            if (Mathf.Abs(controller.MoveInputX) <= 0.1f)
            {
                anim.Play(idle);
                return;
            }

            anim.Play(controller.IsRunning && run != null ? run : walk);
        }
    }
}