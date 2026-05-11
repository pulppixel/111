using UnityEngine;

namespace Steam111
{
    // 스프라이트 시퀀스 및 애니메이션 재생 관련 (frames, fps, loop)
    [CreateAssetMenu(menuName = "Steam111/Sprite Animation Clip", fileName = "NewSpriteAnimClip")]
    public class SpriteAnimationClip : ScriptableObject
    {
        public Sprite[] frames;
        public bool loop = true;

        [Min(1f)]
        public float fps = 12f;
    }
}