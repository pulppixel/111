using UnityEngine;
using UnityEngine.UI;

namespace Steam111
{
    // Button 클릭 시 효과음 1회, 아무 Button 에나 붙여 재사용
    [RequireComponent(typeof(Button))]
    public class UiButtonSfx : MonoBehaviour
    {
        [SerializeField] private AudioClip clickSfx;

        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(PlayClick);
        }

        private void PlayClick()
        {
            Sfx.Play(clickSfx);
        }
    }
}
