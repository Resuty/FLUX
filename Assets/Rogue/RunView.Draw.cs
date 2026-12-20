using static FluxSwarm.FluxText;
using UnityEngine;
using V = UnityEngine.Vector2;
using P = System.Numerics.Vector2;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    public sealed partial class RunView
    {
        static Color Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        static Color Fade(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
        static readonly Color Ink = Hex(0x030e19), Board = Hex(0x061522), Grid = Hex(0x0d2230);
        static readonly Color Aqua = Hex(0x56efeb), Amber = Hex(0xffc263), White = Hex(0xeffaff);
        static readonly Color Mint = Hex(0x72efb0), Dim = Hex(0x91adbf), Rim = Hex(0x244453);
        static readonly Color Soft = Hex(0x0a1e2c), Red = Hex(0xff6872), Bright = Hex(0xff405b);
        static readonly Color Orange = Hex(0xff9557), Gold = Hex(0xffd778), Blue = Hex(0xb398ff);
        static readonly Color Ice = Hex(0x88dfff);
        const TextAnchor Mid = TextAnchor.MiddleCenter;
        const TextAnchor Right = TextAnchor.MiddleRight;
        static V Vec(P p) => new V(p.X, p.Y);
        static V Rot(float a) => new V(Mathf.Cos(a), Mathf.Sin(a));
        static V Perp(V d) => new V(-d.y, d.x);
        static void Point(V p) => GL.Vertex3(p.x, p.y, 0);
        static void Tri(V a, V b, V c, Color color)
        {
            GL.Color(color); Point(a); Point(b); Point(c);
        }
        static void Line(V a, V b, Color color, float width = 1)
        {
            V n = Perp((b - a).normalized) * (.5f * width);
            Tri(a + n, a - n, b + n, color);
            Tri(b + n, a - n, b - n, color);
        }
        static void Fill(Rect r, Color color)
        {
            if (r.width <= 0 || r.height <= 0) return;
            V a = r.min, b = r.max, c = new V(b.x, a.y), d = new V(a.x, b.y);
            Tri(a, c, b, color); Tri(b, d, a, color);
        }
        static void Frame(Rect r, Color color, float width = 1)
        {
            Fill(new Rect(r.x, r.y, r.width, width), color);
            Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
            Fill(new Rect(r.x, r.y + width, width, r.height - 2 * width), color);
            Fill(new Rect(r.xMax - width, r.y + width, width, r.height - 2 * width), color);
        }
        static void Arc(V p, float radius, Color color, float width = 2, float amount = 1,
            float start = -Mathf.PI / 2, int sides = 48)
        {
            if (amount <= 0 || radius <= 0) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(amount * sides));
            V a = p + Rot(start) * radius;
            for (int i = 1; i <= steps; i++)
            {
                V b = p + Rot(start + 2 * Mathf.PI * amount * i / steps) * radius;
                if (width == 0) Tri(p, a, b, color);
                else Line(a, b, color, width);
                a = b;
            }
        }
        static void Annulus(V center, float inner, float outer, Color color)
        {
            V a = V.right;
            for (int i = 1; i <= 96; i++)
            {
                V b = Rot(i * Mathf.PI / 48);
                Tri(center + a * inner, center + a * outer, center + b * outer, color);
                Tri(center + b * outer, center + b * inner, center + a * inner, color);
                a = b;
            }
        }
        static void Arrow(V a, V b, Color color, float width = 2)
        {
            V d = (b - a).normalized, n = Perp(d);
            float tip = Mathf.Min(10, (b - a).magnitude * .48f);
            Line(a, b - d * tip * .7f, color, width);
            Tri(b, b - d * tip + n * tip * .43f, b - d * tip - n * tip * .43f, color);
        }
        static void Cross(V p, float r, Color c, float width = 1)
        {
            Line(p - V.right * r, p + V.right * r, c, width);
            Line(p - V.up * r, p + V.up * r, c, width);
        }
        static void Diamond(V p, float r, Color c, bool solid)
        {
            Arc(p, r, c, solid ? 0 : 1.35f, 1, 0, 4);
        }
        static void Blade(V p, V d, float size, Color c)
        {
            V n = Perp(d);
            V tip = p + d * size, basePoint = p - d * size * .42f;
            Tri(tip, basePoint + n * size * .18f, p - d * size * .23f, c);
            Tri(tip, basePoint - n * size * .18f, p - d * size * .23f, Color.Lerp(c, White, .48f));
            Line(basePoint - n * size * .25f, basePoint + n * size * .25f, c, Mathf.Max(1, size * .09f));
            Line(basePoint, p - d * size * .78f, c, Mathf.Max(1, size * .11f));
        }
        static Color Danger(int damage) => damage == 0 ? Dim : damage == 5 ? Gold : damage == 10 ? Orange : damage == 15 ? Red : Bright;
        static Color ForceColor(Force mode) => mode == Force.Push ? Amber : mode == Force.Pull ? Aqua : Ice;
        Color Accent => battle.Walls == WallRule.Pin ? Amber : Aqua;
        string StyleName => !battle.Walls.HasValue ? T("未选择", "未選択", "Undecided") : battle.Walls == WallRule.Pin ? T("钉墙", "壁刺し", "Pin") : T("反弹", "反射", "Rebound");
        bool ShowBoss => battle.BossWave && battle.Enemies.Count > 0 && battle.Enemies[0].Alive;
        string Duration => ((int)battle.Time / 60).ToString("00") + ":" + ((int)battle.Time % 60).ToString("00");

        static void HatchRect(Rect r, Color c)
        {
            for (float k = 0; k < r.width + r.height; k += 13)
            {
                float a = Mathf.Max(0, k - r.height), b = Mathf.Min(r.width, k);
                Line(new V(r.x + a, r.y + k - a), new V(r.x + b, r.y + k - b), c, 1.1f);
            }
        }
        static void HatchCircle(V center, float outer, float inner, Color c)
        {
            V d = new V(.7071068f, -.7071068f), n = Perp(d);
            for (float s = -outer + 5; s < outer; s += 10)
            {
                V p = center + n * s;
                float a = Mathf.Sqrt(Mathf.Max(0, outer * outer - s * s));
                if (Mathf.Abs(s) < inner)
                {
                    float b = Mathf.Sqrt(Mathf.Max(0, inner * inner - s * s));
                    Line(p - d * a, p - d * b, c);
                    Line(p + d * b, p + d * a, c);
                }
                else Line(p - d * a, p + d * a, c);
            }
        }
        static void DangerBox(Rect r, Color fill, Color hatch)
        {
            Fill(r, fill);
            HatchRect(r, hatch);
        }
        void DrawDanger(RunWarning warning, bool outline)
        {
            float progress = Mathf.Clamp01((battle.Tick - warning.StartTick) /
                (float)Mathf.Max(1, warning.ImpactTick - warning.StartTick));
            Color color = warning.Damage == 0 ? Red : Danger(warning.Damage);
            Color tint = Fade(color, outline ? .64f + progress * .36f : .055f + progress * .08f);
            Color hatch = Fade(color, .14f + .17f * progress);
            float width = 1.2f + progress * 1.3f;
            V center = Origin + Vec(warning.Center);
            bool extreme = warning.Damage == 20;
            switch (warning.Pattern)
            {
                case RunPattern.Burst:
                    for (int i = 0; i < 2; i++)
                    {
                        V at = Origin + Vec(i == 0 ? warning.First : warning.Second);
                        float radius = RunWarning.Radius;
                        if (outline)
                        {
                            Arc(at, radius, tint, width, 1, 0, 80);
                            if (extreme) Arc(at, radius - 5, tint, 1, 1, 0, 80);
                            Arc(at, radius * (1 - progress), Fade(color, .56f), 1.2f);
                        }
                        else
                        {
                            Arc(at, radius, tint, 0, 1, 0, 80);
                            HatchCircle(at, radius, 0, hatch);
                        }
                    }
                    break;
                case RunPattern.Ring:
                    if (outline)
                    {
                        Arc(center, RunWarning.Inner, tint, width, 1, 0, 96);
                        Arc(center, RunWarning.Outer, tint, width, 1, 0, 96);
                        if (extreme) Arc(center, RunWarning.Outer - 5, tint, 1, 1, 0, 96);
                        Arc(center, Mathf.Lerp(RunWarning.Outer, RunWarning.Inner, progress), Fade(color, .48f), 1);
                    }
                    else
                    {
                        Annulus(center, RunWarning.Inner, RunWarning.Outer, tint);
                        HatchCircle(center, RunWarning.Outer, RunWarning.Inner, hatch);
                    }
                    break;
                case RunPattern.Sweep:
                {
                    float h = RunWarning.HalfBand;
                    Rect band = warning.Vertical ? new Rect(center.x - h, 88, h * 2, 600) : new Rect(40, center.y - h, 1200, h * 2);
                    if (outline)
                    {
                        Frame(band, tint, width);
                        if (extreme) Frame(new Rect(band.x + 5, band.y + 5, band.width - 10, band.height - 10), tint);
                        V direction = warning.Vertical ? V.up : V.right;
                        V normal = Perp(direction);
                        for (int j = -1; j <= 1; j += 2)
                        {
                            V at = center + normal * (j * h * (1 - progress));
                            Line(at - direction * 30, at + direction * 30, tint, 1.8f);
                        }
                    }
                    else DangerBox(band, tint, hatch);
                    break;
                }
                case RunPattern.Boundary:
                {
                    float e = RunWarning.Edge;
                    Rect safe = new Rect(40 + e, 88 + e, 1200 - 2 * e, 600 - 2 * e);
                    if (outline)
                    {
                        Frame(safe, tint, width);
                        Frame(new Rect(safe.x + 4, safe.y + 4, safe.width - 8, safe.height - 8), Fade(Aqua, .55f), 1);
                        for (int j = -1; j <= 1; j += 2)
                        {
                            V a = safe.center + V.right * j * (safe.width * .5f - 10);
                            V b = safe.center + V.up * j * (safe.height * .5f - 10);
                            Arrow(a, a - V.right * j * 23, Aqua, 1.6f);
                            Arrow(b, b - V.up * j * 23, Aqua, 1.6f);
                        }
                    }
                    else
                    {
                        DangerBox(new Rect(40, 88, 1200, e), tint, hatch);
                        DangerBox(new Rect(40, 688 - e, 1200, e), tint, hatch);
                        DangerBox(new Rect(40, 88 + e, e, 600 - 2 * e), tint, hatch);
                        DangerBox(new Rect(1240 - e, 88 + e, e, 600 - 2 * e), tint, hatch);
                    }
                    break;
                }
            }
            if (!outline) return;
            V source = Origin + Vec(battle.Enemies[warning.Source].Position);
            Arc(source, 35, Fade(Ink, .9f), 5);
            Arc(source, 35, color, 3, 1 - progress);
            if (warning.Pattern == RunPattern.Burst) Line(source, center, Fade(color, .25f));
        }

        // 装甲は剣と当たり判定の中心より奥に描き、白い半円で反射する側を示す。
        void BossArmor(RunEnemy boss)
        {
            V p = Origin + Vec(boss.Position);
            float turn = battle.Tick * .0027f;
            float radius = (battle.Wave == RunBattle.FirstBossWave ? 55 : 90) + 7 * boss.Tier;
            float open = .5f + .5f * Mathf.Sin(turn * 6);
            Color rim = Color.Lerp(Red, Orange, open * .35f);
            for (int i = 0; i < 8; i++)
            {
                float a = turn + i * Mathf.PI / 4;
                V root = p + Rot(a - .20f) * (37 + open * 4);
                V outer = p + Rot(a + .06f) * (radius - 10);
                V tip = p + Rot(a + .53f) * (radius + open * 5);
                V inner = p + Rot(a + .46f) * (radius * .6f);
                V facet = Vector2.Lerp(root, tip, .65f);
                Tri(root, outer, tip, Fade(rim, .13f));
                Tri(root, tip, inner, Fade(rim, .07f));
                Tri(outer, facet, tip, Fade(rim, .65f));
                Line(root, outer, Fade(rim, .52f), 1.3f);
                Line(outer, tip, Fade(rim, .72f), 1.7f);
                Line(tip, inner, Fade(rim, .4f), 1.3f);
                Line(inner, root, Fade(rim, .22f), 1);
                Line(root, tip, Fade(rim, .64f), 1.2f);
            }
        }
        void DrawEnemy(RunEnemy enemy)
        {
            if (!enemy.Alive) return;
            V p = Origin + Vec(enemy.Position);
            float r = enemy.Kind == RunKind.Swarm ? 12 : enemy.Kind == RunKind.Boss ? 28 : 21;
            Color color = enemy.Kind == RunKind.Field ? Blue : Red;
            Arc(p, r + 5, Fade(color, .09f), 0, 1, 0, 24);
            Arc(p, r + 1, Ink, 0, 1, 0, 24);
            switch (enemy.Kind)
            {
                case RunKind.Swarm:
                    Tri(p + new V(0, -11), p + new V(10, 8), p + new V(-10, 8), Red);
                    Tri(p + new V(0, -11), p + new V(10, 8), p + new V(0, 5), Bright);
                    if (enemy.Leader) Arc(p, 17, Gold, 1.8f, 1, 0, 6);
                    break;
                case RunKind.Heavy:
                    Arc(p, r, Red, 3.7f, 1, Mathf.PI / 8, 8);
                    Arc(p, 13, Red, 1.5f, 1, Mathf.PI / 8, 8);
                    Diamond(p, 6, Red, true);
                    break;
                case RunKind.Field:
                    Arc(p, r, Blue, 2, 1, 0, 6);
                    for (int i = 0; i < 4; i++)
                    {
                        V d = Rot(i * Mathf.PI / 2);
                        Arrow(p + d * (enemy.Pulling ? 19 : 4), p + d * (enemy.Pulling ? 4 : 19), enemy.Pulling ? Aqua : Amber, 1.6f);
                    }
                    break;
                case RunKind.Boss:
                {
                    float turn = battle.Tick * .004f;
                    Arc(p, 20, Fade(Orange, .29f), 0, 1, -turn, 8);
                    Arc(p, 17, Orange, 2.5f, 1, -turn, 8);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = turn + i * Mathf.PI / 4;
                        V left = Rot(a - .29f), right = Rot(a + .29f);
                        V mid = Rot(a);
                        Tri(p + left * 22, p + mid * 28, p + right * 22, Red);
                        Line(p + left * 21, p + right * 21, Fade(Red, .8f), 2);
                    }
                    Diamond(p, 8, Bright, true);
                    for (int i = 0; i < enemy.Tier; i++)
                        Arc(p + new V((i - (enemy.Tier - 1) * .5f) * 6, 0), 1.6f, White, 0, 1, 0, 8);
                    break;
                }
                default:
                    Arc(p, r, Red, 2.2f, 1, 0, enemy.Kind == RunKind.Shield ? 6 : 36);
                    Arc(p, 7, Red, 0, 1, 0, 12);
                    Arc(p, 3, Ink, 0, 1, 0, 12);
                    break;
            }
            if (enemy.Shielded)
            {
                V face = Vec(enemy.Facing);
                Arc(p, 30, White, 4.5f, .5f, Mathf.Atan2(face.y, face.x) - Mathf.PI / 2);
                Line(p + face * 23, p + face * 33, White, 2);
            }
            if ((enemy.Kind == RunKind.Boss || enemy.Kind == RunKind.Shield) && !enemy.Shielded)
                Arc(p, 31, Aqua, 1.5f);
            if (enemy.Kind != RunKind.Boss && enemy.Health < enemy.MaxHealth)
            {
                Fill(new Rect(p.x - 18, p.y - r - 8, 36, 2.5f), Rim);
                Fill(new Rect(p.x - 18, p.y - r - 8, 36f * enemy.Health / enemy.MaxHealth, 2.5f), color);
            }
            if (enemy.BurnStacks > 0)
            {
                Arc(p, r + 4, Orange, 2, Mathf.Min(1, enemy.BurnStacks * .2f), 0);
                for (int k = 0; k < Mathf.Min(5, enemy.BurnStacks); k++)
                {
                    float t = Mathf.Repeat(battle.Tick / 48f + k * .27f, 1);
                    V a = p + new V((k - 2) * 5, -r - t * 12);
                    Line(a, a + new V(2, -5), Fade(Orange, 1 - t), 1.8f);
                }
            }
            if (enemy.IceLayers > 0)
            {
                Arc(p, r + 7, Ice, enemy.Frozen ? 3 : 1.5f,
                    enemy.Frozen ? 1 : enemy.IceLayers / (battle.Draft.Has(RunCard.Deep) ? 6f : 8f), 0, 6);
                if (enemy.Frozen)
                    for (int i = 0; i < 6; i++)
                    {
                        V d = Rot(i * Mathf.PI / 3), n = Perp(d);
                        Tri(p + d * (r + 10), p + d * (r - 2) + n * 3, p + d * (r - 2) - n * 3, Ice);
                    }
            }
        }

        void DrawTraces()
        {
            int head = battle.Tick % History;
            for (int i = 0; i < battle.Swords.Count; i++)
            {
                V last = past[i, head];
                for (int age = 1; age < traceCount; age++)
                {
                    int next = (head + History - age) % History;
                    V at = past[i, next];
                    float strength = 1 - age / (float)History;
                    float speed = Mathf.Min(1, (last - at).magnitude / 10);
                    if (speed > .025f)
                    {
                        Color c = ForceColor(pastMode[(next + 1) % History]);
                        Line(last, at, Fade(c, .10f * strength * speed), 4.8f * strength + .8f);
                        Line(last, at, Fade(c, (.16f + .72f * speed) * strength), 1.45f * strength + .33f);
                    }
                    last = at;
                }
                float hit = (battle.Tick - hitTick[i]) / 20f;
                if (hit < 1 && hit >= 0)
                {
                    Color spark = reflected[i] ? White : Orange;
                    for (int j = 0; j < 5; j++)
                    {
                        V d = Rot(i + j * Mathf.PI * .4f);
                        Line(hitPoint[i] + d * (4 + hit * 14), hitPoint[i] + d * (9 + hit * 16), Fade(spark, 1 - hit), 1.6f);
                    }
                }
            }
        }
        void DrawSword(RunSword sword)
        {
            V p = Origin + Vec(sword.Position), d = Vec(sword.Facing);
            float heat = Mathf.Min(1, sword.Velocity.Length() / 1600f);
            Color c = sword.Disabled ? Rim : sword.Pinned ? Amber : Color.Lerp(White, battle.Mode == Force.Push ? Amber : Aqua, heat * .35f);
            float t = (battle.Tick - sword.ImpactTick) / 30f;
            if (t >= 0 && t < 1)
            {
                V normal = Vec(sword.ImpactNormal), along = Perp(normal);
                V at = Origin + Vec(sword.ImpactPoint) - normal * 8;
                Line(at - along * (30 * t + 4), at + along * (30 * t + 4), Fade(Accent, 1 - t), 3);
                for (int j = -2; j <= 2; j++)
                {
                    V ray = normal * (1 - .23f * Mathf.Abs(j)) + along * j * .45f;
                    Line(at + ray * (9 + 32 * t), at + ray * (19 + 24 * t), Fade(Accent, 1 - t), 1.5f);
                }
            }
            if (sword.Pinned)
            {
                V normal = Vec(sword.ImpactNormal), along = Perp(normal);
                V foot = p - normal * 8;
                Line(foot - along * 9, foot + along * 9, c, 2.5f);
                Line(foot, foot + normal * 9, c, 1.5f);
            }
            if (sword.Disabled)
            {
                Arc(p, 13, Dim, 1.4f, 1f - sword.DisabledTicks / (float)RunBattle.RecoveryTicks);
                Line(p - d * 8, p + d * 11, Dim, 1.5f);
            }
            else Blade(p, d, 14 + heat * 5, c);
        }
        void DrawField()
        {
            Fill(Arena, Board);
            for (int i = 1; i < 20; i++) Line(Origin + new V(i * 60, 0), Origin + new V(i * 60, 600), Grid, Mathf.Max(1.05f, 1.05f / scale));
            for (int i = 1; i < 10; i++) Line(Origin + new V(0, i * 60), Origin + new V(1200, i * 60), Grid, Mathf.Max(1.05f, 1.05f / scale));
            foreach (var enemy in battle.Enemies)
            {
                if (!enemy.Alive || enemy.Kind != RunKind.Field) continue;
                V p = Origin + Vec(enemy.Position);
                Color c = enemy.Pulling ? Aqua : Amber;
                Arc(p, RunEnemy.FieldRadius, Fade(c, .027f), 0, 1, 0, 72);
                for (int j = 0; j < 24; j++)
                    Arc(p, RunEnemy.FieldRadius, Fade(c, .42f), 1.3f, .024f, j * Mathf.PI / 12, 72);
            }
            if (ShowBoss) BossArmor(battle.Enemies[0]);
            foreach (var warning in battle.Warnings) DrawDanger(warning, false);
            DrawTraces();
            DrawFeedback();
            foreach (var enemy in battle.Enemies) DrawEnemy(enemy);
            foreach (var sword in battle.Swords) DrawSword(sword);
            foreach (var item in battle.Pickups) DrawPickup(item);
            foreach (var warning in battle.Warnings) DrawDanger(warning, true);
            if (battle.Page == RunPage.Battle && Arena.Contains(mouse) && !blocked && !waitingRelease)
            {
                Color c = battle.Mode == Force.Free ? White : ForceColor(battle.Mode);
                if (battle.Mode != Force.Free)
                {
                    float t = Mathf.Repeat(battle.Tick / 52f, 1);
                    Arc(mouse, battle.Mode == Force.Push ? 16 + 49 * t : 65 - 49 * t,
                        Fade(c, Mathf.Sin(t * Mathf.PI) * .55f), 1.4f);
                }
                Arc(mouse, 12, Fade(Ink, .72f), 0);
                Arc(mouse, 12, c, 1.5f);
                Arc(mouse, 2.5f, c, 0, 1, 0, 12);
                for (int i = 0; i < 4; i++)
                {
                    V a = Rot(i * Mathf.PI * .5f);
                    Line(mouse + 15 * a, mouse + 20 * a, c, 1.3f);
                }
            }
            Fill(new Rect(-5000, -5000, 10000, 5088), Ink);
            Fill(new Rect(-5000, 688, 10000, 5000), Ink);
            Fill(new Rect(-5000, 88, 5040, 600), Ink);
            Fill(new Rect(1240, 88, 5000, 600), Ink);
            Frame(Arena, Fade(Aqua, .52f), 1);
            Cross(Arena.min, 5, White);
            Cross(Arena.max, 5, White);
            Cross(new V(Arena.xMax, Arena.y), 5, White);
            Cross(new V(Arena.x, Arena.yMax), 5, White);
        }

        struct Caption
        {
            public Rect Area;
            public string Value;
            public Font Face;
            public int Size;
            public Color Tint;
            public TextAnchor Align;
            public bool Bold;
        }
        readonly Caption[] captions = new Caption[128];
        int captionCount;
        void Label(float x, float y, float w, float h, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            if (string.IsNullOrEmpty(text) || captionCount >= captions.Length) return;
            captions[captionCount++] = new Caption {
                Area = new Rect(x, y, w, h), Value = text, Face = font, Size = size, Tint = color, Align = align, Bold = bold
            };
        }
        void Center(Rect r, string text, int size, Color color, bool bold = false)
        {
            Label(r.x, r.y, r.width, r.height, text, size, color, Mid, bold);
        }
        void DrawCaption(Caption caption)
        {
            Rect r = caption.Area;
            var layout = new TextGenerationSettings {
                font = caption.Face, fontSize = Mathf.Max(1, Mathf.RoundToInt(caption.Size * scale)), scaleFactor = 1,
                lineSpacing = 1, fontStyle = caption.Bold ? FontStyle.Bold : FontStyle.Normal,
                textAnchor = caption.Align, color = caption.Tint, pivot = new V(0, 1), generationExtents = r.size * scale,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow,
                richText = false
            };
            float preferred = generator.GetPreferredWidth(caption.Value, layout);
            if (preferred > r.width * scale && preferred > 0)
                layout.fontSize = Mathf.Max(1, Mathf.FloorToInt(layout.fontSize * r.width * scale / preferred));
            if (!generator.Populate(caption.Value, layout)) return;
            flat.mainTexture = caption.Face.material.mainTexture;
            if (!flat.SetPass(0)) return;
            GL.Begin(GL.QUADS);
            GL.Color(caption.Tint);
            var vertices = generator.verts;
            for (int i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i];
                GL.TexCoord2(v.uv0.x, v.uv0.y);
                GL.Vertex3(r.x + v.position.x / scale, r.y - v.position.y / scale, 0);
            }
            GL.End();
        }
        void OnPostRender()
        {
            if (!flat || battle == null || !font) return;
            flat.mainTexture = Texture2D.whiteTexture;
            if (!flat.SetPass(0)) return;
            captionCount = 0;
            GL.PushMatrix();
            GL.LoadPixelMatrix(-margin.x / scale, (Screen.width - margin.x) / scale,
                (Screen.height - margin.y) / scale, -margin.y / scale);
            GL.Begin(GL.TRIANGLES);
            Fill(new Rect(0, 0, 1280, 760), Ink);
            if (overlay != Overlay.None) DrawOverlay();
            else if (atTitle) DrawTitle();
            else if (battle.Page == RunPage.Battle) { DrawField(); DrawHud(); }
            else if (battle.Page == RunPage.Paused)
            {
                DrawField();
                Fill(new Rect(0, 0, 1280, 760), Fade(Ink, .83f));
                DrawPause();
            }
            else if (battle.Page == RunPage.WallChoice) DrawWalls();
            else if (battle.Page == RunPage.Intermission) DrawRewards();
            else DrawResult();
            GL.End();
            if (saveRequested && !atTitle && overlay == Overlay.None &&
                (battle.Page == RunPage.Victory || battle.Page == RunPage.Defeat)) SaveJourney();
            for (int i = 0; i < captionCount; i++) DrawCaption(captions[i]);
            GL.PopMatrix();
        }
    }
}
