using Unity.Cinemachine;
using UnityEngine;

namespace Steam111
{
    // W/S 홀드 시 카메라를 위/아래로 관찰할 수 있게 해준다.
    // 짧은 입력은 무시(오동작 방지용), 일정 시간 홀드해야 동작한다.
    // `CameraOffset`을 통해 Dead Zone과 무관하게 깔끔한 오프셋이 적용된다.
    [RequireComponent(typeof(CinemachineCameraOffset))]
    public class CameraLook : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private CinemachineCameraOffset cameraOffset;

        [Header("Look Behavior")]
        [SerializeField] private float holdDelay = 0.8f; // 입력 후 카메라 올라갈 때 까지의 시간 (이거 이하면 무시)
        [SerializeField] private float lookUpOffset = 3f; // W 홀드 후, 얼마나 올릴 지 Offset
        [SerializeField] private float lookDownOffset = 3f; // S홀드 후, 얼마나 내릴 지
        [SerializeField] private float smoothTime = 0.4f; // 보간 속도 (작을 수록 빠르다.)
        [SerializeField] private bool groundedOnly = true; // 공중에선 무조건 무시

        private float currentYOffset;
        private float yVelocity;
        private float holdTimer;

        private void Awake()
        {
            if (cameraOffset == null)
            {
                cameraOffset = GetComponent<CinemachineCameraOffset>();
            }
        }

        private void Start()
        {
            if (player == null)
            {
                Debug.LogWarning("[CameraLook] PlayerController 미할당 — 인스펙터에서 드래그");
                enabled = false;
            }
        }

        private void Update()
        {
            float inputY = player.MoveInputY;
            bool inputActive = Mathf.Abs(inputY) > 0.5f;
            bool canLook = !groundedOnly || player.Grounded;
            bool engaged = inputActive && canLook;

            // 홀드 누적은 인게이지 중에만, 떼면 즉시 리셋 (다음 인게이지가 다시 holdDelay 거치도록)
            if (engaged) holdTimer += Time.deltaTime;
            else holdTimer = 0f;

            // 인게이지 + 홀드 충족 시에만 오프셋 적용, 아니면 0으로 자연 복귀
            float targetY = 0f;
            if (engaged && holdTimer >= holdDelay)
            {
                targetY = inputY > 0f ? lookUpOffset : -lookDownOffset;
            }

            // `CameraOffset`에는 댐핑이 안 적용돼서, 인게이지/릴리스 모두 여기서 SmoothDamp로 보간
            currentYOffset = Mathf.SmoothDamp(currentYOffset, targetY, ref yVelocity, smoothTime);

            Vector3 offset = cameraOffset.Offset;
            offset.y = currentYOffset;
            cameraOffset.Offset = offset;
        }
    }
}