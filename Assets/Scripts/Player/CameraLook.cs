using Unity.Cinemachine;
using UnityEngine;

namespace Steam111
{
    // W/S 홀드 시 카메라를 위/아래로 관찰할 수 있게 해준다.
    // 짧은 입력은 무시(오동작 방지용), 일정 시간 홀드해야 동작한다.
    // CinemachineCameraOffset을 통해 Dead Zone과 무관하게 깔끔한 오프셋이 적용된다.
    [RequireComponent(typeof(CinemachineCameraOffset))]
    public class CameraLook : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private CinemachineCameraOffset cameraOffset;

        [Header("Look Behavior")]
        // 입력 시작 후 카메라가 룩 시작까지 걸리는 시간 (짧은 입력 무시)
        [SerializeField] private float holdDelay = 0.8f;
        // W 홀드 시 위로 보는 추가 오프셋 (월드 유닛)
        [SerializeField] private float lookUpOffset = 3f;
        // S 홀드 시 아래로 보는 추가 오프셋
        [SerializeField] private float lookDownOffset = 3f;
        // 오프셋 보간 속도 (SmoothDamp의 reference time. 작을수록 빠릿)
        [SerializeField] private float smoothTime = 0.4f;
        // 공중에서 룩 비활성 — 점프 중 상하 입력으로 카메라가 흔들리는 걸 방지
        [SerializeField] private bool groundedOnly = true;

        private float currentYOffset;
        private float yVelocity;
        private float holdTimer;

        private void Awake()
        {
            if (cameraOffset == null) cameraOffset = GetComponent<CinemachineCameraOffset>();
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

            // CinemachineCameraOffset에는 댐핑이 안 적용돼서, 인게이지/릴리즈 모두 여기서 SmoothDamp로 보간
            currentYOffset = Mathf.SmoothDamp(currentYOffset, targetY, ref yVelocity, smoothTime);

            Vector3 offset = cameraOffset.Offset;
            offset.y = currentYOffset;
            cameraOffset.Offset = offset;
        }
    }
}
