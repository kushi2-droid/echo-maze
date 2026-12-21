using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EchoMaze.Tests
{
    public class EchoTimingTests
    {
        private GameObject _host;
        private EchoConfig _echoConfig;
        private NoiseConfig _noiseConfig;
        private EchoController _echo;
        private Light _echoLight;
        private Light _touchLight;

        [SetUp]
        public void SetUp()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;

            _echoConfig = ScriptableObject.CreateInstance<EchoConfig>();
            _echoConfig.visibleDuration = 10f;
            _echoConfig.cooldownDuration = 40f;
            _echoConfig.maxRange = 15f;
            _echoConfig.touchGlowRange = 1.5f;

            _noiseConfig = ScriptableObject.CreateInstance<NoiseConfig>();
            _noiseConfig.clapRadius = 40f;

            _host = new GameObject("TestEchoHost");
            GameObject echoLightGo = new GameObject("EchoLight");
            echoLightGo.transform.SetParent(_host.transform);
            _echoLight = echoLightGo.AddComponent<Light>();

            GameObject touchLightGo = new GameObject("TouchLight");
            touchLightGo.transform.SetParent(_host.transform);
            _touchLight = touchLightGo.AddComponent<Light>();

            _echo = _host.AddComponent<EchoController>();
            _echo.Configure(_echoConfig, _noiseConfig, _host.transform, _echoLight, _touchLight, null);
        }

        [TearDown]
        public void TearDown()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;
            if (_host != null) Object.DestroyImmediate(_host);
            if (_echoConfig != null) Object.DestroyImmediate(_echoConfig);
            if (_noiseConfig != null) Object.DestroyImmediate(_noiseConfig);
        }

        [Test]
        public void Echo_VisibleTenSeconds_ThenCooldownFortySeconds_WithinOneFrame()
        {
            const float dt = 1f / 60f;
            int visibleFrames = 0;
            int cooldownFrames = 0;

            Assert.AreEqual(EchoState.Ready, _echo.State);
            Assert.IsTrue(_echo.TryClap(), "Initial clap should succeed.");
            Assert.AreEqual(EchoState.Visible, _echo.State);
            Assert.IsTrue(_echoLight.enabled);

            // Step through visible window (10 s)
            while (_echo.State == EchoState.Visible)
            {
                _echo.Advance(dt);
                visibleFrames++;
                Assert.Less(visibleFrames, 2000, "Visible state never ended.");
            }

            float visibleTime = visibleFrames * dt;
            Assert.AreEqual(10f, visibleTime, dt + 1e-4f, "Echo visible duration must be 10 s within one frame.");
            Assert.AreEqual(EchoState.Cooldown, _echo.State, "Cooldown must start when visibility ends.");
            Assert.IsFalse(_echoLight.enabled, "Echo light must turn off after visibility ends.");

            // Step through cooldown window (40 s)
            while (_echo.State == EchoState.Cooldown)
            {
                _echo.Advance(dt);
                cooldownFrames++;
                Assert.Less(cooldownFrames, 5000, "Cooldown state never ended.");
            }

            float cooldownTime = cooldownFrames * dt;
            Assert.AreEqual(40f, cooldownTime, dt + 1e-4f, "Cooldown duration must be 40 s within one frame.");
            Assert.AreEqual(EchoState.Ready, _echo.State);
        }

        [Test]
        public void Echo_RejectsClap_DuringVisibleAndCooldown()
        {
            Assert.IsTrue(_echo.TryClap());
            Assert.AreEqual(EchoState.Visible, _echo.State);

            // Clap rejected throughout visible phase
            Assert.IsFalse(_echo.TryClap(), "Clap must be rejected while echo is visible.");
            _echo.Advance(5f);
            Assert.AreEqual(EchoState.Visible, _echo.State);
            Assert.IsFalse(_echo.TryClap(), "Clap must still be rejected halfway through echo.");

            // Transition to cooldown
            _echo.Advance(5.01f);
            Assert.AreEqual(EchoState.Cooldown, _echo.State);
            Assert.IsFalse(_echo.TryClap(), "Clap must be rejected at start of cooldown.");

            _echo.Advance(25f);
            Assert.AreEqual(EchoState.Cooldown, _echo.State);
            Assert.IsFalse(_echo.TryClap(), "Clap must be rejected mid-cooldown.");

            // Finish cooldown -> allowed again
            _echo.Advance(15.05f);
            Assert.AreEqual(EchoState.Ready, _echo.State);
            Assert.IsTrue(_echo.TryClap(), "Clap must succeed once cooldown completes.");
        }

        [UnityTest]
        public IEnumerator Echo_FreezesWhenPaused()
        {
            GameObject pauseGo = new GameObject("Pause");
            GamePauseController pause = pauseGo.AddComponent<GamePauseController>();

            Assert.IsTrue(_echo.TryClap());
            yield return new WaitForSeconds(0.1f);
            float elapsedBeforePause = _echo.StateElapsed;
            Assert.Greater(elapsedBeforePause, 0f);

            pause.SetPaused(true);
            Assert.IsFalse(_echo.TryClap(), "Clap must be rejected while paused.");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(elapsedBeforePause, _echo.StateElapsed, 1e-4f, "Echo timer must freeze when paused.");

            pause.SetPaused(false);
            Object.Destroy(pauseGo);
        }

        [Test]
        public void Echo_ClapEmitsNoiseEvent_WithConfiguredLoudness()
        {
            bool received = false;
            NoiseEvent captured = default;
            NoiseSystem.OnNoiseEmitted += e =>
            {
                received = true;
                captured = e;
            };

            _host.transform.position = new Vector3(3f, 1.5f, -2f);
            Assert.IsTrue(_echo.TryClap());

            Assert.IsTrue(received, "Clap must emit a NoiseSystem event.");
            Assert.AreEqual(_host.transform.position, captured.Position);
            Assert.AreEqual(40f, captured.Loudness, 1e-4f);
        }

        [Test]
        public void NoiseSystem_IgnoresNonPositiveLoudness()
        {
            int count = 0;
            NoiseSystem.OnNoiseEmitted += _ => count++;

            NoiseSystem.Emit(Vector3.zero, 0f);
            NoiseSystem.Emit(Vector3.zero, -5f);

            Assert.AreEqual(0, count);
        }
    }
}
