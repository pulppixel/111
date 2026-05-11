using System.Collections;
using UnityEngine;

namespace Steam111
{
    // 짧게 Time.timeScale=0으로 만들어 타격 순간을 강조
    public class HitStop : MonoBehaviour
    {
        private static HitStop instance;
        private Coroutine current;

        public static void Freeze(float seconds)
        {
            EnsureInstance();
            if (instance.current != null) instance.StopCoroutine(instance.current);
            instance.current = instance.StartCoroutine(instance.Run(seconds));
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;
            var go = new GameObject("[HitStop]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitStop>();
        }

        private IEnumerator Run(float seconds)
        {
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = 1f;
            current = null;
        }
    }
}