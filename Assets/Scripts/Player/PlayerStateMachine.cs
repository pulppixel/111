using System.Collections.Generic;

namespace Steam111
{
    // 플레이어 액션 상태 보유 + 전이 허용 여부 검증
    public class PlayerStateMachine
    {
        private ActionState current = ActionState.None;
        public ActionState Current => current;

        // 각 상태에서 전이 허용된 다음 상태들 (Dead 는 어디서든 진입 가능, terminal)
        private static readonly Dictionary<ActionState, HashSet<ActionState>> allowed = new()
        {
            { ActionState.None, new HashSet<ActionState> { ActionState.Attacking, ActionState.Hurt, ActionState.Dashing, ActionState.Dead, ActionState.WallClinging } },
            { ActionState.Attacking, new HashSet<ActionState> { ActionState.None, ActionState.Hurt, ActionState.Dead } },
            { ActionState.Hurt, new HashSet<ActionState> { ActionState.None, ActionState.Dead } },
            { ActionState.Dashing, new HashSet<ActionState> { ActionState.None, ActionState.Hurt, ActionState.Dead } },
            { ActionState.Dead, new HashSet<ActionState>() },
            { ActionState.WallClinging, new HashSet<ActionState> { ActionState.None, ActionState.Hurt, ActionState.Dead, ActionState.Attacking } },
        };

        // 같은 상태로의 재진입 불가
        public bool TrySet(ActionState next)
        {
            if (next == current) return false;
            if (!allowed[current].Contains(next)) return false;
            current = next;
            return true;
        }
    }
}