using System;
using System.Collections.Generic;

namespace FluxSwarm
{
    public enum RunCard
    {
        Elastic, Momentum, Shock, Charge, Aftershock, Resonance,
        Ignite, Blaze, Spread, Detonate, Frost, Deep, IceBurst, Brittle,
        Discharge, Voltage, Conductor, Arc, Growth, Sharp, Speed, Pull, Push, Spin,
        Thermal, Plasma, Cryo
    }

    public static class RunCards
    {
        public const int Count = 27;
        public const int Extra = 6;
        public const int SpeedStep = 400;
        public const int MaxSwords = LabField.Count + Extra * 3;
        static readonly string[] names = {
            "完全弹性", "动能积蓄", "反射冲击", "蓄势", "余震", "共鸣",
            "点燃", "烈火", "引燃", "爆燃", "寒霜", "深寒", "冰爆", "易碎",
            "放电", "高压", "超导", "电弧", "增殖", "锐化", "超速", "强引力", "强斥力", "角动量保持",
            "热冲击", "等离子", "超导冻结"
        };
        static readonly string[] effects = {
            "反弹法向保速提高至100%", "每次反弹令下次命中增伤25%，最多2次", "撞墙对120范围造成5点伤害",
            "钉墙蓄力2秒，召回初速最高增加50%", "拔剑对120范围造成5点伤害", "召回首击按同批召回比例增伤，最高100%",
            "穿越叠加3秒灼烧，每半秒伤害1", "每层灼烧伤害提高至2", "燃烧目标死亡时向190范围传播火焰", "累积5层灼烧后引爆，范围伤害12",
            "减速并延迟攻击，第7层冻结，第8层湮灭", "第5层冻结，第6层湮灭", "湮灭对190范围其他目标造成10伤害", "冻结期间穿越物理伤害增加75%",
            "穿越向185范围内最多2个目标跳电", "每次闪电伤害由2提高至4", "闪电最多额外跳跃2次", "闪电跳跃距离增至330",
            "每级增加6把独立飞剑", "每级增加25%穿越伤害", "每级提高" + SpeedStep + "速度上限", "每级增加25%吸引力", "每级增加25%排斥力", "每级降低25%切向阻力",
            "湮灭时立即结算剩余灼烧", "闪电从燃烧目标传递灼烧", "闪电命中附加1层寒霜"
        };
        public static string Name(RunCard card) => names[(int)card];
        public static string Effect(RunCard card) => effects[(int)card];
        public static int Cap(RunCard card) => (int)card >= 18 && (int)card < 24 ? 3 : 1;
        public static string Category(RunCard card)
        {
            int i = (int)card;
            return i < 3 ? "反弹" : i < 6 ? "钉墙" : i < 10 ? "火" : i < 14 ? "冰" :
                i < 18 ? "电" : i < 24 ? "物理" : "联动";
        }
        public static string Requirement(RunCard card)
        {
            int i = (int)card;
            if (i < 3) return "反弹流派专属";
            if (i < 6) return "钉墙流派专属";
            if (i > 6 && i < 10) return "前置 · 点燃";
            if (i > 10 && i < 14) return "前置 · 寒霜";
            if (i > 14 && i < 18) return "前置 · 放电";
            if (card == RunCard.Thermal) return "点燃 + 寒霜";
            if (card == RunCard.Plasma) return "点燃 + 放电";
            if (card == RunCard.Cryo) return "寒霜 + 放电";
            return "可与其他体系混搭";
        }
    }

    // 選択前の構成は変更しない。候補はシード、壁の効果、これまでの選択順から決める。
    public sealed class RunDraft
    {
        readonly int[] levels;
        readonly bool campaign;
        public float SpeedLimit => (campaign ? 900f : LabField.Limit) + RunCards.SpeedStep * Level(RunCard.Speed);
        public int Seed { get; }
        public LabField.WallRule? Walls { get; }
        public IReadOnlyList<RunCard> Picks { get; }
        public IReadOnlyList<RunCard> Options { get; }
        public int Level(RunCard card) => levels[(int)card];
        public bool Has(RunCard card) => Level(card) > 0;

        public RunDraft(int seed, LabField.WallRule? walls = null)
            : this(seed, walls, Array.Empty<RunCard>(), !walls.HasValue) { }

