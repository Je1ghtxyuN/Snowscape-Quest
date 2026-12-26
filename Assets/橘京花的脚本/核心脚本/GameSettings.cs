using UnityEngine;
using System.Collections.Generic;

public enum DifficultyLevel { Easy, Normal, Hard, Endless }

public class GameSettings : MonoBehaviour
{
    public static GameSettings Instance { get; private set; }
    [Header("当前难度")]
    public DifficultyLevel currentDifficulty = DifficultyLevel.Normal;
    [Header("各难度的回合目标")]
    public List<GameRoundManager.RoundData> easyRounds;
    public List<GameRoundManager.RoundData> normalRounds;
    public List<GameRoundManager.RoundData> hardRounds;
    [Header("无尽模式")]
    [Min(1)] public int endlessBaseEnemyCount = 4;
    [Min(0)] public float endlessGrowthFactor = 2f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public List<GameRoundManager.RoundData> GetRoundsForCurrentDifficulty()
    {
        switch (currentDifficulty)
        {
            case DifficultyLevel.Easy: return easyRounds;
            case DifficultyLevel.Normal: return normalRounds;
            case DifficultyLevel.Hard: return hardRounds;
            default: return null;
        }
    }
}
