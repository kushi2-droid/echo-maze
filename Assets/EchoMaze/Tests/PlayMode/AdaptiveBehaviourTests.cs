using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EchoMaze.Tests
{
    public class AdaptiveBehaviourTests
    {
        private AdaptiveConfig _adaptiveConfig;
        private EntityConfig _entityConfig;
        private GameObject _entityGo;
        private EntityAI _entity;
        private GameObject _trackerGo;
        private AdaptiveBehaviourTracker _tracker;

        [SetUp]
        public void SetUp()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;

            _adaptiveConfig = ScriptableObject.CreateInstance<AdaptiveConfig>();
            _entityConfig = ScriptableObject.CreateInstance<EntityConfig>();

            _entityGo = new GameObject("TestEntity");
            _entity = _entityGo.AddComponent<EntityAI>();
            _entity.Configure(_entityConfig, new Transform[0], null, null, "Player");

            _trackerGo = new GameObject("TestTracker");
            _tracker = _trackerGo.AddComponent<AdaptiveBehaviourTracker>();
            _tracker.Configure(_adaptiveConfig, _entity);
        }

        [TearDown]
        public void TearDown()
        {
            NoiseSystem.ClearListeners();
            Time.timeScale = 1f;
            if (_trackerGo != null) Object.DestroyImmediate(_trackerGo);
            if (_entityGo != null) Object.DestroyImmediate(_entityGo);
            if (_adaptiveConfig != null) Object.DestroyImmediate(_adaptiveConfig);
            if (_entityConfig != null) Object.DestroyImmediate(_entityConfig);
        }

        [Test]
        public void Adaptive_TracksClapsSprintWalk_FromNoiseEventsOnly()
        {
            NoiseSystem.Emit(new Vector3(1f, 0f, 1f), 40f); // clap
            NoiseSystem.Emit(new Vector3(4f, 0f, 1f), 18f); // sprint
            NoiseSystem.Emit(new Vector3(7f, 0f, 1f), 8f);  // walk
            NoiseSystem.Emit(new Vector3(7f, 0f, 4f), 2f);  // crouch (below walk threshold)

            Assert.AreEqual(1, _tracker.ClapCount);
            Assert.AreEqual(1, _tracker.SprintNoiseCount);
            Assert.AreEqual(1, _tracker.WalkNoiseCount);
            Assert.Greater(_tracker.CurrentHearingMultiplier, 1.0f);
        }

        [Test]
        public void Adaptive_TracksRevisitedAreas_AndReusedRoutes()
        {
            Vector3 cellA = new Vector3(1f, 0f, 1f);
            Vector3 cellB = new Vector3(7f, 0f, 1f);

            NoiseSystem.Emit(cellA, 8f);
            NoiseSystem.Emit(cellB, 8f);
            NoiseSystem.Emit(cellA, 8f); // revisit A
            NoiseSystem.Emit(cellB, 8f); // revisit B + reuse route A->B

            Assert.AreEqual(2, _tracker.RevisitedAreaCount);
            Assert.AreEqual(1, _tracker.ReusedRouteCount);
            Assert.Greater(_tracker.CurrentPatrolBiasWeight, 0f);
            Assert.Greater(_tracker.CurrentSearchDurationBonus, 0f);
        }

        [UnityTest]
        public IEnumerator Adaptive_TracksTimeSpentStill_AndFreezesWhenPaused()
        {
            GameObject pauseGo = new GameObject("Pause");
            GamePauseController pause = pauseGo.AddComponent<GamePauseController>();

            _tracker.Advance(5.0f); // > 4.0 s delay
            float stillBefore = _tracker.TimeSpentStill;
            Assert.Greater(stillBefore, 0f);

            pause.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(stillBefore, _tracker.TimeSpentStill, 1e-4f, "Stillness timer must freeze when paused.");

            pause.SetPaused(false);
            Object.Destroy(pauseGo);
        }

        [Test]
        public void Adaptive_CapsHearingSearchAndPatrolBias_UnderExtremeInput()
        {
            for (int i = 0; i < 200; i++)
            {
                NoiseSystem.Emit(new Vector3(1f, 0f, 1f), 40f);
                NoiseSystem.Emit(new Vector3(7f, 0f, 1f), 18f);
            }
            _tracker.Advance(100f);

            Assert.LessOrEqual(_tracker.CurrentHearingMultiplier, _adaptiveConfig.maxHearingMultiplier + 1e-5f);
            Assert.LessOrEqual(_tracker.CurrentSearchDurationBonus, _adaptiveConfig.maxSearchDurationBonusSeconds + 1e-5f);
            Assert.LessOrEqual(_tracker.CurrentPatrolBiasWeight, _adaptiveConfig.maxPatrolBiasWeight + 1e-5f);
            Assert.LessOrEqual(_entity.HearingMultiplier, _entityConfig.maxHearingMultiplier + 1e-5f);
        }

        [Test]
        public void Adaptive_OnlyProvidesCoarsePastNoiseHotZone_NotExactCoordinate()
        {
            Vector3 exactPos = new Vector3(1.13f, 0f, 2.77f);
            NoiseSystem.Emit(exactPos, 18f);
            NoiseSystem.Emit(exactPos, 18f);

            Assert.IsTrue(_tracker.PreferredHotZoneCenter.HasValue);
            Assert.AreNotEqual(exactPos, _tracker.PreferredHotZoneCenter.Value, "Hot zone must be quantized to coarse cell center.");
            Assert.AreEqual(new Vector3(1.5f, 0f, 1.5f), _tracker.PreferredHotZoneCenter.Value);
        }

        [Test]
        public void Adaptive_EntityAppliesSearchBonus_AndHearingMultiplier()
        {
            NoiseSystem.Emit(new Vector3(1f, 0f, 1f), 40f);
            NoiseSystem.Emit(new Vector3(1f, 0f, 1f), 40f); // triggers revisit -> search bonus

            Assert.Greater(_entity.HearingMultiplier, 1.0f);
            Assert.Greater(_entity.EffectiveSearchDuration, _entityConfig.searchDurationSeconds);
        }

        [Test]
        public void Adaptive_LifeLossHook_BumpsResponsivenessWithinCap()
        {
            float baseHearing = _tracker.CurrentHearingMultiplier;
            float baseSearch = _tracker.CurrentSearchDurationBonus;

            _tracker.NotifyLifeLost();
            Assert.Greater(_tracker.CurrentHearingMultiplier, baseHearing);
            Assert.Greater(_tracker.CurrentSearchDurationBonus, baseSearch);

            for (int i = 0; i < 30; i++)
            {
                _tracker.NotifyLifeLost();
            }

            Assert.LessOrEqual(_tracker.CurrentHearingMultiplier, _adaptiveConfig.maxHearingMultiplier + 1e-5f);
            Assert.LessOrEqual(_tracker.CurrentSearchDurationBonus, _adaptiveConfig.maxSearchDurationBonusSeconds + 1e-5f);
        }
    }
}
