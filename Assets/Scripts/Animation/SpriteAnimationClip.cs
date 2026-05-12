using System;
using UnityEngine;

namespace Steam111
{
    // 스프라이트 시퀀스 및 애니메이션 재생 관련 (frames, fps, loop)
    [CreateAssetMenu(menuName = "Steam111/Sprite Animation Clip", fileName = "NewSpriteAnimClip")]
    public class SpriteAnimationClip : ScriptableObject
    {
        public Sprite[] frames;
        public bool loop = true;
        [Min(1f)] public float fps = 12f;
        [Header("Combat (attack clips only)")] public int damage = 10;
        // 히트박스가 발사되는 프레임 인덱스 목록. 비어있으면 비전투 클립
        public int[] hitFrames = Array.Empty<int>();
        // bottom pivot 기준, 발 앞쪽 + 몸통 중간 높이
        public Vector2 hitBoxOffset = new(1f, 0.5f);
        public Vector2 hitBoxSize = new(1f, 1f);
        // x는 facing으로 부호 결정, y는 그대로 (위로 띄우는 공격용)
        public Vector2 knockback = new(6f, 0f);

        public bool IsHitFrame(int frame)
        {
            if (hitFrames == null) return false;
            for (int i = 0; i < hitFrames.Length; i++)
            {
                if (hitFrames[i] == frame)
                {
                    return true;
                }
            }

            return false;
        }
    }
}