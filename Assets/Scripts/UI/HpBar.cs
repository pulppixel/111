using UnityEngine;
using UnityEngine.UI;

namespace Steam111
{
    // Filled Image의 fillAmount를 PlayerHealth.OnHpChanged에 동기화
    [RequireComponent(typeof(Image))]
    public class HpBar : MonoBehaviour
    {
        [SerializeField] private PlayerHealth target;

        private Image fill;

        private void Awake()
        {
            fill = GetComponent<Image>();
        }

        private void OnEnable()
        {
            if (target == null) return;
            target.OnHpChanged += HandleHpChanged;
            HandleHpChanged(target.CurrentHp, target.MaxHp);
        }

        private void OnDisable()
        {
            if (target != null) target.OnHpChanged -= HandleHpChanged;
        }

        private void HandleHpChanged(int current, int max)
        {
            fill.fillAmount = max > 0 ? (float)current / max : 0f;
        }
    }
}