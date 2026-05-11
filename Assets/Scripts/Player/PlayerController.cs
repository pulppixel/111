using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Steam111
{
    // 플레이어의 이동, 점프, 대시, 한방향 플랫폼 드롭을 담당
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

        [Header("One-Way Platform Drop")]
        // 한방향 발판 전용 레이어 (Platform). groundLayer에도 포함되어 있어야 점프 가능
        [SerializeField] private LayerMask platformLayer;
        [SerializeField] private float dropThroughDuration = 0.3f;

        private Rigidbody2D rb;
        private Vector2 moveInput;
        private int facing = 1;
        private bool grounded;
        private bool dashing;

        // 외부 (PlayerAnimator, PlayerCombat, CameraLook 등)가 읽는 상태
        public Vector2 Velocity => rb.linearVelocity;
        public bool Grounded => grounded;
        public int Facing => facing;
        public float MoveInputX => moveInput.x;
        // 카메라 룩(W=위, S=아래)과 드롭스루 판정에서 같이 쓰는 채널
        public float MoveInputY => moveInput.y;
        public bool IsDashing => dashing;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
        }

        private void FixedUpdate()
        {
            grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            // 대시 중엔 코루틴이 속도를 직접 잡고 있으므로 입력 이동 무시
            if (dashing) return;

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

            // 아래 입력 + 점프 = 한방향 발판 통과 (Hollow Knight / Skul 패턴)
            if (moveInput.y < -0.5f)
            {
                Collider2D platform = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, platformLayer);
                if (platform != null)
                {
                    StartCoroutine(DropThrough(platform));
                    return;
                }
            }

            Vector2 v = rb.linearVelocity;
            v.y = jumpForce;
            rb.linearVelocity = v;
        }

        private void OnDash(InputValue value)
        {
            if (!value.isPressed) return;
            // TODO: 대시 본구현 (방향 잠금, 무적 프레임, 쿨다운). 우선 입력만 받아둠
            Debug.Log("[Player] Dash");
        }

        // 플랫폼 콜라이더만 짧게 꺼서 그 한 장만 뚫고 떨어지게 함.
        // 글로벌 IgnoreLayerCollision은 다른 플랫폼까지 영향 가서 회피
        private IEnumerator DropThrough(Collider2D platform)
        {
            platform.enabled = false;
            yield return new WaitForSeconds(dropThroughDuration);
            platform.enabled = true;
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