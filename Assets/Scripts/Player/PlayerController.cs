using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 플레이어의 이동, 점프, 방향 전환을 담당하는 컨트롤러
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6f;
        [SerializeField] private float jumpForce = 14f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.12f;
        [SerializeField] private LayerMask groundLayer;

        private Rigidbody2D rb;
        private Vector2 moveInput;
        private int facing = 1;
        private bool grounded;

        // 외부 (PlayerAnimator 등)가 읽는 상태
        public Vector2 Velocity => rb.linearVelocity;
        public bool Grounded => grounded;
        public int Facing => facing;
        public float MoveInputX => moveInput.x;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
        }

        private void FixedUpdate()
        {
            grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            // X는 입력 기반으로 즉응, Y는 점프와 중력에 위임
            Vector2 v = rb.linearVelocity;
            v.x = moveInput.x * moveSpeed;
            rb.linearVelocity = v;
        }

        private void OnMove(InputValue value)
        {
            moveInput = value.Get<Vector2>();

            // facing은 입력 들어온 순간만 갱신 (중립 상태에선 마지막 방향 유지)
            if (moveInput.x > 0.1f) facing = 1;
            else if (moveInput.x < -0.1f) facing = -1;
        }

        private void OnJump(InputValue value)
        {
            if (!value.isPressed) return;
            if (!grounded) return;

            Vector2 v = rb.linearVelocity;
            v.y = jumpForce;
            rb.linearVelocity = v;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (groundCheck == null) return;
            Gizmos.color = grounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
#endif
    }
}