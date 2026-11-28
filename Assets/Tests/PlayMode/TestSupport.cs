#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TowerMergeTD.API;
using TowerMergeTD.Game.Audio;
using TowerMergeTD.Game.Gameplay;
using TowerMergeTD.Game.State;
using TowerMergeTD.GameRoot;
using TowerMergeTD.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerMergeTD.Tests
{
    public class FakeApiEnvironment : IAPIEnvironmentService
    {
        public bool IsReady => true;
        public void GameLoadingAndReady() { }
        public void GameplayStart() { }
        public void GameplayStop() { }
        public void SetPaused(bool isPaused) { }
    }

    public class FakeScoreService : IScoreService
    {
        public int Score { get; set; }
        public void CalculateScore() { }
    }

    public class FakeRewardCalculator : IRewardCalculatorService
    {
        public int CalculateCoinReward() => 0;
        public int CalculateGemReward() => 0;
    }

    /// <summary>
    /// Saves the player's PlayerPrefs save keys before a fixture and restores them after, so tests never touch real progress.
    /// </summary>
    public static class TestPrefs
    {
        public static readonly string[] Keys = { "GAME_STATE_KEY", "CURRENCY_GOLD_KEY", "CURRENCY_GEMS_KEY" };

        private static readonly Dictionary<string, (bool isString, string s, int i)> _backup = new Dictionary<string, (bool, string, int)>();

        public static void Backup()
        {
            _backup.Clear();
            foreach (var key in Keys.Where(PlayerPrefs.HasKey))
                _backup[key] = key == "GAME_STATE_KEY" ? (true, PlayerPrefs.GetString(key), 0) : (false, null, PlayerPrefs.GetInt(key));
        }

        public static void Clear()
        {
            foreach (var key in Keys)
                PlayerPrefs.DeleteKey(key);
        }

        public static void Restore()
        {
            Clear();
            foreach (var pair in _backup)
            {
                if (pair.Value.isString)
                    PlayerPrefs.SetString(pair.Key, pair.Value.s);
                else
                    PlayerPrefs.SetInt(pair.Key, pair.Value.i);
            }
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Real save/currency providers over a clean PlayerPrefs state.
    /// </summary>
    public class SaveSandbox : IDisposable
    {
        public ProjectConfig ProjectConfig { get; }
        public PlayerPrefsGameStateProvider Provider { get; }
        public PlayerPrefsCurrencyProvider Currency { get; }
        public PauseService Pause { get; }

        private readonly MonoBehaviourWrapper _wrapper;

        public SaveSandbox()
        {
            TestPrefs.Clear();
            ProjectConfig = Resources.Load<ProjectConfig>("ProjectConfig");
            _wrapper = new GameObject("[TestWrapper]").AddComponent<MonoBehaviourWrapper>();
            Provider = new PlayerPrefsGameStateProvider(ProjectConfig, _wrapper);
            Provider.LoadGameState();
            Currency = new PlayerPrefsCurrencyProvider();
            Currency.LoadCurrency();
            Pause = new PauseService(new FakeApiEnvironment());
        }

        /// <summary>Simulates returning to the main menu: the game reloads the save from PlayerPrefs.</summary>
        public void Reload() => Provider.LoadGameState();

        public void Win(int levelIndex, int score, IRewardCalculatorService reward = null)
        {
            var scoreService = new FakeScoreService { Score = score };
            var state = new WinGameState(levelIndex, Pause, scoreService, reward ?? new FakeRewardCalculator(), Provider, Currency, new FakeApiEnvironment());
            state.Enter();
        }

        public GameState SavedState() => JsonUtility.FromJson<GameState>(PlayerPrefs.GetString("GAME_STATE_KEY"));

        public LevelSaveData SavedLevel(int id)
        {
            var records = SavedState().LevelDatas.Where(x => x.ID == id).ToList();
            NUnit.Framework.Assert.AreEqual(1, records.Count, $"save records for level ID {id}");
            return records[0];
        }

        public void Dispose()
        {
            Time.timeScale = 1f;
            Object.Destroy(_wrapper.gameObject);
        }
    }

    public static class TestReflection
    {
        public static object GetField(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(target);

        public static object GetStaticField(Type type, string name) =>
            type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);

        public static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, args);
    }

    public static class TestAudio
    {
        /// <summary>An initialised AudioPlayer, needed by Enemy.DestroySelf and towers.</summary>
        public static AudioPlayer Create(IGameStateProvider gameStateProvider)
        {
            var instance = new GameObject("[TestAudioPlayer]", typeof(AudioSource)).AddComponent<AudioPlayer>();
            instance.Init(gameStateProvider, Resources.Load<AudioClipsConfig>("AudioClipsConfig"));
            return instance;
        }
    }
}
#endif
