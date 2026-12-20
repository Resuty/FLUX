namespace FluxSwarm
{
    internal enum FluxLanguage { Chinese, Japanese, English }

    internal static class FluxText
    {
        public static FluxLanguage Current { get; set; } = FluxLanguage.Japanese;

        public static string T(string zh, string ja, string en)
        {
            switch (Current)
            {
                case FluxLanguage.Chinese: return zh;
                case FluxLanguage.English: return en;
                default: return ja;
            }
        }

        // RunCard の定義順を保つ。中国語はシミュレーション側の文言を使う。
        static readonly (string JaName, string EnName, string JaEffect, string EnEffect)[] Cards =
            new (string, string, string, string)[RunCards.Count]
        {
            // 反射
            ("完全弾性", "Perfect Rebound",
                "反射時に壁に垂直な方向の速度を100%維持",
                "Rebounds retain 100% of speed perpendicular to the wall."),
            ("勢いの蓄積", "Momentum",
                "反射1回につき次の一撃のダメージ+25%（最大2回）",
                "Next hit gains 25% damage per rebound (max 2 rebounds)."),
            ("反射衝撃波", "Impact Wave",
                "壁に当たると半径120以内の敵に5ダメージ",
                "Wall impacts deal 5 damage within a radius of 120."),

            // 壁への固定
            ("力溜め", "Charge",
                "壁刺し中に2秒間溜め、呼び戻し時の初速が最大50%上昇",
                "Pinned blades charge for 2s, gaining up to 50% recall speed."),
            ("余震", "Aftershock",
                "壁から剣を引き抜くと半径120以内の敵に5ダメージ",
                "Pulling blades free deals 5 damage within a radius of 120."),
            ("共鳴", "Resonance",
                "同時に呼び戻した剣の割合に応じて初撃の威力が最大100%上昇",
                "First hit gains up to 100% damage based on the fraction recalled."),

            // 炎
            ("発火", "Ignite",
                "貫通で燃焼を1段階付与。3秒間、0.5秒ごとに1ダメージ",
                "Piercing adds a Burn stack for 3s, dealing 1 damage every 0.5s."),
            ("烈火", "Blaze",
                "燃焼1段階あたりのダメージが2に上昇",
                "Each Burn stack now deals 2 damage per tick."),
            ("延焼", "Wildfire",
                "燃焼中の敵が倒れると半径190以内の敵に延焼",
                "Burning enemies spread Burn within 190 on death."),
            ("爆燃", "Detonation",
                "燃焼が5段階に達すると爆発し、半径150以内に12ダメージ",
                "At 5 Burn stacks, explode for 12 damage in a radius of 150."),

            // 氷
            ("霜", "Frost",
                "移動と攻撃を遅らせ、霜7段階で凍結、8段階で粉砕",
                "Slows and delays attacks. Freeze at 7 stacks, shatter at 8."),
            ("極寒", "Deep Freeze",
                "霜5段階で凍結、6段階で粉砕",
                "Freeze at 5 Frost stacks and shatter at 6."),
            ("氷爆", "Ice Burst",
                "粉砕時、半径190以内の他の敵に10ダメージ",
                "Shattering deals 10 damage to other enemies within 190."),
            ("脆化", "Brittle",
                "凍結中の敵への貫通による物理ダメージ+75%",
                "Piercing deals 75% more physical damage to frozen enemies."),

            // 雷
            ("放電", "Discharge",
                "貫通時、雷が距離185以内の敵へ最大2回連鎖",
                "Piercing chains lightning to up to 2 foes (185 range per jump)."),
            ("高電圧", "High Voltage",
                "雷のダメージが2から4に上昇",
                "Lightning damage increases from 2 to 4 per hit."),
            ("超伝導", "Superconductor",
                "雷の連鎖回数が最大2回増える",
                "Lightning can jump up to 2 additional times."),
            ("アーク放電", "Long Arc",
                "雷の連鎖距離が330に伸びる",
                "Lightning jump range increases to 330."),

            // 物理
            ("増殖", "Replication",
                "レベルごとに独立して飛ぶ剣が" + RunCards.Extra + "本増える",
                "Gain " + RunCards.Extra + " independently moving blades per level."),
            ("研磨", "Honing",
                "レベルごとに貫通ダメージ+25%",
                "+25% piercing damage per level."),
            ("超速", "Overdrive",
                "レベルごとに速度上限+" + RunCards.SpeedStep,
                "+" + RunCards.SpeedStep + " maximum speed per level."),
            ("引力強化", "Strong Pull",
                "レベルごとに引力+25%",
                "+25% pull strength per level."),
            ("斥力強化", "Strong Push",
                "レベルごとに斥力+25%",
                "+25% push strength per level."),
            ("角運動量保存", "Angular Momentum",
                "レベルごとに接線方向の抵抗を25%軽減",
                "Reduces tangential drag by 25% per level."),

            // 組み合わせ
            ("熱衝撃", "Thermal Shock",
                "粉砕時に残りの燃焼ダメージを即座に与える",
                "Shattering instantly deals all remaining Burn damage."),
            ("プラズマ", "Plasma",
                "雷が燃焼中の敵から次の敵へ燃焼を広げる",
                "Lightning spreads Burn from burning enemies to the next target."),
            ("超伝導凍結", "Cryo Conduction",
                "雷が命中すると霜を1段階付与",
                "Lightning hits apply 1 Frost stack.")
        };

        public static string Name(RunCard c)
        {
            var card = Cards[(int)c];
            return T(RunCards.Name(c), card.JaName, card.EnName);
        }

        public static string Effect(RunCard c)
        {
            var card = Cards[(int)c];
            return T(RunCards.Effect(c), card.JaEffect, card.EnEffect);
        }

        public static string Category(RunCard c)
        {
            string zh = RunCards.Category(c);
            int i = (int)c;
            if (i < (int)RunCard.Charge) return T(zh, "反射", "Rebound");
            if (i < (int)RunCard.Ignite) return T(zh, "壁刺し", "Pin");
            if (i < (int)RunCard.Frost) return T(zh, "炎", "Fire");
            if (i < (int)RunCard.Discharge) return T(zh, "氷", "Ice");
            if (i < (int)RunCard.Growth) return T(zh, "雷", "Lightning");
            if (i < (int)RunCard.Thermal) return T(zh, "物理", "Physical");
            return T(zh, "連携", "Synergy");
        }

        public static string Requirement(RunCard c)
        {
            string zh = RunCards.Requirement(c);
            switch (c)
            {
                case RunCard.Elastic:
                case RunCard.Momentum:
                case RunCard.Shock:
                    return T(zh, "反射専用", "Rebound only");
                case RunCard.Charge:
                case RunCard.Aftershock:
                case RunCard.Resonance:
                    return T(zh, "壁刺し専用", "Pin only");
                case RunCard.Blaze:
                case RunCard.Spread:
                case RunCard.Detonate:
                    return T(zh, "発火が必要", "Requires Ignite");
                case RunCard.Deep:
                case RunCard.IceBurst:
                case RunCard.Brittle:
                    return T(zh, "霜が必要", "Requires Frost");
                case RunCard.Voltage:
                case RunCard.Conductor:
                case RunCard.Arc:
                    return T(zh, "放電が必要", "Requires Discharge");
                case RunCard.Thermal:
                    return T(zh, "発火 + 霜", "Ignite + Frost");
                case RunCard.Plasma:
                    return T(zh, "発火 + 放電", "Ignite + Discharge");
                case RunCard.Cryo:
                    return T(zh, "霜 + 放電", "Frost + Discharge");
                default:
                    return T(zh, "どの流派でも使用可能", "Works with any build");
            }
        }
    }
}
