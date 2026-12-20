using static FluxSwarm.FluxText;
using UnityEngine;
using UnityEngine.InputSystem;
using V = UnityEngine.Vector2;
using P = System.Numerics.Vector2;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class RunView : MonoBehaviour
    {
        const int History = 64;
        static readonly V Origin = new V(40, 88);
        static readonly Rect Arena = new Rect(40, 88, 1200, 600);
        static readonly Rect StartButton = new Rect(112, 408, 320, 64);
        static readonly Rect SettingsButton = new Rect(112, 490, 320, 55);
        static readonly Rect ExitButton = new Rect(112, 558, 320, 55);
        static readonly Rect PauseButton = new Rect(1176, 20, 64, 46);
        static readonly Rect BounceCard = new Rect(208, 211, 412, 353);
        static readonly Rect PinCard = new Rect(660, 211, 412, 353);
        static readonly Rect ContinueButton = new Rect(450, 306, 380, 55);
        static readonly Rect PauseSettings = new Rect(450, 375, 380, 49);
        static readonly Rect RestartButton = new Rect(450, 437, 380, 49);
        static readonly Rect PauseMenu = new Rect(450, 499, 380, 49);
        static readonly Rect VolumeDown = new Rect(414, 320, 52, 48);
        static readonly Rect VolumeUp = new Rect(814, 320, 52, 48);
        static readonly Rect VolumeTrack = new Rect(484, 320, 312, 48);
        static readonly Rect HelpButton = new Rect(414, 408, 452, 52);
        static readonly Rect BackButton = new Rect(414, 482, 452, 52);
        static readonly Rect HelpBack = new Rect(465, 607, 350, 51);
        static readonly Rect RetryButton = new Rect(88, 591, 224, 57);
        static readonly Rect MenuButton = new Rect(327, 591, 224, 57);
        static readonly Rect SaveButton = new Rect(798, 560, 296, 52);
        static readonly Rect Plot = new Rect(646, 220, 600, 300);
        static Rect RewardCard(int slot) => new Rect(102 + slot * 368, 174, 340, 430);

        enum Overlay { None, Settings, Help }
        Overlay overlay;
        readonly V[,] past = new V[RunCards.MaxSwords, History];
        readonly Force[] pastMode = new Force[History];
        readonly V[] hitPoint = new V[RunCards.MaxSwords];
        readonly int[] hitTick = new int[RunCards.MaxSwords];
        readonly bool[] reflected = new bool[RunCards.MaxSwords];
        readonly TextGenerator generator = new TextGenerator(128);
        RunBattle battle;
        Material flat;
        Font font;
        float scale, remainder;
        V margin, mouse;
        P previous;
        bool atTitle, blocked, heldInArena, focus = true, waitingRelease;
        int traceCount, seed, volume = 80;
        bool draggingVolume, saveRequested;
        bool saveError;
        string saveMessage = "";

        void Awake()
        {
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 0;
            var cameraView = GetComponent<Camera>();
            cameraView.clearFlags = CameraClearFlags.SolidColor;
            cameraView.backgroundColor = Ink;
            cameraView.cullingMask = 0;
            flat = new Material(Resources.Load<Shader>("Field"));
            LoadLanguage();
            Fit();
            mouse = Origin + Vec(Swarm.Center);
            seed = Random.Range(0, 100000);
            InitSound();
            sound.volume = volume / 100f;
            ShowTitle();
        }

        void OnDestroy()
        {
            Cursor.visible = true;
            foreach (var clip in clips) if (clip) Destroy(clip);
            if (flat) Destroy(flat);
            foreach (var face in langFonts) if (face) Destroy(face);
        }

        void Fit()
        {
            V size = new V(Screen.width, Screen.height);
            scale = Mathf.Max(.01f, Mathf.Min(size.x / 1280f, size.y / 760f));
            margin = (size - new V(1280, 760) * scale) * .5f;
        }

        void IsolateClick()
        {
            blocked = true;
            heldInArena = false;
            draggingVolume = false;
            remainder = 0;
            previous = battle.Aim;
            Cursor.visible = true;
        }

        void ClearTrace()
        {
            ClearFeedback();
            traceCount = 0;
            for (int i = 0; i < hitTick.Length; i++) hitTick[i] = -1000;
            SaveTrace();
        }

        void ShowTitle()
        {
            atTitle = true;
            waitingRelease = false;
            overlay = Overlay.None;
            saveRequested = false;
            saveMessage = "";
            battle = new RunBattle(seed);
            ResetJourney();
            ClearTrace();
            IsolateClick();
        }

        void StartRun()
        {
            atTitle = false;
            overlay = Overlay.None;
            IsolateClick();
            waitingRelease = true;
            Chime(Cue.Select);
        }

        void NewRun(bool immediately)
        {
            seed = (seed + 37) % 100000;
            ShowTitle();
            if (immediately) StartRun();
        }

        void SaveTrace()
        {
            CollectFeedback();
            int head = battle.Tick % History;
            pastMode[head] = battle.Mode;
            for (int i = 0; i < battle.Swords.Count; i++)
                past[i, head] = Origin + Vec(battle.Swords[i].Position);
            traceCount = Mathf.Min(History, traceCount + 1);
            RecordJourney(head);
            foreach (var damage in battle.Events)
            {
                if (damage.Kind != RunDamageKind.Crossing && damage.Kind != RunDamageKind.Reflection) continue;
                int sword = damage.Source;
                hitPoint[sword] = past[sword, head];
                hitTick[sword] = battle.Tick;
                reflected[sword] = damage.Kind == RunDamageKind.Reflection;
            }
        }

        void OnApplicationFocus(bool focused)
        {
            focus = focused;
            if (focused || battle == null) return;
            sound.Stop();
            if (!atTitle && battle.Page == RunPage.Battle) battle.SetPaused(true);
            waitingRelease = false;
            IsolateClick();
        }

        void ChangeOverlay(Overlay next)
        {
            if (overlay == Overlay.Settings)
            {
                PlayerPrefs.SetInt(VolumeKey, volume);
                PlayerPrefs.Save();
            }
            overlay = next;
            IsolateClick();
            Chime(Cue.Select);
        }

        void Pause(bool value)
        {
            battle.SetPaused(value);
            sound.Stop();
            IsolateClick();
            waitingRelease = !value;
        }

        void SetVolume(int value, bool preview)
        {
            volume = Mathf.Clamp(value, 0, 100);
            sound.volume = volume / 100f;
            if (preview) Chime(Cue.Select);
        }

        void OverlayInput(bool tap, bool left)
        {
            if (overlay == Overlay.Help)
            {
                if (tap && HelpBack.Contains(mouse)) ChangeOverlay(Overlay.Settings);
                return;
            }
            if (draggingVolume)
            {
                SetVolume(Mathf.RoundToInt((mouse.x - VolumeTrack.x) / VolumeTrack.width * 100), !left);
                if (!left) IsolateClick();
                return;
            }
            if (!tap) return;
            for (int i = 0; i < LanguageNames.Length; i++)
            {
                if (!LangButton(i).Contains(mouse)) continue;
                Current = (FluxLanguage)i;
                font = FontFor(Current);
                PlayerPrefs.SetInt(LanguageKey, i);
                PlayerPrefs.Save();
                IsolateClick();
                Chime(Cue.Select);
                return;
            }
            if (VolumeDown.Contains(mouse)) SetVolume(volume - 10, true);
            else if (VolumeUp.Contains(mouse)) SetVolume(volume + 10, true);
            else if (VolumeTrack.Contains(mouse))
            {
                draggingVolume = left;
                SetVolume(Mathf.RoundToInt((mouse.x - VolumeTrack.x) / VolumeTrack.width * 100), !left);
            }
            else if (HelpButton.Contains(mouse)) ChangeOverlay(Overlay.Help);
            else if (BackButton.Contains(mouse)) ChangeOverlay(Overlay.None);
        }

        void MenuInput()
        {
            if (atTitle)
            {
                if (StartButton.Contains(mouse)) StartRun();
                else if (SettingsButton.Contains(mouse)) ChangeOverlay(Overlay.Settings);
                else if (ExitButton.Contains(mouse)) Application.Quit();
                return;
            }
            if (battle.Page == RunPage.Paused)
            {
                if (ContinueButton.Contains(mouse)) Pause(false);
                else if (PauseSettings.Contains(mouse)) ChangeOverlay(Overlay.Settings);
                else if (RestartButton.Contains(mouse)) NewRun(true);
                else if (PauseMenu.Contains(mouse)) NewRun(false);
            }
            else if (battle.Page == RunPage.WallChoice)
            {
                if (!BounceCard.Contains(mouse) && !PinCard.Contains(mouse)) return;
                if (battle.ChooseWalls(BounceCard.Contains(mouse) ? WallRule.Rebound : WallRule.Pin))
                {
                    IsolateClick();
                    Chime(Cue.Select);
                }
            }
            else if (battle.Page == RunPage.Intermission)
            {
                for (int i = 0; i < battle.Offers.Count; i++)
                {
                    if (!RewardCard(i).Contains(mouse)) continue;
                    if (battle.Choose(battle.Offers[i]))
                    {
                        ClearTrace();
                        IsolateClick();
                        waitingRelease = true;
                        Chime(Cue.Select);
                    }
                    break;
                }
            }
            else if (battle.Page == RunPage.Victory || battle.Page == RunPage.Defeat)
            {
                if (RetryButton.Contains(mouse)) NewRun(true);
                else if (MenuButton.Contains(mouse)) NewRun(false);
                else if (SaveButton.Contains(mouse) && !saveRequested)
                {
                    saveRequested = true;
                    saveError = false;
                    saveMessage = T("正在保存…", "保存しています…", "Saving…");
                    IsolateClick();
                }
            }
        }

        void Update()
        {
            Fit();
            var device = Mouse.current;
            if (!focus || device == null) return;
            V position = device.position.ReadValue();
            mouse = (new V(position.x, Screen.height - position.y) - margin) / scale;
            bool left = device.leftButton.isPressed, right = device.rightButton.isPressed;
            bool tapLeft = device.leftButton.wasPressedThisFrame;
            bool tapRight = device.rightButton.wasPressedThisFrame;
            var keyboard = Keyboard.current;
            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (escape && overlay != Overlay.None)
            {
                ChangeOverlay(overlay == Overlay.Help ? Overlay.Settings : Overlay.None);
                return;
            }
            if (escape && !atTitle && (battle.Page == RunPage.Battle || battle.Page == RunPage.Paused))
            {
                Pause(battle.Page == RunPage.Battle);
                return;
            }
            if (waitingRelease)
            {
                if (left || right || tapLeft || tapRight) return;
                waitingRelease = false;
                blocked = false;
                previous = battle.Aim;
                remainder = 0;
                if (battle.Page != RunPage.Battle) return;
            }
            if (blocked)
            {
                if (!left && !right && !tapLeft && !tapRight) blocked = false;
                if (atTitle || overlay != Overlay.None || battle.Page != RunPage.Battle) return;
            }
            if (overlay != Overlay.None)
            {
                OverlayInput(tapLeft, left);
                return;
            }
            if (atTitle || battle.Page != RunPage.Battle)
            {
                Cursor.visible = true;
                if (tapLeft) MenuInput();
                return;
            }
            if (!left && !right && !tapLeft && !tapRight) heldInArena = false;
            if (!blocked && !heldInArena && (tapLeft || tapRight))
            {
                if (Arena.Contains(mouse)) heldInArena = true;
                else if (tapLeft && PauseButton.Contains(mouse))
                {
                    Pause(true);
                    return;
                }
                else blocked = true;
            }
            bool controlling = !blocked && heldInArena;
            Cursor.visible = blocked || !Arena.Contains(mouse);
            V local = mouse - Origin;
            P aim = !blocked && (Arena.Contains(mouse) || controlling) ?
                new P(Mathf.Clamp(local.x, 0, 1200), Mathf.Clamp(local.y, 0, 600)) : battle.Aim;
            remainder += Mathf.Clamp(Time.unscaledDeltaTime, 0, .1f);
            int steps = Mathf.Max(0, Mathf.FloorToInt(remainder / Swarm.Dt));
            // 短い入力を逃さないように1ステップ先に進め、次回の経過時間で調整する。
            if (steps == 0 && ((controlling && (tapLeft || tapRight)) ||
                (!controlling && battle.Mode != Force.Free))) steps = 1;
            remainder -= steps * Swarm.Dt;
            for (int i = 1; i <= steps; i++)
            {
                battle.Step(new RunInput(P.Lerp(previous, aim, i / (float)steps),
                    controlling && (left || tapLeft), controlling && (right || tapRight)));
                SaveTrace();
                if (battle.Page != RunPage.Battle)
                {
                    Chime(battle.Page == RunPage.Defeat ? Cue.Defeat :
                        battle.Page == RunPage.Victory ? Cue.Victory : Cue.Clear);
                    IsolateClick();
                    return;
                }
            }
            PlayFeedback();
            if (steps > 0) previous = aim;
        }
    }
}
