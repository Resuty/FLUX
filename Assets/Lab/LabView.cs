using UnityEngine;
using UnityEngine.InputSystem;
using V = UnityEngine.Vector2;
using P = System.Numerics.Vector2;
using Control = FluxSwarm.LabField.Control;
using WallRule = FluxSwarm.LabField.WallRule;

namespace FluxSwarm
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class LabView : MonoBehaviour
    {
        const float BoardW = 1280, BoardH = 760;
        static readonly V Origin = new V(40,88);
        static readonly Rect Arena = new Rect(40,88,Swarm.Width,Swarm.Height);
        static readonly Rect BounceButton = new Rect(811,22,92,44);
        static readonly Rect PinButton = new Rect(903,22,92,44);
        static readonly Rect ResetButton = new Rect(1013,22,112,44);
        static readonly Rect DefaultButton = new Rect(1137,22,103,44);

        readonly LabField field = new LabField();
        const int History = 32;
        readonly V[,] past = new V[LabField.Count,History];
        readonly Force[] pastMode = new Force[History];

        Material flat;
        Font font;
        readonly TextGenerator textGenerator = new TextGenerator(128);
        float scale, remainder;
        V margin, mouse;
        P previous;
        bool inField, uiHeld, blockUntilRelease, hasFocus=true;
        int dragging=-1, selected=3;

        bool pinning => field.Walls == WallRule.Pin;
        Control Parameter(int i) => i==5 && pinning ? Control.Recall : (Control)i;
        static float StartX(int i) => 42 + i*203;
        static Rect Track(int i) => new Rect(StartX(i),694,181,59);

        void Awake()
        {
            Application.targetFrameRate=120;
            QualitySettings.vSyncCount=0;
            flat=new Material(Resources.Load<Shader>("Field"));
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","Arial"},22);
            Fit();
            mouse=Origin+Vec(Swarm.Center);
            ResetSwords();
        }

        void OnDestroy()
        {
            Cursor.visible=true;
            if (flat) Destroy(flat);
            if (font) Destroy(font);
        }

        void Fit()
        {
            V size=new V(Screen.width,Screen.height);
            scale=Mathf.Max(.01f,Mathf.Min(size.x/BoardW,size.y/BoardH));
            margin=(size-new V(BoardW,BoardH)*scale)*.5f;
        }

        void ResetSwords()
        {
            field.Reset();
            previous=field.Aim;
            remainder=0;
            inField=false;
            dragging=-1;
            SaveTrace();
        }

        void SaveTrace()
        {
            int head=field.Tick%History;
            pastMode[head]=field.Mode;
            for(int i=0;i<LabField.Count;i++) past[i,head]=Origin+Vec(field.Blades[i].Position);
        }

        void OnApplicationFocus(bool focused)
        {
            hasFocus=focused;
            if (focused) return;
            Cursor.visible=true;
            blockUntilRelease=true;
            inField=uiHeld=false;
            dragging=-1;
            remainder=0;
        }

        void Update()
        {
            Fit();
            var m=Mouse.current;
            if (m==null || !hasFocus) return;
            var p=m.position.ReadValue();
            mouse=(new V(p.x,Screen.height-p.y)-margin)/scale;
            var kb=Keyboard.current;
            ReadFrame(Time.unscaledDeltaTime,m.leftButton.isPressed,m.rightButton.isPressed,
                m.leftButton.wasPressedThisFrame,m.rightButton.wasPressedThisFrame,
                kb!=null && kb.rKey.wasPressedThisFrame,m.scroll.ReadValue().y);
            Cursor.visible=!Arena.Contains(mouse) || uiHeld;
        }

        int HoverSlider()
        {
            for(int i=0;i<6;i++) if(Track(i).Contains(mouse)) return i;
            return -1;
        }

        void ReadFrame(float seconds,bool left,bool right,bool tapL,bool tapR,bool reset,float wheel)
        {
            if (reset)
            {
                ResetSwords();
                blockUntilRelease=true;
                return;
            }
            if (!left && !right && !tapL && !tapR)
            {
                inField=uiHeld=blockUntilRelease=false;
                dragging=-1;
            }
            int hover=HoverSlider();
            if (!blockUntilRelease && !inField && !uiHeld && (tapL||tapR))
            {
                inField=Arena.Contains(mouse);
                uiHeld=!inField;
                if (uiHeld && tapL)
                {
                    if (BounceButton.Contains(mouse)) field.SelectWalls(WallRule.Rebound);
                    else if (PinButton.Contains(mouse)) field.SelectWalls(WallRule.Pin);
                    else if (ResetButton.Contains(mouse)) { ResetSwords(); return; }
                    else if (DefaultButton.Contains(mouse)) field.Settings.Restore();
                    else if (hover>=0)
                    {
                        selected=hover;
                        if (mouse.y>=722) dragging=hover;
                    }
                }
            }
            if (dragging>=0 && (left||tapL))
                field.Settings.Adjust(Parameter(dragging),(mouse.x-StartX(dragging))/181f);
            if (wheel!=0 && dragging<0)
            {
                if (hover>=0 && !inField) selected=hover;
                var k=Parameter(selected);
                field.Settings.Adjust(k,field.Settings.Normalized(k)+.02f*Mathf.Sign(wheel));
            }

            Force mode=!inField || blockUntilRelease ? Force.Free :
                right||tapR ? Force.Push : left||tapL ? Force.Pull : Force.Free;
            var local=mouse-Origin;
            var aim=(!uiHeld && Arena.Contains(mouse)) || inField
                ? new P(Mathf.Clamp(local.x,0,Swarm.Width),Mathf.Clamp(local.y,0,Swarm.Height))
                : field.Aim;

            // Queue very short presses even when a render frame is shorter than a simulation step.
            remainder+=Mathf.Clamp(seconds,0,.1f);
            int steps=Mathf.FloorToInt(remainder/LabField.Dt);
            if (steps==0 && inField && (tapL||tapR)) steps=1;
            remainder-=steps*LabField.Dt;
            for(int i=1;i<=steps;i++)
            {
                field.Step(P.Lerp(previous,aim,i/(float)steps),mode);
                SaveTrace();
            }
            if (steps>0) previous=aim;
        }
    }
}
