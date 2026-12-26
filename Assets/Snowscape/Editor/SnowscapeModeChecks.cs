using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Group = ExperimentVisualControl.ExperimentGroup;

// Optional coverage beyond the normal run. Change experiment groups in Play Mode only.
internal static class SnowscapeModeChecks
{
    private static readonly DifficultyLevel[] modes = { DifficultyLevel.Easy, DifficultyLevel.Hard, DifficultyLevel.Endless };
    private static readonly Group[] groups = { Group.GroupA_FullExperience, Group.GroupB_NoVisuals, Group.GroupC_NoWaterEnv };
    private enum Stage { Home, Intro, Combat, Return }
    private static Stage stage;
    private static int next, testedWave;

    private static void Require(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException($"{modes[next]}: {reason}");
    }

    private static void SelectGroup(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= SelectGroup;
        if (ExperimentVisualControl.Instance) ExperimentVisualControl.Instance.currentGroup = groups[next];
    }

    internal static bool Tick()
    {
        var game = GameRoundManager.Instance;
        switch (stage)
        {
            case Stage.Home:
                if (!SnowMenu.Get().Ready) return false;
                SceneManager.sceneLoaded += SelectGroup;
                Object.FindObjectOfType<MainMenuController>(true).SelectDifficultyAndStart((int)modes[next]);
                stage = Stage.Intro;
                break;
            case Stage.Intro:
                if (!game || !game.IsWaiting || !SnowMenu.Get().Ready) return false;
                Require(game.Difficulty == modes[next] && game.TotalKills == 0, "incorrect difficulty or stale run.");
                Require(ExperimentVisualControl.Instance.currentGroup == groups[next], "wrong experiment group.");
                game.SkipIntro();
                testedWave = -1;
                stage = Stage.Combat;
                break;
            case Stage.Combat:
                Require(game && !game.SpawnFailed, "spawn failed.");
                bool endless = game.Difficulty == DifficultyLevel.Endless;
                if (game.HasEnded)
                {
                    if (!SnowMenu.Get().Ready) return false;
                    Require(game.isGameComplete != endless, "unexpected result.");
                    Require(game.TotalKills == (endless ? 10 : game.Difficulty == DifficultyLevel.Easy ? 4 : 60),
                        $"wrong kill count {game.TotalKills}.");
                    Debug.Log($"[Snowscape] PASS {game.Difficulty}, wave {game.currentRoundIndex + 1}, " +
                              $"{game.TotalKills} credited kills, group {groups[next]}.");
                    SnowMenu.Get().Load("主菜单");
                    stage = Stage.Return;
                    return false;
                }
                if (game.IsChoosingUpgrade)
                {
                    if (SnowMenu.Get().Ready)
                        Require(game.Choices.Count == 3 && game.TryChooseUpgrade(0), "missing or invalid upgrade.");
                    return false;
                }
                if (SnowMenu.BlocksGameplay || game.spawner.LiveCount == 0) return false;
                if (testedWave < 0)
                {
                    var settings = ExperimentVisualControl.Instance;
                    bool water = settings.ShouldEnableWaterEnvironment();
                    var env = Object.FindObjectOfType<ExperimentEnvironmentManager>();
                    Require(env && env.objectsToDisable.Count > 0 &&
                        env.objectsToDisable.TrueForAll(o => o && o.activeSelf == water), "wrong water visibility.");
                    bool depth = Camera.main.GetUniversalAdditionalCameraData().requiresDepthTexture;
                    Require(!water || depth, "water lacks a depth texture.");
                    Debug.Log($"[Snowscape] {groups[next]} water={water} depth={depth}");
                }
                if (game.currentRoundIndex == testedWave) return false;
                testedWave = game.currentRoundIndex;
                if (endless && testedWave == 2)
                {
                    Require(game.enemiesAlive == 8 && game.TotalKills == 10, "endless growth failed.");
                    game.EndRun(false);
                    return false;
                }
                // Normal difficulty already verifies deaths on every spawned actor. Fast-forward
                // the remaining quotas here after one real spawn per wave.
                int count = game.enemiesAlive;
                Require(count > 0 && count <= 60, "invalid quota.");
                for (int i = 0; i < count; i++) game.OnEnemyKilled();
                Require(game.HasEnded || game.IsChoosingUpgrade, "no transition after wave.");
                break;
            case Stage.Return:
                if (game || SceneManager.GetActiveScene().name != "主菜单" || !SnowMenu.Get().Ready) return false;
                Require(Time.timeScale == 1f && SnowMenu.Get().Page == SnowMenu.Screen.Home, "menu did not recover.");
                if (++next == modes.Length) return true;
                stage = Stage.Home;
                break;
        }
        return false;
    }
}
