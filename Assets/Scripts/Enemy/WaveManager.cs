using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Steam111
{
    // 웨이브 단위로 적을 스폰, 한 웨이브 완료(스폰 끝 + 잔존 0) 후 다음으로 진행
    public class WaveManager : MonoBehaviour
    {
        [Serializable]
        public class SpawnEntry
        {
            public GameObject enemyPrefab;
            // 웨이브 시작 후 이 시간 경과 시 스폰
            public float spawnAtSeconds = 0f;
        }

        [Serializable]
        public class Wave
        {
            // 인터미션 중앙에 표시될 라벨, 예: "WAVE 1" 또는 "BOSS"
            public string label = "WAVE";
            public List<SpawnEntry> spawns = new();
        }

        [SerializeField] private List<Wave> waves = new();
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private float startDelay = 1f;
        [SerializeField] private float waveIntroDuration = 2.5f;
        [SerializeField] private float intermissionDelay = 2f;

        // (waveIndex, label) - 스폰 시작 직전 호출
        public event Action<int, string> OnWaveStart;
        public event Action<int> OnWaveCleared;
        public event Action OnVictory;
        // (alive, totalSpawnedThisWave)
        public event Action<int, int> OnAliveCountChanged;

        private readonly List<EnemyHealth> alive = new();
        private int currentWaveIndex = -1;
        private int spawnedThisWave;
        // private bool spawningDone;

        public int CurrentWaveIndex => currentWaveIndex;
        public int TotalWaves => waves.Count;
        public int AliveCount => alive.Count;

        private void Start()
        {
            StartCoroutine(RunWaves());
        }

        private IEnumerator RunWaves()
        {
            yield return new WaitForSeconds(startDelay);

            for (int i = 0; i < waves.Count; i++)
            {
                currentWaveIndex = i;
                // spawningDone = false;
                spawnedThisWave = 0;
                alive.Clear();

                OnWaveStart?.Invoke(i, waves[i].label);
                yield return new WaitForSeconds(waveIntroDuration);

                yield return SpawnWave(waves[i]);
                // spawningDone = true;

                // 모두 스폰된 뒤 잔존 0이 될 때까지 대기
                while (alive.Count > 0)
                {
                    PruneDestroyed();
                    yield return null;
                }

                ImpactPunch.Punch();
                OnWaveCleared?.Invoke(i);
                if (i < waves.Count - 1) yield return new WaitForSeconds(intermissionDelay);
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

        private void Spawn(SpawnEntry entry)
        {
            if (entry.enemyPrefab == null) return;
            if (spawnPoints == null || spawnPoints.Length == 0) return;

            Transform pt = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            GameObject go = Instantiate(entry.enemyPrefab, pt.position, Quaternion.identity);
            if (go.TryGetComponent<EnemyHealth>(out var s))
            {
                alive.Add(s);
                spawnedThisWave++;
                // 캡처 충돌 방지를 위해 로컬 변수로 고정
                EnemyHealth captured = s;
                captured.OnDied += () => HandleEnemyDied(captured);
                OnAliveCountChanged?.Invoke(alive.Count, spawnedThisWave);
            }
        }

        private void HandleEnemyDied(EnemyHealth enemy)
        {
            alive.Remove(enemy);
            OnAliveCountChanged?.Invoke(alive.Count, spawnedThisWave);
        }

        // 외부에서 강제 파괴되거나 OnDied 미발행 케이스 보호
        private void PruneDestroyed()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (alive[i] == null) alive.RemoveAt(i);
            }
        }
    }
}
