using UnityEngine;
using UnityEngine.UI;

namespace EchoMaze
{
    /// <summary>
    /// Minimal Milestone 2 catch feedback before Milestone 5 adds full lives/checkpoints/game-over UI.
    /// Briefly flashes a caught notice and resets player & entity positions.
    /// </summary>
    public class CaughtBannerUI : MonoBehaviour
    {
        [SerializeField] private EntityAI entity;
        [SerializeField] private Transform player;
        [SerializeField] private CharacterController playerController;
        [SerializeField] private Text bannerText;
        [SerializeField] private float displaySeconds = 2.2f;

        private Vector3 _playerStartPos;
        private float _timer;

        public void Configure(EntityAI targetEntity, Transform targetPlayer, Text label)
        {
            entity = targetEntity;
            player = targetPlayer;
            playerController = targetPlayer != null ? targetPlayer.GetComponent<CharacterController>() : null;
            bannerText = label;
            if (player != null)
            {
                _playerStartPos = player.position;
            }
            if (bannerText != null)
            {
                bannerText.gameObject.SetActive(false);
            }
        }

        private void Awake()
        {
            if (player != null)
            {
                _playerStartPos = player.position;
            }
            if (bannerText != null)
            {
                bannerText.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (entity != null) entity.OnPlayerCaught += HandleCaught;
        }

        private void OnDisable()
        {
            if (entity != null) entity.OnPlayerCaught -= HandleCaught;
        }

        private void HandleCaught()
        {
            _timer = displaySeconds;
            if (bannerText != null)
            {
                bannerText.text = "CAUGHT — RESETTING";
                bannerText.gameObject.SetActive(true);
            }

            if (player != null)
            {
                if (playerController != null) playerController.enabled = false;
                player.position = _playerStartPos;
                if (playerController != null) playerController.enabled = true;
            }

            entity?.ResetToHome();
        }

        private void Update()
        {
            if (_timer > 0f)
            {
                _timer -= Time.deltaTime;
                if (_timer <= 0f && bannerText != null)
                {
                    bannerText.gameObject.SetActive(false);
                }
            }
        }
    }
}