        internal RunDraft WithWalls(LabField.WallRule walls)
        {
            var picks = new RunCard[Picks.Count];
            for (int i = 0; i < Picks.Count; i++) picks[i] = Picks[i];
            return new RunDraft(Seed, walls, picks, campaign);
        }

        RunDraft(int seed, LabField.WallRule? walls, RunCard[] picks, bool campaign)
        {
            if (walls.HasValue && walls != LabField.WallRule.Rebound && walls != LabField.WallRule.Pin)
                throw new ArgumentOutOfRangeException(nameof(walls));
            Seed = seed;
            this.campaign = campaign;
            Walls = walls;
            Picks = Array.AsReadOnly(picks);
            levels = new int[RunCards.Count];
            uint pool = walls.HasValue ? (uint)walls.Value : 2u;
            uint random = unchecked((uint)seed * 2654435761u + 0x9e3779b9u + pool * 1013904223u);
            foreach (RunCard card in picks)
            {
                levels[(int)card]++;
                random = unchecked((random ^ ((uint)card + 1u)) * 16777619u);
            }
            if (random == 0) random = 0x6d2b79f5u;
            var result = new List<RunCard>(3);
            if (picks.Length < RunBattle.RewardCount)
            {
                Draw(result, 0, ref random);
                Draw(result, 1, ref random);
                Draw(result, 2, ref random);
                // 抽選後に先頭だけを差し替え、残り2枚と乱数の進み方を保つ。
                if (campaign && picks.Length % 3 == 0 && Legal(RunCard.Speed) && !result.Contains(RunCard.Speed))
                    result[0] = RunCard.Speed;
            }
            Options = result.AsReadOnly();
        }

        public bool Legal(RunCard card)
        {
            int i = (int)card;
            if (i < 0 || i >= RunCards.Count || Picks.Count >= RunBattle.RewardCount || Level(card) >= RunCards.Cap(card)) return false;
            if (i < 3) return Walls == LabField.WallRule.Rebound;
            if (i < 6) return Walls == LabField.WallRule.Pin;
            if (i > 6 && i < 10) return Has(RunCard.Ignite);
            if (i > 10 && i < 14) return Has(RunCard.Frost);
            if (i > 14 && i < 18) return Has(RunCard.Discharge);
            if (card == RunCard.Thermal) return Has(RunCard.Ignite) && Has(RunCard.Frost);
            if (card == RunCard.Plasma) return Has(RunCard.Ignite) && Has(RunCard.Discharge);
            if (card == RunCard.Cryo) return Has(RunCard.Frost) && Has(RunCard.Discharge);
            return true;
        }

        static uint Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        int Weight(RunCard card)
        {
            int i = (int)card;
            if (i >= 24) return 5;
            if (Picks.Count < 5) return 2;
            if (Has(card)) return 4;
            if (i >= 6 && i < 18 && i != 6 && i != 10 && i != 14) return 4;
            return 2;
        }

        void Draw(List<RunCard> result, int group, ref uint random)
        {
            var pool = new List<RunCard>();
            for (int pass = 0; pass < 2 && pool.Count == 0; pass++)
            {
                for (int i = 0; i < RunCards.Count; i++)
                {
                    RunCard card = (RunCard)i;
                    int category = i >= 18 && i < 24 ? 0 : i >= 6 && i < 18 ? 1 : 2;
                    if (pass == 0 && category != group) continue;
                    if (!Legal(card) || result.Contains(card)) continue;
                    int weight = Weight(card);
                    for (int n = 0; n < weight; n++) pool.Add(card);
                }
            }
            if (pool.Count == 0) throw new InvalidOperationException("合法奖励不足");
            result.Add(pool[(int)(Next(ref random) % (uint)pool.Count)]);
        }

        public RunDraft Select(RunCard card)
        {
            bool offered = false;
            foreach (var item in Options) if (item == card) offered = true;
            if (!offered || !Legal(card)) return null;
            var picks = new RunCard[Picks.Count + 1];
            for (int i = 0; i < Picks.Count; i++) picks[i] = Picks[i];
            picks[Picks.Count] = card;
            return new RunDraft(Seed, Walls, picks, campaign);
        }
    }
}
