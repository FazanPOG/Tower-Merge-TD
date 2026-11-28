#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using R3;
using TowerMergeTD.Game.Gameplay;
using TowerMergeTD.Game.State;
using TowerMergeTD.GameRoot;
using TowerMergeTD.Gameplay.Root;
using TowerMergeTD.MainMenu.Root;
using TowerMergeTD.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;
using Object = UnityEngine.Object;

namespace TowerMergeTD.Tests
{
    /// <summary>
    /// Plays every level with simple bots through the real game flow (Boot -> MainMenu -> Gameplay) at x8 speed.
    /// Fails on any logged error/exception, a soft-lock or a level that never ends. Win/lose is balance data, not a failure.
    /// Long (~25 min per profile): marked Explicit; in batch mode also needs TMTD_AUTOPLAY=1. Run with
    ///   Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testCategory Autoplay -logFile E:\Temp\...\unity.log
    /// Env: TMTD_OUT (results folder, default Logs/AutoPlay), TMTD_LEVELS ("2-68"), TMTD_PROFILES ("GunOnly,Mixed").
    /// </summary>
    [Explicit("Long run: ~25 minutes per bot profile")]
    [Category("Autoplay")]
    public class AutoPlayTests
    {
        private const float GAME_SPEED = 8f;
        private const float LEVEL_TIMEOUT_GAME_SECONDS = 1800f;
        private const float BOT_ACTION_INTERVAL = 0.25f;
        private const float SLOT_COVERAGE_RADIUS = 2.25f;

        private static readonly TowerType[] MixedTowers =
            { TowerType.Gun, TowerType.Rapid, TowerType.Rocket, TowerType.Sniper, TowerType.Laser, TowerType.Electric, TowerType.Impact };

        private readonly List<string> _errors = new List<string>();
        private GameplayEntryPoint _lastEntryPoint;

        [OneTimeSetUp] public void OneTimeSetUp() => TestPrefs.Backup();
        [OneTimeTearDown] public void OneTimeTearDown() => TestPrefs.Restore();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator AllLevels_PlayToTheEndWithoutErrors()
        {
            // Command-line -runTests ignores [Explicit], so the long run is also gated by an env variable
            if (Application.isBatchMode && Environment.GetEnvironmentVariable("TMTD_AUTOPLAY") != "1")
                Assert.Ignore("Set TMTD_AUTOPLAY=1 to run the autoplay in batch mode");

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += CollectError;

            string outDir = Environment.GetEnvironmentVariable("TMTD_OUT") ?? System.IO.Path.Combine(Application.dataPath, "..", "Logs", "AutoPlay");
            Directory.CreateDirectory(outDir);
            string csvPath = System.IO.Path.Combine(outDir, "autoplay.csv");
            File.WriteAllText(csvPath, "profile;level;paths;waves;result;hpLeft;hpInit;currencyLeft;startCurrency;score;stars;gameTimeSec;wavesDone;towers;maxTowerLvl;leakedDamage;errors;firstError\n");

            var entry = TestReflection.GetStaticField(typeof(GameEntryPoint), "_instance");
            var wrapper = (MonoBehaviourWrapper)TestReflection.GetField(entry, "_monoBehaviourWrapper");

            TestPrefs.Clear();
            yield return BootToMainMenu(entry, wrapper);

            var config = Resources.Load<ProjectConfig>("ProjectConfig");
            var (from, to) = LevelRange(config.Levels.Length);
            var profiles = (Environment.GetEnvironmentVariable("TMTD_PROFILES") ?? "GunOnly,Mixed").Split(',');
            var failures = new List<string>();

            foreach (var profile in profiles)
            {
                for (int levelIndex = from; levelIndex <= to; levelIndex++)
                {
                    if (config.Levels[levelIndex].LevelConfig.IsTutorial)
                        continue;

                    var run = new LevelRun(profile, levelIndex);
                    yield return PlayLevel(entry, wrapper, config, run);

                    File.AppendAllText(csvPath, run.ToCsv() + "\n");
                    Debug.Log("[AUTOPLAY] " + run.ToCsv());

                    if (run.Errors.Count > 0 || run.Result == "TIMEOUT" || run.Result == "STUCK" || run.Result == "NOT_LOADED")
                        failures.Add($"{profile} level {levelIndex + 1}: {run.Result}, {run.Errors.FirstOrDefault()}");

                    Time.timeScale = 1f;
                    yield return null;
                }
            }

            Application.logMessageReceived -= CollectError;
            Assert.IsEmpty(failures, $"Results: {csvPath}\n" + string.Join("\n", failures));
        }

        private void CollectError(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                _errors.Add(message.Replace("\n", " ").Replace(";", ","));
        }

        private static (int from, int to) LevelRange(int levelsCount)
        {
            var range = Environment.GetEnvironmentVariable("TMTD_LEVELS");
            if (string.IsNullOrEmpty(range))
                return (1, levelsCount - 1);

            var parts = range.Split('-');
            return (int.Parse(parts[0]) - 1, int.Parse(parts[1]) - 1);
        }

