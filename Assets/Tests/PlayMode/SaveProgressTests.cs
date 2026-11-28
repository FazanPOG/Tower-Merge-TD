#if UNITY_INCLUDE_TESTS
using System.Linq;
using NUnit.Framework;
using TowerMergeTD.Game.Gameplay;
using TowerMergeTD.Game.State;
using UnityEngine.TestTools;

namespace TowerMergeTD.Tests
{
    /// <summary>
    /// Level progress saved by WinGameState. Covers bugs B01, B02, B11 (Docs/Bug-Report.md), tasks T-102, T-103, T-114.
    /// </summary>
    public class SaveProgressTests
    {
        private SaveSandbox _sandbox;

        [OneTimeSetUp] public void OneTimeSetUp() => TestPrefs.Backup();
        [OneTimeTearDown] public void OneTimeTearDown() => TestPrefs.Restore();

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            _sandbox = new SaveSandbox();
        }

        [TearDown] public void TearDown() => _sandbox.Dispose();

        [Test]
        public void NextLevelFlow_KeepsExactlyOneRecordPerLevel()
        {
            // Win -> "Next level" -> win -> "Next level" -> win, without returning to the main menu
            _sandbox.Win(0, 500);
            _sandbox.Win(1, 500);
            _sandbox.Win(2, 500);

            var ids = _sandbox.SavedState().LevelDatas.Select(x => x.ID).ToList();
            CollectionAssert.AllItemsAreUnique(ids, "duplicated level records");
            CollectionAssert.AreEquivalent(Enumerable.Range(0, _sandbox.ProjectConfig.Levels.Length), ids, "missing level records");
        }

        [Test]
        public void NextLevelFlow_SavesScoresAndUnlocksNextLevel()
        {
            _sandbox.Win(0, 500);
            _sandbox.Win(1, 600);

            Assert.AreEqual(500, _sandbox.SavedLevel(0).Score);
            Assert.AreEqual(600, _sandbox.SavedLevel(1).Score);
            Assert.IsTrue(_sandbox.SavedLevel(2).IsOpen, "level 3 must be unlocked");
        }

        [Test]
        public void ReplayWithWorseScore_KeepsBestScoreAndOpenLevels()
        {
            _sandbox.Win(0, 500);
            _sandbox.Win(1, 500);
            _sandbox.Reload();

            _sandbox.Win(1, 100);

            Assert.AreEqual(500, _sandbox.SavedLevel(1).Score, "best score of the replayed level");
            Assert.IsTrue(_sandbox.SavedLevel(1).IsOpen);
            Assert.IsTrue(_sandbox.SavedLevel(2).IsOpen);
        }

        [Test]
        public void Replay_DoesNotResetNextLevelScore()
        {
            _sandbox.Win(0, 500);
            _sandbox.Win(1, 500);
            _sandbox.Reload();

            _sandbox.Win(0, 700);

            Assert.AreEqual(700, _sandbox.SavedLevel(0).Score);
            Assert.AreEqual(500, _sandbox.SavedLevel(1).Score, "next level keeps its score");
        }

        [Test]
        public void WinOnPreLastLevel_UnlocksLastLevel()
        {
            int levels = _sandbox.ProjectConfig.Levels.Length;

            _sandbox.Win(levels - 2, 500);

            Assert.IsTrue(_sandbox.SavedLevel(levels - 1).IsOpen, "last level must be unlocked");
        }

        [Test]
        public void ImprovingStars_GivesGemsForTheDifferenceOnly()
        {
            var config = _sandbox.ProjectConfig.Levels[0].LevelConfig;
            int gemsBefore = _sandbox.Currency.Gems.Gems.Value;

            WinWithRealReward(0, config.ScoreForOneStar);   // 0 -> 1 star: +1
            WinWithRealReward(0, config.ScoreForThreeStars); // 1 -> 3 stars: +2

            Assert.AreEqual(gemsBefore + 3, _sandbox.Currency.Gems.Gems.Value);
        }

        private void WinWithRealReward(int levelIndex, int score)
        {
            var config = _sandbox.ProjectConfig.Levels[levelIndex].LevelConfig;
            var scoreService = new FakeScoreService { Score = score };
            var reward = new RewardCalculatorService(scoreService, levelIndex, config, _sandbox.Provider, new IWaveSpawnerService[] { new StubSpawner() });
            var state = new WinGameState(levelIndex, _sandbox.Pause, scoreService, reward, _sandbox.Provider, _sandbox.Currency, new FakeApiEnvironment());
            state.Enter();
        }

        private class StubSpawner : IWaveSpawnerService
        {
            public int WavesCount => 3;
#pragma warning disable 67
            public event System.Action OnWaveCompleted;
            public event System.Action OnAllWavesCompleted;
#pragma warning restore 67
            public void SpawnNextWave() { }
        }
    }
}
#endif
