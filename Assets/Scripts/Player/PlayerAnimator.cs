using UnityEngine;

namespace Steam111
{
    // 플레이어 컨트롤러의 상태에 맞는 애니메이션 클립을 재생
    [RequireComponent(typeof(SpriteAnimator), typeof(SpriteRenderer))]
    public class PlayerAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;

        [Header("Locomotion Clips")]
        [SerializeField] private SpriteAnimationClip idle;
        [SerializeField] private SpriteAnimationClip run;
        [SerializeField] private SpriteAnimationClip jump;
        [SerializeField] private SpriteAnimationClip fall;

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
            sr.flipX = (controller.Facing == -1);

            // 액션 중에는 locomotion 클립으로 덮지 않음 (액션 클립은 호출 측에서 재생)
            if (controller.CurrentAction != ActionState.None) return;

            // 공중에서 상승은 jump, 그 외(정점/하강)는 fall
            if (!controller.Grounded)
            {
                anim.Play(controller.Velocity.y > 0.1f ? jump : fall);
                return;
            }

            // 지상은 입력 유무에 따라 나뉜다.
            anim.Play(Mathf.Abs(controller.MoveInputX) > 0.1f ? run : idle);
        }
    }
}