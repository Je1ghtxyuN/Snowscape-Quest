using System;
using System.Collections.Generic;
using UnityEngine;

public class GameRoundManager : MonoBehaviour
{
    public static GameRoundManager Instance { get; private set; }

    [Serializable]
    public struct RoundData
    {
        public string roundName;
        public int enemyCount;
    }

    [Header("场景引用")]
    public AdvancedSnowmanManager spawner;
    public UpgradeUIManager upgradeUI;
    public GameInfoUI gameInfoUI;
    public GameObject startWall;
    [Range(0, 5)] public int extraSpawnCount = 2;
    [Min(0f)] public float tutorialDuration = 43f;
    [Tooltip("0 为每局随机，非零可重现升级池的随机序列。")]
    public int upgradeSeed;
    [Header("本局状态")]
    public int currentRoundIndex = -1;
    public int enemiesAlive;
    public bool isGameComplete;

    private enum Phase { Waiting, Fighting, Choosing, Ended }
    private Phase phase;
    private UpgradeDeck deck;
    private List<RoundData> rounds;
    private List<RunUpgrade> choices = new List<RunUpgrade>();
    private string roundTitle;
    private int crystals;
    private int lastChoiceFrame = -1;
    private PlayerUpgradeHandler player;

    public bool IsFighting => phase == Phase.Fighting;
    public bool IsWaiting => phase == Phase.Waiting;
    public bool IsChoosingUpgrade => phase == Phase.Choosing;
    public bool HasEnded => phase == Phase.Ended;
    public bool SpawnFailed { get; private set; }
    public float IntroSecondsRemaining { get; private set; }
    public DifficultyLevel Difficulty { get; private set; }
    public int TotalKills { get; private set; }
    public int RerollsRemaining { get; private set; } = 1;
    public IReadOnlyList<RunUpgrade> Choices => choices;
    public int RunSeed { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        currentRoundIndex = -1;
        enemiesAlive = 0;
        isGameComplete = false;
        IntroSecondsRemaining = Mathf.Max(0f, tutorialDuration);
        RunSeed = upgradeSeed != 0 ? upgradeSeed : Guid.NewGuid().GetHashCode();
        deck = new UpgradeDeck(RunSeed);
    }

    private void Start()
    {
        if (!spawner) spawner = FindObjectOfType<AdvancedSnowmanManager>();
        if (!upgradeUI) upgradeUI = FindObjectOfType<UpgradeUIManager>(true);
        if (!gameInfoUI) gameInfoUI = FindObjectOfType<GameInfoUI>(true);
        player = PlayerUpgradeHandler.Instance;
        var settings = GameSettings.Instance;
        Difficulty = settings ? settings.currentDifficulty : DifficultyLevel.Endless;
        if (Difficulty != DifficultyLevel.Endless)
        {
            rounds = settings.GetRoundsForCurrentDifficulty();
            if (rounds == null || rounds.Count == 0)
                rounds = new List<RoundData> { new RoundData { enemyCount = 4 } };
        }

        if (startWall) startWall.SetActive(true);
        if (PetVoiceSystem.Instance && IntroSecondsRemaining > 0f)
        {
            PetVoiceSystem.Instance.PlayVoice("Start", 1f);
            PetVoiceSystem.Instance.PlayVoice("Tutorial_Move", 1.5f);
            PetVoiceSystem.Instance.PlayVoice("Tutorial_Look", 1f);
        }
        else IntroSecondsRemaining = 0f;
    }

    private void Update()
    {
        if (!IsWaiting || Time.timeScale <= 0f) return;
        IntroSecondsRemaining = Mathf.Max(0f, IntroSecondsRemaining - Time.deltaTime);
        if (IntroSecondsRemaining <= 0f) BeginRound();
    }

    public void SkipIntro()
    {
        if (!IsWaiting) return;
        IntroSecondsRemaining = 0f;
        if (PetVoiceSystem.Instance) PetVoiceSystem.Instance.StopQueue();
        BeginRound();
    }

