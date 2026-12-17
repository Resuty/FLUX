using static FluxSwarm.FluxText;
using UnityEngine;
using V = UnityEngine.Vector2;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed partial class RunView
    {
        static Color CardColor(RunCard card)
        {
            int i = (int)card;
            return i < 3 ? Aqua : i < 6 ? Amber : i < 10 ? Orange : i < 14 ? Ice :
                i < 18 ? Blue : i < 24 ? Aqua : Gold;
        }
        static void SplitEffect(ref string text, out string second)
        {
            second = "";
            int max = Current == FluxLanguage.English ? 36 : 18;
            if (text.Length <= max) return;
            int split = text.Length / 2;
            if (Current == FluxLanguage.English)
            {
                int before = text.LastIndexOf(' ', split);
                int after = text.IndexOf(' ', split);
                if (before > 0 && (after < 0 || split - before < after - split)) split = before;
                else if (after > 0) split = after;
            }
            else
            {
                int best = int.MaxValue;
                for (int i = 3; i < text.Length - 3; i++)
                {
                    int penalty = Mathf.Abs(text.Length / 2 - i);
                    if ("、。%，,）".IndexOf(text[i]) >= 0 || char.IsDigit(text[i-1])) continue;
                    if ("、。，,（".IndexOf(text[i-1]) >= 0 || text[i] == '（') penalty -= 5;
                    if (penalty < best) { best = penalty; split = i; }
                }
            }
            second = text.Substring(split).TrimStart();
            text = text.Substring(0, split).TrimEnd();
        }
        string SecondLine(RunCard card)
        {
            if (card == RunCard.Speed) return battle.Draft.SpeedLimit + " → " + (battle.Draft.SpeedLimit + RunCards.SpeedStep);
            if (card == RunCard.Growth) return battle.Swords.Count + " → " + (battle.Swords.Count + RunCards.Extra);
            if ((int)card >= 18 && (int)card < 24)
            {
                int level = battle.Draft.Level(card);
                string sign = card == RunCard.Spin ? "−" : "+";
                return sign + level * 25 + "% → " + sign + (level + 1) * 25 + "%";
            }
            return string.Empty;
        }
        void Button(Rect r, string text, bool primary = false, int size = 19)
        {
            bool hover = r.Contains(mouse);
            Color c = hover ? White : Aqua;
            Fill(r, primary ? c : hover ? Hex(0x103342) : Soft);
            Frame(r, primary || hover ? c : Rim, hover ? 1.8f : 1);
            if (hover && r.width > 215)
                Arrow(new V(r.xMax - 37, r.center.y), new V(r.xMax - 19, r.center.y), primary ? Ink : Aqua, 1.8f);
            Center(r, text, size, primary ? Ink : White, primary);
        }
        static void Rule(float x, float y, float width, Color c)
        {
            Line(new V(x, y), new V(x + width, y), c);
        }
        static void Crystal(V p, float s, Color c)
        {
            for (int i = 0; i < 6; i++)
            {
                V d = Rot(i * Mathf.PI / 3), n = Perp(d);
                Line(p, p + d * s, c, Mathf.Max(1, s * .065f));
                V a = p + d * s * .52f;
                Line(a, a + (d + n) * s * .23f, c, Mathf.Max(1, s * .045f));
                Line(a, a + (d - n) * s * .23f, c, Mathf.Max(1, s * .045f));
            }
            Diamond(p, s * .21f, White, true);
        }
        static void Bolt(V a, V b, Color c, float width)
        {
            V d = b - a, n = Perp(d) * .16f;
            V u = a + d * .36f + n, v = a + d * .63f - n;
            Line(a, u, c, width); Line(u, v, c, width); Line(v, b, c, width);
        }
        static void Flame(V p, float s, Color c)
        {
            V a = p + new V(-.56f, .27f) * s, b = p + new V(.52f, .32f) * s;
            Tri(a, b, p + new V(.12f, -1) * s, c);
            Tri(a, b, p + new V(0, .8f) * s, c);
            Tri(a, p + new V(-.62f, -.53f) * s, p + new V(.08f, .2f) * s, c);
            Tri(p + new V(-.24f, .37f) * s, p + new V(.25f, .37f) * s, p + new V(.1f, -.3f) * s, Gold);
        }
        static void WallGlyph(V p, float s, bool pin, Color c)
        {
            V wall = p + V.right * s * .66f;
            Line(wall - V.up * s, wall + V.up * s, c, Mathf.Max(1.5f, s * .065f));
            if (pin)
            {
                for (int j = -1; j <= 1; j++)
                {
                    V a = wall + V.up * (j * s * .66f) - V.right * s * .08f;
                    Arrow(a, p + new V(-.78f, j * .16f) * s, c, Mathf.Max(1.4f, s * .04f));
                }
            }
            else
            {
                Arrow(p + new V(-.8f, -.76f) * s, wall, c, Mathf.Max(1.4f, s * .044f));
                Arrow(wall, p + new V(-.8f, .76f) * s, c, Mathf.Max(1.4f, s * .044f));
            }
        }
        static void CardGlyph(RunCard card, V p, float s)
        {
            int i = (int)card;
            Color c = CardColor(card);
            float w = Mathf.Max(1.3f, s * .055f);
            if (i < 6)
            {
                WallGlyph(p, s * .77f, i >= 3, c);
                if (i == 1 || i == 3) Arc(p + V.right * s * .48f, s * .42f, Fade(c, .7f), w, .7f, 1);
                if (i == 2 || i == 4) for (int k = 1; k < 4; k++)
                    Arc(p + V.right * s * .47f, s * k * .28f, Fade(White, .65f), w * .6f, .4f, 1.88f);
                if (i == 5) Diamond(p - V.right * s * .77f, s * .16f, White, true);
            }
            else if (i < 10)
            {
                Flame(p, s * .8f, c);
                if (i == 7) Flame(p + V.right * s * .45f, s * .49f, Red);
                if (i == 8)
                    for (int k = -1; k <= 1; k += 2) Flame(p + V.right * s * k * .78f, s * .32f, Orange);
                if (i == 9)
                    for (int k = 0; k < 8; k++)
                    {
                        V d = Rot(k * Mathf.PI / 4);
                        Line(p + d * s * .77f, p + d * s, Gold, w);
                    }
            }
            else if (i < 14)
            {
                Crystal(p, s * .76f, c);
                if (i == 11) Arc(p, s * .89f, Fade(c, .65f), w * .65f, 1, 0, 6);
                if (i == 12)
                    for (int k = 0; k < 6; k++) Diamond(p + Rot(k * Mathf.PI / 3) * s, s * .1f, Ice, true);
                if (i == 13) Line(p + new V(-.55f, .85f) * s, p + new V(.55f, -.85f) * s, White, w);
            }
            else if (i < 18)
            {
                V a = p + new V(-.85f, .55f) * s, b = p + new V(.82f, -.62f) * s;
                Bolt(a, b, c, i == 15 ? w * 1.65f : w);
                Diamond(a, s * .14f, White, true); Diamond(b, s * .14f, c, true);
                if (i == 16)
                {
                    V v = p + new V(.83f, .61f) * s;
                    Bolt(p, v, c, w); Diamond(v, s * .13f, White, true);
                }
                if (i == 17) Arc(p, s, Fade(c, .6f), w * .6f, .65f, -.5f);
            }
            else if (card == RunCard.Growth)
            {
                for (int j = -1; j <= 1; j++)
                {
                    V d = Rot(-Mathf.PI / 2 + j * .42f);
                    Blade(p + d * s * .42f + V.right * j * s * .31f, d, s * .55f, j == 0 ? White : c);
                }
            }
            else if (card == RunCard.Sharp || card == RunCard.Speed)
            {
                V d = Rot(-.57f), n = Perp(d);
                if (card == RunCard.Speed)
                    for (int j = -2; j <= 2; j++)
                    {
                        V a = p + n * (j * s * .19f);
                        Line(a - d * s * (1.1f - .11f * Mathf.Abs(j)), a + d * s * .12f, Fade(c, .8f - .17f * Mathf.Abs(j)), w * .6f);
                    }
                else Cross(p + d * s * .77f, s * .21f, c, w * .65f);
                Blade(p + d * s * .14f, d, s * .87f, White);
            }
            else if (card == RunCard.Pull || card == RunCard.Push)
            {
                bool pull = card == RunCard.Pull;
                c = pull ? Aqua : Amber;
                Arc(p, s * .19f, c, w);
                for (int k = 0; k < 4; k++)
                {
                    V d = Rot(k * Mathf.PI / 2);
                    Arrow(p + d * s * (pull ? .95f : .3f), p + d * s * (pull ? .3f : .95f), c, w);
                }
            }
            else if (card == RunCard.Spin)
            {
                Arc(p, s * .74f, c, w, .81f, -.52f);
                V d = Rot(4.57f);
                Blade(p + d * s * .74f, Perp(d), s * .39f, White);
                Arc(p, s * .42f, Fade(c, .6f), w * .55f, .74f, .1f);
            }
            else
            {
                if (card != RunCard.Cryo) Flame(p - V.right * s * .33f, s * .63f, Orange);
                if (card != RunCard.Plasma) Crystal(p + V.right * s * .36f, s * .6f, Ice);
                if (card != RunCard.Thermal) Bolt(p + new V(-.67f, .74f) * s, p + new V(.7f, -.82f) * s, Blue, w);
            }
        }

        void BuildIcons(float x, float y, float spacing, float radius, bool hover)
        {
            int shown = 0;
            for (int i = 0; i < RunCards.Count; i++)
            {
                RunCard card = (RunCard)i;
                int level = battle.Draft.Level(card);
                if (level == 0) continue;
                V p = new V(x + spacing * shown++, y);
                CardGlyph(card, p, radius);
                for (int j = 0; j < level; j++)
                    Arc(p + new V((j - (level - 1) * .5f) * 5, radius + 5), 1.65f, CardColor(card), 0, 1, 0, 8);
                if (hover && Mathf.Abs(mouse.x - p.x) < spacing * .48f && Mathf.Abs(mouse.y - y) < 18)
                    Label(372, 691, 536, 23, FluxText.Name(card) + "   Lv." + level, 14, CardColor(card), Mid);
            }
        }
        void MouseGlyph(V p, bool right, Color c)
        {
            Frame(new Rect(p.x - 9, p.y - 13, 18, 26), c, 1.3f);
            Fill(new Rect(p.x + (right ? 1 : -7), p.y - 11, 6, 9), c);
            Line(p - V.up * 11, p, c);
        }
        void DrawHud()
        {
            Color hp = battle.Health <= 30 ? Red : Aqua;
            Cross(new V(55, 37), 10, hp, 4);
            Label(80, 15, 180, 39, battle.Health + " / " + RunHealth.Maximum, 24, White, TextAnchor.MiddleLeft, true);
            Fill(new Rect(44, 61, 238, 4), Rim);
            Fill(new Rect(44, 61, 238f * battle.Health / RunHealth.Maximum, 4), hp);
            if (battle.Tick < damageUntil) Label(206, 17, 75, 35, "−" + damageTaken, 19, Red, Right, true);
            else if (battle.Tick < healUntil) Label(206, 17, 75, 35, "+" + healAmount, 19, Mint, Right, true);
            Label(496, 10, 288, 40, "WAVE  " + battle.Wave.ToString("00") + " / " + RunBattle.WaveCount, 23, White, Mid, true);
            if (ShowBoss)
            {
                RunEnemy boss = battle.Enemies[0];
                float ratio = Mathf.Clamp01(boss.Health / (float)boss.MaxHealth);
                for (int j = 0; j < 3; j++)
                {
                    float x = 433 + j * 140;
                    Fill(new Rect(x, 57, 134, 6), Rim);
                    Fill(new Rect(x, 57, 134 * Mathf.Clamp01(ratio * 3 - j), 6), Red);
                }
                Label(310, 46, 113, 27, T("阶段 ", "形態 ", "Phase ") + boss.Tier, 14, Red, Right);
                Label(855, 46, 135, 27, Mathf.CeilToInt(boss.Health) + " / " + boss.MaxHealth, 14, Dim);
            }
            else
            {
                int count = battle.BatchCount;
                for (int i = 0; i < count; i++)
                    Diamond(new V(640 + (i - (count - 1) * .5f) * 24, 61), 5.8f,
                        i < battle.Batch ? Aqua : Dim, i < battle.Batch);
            }
            Label(975, 20, 173, 43, "KILLS   " + battle.Kills.ToString("000"), 20, White, Right, true);
            Fill(PauseButton, PauseButton.Contains(mouse) ? Rim : Soft);
            Frame(PauseButton, PauseButton.Contains(mouse) ? Aqua : Rim);
            for (int i = 0; i < 2; i++) Fill(new Rect(1200 + 11 * i, 34, 4, 18), White);
            Blade(new V(54, 723), Rot(-.83f), 15, White);
            Label(77, 704, 85, 39, "× " + battle.Swords.Count, 23, White, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < battle.Swords.Count; i++)
            {
                RunSword sword = battle.Swords[i];
                Color c = sword.Disabled ? Rim : sword.Pinned ? Amber : Aqua;
                Fill(new Rect(158 + i % 24 * 4.1f, 715 + i / 24 * 10, 2.5f, 7), c);
            }
            if (battle.Walls.HasValue)
            {
                WallGlyph(new V(289, 723), 11, battle.Walls == WallRule.Pin, Accent);
                Label(308, 706, 79, 35, StyleName, 16, Accent);
            }
            Label(1051, 706, 188, 38, Duration, 24, White, Right, true);
            RunWarning warning = battle.Warning;
            if (warning != null)
            {
                string action = warning.Pattern == RunPattern.Boundary ? T("边界危险，召回飞剑", "外周攻撃　中央へ", "Pull blades inward") :
                    warning.Pattern == RunPattern.Ring ? T("避开圆环，内圈安全", "環状攻撃　輪の外か内側へ", "Avoid the ring") :
                    warning.Pattern == RunPattern.Sweep ? T("移出扫荡区域", "帯の外へ", "Leave the strip") : T("散开或击破施法者", "範囲から離れる", "Scatter or kill the caster");
                float seconds = Mathf.Max(0, (warning.ImpactTick - battle.Tick) * Swarm.Dt);
                string message = action + "    " + seconds.ToString("0.00") + T("秒   ", "秒   ", "s   ") +
                    warning.Affected + "/" + warning.Total + "    HP −" + warning.Damage;
                if (battle.Warnings.Count > 1) message += T("    预警 ×", "    警告 ×", "    Alerts ×") + battle.Warnings.Count;
                Label(358, 692, 564, 23, message, 15, warning.Damage == 0 ? White : Danger(warning.Damage), Mid, true);
            }
            else if (waitingRelease) Label(380, 692, 520, 23, T("松开鼠标开始", "マウスボタンを離すと開始", "Release the mouse buttons to begin"), 15, Aqua, Mid);
            else if (battle.Batch > 1 && battle.BatchTick < 144)
                Label(380, 692, 520, 23, ShowBoss ? T("增援入场，击破首领即可过关", "増援出現　ボスを倒せば突破", "Reinforcements! Defeat the boss to advance.") : T("增援入场", "増援出現", "Reinforcements"), 15, Aqua, Mid);
            else if (battle.Pickups.Count > 0 && battle.Health < RunHealth.Maximum)
                Label(380, 692, 520, 23, T("飞剑触碰绿色十字，生命 +", "緑の十字に剣を当てると HP +", "Guide blades through a green cross for +") + RunPickup.Amount, 15, Mint, Mid);
            else if (battle.Pinned > 0)
                Label(380, 692, 520, 23, T("松开左键再按下，召回钉墙的飞剑", "左ボタンを離してもう一度押すと、剣を呼び戻せます", "Release and press left again to recall pinned blades"), 14, Amber, Mid);
            else if (ShowBoss && battle.Enemies[0].Shielded)
                Label(380, 692, 520, 23, T("绕到白盾背后攻击", "白い盾の背後を狙う", "Strike behind the white shield"), 15, Dim, Mid);
            if (battle.Wave == 1)
            {
                MouseGlyph(new V(465, 732), false, Aqua);
                Label(483, 716, 128, 31, T("左键吸引", "左　吸引", "Left · Pull"), 16, Aqua);
                MouseGlyph(new V(602, 732), true, Amber);
                Label(620, 716, 124, 31, T("右键排斥", "右　反発", "Right · Push"), 16, Amber);
                Label(741, 716, 152, 31, T("松开甩出", "離すと慣性飛行", "Release · Glide"), 15, Dim);
            }
            else BuildIcons(415, 730, 35, 10, warning == null && !waitingRelease && battle.Pinned == 0 &&
                !(battle.Batch > 1 && battle.BatchTick < 144) && !(battle.Pickups.Count > 0 && battle.Health < RunHealth.Maximum) && !ShowBoss);
        }

        static V Vortex(float u, float lane)
        {
            float a = 2.54f - u * 4.96f + lane * .16f;
            float spread = Mathf.Sin(u * Mathf.PI);
            float radius = 344 + lane * (123 - 66 * spread) + 34 * Mathf.Sin(5 * u + lane * 1.7f);
            return new V(740 + Mathf.Cos(a) * radius + 119 * spread + 80 * lane,
                380 + Mathf.Sin(a) * radius * .98f + 23 * lane);
        }
        void TitleEntry(Rect r, string text, bool active)
        {
            if (active)
            {
                V p = new V(r.x - 8, r.center.y);
                Tri(p + new V(-8, -9), p + new V(6, 0), p + new V(-8, 9), Aqua);
                Rule(r.x + 18, r.yMax - 5, 148, Aqua);
            }
            Label(r.x + 18, r.y, r.width - 18, r.height, text, active ? 29 : 26, active ? White : Dim, TextAnchor.MiddleLeft, true);
        }
        void DrawTitle()
        {
            float clock = Time.unscaledTime;
            for (int i = 0; i < 112; i++)
            {
                float lane = Mathf.Repeat(i * .618034f, 1) * 2 - 1;
                float u = Mathf.Repeat(i * .75487767f + clock * (.075f + .025f * lane), 1);
                float alpha = Mathf.Clamp01(Mathf.Min(u, 1 - u) * 10);
                float length = .095f + .14f * Mathf.Repeat(i * .427f, 1);
                V head = Vortex(u, lane), last = head;
                Color c = i % 11 == 0 ? Amber : i % 7 == 0 ? White : Aqua;
                for (int j = 1; j <= 24; j++)
                {
                    float f = j / 24f;
                    V at = Vortex(Mathf.Max(0, u - f * length), lane);
                    Line(last, at, Fade(c, alpha * (1 - f) * .105f), (1 - f) * 4 + 1);
                    Line(last, at, Fade(c, alpha * (1 - f) * .8f), (1 - f) + .54f);
                    last = at;
                }
                V d = (Vortex(u + .002f, lane) - head).normalized;
                if (alpha > .04f) Blade(head, d, 10 + 9 * Mathf.Repeat(i * .173f, 1), Fade(Color.Lerp(c, White, .74f), alpha));
            }
            DrawLogo(new V(103, 169), 1.07f);
            Label(110, 282, 430, 52, T("万 剑 归 宗", "万 剣 帰 宗", "BLADE SWARM"), 31, Aqua, TextAnchor.MiddleLeft, true);
            bool settings = SettingsButton.Contains(mouse), exit = ExitButton.Contains(mouse);
            TitleEntry(StartButton, T("开始游戏", "ゲーム開始", "Play"), !settings && !exit);
            TitleEntry(SettingsButton, T("设置", "設定", "Settings"), settings);
            TitleEntry(ExitButton, T("退出游戏", "終了", "Quit"), exit);
            Label(114, 668, 420, 28, T("鼠标操作     Esc 暂停", "マウスで操作　　Esc で一時停止", "Mouse controls     Esc to pause"), 15, Dim);
        }
        static void DrawLogo(V p, float s)
        {
            Color c = White;
            float w = 17 * s;
            V a = p + new V(15, 0) * s;
            Line(a, p + new V(0, 85) * s, c, w);
            Line(a - V.right * 5 * s, a + V.right * 65 * s, c, w);
            Line(a + new V(-7, 39) * s, a + new V(43, 39) * s, c, w);
            Line(p + new V(105, -5) * s, p + new V(90, 80) * s, c, w);
            Line(p + new V(84, 79) * s, p + new V(150, 79) * s, c, w);
            Line(p + new V(185, -5) * s, p + new V(174, 60) * s, c, w);
            Line(p + new V(174, 58) * s, p + new V(189, 79) * s, c, w);
            Line(p + new V(185, 79) * s, p + new V(222, 79) * s, c, w);
            Line(p + new V(219, 79) * s, p + new V(241, 59) * s, c, w);
            Line(p + new V(240, 62) * s, p + new V(251, -5) * s, c, w);
            Line(p + new V(278, -3) * s, p + new V(336, 84) * s, c, w);
            Line(p + new V(353, -3) * s, p + new V(264, 84) * s, c, w);
            Line(p + new V(268, 58) * s, p + new V(344, 25) * s, Ink, 5 * s);
            Line(p + new V(342, 25) * s, p + new V(373, 12) * s, Aqua, 3 * s);
        }

        void CardPreview(RunCard card, V p, Color c, bool hover)
        {
            float t = hover ? Mathf.Sin(Time.unscaledTime * 3f) : 0;
            if (card == RunCard.Speed || card == RunCard.Growth)
            {
                int count = card == RunCard.Growth ? RunCards.Extra : 3;
                for (int k = 0; k < count; k++)
                {
                    float lane = 2f * k / (count - 1) - 1;
                    V start = p + (count == 3 ? new V(-111, 62 + 32 * lane) : new V(-111, 8));
                    V end = p + (count == 3 ? new V(86 + lane * 24, -55 + lane * 42) : new V(103 - lane * lane * 24, 80 * lane));
                    V bend = (end + start) * .5f + V.up * (count == 3 ? 18 : -41 + lane * 12);
                    V last = start, d = V.right;
                    for (int step = 1; step <= 16; step++)
                    {
                        float u = step / 16f * (.95f + .05f * t);
                        V at = V.Lerp(V.Lerp(start, bend, u), V.Lerp(bend, end, u), u);
                        d = (at - last).normalized;
                        Line(last, at, Fade(c, .12f), 5);
                        Line(last, at, Fade(c, .34f + u * .65f), 1.55f);
                        last = at;
                    }
                    Blade(last, d, 19 + 2 * t, White);
                }
            }
            else if (card == RunCard.Frost)
            {
                for (int i = 0; i < 14; i++)
                {
                    float a = i * (2 * Mathf.PI / 14);
                    V d = Rot(a), n = Perp(d);
                    V root = p + d * 24, left = p + d * 43 + n * 15, right = p + d * 48 - n * 15;
                    V tip = p + d * (72 + 19 * Mathf.Sin(i * 5) + 5 * t);
                    Tri(root, left, tip, Fade(c, .69f));
                    Tri(root, right, tip, Fade(c, .28f));
                    Line(tip, left, c, 1.5f);
                    Line(tip, right, c, 1.2f);
                    Line(tip, root, White, 1);
                }
                Arc(p, 35, Ink, 0, 1, 0, 6);
                Arc(p, 31, Red, 3, 1, 0, 6);
                Diamond(p, 13, Red, true);
            }
            else CardGlyph(card, p, hover ? 61 + t * 3 : 55);
        }
        void DrawRewards()
        {
            Label(40, 39, 1200, 34, "WAVE  " + battle.Wave.ToString("00") + T("  清场", "  クリア", "  CLEAR"), 17, Aqua, Mid, true);
            Label(40, 78, 1200, 65, T("选择强化", "強化を選択", "Choose an upgrade"), 36, White, Mid, true);
            for (int i = 0; i < battle.Offers.Count; i++)
            {
                Rect r = RewardCard(i);
                RunCard card = battle.Offers[i];
                Color c = CardColor(card);
                bool hover = r.Contains(mouse);
                Fill(r, hover ? Hex(0x0d2736) : Soft);
                Frame(r, hover ? Aqua : Rim, hover ? 2.5f : 1);
                Label(r.x + 24, r.y + 15, 146, 30, Category(card), 16, c, TextAnchor.MiddleLeft, true);
                int level = battle.Draft.Level(card);
                Label(r.x + 159, r.y + 15, 157, 30, "Lv." + (level + 1) + " / " + RunCards.Cap(card), 15, Dim, Right);
                V p = new V(r.center.x, r.y + 128);
                Arc(p, 72, Fade(c, .045f), 0, 1, 0, 64);
                Arc(p, 75, Fade(c, .2f), 1, .31f, -.3f);
                Arc(p, 75, Fade(c, .2f), 1, .31f, Mathf.PI - .3f);
                CardPreview(card, p, c, hover);
                Rule(r.x + 24, r.y + 216, 292, Rim);
                Label(r.x + 22, r.y + 225, 296, 48, FluxText.Name(card), 26, White, Mid, true);
                string effect = FluxText.Effect(card);
                string detail = SecondLine(card);
                bool stat = detail.Length > 0;
                if (!stat) SplitEffect(ref effect, out detail);
                Label(r.x + 16, r.y + 279, 308, 28, effect, 16, White, Mid);
                Label(r.x + 16, r.y + 308, 308, 28, detail, 16, stat ? c : White, Mid);
                Label(r.x + 18, r.y + 347, 304, 29, Requirement(card), 14, Dim, Mid);
                if (hover)
                {
                    Label(r.x + 66, r.y + 383, 175, 29, T("选择此强化", "この強化を選ぶ", "Select"), 16, Aqua, Mid, true);
                    Arrow(new V(r.x + 242, r.y + 398), new V(r.x + 272, r.y + 398), Aqua, 2);
                }
                else
                    for (int k = 0; k < RunCards.Cap(card); k++)
                        Diamond(new V(r.center.x + (k - (RunCards.Cap(card) - 1) * .5f) * 16, r.y + 397), 4.4f, c, k <= level);
            }
            Label(50, 634, 1180, 34, battle.Walls.HasValue ? T("强化在本局内持续生效", "強化は今回のプレイ中ずっと有効です", "Upgrades last for the rest of this run.") :
                T("击败第 3 波首领后，可选择反弹或钉墙", "第3ウェーブのボス撃破後に「反射」か「壁刺し」を選べます", "Defeat the boss in Wave 3 to unlock Rebound or Pin."), 17, Dim, Mid);
            Label(50, 679, 1180, 30, T("强化  ", "強化  ", "Upgrades  ") + (battle.Draft.Picks.Count + 1) + " / " + RunBattle.RewardCount, 15, Aqua, Mid);
        }
        void DrawWalls()
        {
            Label(40, 54, 1200, 35, T("第 3 波首领已击破", "第3ウェーブのボスを撃破", "Wave 3 boss defeated"), 18, Aqua, Mid);
            Label(40, 101, 1200, 65, T("选择墙面流派", "壁に当たったときの挙動を選択", "Choose a wall technique"), 35, White, Mid, true);
            for (int i = 0; i < 2; i++)
            {
                bool pin = i == 1;
                Rect r = pin ? PinCard : BounceCard;
                Color c = pin ? Amber : Aqua;
                bool hover = r.Contains(mouse);
                Fill(r, hover ? Hex(0x102b38) : Soft);
                Frame(r, hover ? Aqua : Rim, hover ? 2.5f : 1);
                WallGlyph(new V(r.center.x, r.y + 100), 58, pin, c);
                Label(r.x + 26, r.y + 177, r.width - 52, 50, pin ? T("钉墙", "壁刺し", "Pin") : T("反弹", "反射", "Rebound"), 29, c, Mid, true);
                Label(r.x + 16, r.y + 237, r.width - 32, 30, pin ? T("飞剑撞墙后钉住", "剣が壁に突き刺さります", "Blades stick to walls.") : T("飞剑撞墙后反弹", "壁に当たると跳ね返る", "Blades bounce off walls."), 17, White, Mid);
                Label(r.x + 16, r.y + 272, r.width - 32, 27, pin ? T("松开左键，再次按下召回", "左ボタンを離し、再び押すと呼び戻せます", "Release and press left again to recall.") : T("保留 88% 的法向速度", "壁に垂直な速度を88%維持", "Keeps 88% of perpendicular speed."), 15, Dim, Mid);
                Label(r.x + 16, r.y + 301, r.width - 32, 27, pin ? T("以撞墙速度的 74% 飞回", "衝突時の速度の74%で飛び出す", "Recall at 74% of impact speed.") : T("反复折返，连续穿越", "反射を繰り返して連続で貫通", "Chain hits on the rebound."), 15, Dim, Mid);
                if (hover) Arrow(new V(r.xMax - 55, r.y + 30), new V(r.xMax - 24, r.y + 30), Aqua);
            }
            Label(40, 600, 1200, 33, T("本局只能选择一种流派，已有强化全部保留。", "このプレイ中は変更できません。これまでの強化は維持されます。", "Your choice is final for this run. You keep all upgrades."), 17, Dim, Mid);
            Label(40, 642, 1200, 30, T("选择流派后，继续领取本波强化", "選択後、今回の強化を受け取れます", "Choose a technique, then take your upgrade."), 16, Aqua, Mid);
        }
        void DrawPause()
        {
            Rect panel = new Rect(375, 147, 530, 450);
            Fill(panel, Board); Frame(panel, Rim);
            Label(390, 175, 500, 58, T("暂停", "一時停止", "Paused"), 32, White, Mid, true);
            Label(390, 239, 500, 36, "WAVE  " + battle.Wave.ToString("00") + " / 15     " + Duration + "     " + StyleName, 17, Aqua, Mid);
            Button(ContinueButton, T("继续游戏", "再開", "Resume"), true);
            Button(PauseSettings, T("设置与操作说明", "設定・操作方法", "Settings & controls"));
            Button(RestartButton, T("重新开始", "最初からやり直す", "Restart"));
            Button(PauseMenu, T("返回主菜单", "タイトルに戻る", "Main menu"));
        }
        void DrawOverlay()
        {
            if (overlay == Overlay.Settings)
            {
                Rect box = new Rect(320, 84, 640, 548);
                Fill(box, Board); Frame(box, Rim);
                Label(360, 108, 560, 58, T("设置", "設定", "Settings"), 33, White, Mid, true);
                Label(383, 167, 514, 29, T("语言", "言語", "Language"), 16, Dim);
                for (int i = 0; i < LanguageNames.Length; i++)
                {
                    font = FontFor((FluxLanguage)i);
                    Button(LangButton(i), LanguageNames[i], (int)Current == i, 17);
                }
                font = FontFor(Current);
                Label(414, 275, 224, 35, T("音效音量", "効果音の音量", "Sound effects"), 19, White);
                Label(644, 275, 222, 35, volume + "%", 20, Aqua, Right, true);
                Button(VolumeDown, "−", false, 24);
                Button(VolumeUp, "+", false, 24);
                Fill(new Rect(VolumeTrack.x, VolumeTrack.center.y - 2, VolumeTrack.width, 4), Rim);
                float x = VolumeTrack.x + VolumeTrack.width * volume / 100f;
                Fill(new Rect(VolumeTrack.x, VolumeTrack.center.y - 2, x - VolumeTrack.x, 4), Aqua);
                Diamond(new V(x, VolumeTrack.center.y), 8, draggingVolume || VolumeTrack.Contains(mouse) ? White : Aqua, true);
                Button(HelpButton, T("操作说明", "操作方法", "Controls"));
                Button(BackButton, T("返回", "戻る", "Back"), true);
                return;
            }
            Rect panel = new Rect(180, 62, 920, 640);
            Fill(panel, Board); Frame(panel, Rim);
            Label(200, 86, 880, 59, T("操作说明", "操作方法", "Controls"), 32, White, Mid, true);
            string[] keys = { T("移动鼠标", "マウス移動", "Move mouse"), T("鼠标左键", "左ボタン", "Left button"), T("鼠标右键", "右ボタン", "Right button"), T("松开按键", "ボタンを離す", "Release"), T("攻击与闪避", "攻撃と回避", "Dodging"), T("护盾与回血", "盾と回復", "Shield & HP"), T("钉墙", "壁刺し", "Pin"), "Esc" };
            string[] notes = {
                T("移动鼠标，改变飞剑的轨迹。", "カーソルを動かして剣の軌道を変えます。", "Move the cursor to steer your blades."),
                T("按住吸引飞剑，同时移动鼠标让剑群旋转。", "押し続けると剣を引き寄せます。動かしながら集めて旋回させます。", "Hold to pull blades in. Move in a curve to make them orbit."),
                T("按住将飞剑推离鼠标。", "押し続けると剣を押し出します。", "Hold to push blades away from the cursor."),
                T("飞剑依靠惯性飞行，高速穿过敌人可造成伤害。", "剣は慣性で飛び続けます。高速で敵を貫くとダメージを与えます。", "Blades coast on release. Pierce enemies at high speed to deal damage."),
                T("让飞剑离开斜纹区域。被击中的飞剑占比越高，损失生命越多。", "斜線の範囲から剣を逃がしましょう。巻き込まれる割合でHPが減ります。", "Move blades out of striped zones. The more blades caught, the more HP you lose."),
                T("绕开白盾攻击背面，飞剑触碰绿色十字可回血。", "白い盾は背後から攻撃。緑の十字に飛んでいる剣を当てるとHPが回復します。", "Flank white shields. Fly through green crosses to restore HP."),
                T("松开左键，再按下即可召回钉在墙上的飞剑。", "壁に刺さった剣は、左ボタンを離してからもう一度押すと戻ります。", "Release and press the left button again to recall pinned blades."),
                T("暂停或继续战斗，在设置中返回上一级。", "戦闘を一時停止・再開します。メニューでは前の画面に戻ります。", "Pause or resume combat. Go back in settings.")
            };
            for (int i = 0; i < keys.Length; i++)
            {
                float y = 163 + i * 52;
                Rule(229, y, 822, Rim);
                Label(235, y + 5, 146, 41, keys[i], 17, i == 2 ? Amber : Aqua, TextAnchor.MiddleLeft, true);
                Label(392, y + 5, 652, 41, notes[i], 16, White);
            }
            Button(HelpBack, T("返回设置", "設定に戻る", "Back to settings"), true);
        }

        void ResultRow(float y, string name, string value)
        {
            Label(90, y, 223, 37, name, 17, Dim);
            Label(310, y, 239, 37, value, 22, White, Right, true);
            Rule(90, y + 41, 459, Rim);
        }
        void DrawResult()
        {
            bool won = battle.Page == RunPage.Victory;
            Color c = won ? Aqua : Red;
            Label(86, 81, 500, 85, won ? "VICTORY" : T("挑战失败", "敗北", "DEFEAT"), won ? 58 : 52, c, TextAnchor.MiddleLeft, true);
            Label(90, 167, 480, 36, won ? T("完成全部 15 波战斗", "全15ウェーブを突破", "All 15 waves cleared") : string.Format(T("止步于第 {0} 波", "第{0}ウェーブで力尽きました", "Defeated in Wave {0}"), battle.Wave), 19, White);
            ResultRow(223, T("本局时间", "プレイ時間", "Time"), Duration);
            ResultRow(272, T("击杀数量", "撃破数", "Kills"), battle.Kills.ToString());
            ResultRow(321, T("飞剑数量", "剣の本数", "Blades"), battle.Swords.Count + T(" 把", "本", ""));
            ResultRow(370, T("速度上限", "速度上限", "Speed limit"), battle.Draft.SpeedLimit.ToString("0"));
            Label(90, 437, 457, 32, T("强化  ", "強化  ", "Upgrades  ") + battle.Draft.Picks.Count + " / " + RunBattle.RewardCount + "     " + StyleName, 17, Accent);
            if (battle.Draft.Picks.Count > 0) BuildIcons(104, 498, 33, 11, false);
            else Label(90, 479, 460, 34, T("暂无强化", "強化なし", "No upgrades"), 16, Dim);
            if (!won && battle.LastAttack != null)
                Label(90, 532, 459, 28, T("最后一次受击覆盖  ", "最後の攻撃に巻き込まれた剣　", "Blades caught in the final hit   ") + battle.LastAttack.Affected + " / " + battle.LastAttack.Total, 15, Red);
            Button(RetryButton, T("再来一局", "再挑戦", "Play again"), true);
            Button(MenuButton, T("返回主菜单", "タイトルに戻る", "Main menu"));
            Label(646, 143, 600, 53, T("本局轨迹", "今回の軌跡", "Blade trails"), 28, White, Mid, true);
            DrawJourney();
            Button(SaveButton, T("保存图片", "画像を保存", "Save image"));
            Label(622, 628, 644, 35, saveMessage, 15, saveError ? Red : Mint, Mid);
        }

        const int JourneySlots = 16;
        const int JourneySteps = 60;
        const int JourneyPoints = JourneySteps / 3 + 1;
        readonly V[,] journey = new V[RunBattle.WaveCount * JourneySlots, JourneyPoints];
        readonly Force[,] journeyMode = new Force[RunBattle.WaveCount * JourneySlots, JourneyPoints];
        readonly int[] journeyLength = new int[RunBattle.WaveCount * JourneySlots];
        readonly int[] journeySeen = new int[RunBattle.WaveCount];
        void ResetJourney()
        {
            System.Array.Clear(journeyLength, 0, journeyLength.Length);
            System.Array.Clear(journeySeen, 0, journeySeen.Length);
        }
        static uint JourneyHash(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7feb352du;
                value ^= value >> 15;
                value *= 0x846ca68bu;
                return value ^ (value >> 16);
            }
        }
        void RecordJourney(int head)
        {
            if (atTitle || traceCount < 2 || battle.WaveTick == 0) return;
            if (battle.WaveTick % JourneySteps != 0 && battle.Page == RunPage.Battle) return;
            int wave = battle.Wave - 1;
            int span = Mathf.Min(traceCount - 1, JourneySteps);
            int count = battle.Swords.Count;
            for (int j = 0; j < 4; j++)
            {
                int sword = (battle.WaveTick / JourneySteps * 7 + j * 11) % count;
                int oldest = (head + History - span) % History;
                float travel = 0;
                V last = past[sword, oldest];
                for (int k = 1; k <= span; k++)
                {
                    V at = past[sword, (oldest + k) % History];
                    travel += (at - last).magnitude;
                    last = at;
                }
                if (travel < 2) continue;
                int seen = ++journeySeen[wave];
                int slot = seen - 1;
                if (seen > JourneySlots)
                {
                    uint hash = JourneyHash(unchecked((uint)seen * 1619u + (uint)wave * 31337u + (uint)battle.Seed));
                    slot = (int)(hash % (uint)seen);
                    if (slot >= JourneySlots) continue;
                }
                slot += wave * JourneySlots;
                int segments = Mathf.Min(JourneyPoints - 1, Mathf.CeilToInt(span / 3f));
                journeyLength[slot] = segments + 1;
                for (int k = 0; k <= segments; k++)
                {
                    int sample = (oldest + k * span / segments) % History;
                    journey[slot, k] = past[sword, sample] - Origin;
                    journeyMode[slot, k] = pastMode[sample];
                }
            }
        }
        static V PlotPoint(V source)
        {
            return Plot.min + new V(3 + Mathf.Clamp01(source.x / 1200f) * (Plot.width - 6),
                3 + Mathf.Clamp01(source.y / 600f) * (Plot.height - 6));
        }
        void DrawJourney()
        {
            Fill(Plot, Board);
            for (int i = 1; i < 10; i++)
                Line(Plot.min + V.right * i * 60, Plot.min + V.right * i * 60 + V.up * 300, Grid, .8f);
            for (int j = 1; j < 5; j++) Rule(Plot.x, Plot.y + j * 60, Plot.width, Grid);
            for (int i = 0; i < journeyLength.Length; i++)
            {
                int end = journeyLength[i];
                if (end < 2) continue;
                V last = PlotPoint(journey[i, 0]);
                for (int k = 1; k < end; k++)
                {
                    V at = PlotPoint(journey[i, k]);
                    Color tint = ForceColor(journeyMode[i, k]);
                    float strength = .055f + .49f * k / (end - 1f);
                    Line(last, at, Fade(tint, strength * .19f), 2.6f);
                    Line(last, at, Fade(tint, strength), 1);
                    last = at;
                }
            }
            Frame(Plot, Fade(Aqua, .5f));
            Cross(Plot.min + new V(5, 5), 3, White);
            Cross(Plot.max - new V(5, 5), 3, White);
        }
        void SaveJourney()
        {
            saveRequested = false;
            Texture2D image = null;
            try
            {
                string folder = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrEmpty(folder) || !System.IO.Path.IsPathRooted(folder))
                    throw new System.IO.IOException();
                string root = System.IO.Path.GetPathRoot(folder);
                if (string.IsNullOrEmpty(root) || root.StartsWith("\\\\") ||
                    new System.IO.DriveInfo(root).DriveType != System.IO.DriveType.Fixed || !System.IO.Directory.Exists(folder))
                    throw new System.IO.IOException();
                int x = Mathf.Clamp(Mathf.RoundToInt(margin.x + Plot.x * scale), 0, Screen.width - 1);
                int y = Mathf.Clamp(Mathf.RoundToInt(Screen.height - margin.y - Plot.yMax * scale), 0, Screen.height - 1);
                int width = Mathf.Min(Screen.width - x, Mathf.Max(1, Mathf.RoundToInt(Plot.width * scale)));
                int height = Mathf.Min(Screen.height - y, Mathf.Max(1, Mathf.RoundToInt(Plot.height * scale)));
                image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(x, y, width, height), 0, 0, false);
                image.Apply(false, false);
                byte[] png = RunPng.EncodeRgb24(image.GetRawTextureData(), width, height);
                if (png == null || png.Length == 0) throw new System.IO.IOException();
                string name = "FLUX-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png";
                string path = System.IO.Path.Combine(folder, name);
                using (var output = new System.IO.FileStream(path, System.IO.FileMode.CreateNew,
                    System.IO.FileAccess.Write, System.IO.FileShare.None))
                    output.Write(png, 0, png.Length);
                saveMessage = T("已保存至图片文件夹  ", "ピクチャに保存しました　", "Saved to Pictures   ") + name;
                Chime(Cue.Select);
            }
            catch (System.Exception)
            {
                saveError = true;
                saveMessage = T("保存失败，请检查本机图片文件夹。", "保存できませんでした。ローカルのピクチャフォルダーをご確認ください。", "Could not save. Check your local Pictures folder.");
            }
            finally
            {
                if (image) Destroy(image);
            }
        }
    }
}
