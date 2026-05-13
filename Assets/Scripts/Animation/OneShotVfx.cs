using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 클립 1회 재생 후 자기 파괴, 모든 VFX 공용 prefab
    [RequireComponent(typeof(SpriteRenderer), typeof(SpriteAnimator))]
    public class OneShotVfx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private SpriteAnimator anim;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<SpriteAnimator>();
        }

        // flip/rotation/scale 로 한 자산을 attack 방향별 재사용
        public void Play(SpriteAnimationClip clip, bool flipX = false, bool flipY = false, float rotationZ = 0f, float scale = 1f)
        {
            if (clip == null)
            {
                Destroy(gameObject);
                return;
            }

            sr.flipX = flipX;
            sr.flipY = flipY;
            transform.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
            transform.localScale = new Vector3(scale, scale, 1f);
            anim.Play(clip, restart: true);
            StartCoroutine(WaitAndDie());
        }

        private IEnumerator WaitAndDie()
        {
            yield return null;

            SpriteAnimationClip playing = anim.CurrentClip;
            if (playing != null && playing.loop)
            {
                float duration = playing.frames is { Length: > 0 }
                    ? playing.frames.Length / playing.fps
                    : 1f;
                yield return new WaitForSeconds(duration);
            }
            else
            {
                while (!anim.IsFinished) yield return null;
            }

            Destroy(gameObject);
        }
    }
}
