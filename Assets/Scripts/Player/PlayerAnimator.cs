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

        [Header("Run Transition Clips")]
        // 달리기 진입 1회, 칼 넣기, non-loop 필수
        [SerializeField] private SpriteAnimationClip runStartClip;
        // 달리기 종료 1회, 칼 뽑기, non-loop 필수
        [SerializeField] private SpriteAnimationClip runEndClip;

        [Header("I-Frame Blink")]
        [SerializeField] private float blinkRate = 12f;
        [SerializeField, Range(0f, 1f)] private float blinkAlpha = 0.3f;

        private SpriteAnimator anim;
        private SpriteRenderer sr;
        // 달리기 진입/종료 1회 전환 클립 트리거용
        private bool prevRunning;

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

            // 달리기 진입/종료 감지, 가드보다 먼저 잡아야 한 프레임짜리 변화 안 놓침
            bool running = controller.IsRunning;
            bool runChanged = running != prevRunning;
            prevRunning = running;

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

            // 달리기 진입 = 칼 넣기, 종료 = 칼 뽑기 1회, 공격 등으로 끝나면 위 가드가 먼저 return 해서 재생 안 됨
            if (runChanged)
            {
                SpriteAnimationClip transition = running ? runStartClip : runEndClip;
                if (transition != null)
                {
                    anim.Play(transition, restart: true);
                    return;
                }
            }
            // 전환 클립 재생 중이면 끝날 때까지 locomotion 으로 안 덮음
            if ((anim.CurrentClip == runStartClip || anim.CurrentClip == runEndClip) && !anim.IsFinished)
            {
                return;
            }

            // 지상: 입력 또는 잔여 속도 둘 다 죽었을 때만 idle, 방향 전환 중 입력공백/속도0교차에 idle 끼어드는 것 차단
            bool moving = Mathf.Abs(controller.MoveInputX) > 0.1f || Mathf.Abs(controller.Velocity.x) > 0.5f;
            if (!moving)
            {
                anim.Play(idle);
                return;
            }

            anim.Play(running && run != null ? run : walk);
        }
    }
}