using UnityEngine;

namespace Steam111
{
    // 2D 효과음 단일 출력 버스, HitStop / ImpactPunch 와 같은 카메라 상주 연출 싱글톤
    [RequireComponent(typeof(AudioSource))]
    public class Sfx : MonoBehaviour
    {
        public static Sfx Instance { get; private set; }

        private AudioSource source;

        // clip 또는 Instance null 이면 skip, pitchJitter 로 연타 시 같은 소리 반복되는 기계음 방지
        public static void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0f)
        {
            if (clip == null || Instance == null) return;
            Instance.source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            Instance.source.PlayOneShot(clip, volume);
        }

        private void Awake()
        {
            Instance = this;
            source = GetComponent<AudioSource>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
