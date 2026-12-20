using UnityEngine;
using V = UnityEngine.Vector2;

namespace FluxSwarm
{
    public sealed partial class RunView
    {
        // 次のステップでイベントが消え、敵の番号も再利用され得るため、毎ステップ直後に位置を保存する。
        struct Pulse
        {
            public V From, To;
            public int Until;
            public RunDamageKind Kind;
        }

        const int Lifetime = 20;
        readonly Pulse[] pulses = new Pulse[36];
        int pulseIndex, damageUntil, damageTaken, healUntil, healAmount, nextSound;
        Cue pending;
        enum Cue { None, Hit, Wall, Lightning, Shatter, Heal, Alert, Hurt, Select, Clear, Victory, Defeat }
        readonly AudioClip[] clips = new AudioClip[(int)Cue.Defeat + 1];
        AudioSource sound;

        void ClearFeedback()
        {
            System.Array.Clear(pulses, 0, pulses.Length);
            pulseIndex = damageUntil = damageTaken = nextSound = 0;
            healUntil = healAmount = 0;
            pending = Cue.None;
            sound.Stop();
        }

        void CollectFeedback()
        {
            if (battle.Healed > 0)
            {
                healAmount = battle.Healed + (battle.Tick < healUntil ? healAmount : 0);
                healUntil = battle.Tick + 96;
                damageUntil = 0;
                QueueCue(Cue.Heal);
            }
            foreach (var warning in battle.Warnings)
                if (warning.StartTick == battle.Tick) QueueCue(Cue.Alert);
            foreach (var e in battle.Events)
            {
                if (e.Kind == RunDamageKind.EnemyAttack)
                {
                    if (e.Amount > 0)
                    {
                        healUntil = 0;
                        if (damageUntil != battle.Tick + 72) damageTaken = 0;
                        damageTaken += (int)e.Amount;
                        damageUntil = battle.Tick + 72;
                        QueueCue(Cue.Hurt);
                    }
                    continue;
                }
                switch (e.Kind)
                {
                    case RunDamageKind.Reflection:
                    case RunDamageKind.Crossing:
                        QueueCue(Cue.Hit);
                        continue;
                    case RunDamageKind.Lightning:
                        QueueCue(Cue.Lightning);
                        break;
                    case RunDamageKind.Shatter:
                    case RunDamageKind.Explosion:
                    case RunDamageKind.Thermal:
                        QueueCue(Cue.Shatter);
                        break;
                    case RunDamageKind.RecallShock:
                    case RunDamageKind.WallShock:
                        QueueCue(Cue.Wall);
                        break;
                    default: continue;
                }
                V at = Origin + Vec(battle.Enemies[e.Target].Position);
                pulses[pulseIndex] = new Pulse {
                    From = e.Origin < 0 ? at : Origin + Vec(battle.Enemies[e.Origin].Position),
                    To = at, Kind = e.Kind, Until = battle.Tick + Lifetime
                };
                pulseIndex = (pulseIndex + 1) % pulses.Length;
            }
        }

        void DrawPickup(RunPickup item)
        {
            V p = Origin + Vec(item.Position);
            int age = battle.Tick - item.SpawnTick;
            float life = 1 - age / (float)RunPickup.Lifetime;
            float radius = 17 + 1.6f * Mathf.Sin(age * .07f);
            Color tint = age < RunPickup.Delay ? White : Mint;
            Arc(p, radius + 5, Fade(Mint, .12f), 0);
            Arc(p, radius, Ink, 0);
            Arc(p, radius, tint, 2.5f, life);
            Line(p - V.right * 9, p + V.right * 9, tint, 5);
            Line(p - V.up * 9, p + V.up * 9, tint, 5);
        }

        void DrawFeedback()
        {
            foreach (var pulse in pulses)
            {
                float alpha = (pulse.Until - battle.Tick) / (float)Lifetime;
                if (alpha <= 0) continue;
                if (pulse.Kind == RunDamageKind.Lightning)
                {
                    V d = pulse.To - pulse.From;
                    V bend = new V(-d.y, d.x).normalized * Mathf.Min(d.magnitude * .08f, 10);
                    V a = pulse.From + d * .33f + bend;
                    V b = pulse.From + d * .64f - bend;
                    Color edge = Fade(Blue, .8f * alpha);
                    Line(pulse.From, a, edge, 3);
                    Line(a, b, edge, 3);
                    Line(b, pulse.To, edge, 3);
                    Line(pulse.From, pulse.To, Fade(White, .6f * alpha));
                }
                else
                {
                    bool ice = pulse.Kind == RunDamageKind.Shatter;
                    Color color = ice ? Aqua : pulse.Kind == RunDamageKind.Explosion ||
                        pulse.Kind == RunDamageKind.Thermal ? Orange : Accent;
                    Arc(pulse.To, 12 + (1 - alpha) * 36, Fade(color, .8f * alpha), 2.6f, 1, 0, ice ? 6 : 24);
                }
            }
            float hurt = (damageUntil - battle.Tick) / 72f;
            if (hurt > 0) Frame(Arena, Fade(Red, .85f * hurt), 6);
        }

        void InitSound()
        {
            if (!GetComponent<AudioListener>()) gameObject.AddComponent<AudioListener>();
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
            Tone(Cue.Hit, 780, 465, .065f);
            Tone(Cue.Wall, 390, 190, .10f);
            Tone(Cue.Lightning, 1380, 465, .09f);
            Tone(Cue.Shatter, 1220, 1870, .16f);
            Tone(Cue.Heal, 490, 920, .21f);
            Tone(Cue.Alert, 335, 470, .18f);
            Tone(Cue.Hurt, 190, 52, .28f);
            Tone(Cue.Select, 523, 784, .13f);
            Tone(Cue.Clear, 659, 988, .30f);
            Tone(Cue.Victory, 523, 1046, .58f);
            Tone(Cue.Defeat, 247, 98, .52f);
        }

        void Tone(Cue cue, float from, float to, float length)
        {
            const int rate = 44100;
            var samples = new float[Mathf.RoundToInt(length * rate)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float progress = t / length;
                float phase = 2 * Mathf.PI * t * Mathf.Lerp(from, to, progress * .5f);
                float envelope = Mathf.Min(1, t * 320) * (1 - progress) * (1 - progress);
                samples[i] = envelope * (.18f * Mathf.Sin(phase) + .055f * Mathf.Sin(phase * 2.01f));
            }
            AudioClip clip = AudioClip.Create(cue.ToString(), samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            clips[(int)cue] = clip;
        }

        void QueueCue(Cue cue)
        {
            if (cue > pending) pending = cue;
        }

        void PlayFeedback()
        {
            if (pending == Cue.None) return;
            if (pending >= Cue.Alert || battle.Tick >= nextSound)
            {
                sound.PlayOneShot(clips[(int)pending], pending >= Cue.Alert ? .95f : .48f);
                nextSound = battle.Tick + (pending >= Cue.Alert ? 22 : 10);
            }
            pending = Cue.None;
        }

        void Chime(Cue cue)
        {
            pending = Cue.None;
            sound.Stop();
            sound.PlayOneShot(clips[(int)cue]);
        }
    }
}