        private IEnumerator BootToMainMenu(object entry, MonoBehaviourWrapper wrapper)
        {
            // The test scene is active at play start, so GameEntryPoint does not autostart. Boot is scene 0 in a real build.
            yield return SceneManager.LoadSceneAsync(Scenes.Boot);

            float start = Time.realtimeSinceStartup;
            while (!(bool)TestReflection.GetField(entry, "_isDataLoaded"))
            {
                Assert.Less(Time.realtimeSinceStartup - start, 60f, "player data did not load");
                yield return null;
            }

            wrapper.StartCoroutine((IEnumerator)TestReflection.Invoke(entry, "LoadAndStartMainMenu", new object[] { null }));
            start = Time.realtimeSinceStartup;
            while (Object.FindFirstObjectByType<MainMenuEntryPoint>() == null || Time.realtimeSinceStartup - start < 3f)
            {
                Assert.Less(Time.realtimeSinceStartup - start, 120f, "main menu did not load");
                yield return null;
            }
            Assert.IsEmpty(_errors, "errors while loading the main menu");
        }

        private IEnumerator PlayLevel(object entry, MonoBehaviourWrapper wrapper, ProjectConfig config, LevelRun run)
        {
            int errorsBefore = _errors.Count;
            wrapper.StartCoroutine((IEnumerator)TestReflection.Invoke(entry, "LoadAndStartGameplay", new GameplayEnterParams(run.LevelIndex)));

            GameplayEntryPoint entryPoint = null;
            float loadStart = Time.realtimeSinceStartup;
            while (entryPoint == null)
            {
                var found = Object.FindFirstObjectByType<GameplayEntryPoint>();
                if (found != null && found != _lastEntryPoint && TestReflection.GetField(found, "_gameStateMachine") != null)
                    entryPoint = found;
                else if (Time.realtimeSinceStartup - loadStart > 60f)
                {
                    run.Result = "NOT_LOADED";
                    yield break;
                }
                yield return null;
            }
            _lastEntryPoint = entryPoint;

            var container = (DiContainer)TestReflection.GetField(entry, "_cashedSceneContainer");
            var bot = new TowerBot(config, container, Object.FindFirstObjectByType<Level>(), run.Profile == "GunOnly" ? new[] { TowerType.Gun } : MixedTowers);
            run.Begin(bot, _errors);
            var stateMachine = TestReflection.GetField(entryPoint, "_gameStateMachine");

            float nextAction = 0f;
            while (true)
            {
                var state = TestReflection.GetField(stateMachine, "_currentState");
                if (state is WinGameState) { run.Result = "WIN"; break; }
                if (state is LoseGameState) { run.Result = "LOSE"; break; }
                if (run.GameTime > LEVEL_TIMEOUT_GAME_SECONDS) { run.Result = "TIMEOUT"; break; }

                if (Time.timeScale == 0f)
                {
                    // Paused outside Win/Lose: popup or exception soft-lock
                    float pausedAt = Time.realtimeSinceStartup;
                    while (Time.timeScale == 0f && Time.realtimeSinceStartup - pausedAt < 3f)
                        yield return null;
                    if (Time.timeScale == 0f && !(TestReflection.GetField(stateMachine, "_currentState") is WinGameState || TestReflection.GetField(stateMachine, "_currentState") is LoseGameState))
                    {
                        run.Result = "STUCK";
                        break;
                    }
                    continue;
                }

                Time.timeScale = GAME_SPEED;
                run.GameTime += Time.deltaTime;

                if (run.GameTime >= nextAction)
                {
                    nextAction = run.GameTime + BOT_ACTION_INTERVAL;
                    bot.Act();
                }
                yield return null;
            }

            run.End(_errors.Skip(errorsBefore).ToList());
        }

        /// <summary>Greedy bot: builds on free cells covering the most path, merges only when cells run out, never sells.</summary>
        private class TowerBot
        {
            private readonly ProjectConfig _config;
            private readonly TowerFactory _factory;
            private readonly PlayerBuildingCurrencyProxy _currency;
            private readonly TowerType[] _types;
            private readonly List<Vector2> _slots;
            private readonly List<(Vector2 a, Vector2 b)> _segments = new List<(Vector2, Vector2)>();
            private int _rotation;

            public Level Level { get; }
            public DiContainer Container { get; }
            public int Placed { get; private set; }
            public int MaxTowerLevel { get; private set; } = 1;
            public string SlotsError { get; }

            public TowerBot(ProjectConfig config, DiContainer container, Level level, TowerType[] types)
            {
                _config = config;
                Container = container;
                Level = level;
                _types = types;
                _factory = container.Resolve<TowerFactory>();
                _currency = container.Resolve<PlayerBuildingCurrencyProxy>();
                var map = container.Resolve<MapCoordinator>();

                foreach (var path in level.Paths)
                {
                    var points = path.PathPoints.Select(x => (Vector2)x.position).Prepend((Vector2)path.EnemySpawnPosition.position).ToList();
                    for (int i = 0; i < points.Count - 1; i++)
                        _segments.Add((points[i], points[i + 1]));
                }

                List<Vector2> corners;
                try { corners = map.GetAllTowerPlaceTileWorldPositions(); }
                catch (Exception e) { SlotsError = "NO BUILD SLOTS: " + e.Message; corners = new List<Vector2>(); }

                var samples = SamplePath(0.1f);
                _slots = corners
                    .Select(c => map.GetCellCenterPosition(TilemapType.Base, c + new Vector2(0.05f, 0.05f)))
                    .Where(c => map.CanPlaceTower(c)).Distinct()
                    .OrderByDescending(c => samples.Count(p => Vector2.Distance(p, c) <= SLOT_COVERAGE_RADIUS))
                    .ThenBy(DistanceToPath)
                    .ToList();
            }

