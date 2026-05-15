using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Steam111
{
    public enum SpawnPool { Ground, Flying, Boss }

    // 웨이브 단위로 적을 스폰, 한 웨이브 완료(스폰 끝 + 잔존 0) 후 다음으로 진행
    public class WaveManager : MonoBehaviour
    {
        [Serializable]
        public class SpawnEntry
        {
            public GameObject enemyPrefab;
            // 웨이브 시작 후 이 시간 경과 시 스폰
            public float spawnAtSeconds = 0f;
            // 사용할 spawn point 풀, WaveManager 의 ground/flying/boss 슬롯 중 하나
            public SpawnPool pool = SpawnPool.Ground;
        }

        [Serializable]
        public class Wave
        {
            // 인터미션 중앙에 표시될 라벨, 예: "WAVE 1" 또는 "BOSS"
            public string label = "WAVE";
            public List<SpawnEntry> spawns = new();
            // wave 시작 직전 비활성화
            public GameObject[] disableOnStart;
            // wave 시작 직전 활성화, 보스 전용 평지 arena 또는 미리 배치한 보스 인스턴스 등
            public GameObject[] enableOnStart;
            // 보스 wave 등에서 enemy count UI 숨김
            public bool hideEnemyCount = false;
            // 보스 wave 등에서 wave 시작 시 player 를 playerSpawnPoint 로 이동
            public bool teleportPlayer = false;
        }

        [SerializeField] private List<Wave> waves = new();
        // 지상 적 풀 (Slime / Rat / Range)
        [SerializeField] private Transform[] spawnPoints;
        // 천장 / 공중 풀 (Bat)
        [SerializeField] private Transform[] flyingSpawnPoints;
        // 보스 풀 (Mimic)
        [SerializeField] private Transform[] bossSpawnPoints;
        // wave 시작 시 player 위치 reset 용, teleportPlayer 플래그 켠 wave 에서만 사용
        [SerializeField] private Transform playerSpawnPoint;
        [SerializeField] private float startDelay = 1f;
        [SerializeField] private float waveIntroDuration = 2.5f;
        [SerializeField] private float intermissionDelay = 2f;
        // teleportPlayer wave 진입 시 맵 스왑 / 텔레포트를 가리는 검은 페이드 길이
        [SerializeField] private float transitionFadeDuration = 0.4f;
        // teleportPlayer wave 의 맵 스왑 후 텔레포트 전까지 검은 화면 유지 시간
        [SerializeField] private float bossTransitionHold = 0.4f;

        [Header("Spawn Distance")]
        // 플레이어와 이 거리 이하인 spawn point 는 후보 제외, 머리 위 스폰 방지
        [SerializeField] private float minDistanceFromPlayer = 4f;
        // 이 거리 초과면 후보 제외, 화면 밖 너무 먼 곳 스폰 방지
        [SerializeField] private float maxDistanceFromPlayer = 20f;
        // 살아있는 적과 이 거리 이하인 spawn point 도 제외, 한 자리 겹쳐 스폰 방지
        [SerializeField] private float minDistanceFromEnemy = 2.5f;

        // (waveIndex, label, hideEnemyCount) - 스폰 시작 직전 호출
        public event Action<int, string, bool> OnWaveStart;
        public event Action<int> OnWaveCleared;
        public event Action OnVictory;
        // (alive, spawnedTotal, waveTotal) - waveTotal 은 이 wave 에 예정된 전체 스폰 수
        public event Action<int, int, int> OnAliveCountChanged;

        private readonly List<EnemyHealth> alive = new();
        // 거리 필터 후보 임시 저장, 매 spawn 마다 Clear 후 재사용 (GC 회피)
        private readonly List<Transform> candidateBuffer = new();
        private PlayerController cachedPlayer;
        private int currentWaveIndex = -1;
        private int spawnedThisWave;

        public int CurrentWaveIndex => currentWaveIndex;
        public int TotalWaves => waves.Count;
        public int AliveCount => alive.Count;

        // GameOver 에서 Restart 시 시작 wave 지정용, scene reload 후 RunWaves 가 1회 소비 후 0 으로 리셋
        public static int restartFromWave = 0;

        private void Start()
        {
            StartCoroutine(RunWaves());
        }

        private IEnumerator RunWaves()
        {
            int startIndex = Mathf.Clamp(restartFromWave, 0, Mathf.Max(0, waves.Count - 1));
            restartFromWave = 0;

            // 텔레포트 wave 에서 restart 시 검은 화면에서 arena 스왑, wave 진입 시 자동 fade-in
            bool needsBlackoutEntry = startIndex > 0 && startIndex < waves.Count && waves[startIndex].teleportPlayer;
            if (needsBlackoutEntry) ScreenFader.FadeOut(0f);

            yield return new WaitForSeconds(startDelay);
            // 시작 wave 의 환경 토글 미리 적용, 이후 wave 는 이전 wave 클리어 직후 (슬로모션 중) 적용
            if (waves.Count > 0) ApplyArenaToggle(waves[startIndex]);

            for (int i = startIndex; i < waves.Count; i++)
            {
                currentWaveIndex = i;
                spawnedThisWave = 0;
                alive.Clear();

                ApplyPlayerReset(waves[i]);
                // teleportPlayer wave 는 검은 화면에서 위치 잡고 fade-in
                if (waves[i].teleportPlayer) ScreenFader.FadeIn(transitionFadeDuration);
                OnWaveStart?.Invoke(i, waves[i].label, waves[i].hideEnemyCount);
                yield return new WaitForSeconds(waveIntroDuration);

                yield return SpawnWave(waves[i]);

                // 모두 스폰된 뒤 잔존 0이 될 때까지 대기
                while (alive.Count > 0)
                {
                    PruneDestroyed();
                    yield return null;
                }

                // 보스 wave 클리어는 더 진한 슬로 (cinematic finish), 그 외 wave 는 기본
                if (i == waves.Count - 1) ImpactPunch.Punch(0.05f, 0.15f, 1.2f, 1.0f);
                else ImpactPunch.Punch();
                OnWaveCleared?.Invoke(i);
                if (i < waves.Count - 1)
                {
                    if (waves[i + 1].teleportPlayer)
                    {
                        // 맵 스왑 + 텔레포트를 짧은 black hold 안에서 처리, intermissionDelay 는 건너뜀
                        ScreenFader.FadeOut(transitionFadeDuration);
                        yield return new WaitForSecondsRealtime(transitionFadeDuration);
                        // OnDied 시점에 alive 에서 빠지지만 DieRoutine 의 사망 애니가 진행 중일 수 있음, 검은 화면 뒤에서 일괄 정리
                        DestroyLingeringTransients();
                        ApplyArenaToggle(waves[i + 1]);
                        yield return new WaitForSecondsRealtime(bossTransitionHold);
                    }
                    else
                    {
                        // 다음 wave 의 환경 변경을 라벨 표시 전에 미리 반영, intermission + impactPunch 슬로모션 동안 처리
                        ApplyArenaToggle(waves[i + 1]);
                        yield return new WaitForSeconds(intermissionDelay);
                    }
                }
            }

            OnVictory?.Invoke();
        }

        private IEnumerator SpawnWave(Wave wave)
        {
            float waveStartTime = Time.time;
            // spawnAtSeconds가 정렬돼있다고 가정하지 않고 매 프레임 도래 여부 체크
            var pending = new List<SpawnEntry>(wave.spawns);

            while (pending.Count > 0)
            {
                float elapsed = Time.time - waveStartTime;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    if (elapsed >= pending[i].spawnAtSeconds)
                    {
                        Spawn(pending[i]);
                        pending.RemoveAt(i);
                    }
                }
                yield return null;
            }
        }

        // wave 시작 직전 player 풀피, teleportPlayer 플래그 켠 wave 는 spawn 위치로 이동
        private void ApplyPlayerReset(Wave wave)
        {
            PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
            if (ph == null) return;
            ph.HealFull();
            if (wave.teleportPlayer && playerSpawnPoint != null)
            {
                ph.transform.position = playerSpawnPoint.position;
                if (ph.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = Vector2.zero;
            }
        }

        private void ApplyArenaToggle(Wave wave)
        {
            if (wave.disableOnStart != null)
            {
                for (int i = 0; i < wave.disableOnStart.Length; i++)
                {
                    if (wave.disableOnStart[i] != null) wave.disableOnStart[i].SetActive(false);
                }
            }
            if (wave.enableOnStart != null)
            {
                for (int i = 0; i < wave.enableOnStart.Length; i++)
                {
                    if (wave.enableOnStart[i] != null) wave.enableOnStart[i].SetActive(true);
                }
            }
        }

        private void Spawn(SpawnEntry entry)
        {
            if (entry.enemyPrefab == null) return;

            Transform[] pool = entry.pool switch
            {
                SpawnPool.Flying => flyingSpawnPoints,
                SpawnPool.Boss => bossSpawnPoints,
                _ => spawnPoints,
            };
            if (pool == null || pool.Length == 0) return;

            Transform pt = PickSpawnPoint(pool);
            GameObject go = Instantiate(entry.enemyPrefab, pt.position, Quaternion.identity);
            if (go.TryGetComponent<EnemyHealth>(out var s))
            {
                alive.Add(s);
                spawnedThisWave++;
                // 캡처 충돌 방지를 위해 로컬 변수로 고정
                EnemyHealth captured = s;
                captured.OnDied += () => HandleEnemyDied(captured);
                OnAliveCountChanged?.Invoke(alive.Count, spawnedThisWave, waves[currentWaveIndex].spawns.Count);
            }
        }

        // min ~ max 거리 안 후보에서 랜덤, 모두 탈락 시 플레이어로부터 가장 먼 점 fallback
        private Transform PickSpawnPoint(Transform[] pool)
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer == null) return pool[Random.Range(0, pool.Length)];

            Vector2 pp = cachedPlayer.transform.position;
            candidateBuffer.Clear();
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                float d = Vector2.Distance(pool[i].position, pp);
                if (d < minDistanceFromPlayer || d > maxDistanceFromPlayer) continue;
                if (IsTooCloseToAlive(pool[i].position)) continue;
                candidateBuffer.Add(pool[i]);
            }

            if (candidateBuffer.Count > 0) return candidateBuffer[Random.Range(0, candidateBuffer.Count)];

            Transform farthest = pool[0];
            float maxD = -1f;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                float d = Vector2.Distance(pool[i].position, pp);
                if (d > maxD)
                {
                    maxD = d;
                    farthest = pool[i];
                }
            }

            return farthest;
        }

        // 살아있는 적 중 하나라도 minDistanceFromEnemy 이내면 true
        private bool IsTooCloseToAlive(Vector3 pos)
        {
            for (int i = 0; i < alive.Count; i++)
            {
                if (alive[i] == null) continue;
                if (Vector2.Distance(pos, alive[i].transform.position) < minDistanceFromEnemy) return true;
            }

            return false;
        }

        private void HandleEnemyDied(EnemyHealth enemy)
        {
            alive.Remove(enemy);
            OnAliveCountChanged?.Invoke(alive.Count, spawnedThisWave, waves[currentWaveIndex].spawns.Count);
        }

        // 외부에서 강제 파괴되거나 OnDied 미발행 케이스 보호
        private void PruneDestroyed()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (alive[i] == null) alive.RemoveAt(i);
            }
        }

        // 사망 애니 / 슬래시 VFX / 투사체 / FrostSpire 등 잔존 트랜션트 일괄 제거, 보스 텔레포트 검은 화면 뒤에서 호출
        private void DestroyLingeringTransients()
        {
            EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null) Destroy(enemies[i].gameObject);
            }
            OneShotVfx[] vfx = FindObjectsByType<OneShotVfx>(FindObjectsSortMode.None);
            for (int i = 0; i < vfx.Length; i++)
            {
                if (vfx[i] != null) Destroy(vfx[i].gameObject);
            }
            Projectile[] projectiles = FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            for (int i = 0; i < projectiles.Length; i++)
            {
                if (projectiles[i] != null) Destroy(projectiles[i].gameObject);
            }
            FrostSpire[] spires = FindObjectsByType<FrostSpire>(FindObjectsSortMode.None);
            for (int i = 0; i < spires.Length; i++)
            {
                if (spires[i] != null) Destroy(spires[i].gameObject);
            }
        }
    }
}