    private void BeginRound()
    {
        if (HasEnded) return;
        if (startWall) startWall.SetActive(false);
        currentRoundIndex++;
        phase = Phase.Fighting;
        if (Difficulty == DifficultyLevel.Endless)
        {
            var settings = GameSettings.Instance;
            int start = settings ? settings.endlessBaseEnemyCount : 4;
            float growth = settings ? settings.endlessGrowthFactor : 2f;
            enemiesAlive = Mathf.Clamp(Mathf.FloorToInt(start + currentRoundIndex * Mathf.Max(0f, growth)), 1, 60);
            roundTitle = $"无尽 | 第 {currentRoundIndex + 1} 波";
        }
        else
        {
            var data = rounds[currentRoundIndex];
            enemiesAlive = Mathf.Max(1, data.enemyCount);
            roundTitle = $"第 {currentRoundIndex + 1} / {rounds.Count} 波";
            if (!string.IsNullOrWhiteSpace(data.roundName) && !int.TryParse(data.roundName, out _))
                roundTitle += " | " + (data.roundName == "Tutorial" ? "初雪" : data.roundName);
        }
        if (gameInfoUI) gameInfoUI.UpdateInfo(roundTitle, enemiesAlive);
        // 必须先进入战斗状态，生成器可以在本次调用内报告配置或落点失败。
        if (spawner) spawner.SpawnEnemies(enemiesAlive + Mathf.Clamp(extraSpawnCount, 0, 5));
        else OnSpawnFailed();
    }

    public void OnSpawnFailed()
    {
        if (!IsFighting) return;
        SpawnFailed = true;
        EndRun(false);
    }

    public void OnEnemyKilled()
    {
        if (!IsFighting || enemiesAlive <= 0) return;
        TotalKills++;
        enemiesAlive--;
        if (player) player.OnKill();
        if (gameInfoUI) gameInfoUI.UpdateInfo(roundTitle, enemiesAlive);
        if (enemiesAlive > 0) return;

        if (Difficulty != DifficultyLevel.Endless && currentRoundIndex + 1 >= rounds.Count)
        {
            EndRun(true);
            return;
        }
        phase = Phase.Choosing;
        ClearCombat();
        if (player) player.ExpireWaveBonuses();
        if (upgradeUI && player)
        {
            choices = deck.Draw(player.CanOffer);
            if (choices.Count > 0)
            {
                upgradeUI.ShowUpgradePanel();
                return;
            }
        }
        FinishUpgrade();
    }

    public void OnCrystalCollected()
    {
        if (!IsFighting) return;
        if (++crystals % 4 == 0) RerollsRemaining = Mathf.Min(3, RerollsRemaining + 1);
    }

    public bool TryReroll()
    {
        if (!IsChoosingUpgrade || RerollsRemaining < 1 || !player || lastChoiceFrame == Time.frameCount) return false;
        var draw = deck.Draw(player.CanOffer, choices);
        if (!draw.Exists(c => !choices.Exists(previous => previous.Id == c.Id))) return false;
        lastChoiceFrame = Time.frameCount;
        choices = draw;
        RerollsRemaining--;
        return true;
    }

    public bool TryChooseUpgrade(int index)
    {
        if (!IsChoosingUpgrade || !player || index < 0 || index >= choices.Count ||
            lastChoiceFrame == Time.frameCount) return false;
        RunUpgrade choice = choices[index];
        if (!player.Apply(choice)) return false;
        lastChoiceFrame = Time.frameCount;
        deck.Record(choice);
        FinishUpgrade();
        return true;
    }

    public void FinishUpgrade()
    {
        if (!IsChoosingUpgrade) return;
        choices.Clear();
        if (upgradeUI) upgradeUI.HideUpgradePanel();
        BeginRound();
    }

    public void EndRun(bool victory)
    {
        if (HasEnded) return;
        phase = Phase.Ended;
        isGameComplete = victory; // 城堡只对胜利者开放。
        choices.Clear();
        if (startWall) startWall.SetActive(false);
        ClearCombat();
        if (gameInfoUI) gameInfoUI.UpdateInfo(victory ? "城门已解锁" : "本局结束", enemiesAlive);
        if (PetVoiceSystem.Instance)
        {
            PetVoiceSystem.Instance.StopQueue();
            if (!SpawnFailed) PetVoiceSystem.Instance.PlayVoice(victory ? "Level_Complete" : "Game_Over");
        }
        if (upgradeUI) upgradeUI.ShowResult(victory);
    }

    private void ClearCombat()
    {
        if (spawner) spawner.ClearAllSnowmen();
        // 时间即将暂停，清掉残留投射物，避免下一波恢复时造成伤害。
        foreach (var ball in FindObjectsOfType<SnowballCollision>()) ball.Despawn();
        foreach (var shot in FindObjectsOfType<PetProjectile>()) Destroy(shot.gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
