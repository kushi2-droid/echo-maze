using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EchoMaze.Tests
{
    public class EntityAITests
    {
        private EntityConfig _config;
        private GameObject _entityGo;
        private EntityAI _entity;
        private GameObject _playerGo;
        private GameObject _wallGo;

        [SetUp]
        public void SetUp()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;

            _config = ScriptableObject.CreateInstance<EntityConfig>();
            _config.patrolSpeed = 1.6f;
            _config.investigateSpeed = 2.6f;
            _config.searchSpeed = 2.0f;
            _config.huntSpeed = 4.5f;
            _config.returnSpeed = 2.0f;
            _config.arrivalDistance = 0.75f;
            _config.baseHearingMultiplier = 1.0f;
            _config.maxHearingMultiplier = 1.5f;
            _config.wallAttenuationFactor = 0.8f;
            _config.huntTriggerDistance = 12f;
            _config.huntMinLoudness = 12f;
            _config.escalationWindowSeconds = 8f;
            _config.noisesToEscalate = 2;
            _config.investigatePauseSeconds = 0.5f;
            _config.searchDurationSeconds = 5.0f;
            _config.searchRadius = 3.0f;
            _config.huntMaxTimeWithoutNoise = 4.0f;
            _config.catchRadius = 1.0f;

            _entityGo = new GameObject("TestEntity");
            _entityGo.transform.position = Vector3.zero;
            _entity = _entityGo.AddComponent<EntityAI>();
            _entity.Configure(_config, new Transform[0], null, null, "Player");

            _playerGo = new GameObject("TestPlayer");
            _playerGo.tag = "Player";
            _playerGo.transform.position = new Vector3(0f, 0f, 5f);
            CapsuleCollider cc = _playerGo.AddComponent<CapsuleCollider>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.radius = 0.35f;
        }

        [TearDown]
        public void TearDown()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;
            if (_entityGo != null) Object.DestroyImmediate(_entityGo);
            if (_playerGo != null) Object.DestroyImmediate(_playerGo);
            if (_wallGo != null) Object.DestroyImmediate(_wallGo);
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void Entity_DoesNotDetectPlayer_WithoutNoiseOrCloseContact()
        {
            _playerGo.transform.position = new Vector3(0f, 0f, 3f);

            for (int i = 0; i < 120; i++)
            {
                _entity.Advance(1f / 30f);
                Assert.IsFalse(_entity.CheckCloseRangeCatch());
            }

            Assert.AreEqual(EntityState.Dormant, _entity.State);
        }

        [Test]
        public void Entity_MovesToNoisePosition_AndNotPlayerPosition()
        {
            Vector3 noisePos = new Vector3(18f, 0f, 0f);
            _playerGo.transform.position = new Vector3(-10f, 0f, 10f);

            NoiseSystem.Emit(noisePos, 40f);

            Assert.AreEqual(EntityState.Investigating, _entity.State);
            Assert.AreEqual(noisePos, _entity.LastNoisePosition);
            Assert.AreEqual(noisePos, _entity.CurrentTargetPosition);
            Assert.AreNotEqual(_playerGo.transform.position, _entity.CurrentTargetPosition);
        }

        [Test]
        public void Entity_IgnoresNoise_OutsideHearingRange()
        {
            Vector3 farQuietNoise = new Vector3(12f, 0f, 0f);
            NoiseSystem.Emit(farQuietNoise, 8f); // walk loudness 8 m < distance 12 m

            Assert.AreEqual(EntityState.Dormant, _entity.State);
        }

        [Test]
        public void Entity_CanLoseTrail_SearchThenReturnToDormant()
        {
            Vector3 noisePos = new Vector3(18f, 0f, 0f);
            NoiseSystem.Emit(noisePos, 40f);
            Assert.AreEqual(EntityState.Investigating, _entity.State);

            // Arrive at noise position and wait pause
            _entity.ForceArriveAtTarget();
            _entity.Advance(0.6f);
            Assert.AreEqual(EntityState.Searching, _entity.State);

            // Expire search timer with no new noise -> Returning
            _entity.Advance(5.1f);
            Assert.AreEqual(EntityState.Returning, _entity.State);

            // Arrive back home -> Dormant
            _entity.ForceArriveAtTarget();
            _entity.Advance(0.1f);
            Assert.AreEqual(EntityState.Dormant, _entity.State);
        }

        [Test]
        public void Entity_EntersHunt_OnCloseLoudNoise()
        {
            Vector3 closeClap = new Vector3(6f, 0f, 0f);
            NoiseSystem.Emit(closeClap, 40f);

            Assert.AreEqual(EntityState.Hunting, _entity.State);
            Assert.AreEqual(closeClap, _entity.CurrentTargetPosition);
        }

        [UnityTest]
        public IEnumerator Entity_CatchesPlayer_OnlyWithinOneMeter_WithLineOfSight()
        {
            bool caught = false;
            _entity.OnPlayerCaught += () => caught = true;

            _playerGo.transform.position = new Vector3(0f, 0f, 1.5f);
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(_entity.CheckCloseRangeCatch(), "Must not catch beyond 1 m.");
            Assert.IsFalse(caught);

            _playerGo.transform.position = new Vector3(0f, 0f, 0.8f);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(_entity.CheckCloseRangeCatch(), "Must catch within 1 m with clear LOS.");
            Assert.IsTrue(caught);
        }

        [UnityTest]
        public IEnumerator Entity_BlockedByWall_DoesNotCatchThroughObstacle()
        {
            bool caught = false;
            _entity.OnPlayerCaught += () => caught = true;

            _wallGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wallGo.transform.position = new Vector3(0f, 1f, 0.45f);
            _wallGo.transform.localScale = new Vector3(4f, 3f, 0.25f);

            _playerGo.transform.position = new Vector3(0f, 0f, 0.9f);
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(_entity.CheckCloseRangeCatch(), "Wall must block close-range catch LOS.");
            Assert.IsFalse(caught);
        }

        [UnityTest]
        public IEnumerator Entity_Paused_FreezesStateAndIgnoresNoise()
        {
            GameObject pauseGo = new GameObject("Pause");
            GamePauseController pause = pauseGo.AddComponent<GamePauseController>();

            pause.SetPaused(true);
            NoiseSystem.Emit(new Vector3(5f, 0f, 0f), 40f);
            yield return null;
            Assert.AreEqual(EntityState.Dormant, _entity.State, "Paused entity must ignore noise.");

            pause.SetPaused(false);
            Object.Destroy(pauseGo);
        }
    }
}
