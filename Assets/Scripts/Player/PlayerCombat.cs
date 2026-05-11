using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 공격, 스킬1, 스킬2 입력을 받아 전투 액션으로 분배.
    // 같은 GameObject에 PlayerInput(Send Messages 모드)이 붙어 있어야 OnEvents가 호출됨
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        private void OnAttack(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 근접 공격 본구현 (히트박스, 콤보, 히트스톱)
            Debug.Log($"[Combat] Attack (facing={controller.Facing})");
        }

        private void OnSkill1(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 스킬1 본구현 (현재 후보: 강공격 / 대시공격 / AoE 중 하나)
            Debug.Log($"[Combat] Skill1 (facing={controller.Facing})");
        }

        private void OnSkill2(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 스킬2 본구현 (현재 후보: 투사체 — 페이싱 방향으로 발사)
            Debug.Log($"[Combat] Skill2 (facing={controller.Facing})");
        }
    }
}
