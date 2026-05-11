using UnityEngine;

namespace Steam111
{
    // 코드에서 직접 교체/캔슬 가능한 스프라이트 클립
    // 추후 hitFrames, cancelFrame 등 전투 메타데이터 추가 예정
    [CreateAssetMenu(menuName = "Steam111/Sprite Animation Clip", fileName = "NewSpriteAnimClip")]
    public class SpriteAnimationClip : ScriptableObject
    {
        public Sprite[] frames;

        [Min(1f)]
        public float fps = 12f;

        public bool loop = true;
    }
}
