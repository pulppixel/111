using UnityEngine;

namespace Steam111
{
    // SpriteAnimation을 SpriteRenderer로 재생하는 컴포넌트
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteAnimator : MonoBehaviour
    {
        // 시작 시 자동 재생할 클립 (보통 idle)
        [SerializeField]
        private SpriteAnimationClip playOnStart;

        private SpriteRenderer sr;
        private SpriteAnimationClip current;
        private float elapsed;
        private int frameIndex;
        private bool finished;

        public SpriteAnimationClip CurrentClip => current;
        public int FrameIndex => frameIndex;
        public bool IsFinished => finished;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (playOnStart != null)
            {
                Play(playOnStart);
            }
        }

        // restart true면 같은 클립도 0프레임부터 (공격 연타용)
        public void Play(SpriteAnimationClip clip, bool restart = false)
        {
            if (clip == null) return;
            if (current == clip && !restart) return;

            current = clip;
            elapsed = 0f;
            frameIndex = 0;
            finished = false;
            sr.sprite = clip.frames[0];
        }

        private void Update()
        {
            if (current == null || finished) return;
            if (current.frames == null || current.frames.Length == 0) return;

            elapsed += Time.deltaTime;
            float frameDuration = 1f / current.fps;

            // 한 Update 안에 여러 프레임 진행 가능 (저FPS, 고프레임 양쪽 대응)
            while (elapsed >= frameDuration)
            {
                elapsed -= frameDuration;
                frameIndex++;

                if (frameIndex >= current.frames.Length)
                {
                    if (current.loop)
                    {
                        frameIndex = 0;
                    }
                    else
                    {
                        // 끝 프레임 유지, 컨트롤러가 IsFinished 보고 전이
                        frameIndex = current.frames.Length - 1;
                        finished = true;
                        break;
                    }
                }

                sr.sprite = current.frames[frameIndex];
            }
        }
    }
}
