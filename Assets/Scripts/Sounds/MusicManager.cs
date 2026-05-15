using System.Collections;
using UnityEngine;

namespace Steam111
{
    // wave 중 combat / 보스 / 승패 BGM 전환, env 앰비언스는 별도 always-on AudioSource 담당 (이 스크립트 밖)
    [RequireComponent(typeof(AudioSource))]
    public class MusicManager : MonoBehaviour
    {
        [Header("Tracks")]
        // wave 중 재생되는 전투 BGM, 인터미션엔 정지 대신 볼륨만 매우 낮춤
        [SerializeField] private AudioClip combatBgm;
        // 보스 인트로 완료 후 재생되는 별도 트랙
        [SerializeField] private AudioClip bossBgm;
        [SerializeField] private AudioClip victoryBgm;
        [SerializeField] private AudioClip defeatBgm;
        // 보스 2페이즈 진입 시 BGM 재생 속도 살짝 상승, AudioSource pitch 라 음정도 같이 올라감
        [SerializeField] private float phase2PitchBump = 1.08f;

        [Header("Wave Volume Fade")]
        // wave 전투 중 combat 볼륨, 여기서 전체 음량 조절
        [SerializeField] private float fullVolume = 0.55f;
        // 인터미션 중 combat 볼륨, 끄지 않고 깔리게만
        [SerializeField] private float duckedVolume = 0.12f;
        // 볼륨 페이드 길이
        [SerializeField] private float fadeDuration = 0.8f;
        // 보스 / 승패 트랙 교체 시 무음을 거치는 페이드 길이, 0 이면 즉시 컷
        [SerializeField] private float swapFadeDuration = 0.3f;

        private AudioSource source;
        private WaveManager waveManager;
        private PlayerHealth playerHealth;
        private BossAI boss;
        // 진행 중인 볼륨 페이드, 새 페이드 시작 시 교체
        private Coroutine fadeRoutine;
        // 보스 BGM 진입 후엔 OnWaveCleared 가 BGM 을 멈추지 않음
        private bool bossMode;
        // 승/패 확정 후엔 wave 이벤트가 BGM 을 못 건드리게 잠금
        private bool ended;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.loop = true;
        }

        public void SetPaused(bool paused)
        {
            if (source == null) return;
            if (paused) source.Pause();
            else source.UnPause();
        }

        private void Start()
        {
            waveManager = FindAnyObjectByType<WaveManager>();
            playerHealth = FindAnyObjectByType<PlayerHealth>();

            if (waveManager != null)
            {
                waveManager.OnWaveStart += HandleWaveStart;
                waveManager.OnWaveCleared += HandleWaveCleared;
                waveManager.OnVictory += HandleVictory;
            }
            if (playerHealth != null) playerHealth.OnDied += HandleDefeat;
        }

        // 보스는 런타임 스폰
        private void Update()
        {
            if (boss != null || ended) return;
            boss = FindAnyObjectByType<BossAI>();
            if (boss == null) return;
            boss.OnIntroComplete += HandleBossIntroComplete;
            boss.OnPhase2Entered += HandlePhase2;
        }

        private void OnDestroy()
        {
            if (waveManager != null)
            {
                waveManager.OnWaveStart -= HandleWaveStart;
                waveManager.OnWaveCleared -= HandleWaveCleared;
                waveManager.OnVictory -= HandleVictory;
            }
            if (playerHealth != null) playerHealth.OnDied -= HandleDefeat;
            if (boss != null)
            {
                boss.OnIntroComplete -= HandleBossIntroComplete;
                boss.OnPhase2Entered -= HandlePhase2;
            }
        }

        // wave 시작: combat 을 fullVolume 으로 페이드 업
        private void HandleWaveStart(int idx, string label, bool hideEnemyCount)
        {
            if (ended || bossMode) return;
            if (waveManager != null && idx >= waveManager.TotalWaves - 1)
            {
                FadeTo(0f);
                return;
            }
            // combat 클립이 아직 안 깔렸으면 볼륨 0 에서 시작
            if (source.clip != combatBgm || !source.isPlaying)
            {
                source.pitch = 1f;
                source.volume = 0f;
                source.clip = combatBgm;
                if (combatBgm != null) source.Play();
            }
            FadeTo(fullVolume);
        }

        // wave 클리어: 정지 대신 볼륨만 매우 낮춤
        private void HandleWaveCleared(int idx)
        {
            if (ended || bossMode) return;
            FadeTo(duckedVolume);
        }

        private void HandleBossIntroComplete()
        {
            if (ended) return;
            bossMode = true;
            CrossfadeTo(bossBgm);
        }

        // 보스 2페이즈, 진행 중인 boss BGM 속도만 살짝 올려 긴장감 상승
        private void HandlePhase2()
        {
            if (ended) return;
            source.pitch = phase2PitchBump;
        }

        private void HandleVictory()
        {
            ended = true;
            CrossfadeTo(victoryBgm);
        }

        private void HandleDefeat()
        {
            ended = true;
            CrossfadeTo(defeatBgm);
        }

        // 현재 트랙을 무음까지 내린 뒤 clip 으로 교체, 다시 fullVolume 으로 올림
        private void CrossfadeTo(AudioClip clip)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(CrossfadeRoutine(clip));
        }

        private IEnumerator CrossfadeRoutine(AudioClip clip)
        {
            float t = 0f;
            // 이미 무음이면 (보스 인트로) 페이드 아웃 생략
            float start = source.volume;
            if (start > 0.01f)
            {
                while (t < swapFadeDuration)
                {
                    t += Time.unscaledDeltaTime;
                    source.volume = Mathf.Lerp(start, 0f, t / swapFadeDuration);
                    yield return null;
                }
            }
            source.volume = 0f;

            // clip 교체, pitch 복귀
            source.pitch = 1f;
            if (clip == null)
            {
                source.Stop();
                source.volume = fullVolume;
                fadeRoutine = null;
                yield break;
            }
            source.clip = clip;
            source.Play();

            // 새 트랙 fullVolume 까지 페이드 인
            t = 0f;
            while (t < swapFadeDuration)
            {
                t += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(0f, fullVolume, t / swapFadeDuration);
                yield return null;
            }
            source.volume = fullVolume;
            fadeRoutine = null;
        }

        // 현재 볼륨에서 target 으로 페이드, 직전 페이드는 교체
        private void FadeTo(float target)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(target));
        }

        private IEnumerator FadeRoutine(float target)
        {
            float start = source.volume;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, target, t / fadeDuration);
                yield return null;
            }
            source.volume = target;
            fadeRoutine = null;
        }
    }
}
