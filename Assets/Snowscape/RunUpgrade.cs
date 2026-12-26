using System;
using System.Collections.Generic;

/// <summary>一张可展示、不可修改的本局升级。Level 为选中后的等级，临时效果不占用永久等级。</summary>
public sealed class RunUpgrade
{
    public string Id { get; }
    public string Category { get; }
    public string Title { get; }
    public string Description { get; }
    public int Level { get; }
    public int MaxLevel { get; }
    public bool Temporary { get; }

    public RunUpgrade(string id, string category, string title, string description, int maxLevel = 1,
        int level = 1, bool temporary = false)
    {
        Id = id;
        Category = category;
        Title = title;
        Description = description;
        MaxLevel = maxLevel;
        Level = level;
        Temporary = temporary;
    }
}

/// <summary>与场景及 Unity 的全局随机数分开，粒子、敌人巡逻和音效不会改变同种子的发牌结果。</summary>
public sealed class UpgradeDeck
{
    private static readonly RunUpgrade[] Cards =
    {
        new RunUpgrade("DAMAGE", "武器", "坚冰", "雪球与冰剑伤害增加基础值的 25%", 4),
        new RunUpgrade("BURST", "武器", "霜爆", "雪球命中时对附近敌人造成 35% 溅射伤害", 2),
        new RunUpgrade("RHYTHM", "武器", "三连星", "每第 3 次雪球命中造成双倍伤害"),
        new RunUpgrade("SWORD", "武器", "寒冰剑", "解锁近战和格挡，按右手 B 切换"),
        new RunUpgrade("RIPOSTE", "武器", "冰棱反击", "用剑挡下雪球时恢复 5 点生命", 2),
        new RunUpgrade("PET_MULTI", "精灵", "星群", "精灵每次多发射一枚追踪弹", 2),
        new RunUpgrade("PET_RATE", "精灵", "疾风", "精灵射速增加基础值的 25%", 3),
        new RunUpgrade("PET_DMG", "精灵", "星火", "精灵伤害增加基础值的 30%", 4),
        new RunUpgrade("PET_ECHO", "精灵", "共鸣", "雪球命中后的 4 秒内精灵射速翻倍"),
        new RunUpgrade("VITALITY", "守护", "雪松", "生命上限增加 20，立即恢复 20 点", 4),
        new RunUpgrade("GUARD", "守护", "厚绒", "每次受到的伤害减少 10%", 3),
        new RunUpgrade("MEND", "守护", "回春", "每击败一名目标恢复 3 点生命", 3),
        new RunUpgrade("SPEED", "探索", "轻步", "移动速度增加基础值的 10%", 2),
        new RunUpgrade("MAGNET", "探索", "引力", "冰晶吸附距离增加 3 米，额外恢复 5 点", 2),
        new RunUpgrade("HEAL", "补给", "热茶", "立刻恢复 40 点生命", temporary: true),
        new RunUpgrade("FOCUS", "补给", "聚力", "下回合雪球和冰剑伤害额外提升 60%", temporary: true),
        new RunUpgrade("SHELTER", "补给", "雪障", "抵挡下回合的前 3 次伤害", temporary: true),
        new RunUpgrade("BOND", "补给", "同心", "下回合精灵伤害翻倍", temporary: true)
    };

    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private readonly Random random;
    public UpgradeDeck(int seed) => random = new Random(seed);
    public int Level(string id) => levels.TryGetValue(id, out int level) ? level : 0;

    public List<RunUpgrade> Draw(Predicate<string> available, IReadOnlyList<RunUpgrade> avoid = null)
    {
        var pool = new List<RunUpgrade>();
        foreach (var card in Cards)
        {
            if (Level(card.Id) >= card.MaxLevel || !available(card.Id)) continue;
            if (card.Id == "RIPOSTE" && Level("SWORD") == 0) continue;
            if (card.Id == "PET_ECHO" && Level("PET_MULTI") + Level("PET_RATE") + Level("PET_DMG") == 0) continue;
            pool.Add(card);
        }

        var hand = new List<RunUpgrade>(3);
        while (hand.Count < 3 && pool.Count > 0)
        {
            // 重抽优先全新卡，随后优先不同流派。补给只占一个候选位，除非常驻升级已满。
            int best = -1;
            var candidates = new List<int>();
            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                int score = item.Temporary && hand.Count < 2 ? 0 : 1;
                if (!hand.Exists(c => c.Category == item.Category)) score += 2;
                if (avoid != null)
                {
                    bool repeated = false;
                    foreach (var old in avoid) if (old.Id == item.Id) repeated = true;
                    if (!repeated) score += 4;
                }
                if (score > best) { candidates.Clear(); best = score; }
                if (score == best) candidates.Add(i);
            }
            int chosen = candidates[random.Next(candidates.Count)];
            var c = pool[chosen];
            hand.Add(new RunUpgrade(c.Id, c.Category, c.Title, c.Description, c.MaxLevel,
                Level(c.Id) + 1, c.Temporary));
            pool.RemoveAt(chosen);
        }
        return hand;
    }

    public void Record(RunUpgrade card)
    {
        if (!card.Temporary) levels[card.Id] = card.Level;
    }
}