            public void Act()
            {
                var towers = Object.FindObjectsByType<TowerObject>(FindObjectsSortMode.None).ToList();
                var free = _slots.Where(slot => towers.All(t => Vector2.Distance(t.transform.position, slot) > 0.3f)).ToList();

                if (free.Count > 0)
                {
                    var type = _types[_rotation % _types.Length];
                    int cost = _factory.GetCreateCost(type);
                    if (_currency.BuildingCurrency.CurrentValue < cost)
                        return;

                    _factory.Create(type, free[0], 1);
                    _currency.BuildingCurrency.Value -= cost;
                    Placed++;
                    _rotation++;
                    return;
                }

                var pair = towers.GroupBy(t => (t.Type, t.Level)).Where(g => g.Count() >= 2).Select(g => g.ToList())
                    .Where(g => !Generation(g[0].Type).IsLastInGeneration(g[0].Level))
                    .OrderBy(g => g[0].Level).FirstOrDefault();
                if (pair == null)
                    return;

                var removed = pair.OrderByDescending(t => DistanceToPath(t.transform.position)).First();
                var kept = pair.First(t => t != removed);
                MergeHandler.TryMerge(Generation(kept.Type), removed, kept);
                MaxTowerLevel = Mathf.Max(MaxTowerLevel, kept.Level + 1);
            }

            private TowerGenerationConfig Generation(TowerType type) => _config.TowerGenerations.First(x => x.TowersType == type);

            private List<Vector2> SamplePath(float step)
            {
                var samples = new List<Vector2>();
                foreach (var (a, b) in _segments)
                {
                    int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / step));
                    for (int i = 0; i <= count; i++)
                        samples.Add(Vector2.Lerp(a, b, i / (float)count));
                }
                return samples;
            }

            private float DistanceToPath(Vector2 point) => _segments.Min(s =>
            {
                var ab = s.b - s.a;
                float t = Mathf.Clamp01(Vector2.Dot(point - s.a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
                return Vector2.Distance(point, s.a + ab * t);
            });
        }

        private class LevelRun
        {
            public string Profile { get; }
            public int LevelIndex { get; }
            public string Result = "TIMEOUT";
            public float GameTime;
            public List<string> Errors = new List<string>();

            private TowerBot _bot;
            private PlayerHealthProxy _health;
            private IScoreService _score;
            private IWaveSpawnerService[] _spawners;
            private int _leaked;
            private int _waveEvents;

            public LevelRun(string profile, int levelIndex)
            {
                Profile = profile;
                LevelIndex = levelIndex;
            }

            public void Begin(TowerBot bot, List<string> errors)
            {
                _bot = bot;
                _health = bot.Container.Resolve<PlayerHealthProxy>();
                _score = bot.Container.Resolve<IScoreService>();
                _spawners = bot.Container.Resolve<IWaveSpawnerService[]>();
                _health.Health.Pairwise().Subscribe(p => { if (p.Current < p.Previous) _leaked += p.Previous - p.Current; });
                foreach (var spawner in _spawners)
                    spawner.OnWaveCompleted += () => _waveEvents++;
                if (bot.SlotsError != null)
                    errors.Add(bot.SlotsError);
            }

            public void End(List<string> errors)
            {
                Errors = errors;
                if (Result != "WIN")
                    _score.CalculateScore();
            }

            public string ToCsv()
            {
                if (_bot == null)
                    return $"{Profile};{LevelIndex + 1};;;{Result};;;;;;;;;;;;{Errors.Count};{Errors.FirstOrDefault()}";

                var config = _bot.Level.LevelConfig;
                int score = _score.Score;
                int stars = Result != "WIN" ? 0 : score >= config.ScoreForThreeStars ? 3 : score >= config.ScoreForTwoStars ? 2 : score >= config.ScoreForOneStar ? 1 : 0;
                string firstError = Errors.FirstOrDefault() ?? string.Empty;
                return string.Join(";", Profile, LevelIndex + 1, _bot.Level.Paths.Length, _spawners[0].WavesCount, Result,
                    _health.Health.CurrentValue, config.InitialHealth, _bot.Container.Resolve<PlayerBuildingCurrencyProxy>().BuildingCurrency.CurrentValue,
                    config.InitialBuildingCurrency, score, stars, GameTime.ToString("F0"), _waveEvents / Mathf.Max(1, _spawners.Length),
                    _bot.Placed, _bot.MaxTowerLevel, _leaked, Errors.Count, firstError.Substring(0, Math.Min(200, firstError.Length)));
            }
        }
    }
}
#endif
