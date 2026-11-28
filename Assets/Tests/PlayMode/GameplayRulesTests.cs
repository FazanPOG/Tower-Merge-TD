#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMergeTD.Game.Gameplay;
using TowerMergeTD.GameRoot;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerMergeTD.Tests
{
    /// <summary>
    /// Combat, speed and reward rules. Covers bugs B03, B04, B08, B09 (Docs/Bug-Report.md), tasks T-106, T-110, T-111, T-112.
    /// </summary>
    public class GameplayRulesTests
    {
        private SaveSandbox _sandbox;
        private readonly List<Object> _spawned = new List<Object>();

        [OneTimeSetUp] public void OneTimeSetUp() => TestPrefs.Backup();
        [OneTimeTearDown] public void OneTimeTearDown() => TestPrefs.Restore();

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            _sandbox = new SaveSandbox();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _spawned)
                if (obj != null) Object.Destroy(obj);
            _spawned.Clear();
            _sandbox.Dispose();
            Time.timeScale = 1f;
        }

        [Test]
        public void GameSpeed_IsKeptAfterPause()
        {
            var speed = new GameSpeedService();
            var pause = new PauseService(new FakeApiEnvironment());

            speed.SetSpeed(GameSpeed.X4);
            pause.SetPause(true);
            pause.SetPause(false);

            Assert.AreEqual(4f, Time.timeScale);
        }

        [Test]
        public void ScoreFormula_OneHealthNoCurrency_IsBelowOneStarThreshold()
        {
            // Documents why a win can end with a score below the 1-star threshold (B04)
            var score = new ScoreService(new PlayerHealthProxy(new PlayerHealth(1)), new PlayerBuildingCurrencyProxy(new PlayerBuildingCurrency(0)));
            score.CalculateScore();

            Assert.Less(score.Score, _sandbox.ProjectConfig.Levels[1].LevelConfig.ScoreForOneStar);
        }

        [Test]
        public void Win_WithScoreBelowOneStar_DoesNotThrow()
        {
            var config = _sandbox.ProjectConfig.Levels[1].LevelConfig;
            var scoreService = new FakeScoreService { Score = 50 };
            var reward = new RewardCalculatorService(scoreService, 1, config, _sandbox.Provider, new IWaveSpawnerService[0]);

            Assert.DoesNotThrow(() => reward.CalculateGemReward());
        }

        [UnityTest]
        public IEnumerator Enemy_TwoLethalHitsInOneFrame_DiesOnce()
        {
            var (enemy, currency, config) = SpawnEnemy();
            int died = 0;
            enemy.OnDied += () => died++;

            enemy.TakeDamage(100000);
            enemy.TakeDamage(100000);
            yield return null;

            Assert.AreEqual(1, died, "OnDied invocations");
            Assert.AreEqual(config.BuildingCurrencyOnDeath, currency.BuildingCurrency.Value, "currency reward");
        }

        [UnityTest]
        public IEnumerator Enemy_ReachingBase_TakesHealthAndGivesNoCurrency()
        {
            var (enemy, currency, config) = SpawnEnemy();
            var health = new PlayerHealthProxy(new PlayerHealth(20));
            var finish = new GameObject("[TestFinish]", typeof(BoxCollider2D)).AddComponent<EnemyFinishTrigger>();
            _spawned.Add(finish.gameObject);
            finish.Init(health);

            TestReflection.Invoke(finish, "OnTriggerEnter2D", enemy.GetComponent<Collider2D>());
            yield return null;

            Assert.AreEqual(20 - config.Damage, health.Health.Value, "base health");
            Assert.AreEqual(0, currency.BuildingCurrency.Value, "currency for a leaked enemy");
        }

        private (Enemy enemy, PlayerBuildingCurrencyProxy currency, EnemyConfig config) SpawnEnemy()
        {
            var prefabs = Resources.Load<PrefabReferencesConfig>("PrefabReferencesConfig");
            var config = _sandbox.ProjectConfig.Levels[1].LevelConfig.WaveDatas[0].Waves[0].Enemies[0];
            var currency = new PlayerBuildingCurrencyProxy(new PlayerBuildingCurrency(0));
            var audio = TestAudio.Create(_sandbox.Provider);
            _spawned.Add(audio.gameObject);

            var enemy = Object.Instantiate(prefabs.EnemyPrefab);
            _spawned.Add(enemy.gameObject);
            enemy.Init(currency, config, new List<Vector3> { new Vector3(100, 100, 0) }, audio);
            return (enemy, currency, config);
        }
    }
}
#endif
