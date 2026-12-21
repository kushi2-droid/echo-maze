using UnityEngine;
using UnityEngine.UI;

namespace EchoMaze
{
    /// <summary>
    /// Displays the circular echo/cooldown ring driven by EchoController.
    /// Uses Image.Type.Filled / Radial360 pattern inspired by Welding (RadialProgressBar.cs, MIT).
    /// </summary>
    public class EchoCooldownHUD : MonoBehaviour
    {
        [SerializeField] private EchoController echoController;
        [SerializeField] private Image ringImage;
        [SerializeField] private Text stateLabel;
        [SerializeField] private Text timerLabel;

        [SerializeField] private Color readyColor = new Color(0.68f, 0.90f, 1.0f, 0.95f);
        [SerializeField] private Color visibleColor = new Color(0.95f, 0.98f, 1.0f, 0.95f);
        [SerializeField] private Color cooldownColor = new Color(0.42f, 0.48f, 0.54f, 0.75f);

        private bool _touchMode;

        public void SetTouchMode(bool touchMode)
        {
            _touchMode = touchMode;
        }

        public void Configure(EchoController controller, Image ring, Text stateText, Text timerText)
        {
            echoController = controller;
            ringImage = ring;
            stateLabel = stateText;
            timerLabel = timerText;
        }

        private void Update()
        {
            if (echoController == null)
            {
                return;
            }

            if (ringImage != null)
            {
                ringImage.fillAmount = echoController.RingFillNormalized;
                ringImage.color = echoController.State switch
                {
                    EchoState.Ready => readyColor,
                    EchoState.Visible => visibleColor,
                    _ => cooldownColor
                };
            }

            if (stateLabel != null)
            {
                stateLabel.text = echoController.State switch
                {
                    EchoState.Ready => "FLASH",
                    EchoState.Visible => "ECHO",
                    _ => "COOLDOWN"
                };
            }

            if (timerLabel != null)
            {
                if (echoController.State == EchoState.Ready)
                {
                    timerLabel.text = _touchMode ? "TAP" : "SPACE";
                }
                else
                {
                    timerLabel.text = $"{Mathf.CeilToInt(echoController.StateRemaining)}s";
                }
            }
        }
    }
}
