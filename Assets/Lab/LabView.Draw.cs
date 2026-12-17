using UnityEngine;
using V = UnityEngine.Vector2;
using SimPoint = System.Numerics.Vector2;
using Control = FluxSwarm.LabField.Control;

namespace FluxSwarm
{
    public sealed partial class LabView
    {
        static readonly Color Ink = Hex(0x090f19), Board = Hex(0x101c2b), Grid = Hex(0x1b2b3d);
        static readonly Color White = Hex(0xeff8ff), Dim = Hex(0x98aec4), Aqua = Hex(0x52efe3);
        static readonly Color Amber = Hex(0xffbf52), Blue = Hex(0x8198ff);
        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Fade(Color c, float alpha) { c.a = alpha; return c; }
        static V Vec(SimPoint p) => new V(p.X, p.Y);
        static V Rot(float r) => new V(Mathf.Cos(r), Mathf.Sin(r));
        static void Point(V v) => GL.Vertex3(v.x, v.y, 0);
        static void Tri(V a, V b, V c, Color col)
        {
            GL.Color(col); Point(a); Point(b); Point(c);
        }
        static void Line(V a, V b, Color col, float width = 1)
        {
            var d = (b - a).normalized;
            var n = new V(-d.y, d.x) * (width * .5f);
            Tri(a + n, a - n, b + n, col); Tri(b + n, a - n, b - n, col);
        }
        static void Fill(Rect r, Color col)
        {
            V a = r.min, b = r.max, c = new V(b.x, a.y), d = new V(a.x, b.y);
            Tri(a,c,b,col); Tri(b,d,a,col);
        }
        static void Frame(Rect r, Color col, float w = 1)
        {
            Fill(new Rect(r.x,r.y,r.width,w),col);
            Fill(new Rect(r.x,r.yMax-w,r.width,w),col);
            Fill(new Rect(r.x,r.y,w,r.height),col);
            Fill(new Rect(r.xMax-w,r.y,w,r.height),col);
        }
        static void Arc(V p, float radius, Color color, float width = 2, float amount = 1, float start = -Mathf.PI/2, int sides = 60)
        {
            var a = p + radius * Rot(start);
            int steps = Mathf.Max(1, Mathf.CeilToInt(amount * sides));
            for (int i = 1; i <= steps; i++)
            {
                var b = p + radius * Rot(start + 2*Mathf.PI*amount*i/steps);
                if (width == 0) Tri(p,a,b,color);
                else Line(a,b,color,width);
                a = b;
            }
        }

        void Label(float x, float y, float w, float h, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var layout = new TextGenerationSettings {
                font = font, fontSize = Mathf.Max(1,Mathf.RoundToInt(size * scale)), scaleFactor = 1,
                lineSpacing = 1, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                textAnchor = align, color = color, pivot = new V(0,1),
                generationExtents = new V(w,h) * scale,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow
            };
            if (!textGenerator.Populate(text,layout)) return;
            flat.mainTexture = font.material.mainTexture;
            flat.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(color);
            var verts = textGenerator.verts;
            for (int i=0; i<verts.Count;i++)
            {
                var v = verts[i];
                GL.TexCoord2(v.uv0.x,v.uv0.y);
                GL.Vertex3(x+v.position.x/scale,y-v.position.y/scale,0);
            }
            GL.End();
        }


        static Color Tint(Force mode) => mode==Force.Push ? Amber : mode==Force.Pull ? Aqua : White;
        static readonly Color Rim = Hex(0x354d63), Soft = Hex(0x152537);
        Color Accent => pinning ? Amber : Aqua;

        void DrawArena()
        {
            Fill(Arena,Board);
            for(int i=1;i<20;i++)
                Line(Origin+new V(i*60,0),Origin+new V(i*60,600),i==10?Rim:Grid);
            for(int i=1;i<10;i++)
                Line(Origin+new V(0,i*60),Origin+new V(1200,i*60),i==5?Rim:Grid);
            for(int x=1;x<20;x+=2)
                for(int y=1;y<10;y+=2)
                    Fill(new Rect(Origin.x+x*60-1,Origin.y+y*60-1,2,2),Rim);

            for(int i=0;i<field.Blades.Length;i++)
            {
                var b=field.Blades[i];
                float t=(field.Tick-b.ImpactTick)/30f;
                if (t<1)
                {
                    V normal=Vec(b.ImpactNormal);
                    V along=new V(-normal.y,normal.x);
                    V p=Origin+Vec(b.ImpactPoint)-normal*9;
                    Line(p-along*(30*t+4),p+along*(30*t+4),Fade(Accent,1-t),4);
                    for(int j=-2;j<=2;j++)
                    {
                        V v=normal*(1-.23f*Mathf.Abs(j))+along*j*.45f;
                        V f=p+v*(9+32*t);
                        Line(f,f+v*(10-8*t),Fade(Accent,1-t),2);
                    }
                }
            }

            // The ribbon follows the simulated path, including curves and wall contacts.
            int samples=Mathf.Min(field.Tick,History-1);
            for(int i=0;i<LabField.Count;i++)
            {
                int head=field.Tick%History;
                V last=past[i,head];
                for(int age=1;age<=samples;age++)
                {
                    int next=(head+History-age)%History;
                    V at=past[i,next];
                    float strength=1-age/(float)History;
                    float speed=Mathf.Min(1,(last-at).magnitude/13);
                    if(speed>.025f)
                    {
                        Color tint=pastMode[next]==Force.Push ? Amber : pastMode[next]==Force.Pull ? Aqua : Blue;
                        Line(last,at,Fade(tint,.13f*strength*speed),6.7f*strength+.65f);
                        Line(last,at,Fade(tint,(.15f+.73f*speed)*strength),2.35f*strength+.2f);
                    }
                    last=at;
                }
            }
            foreach(var b in field.Blades) DrawSword(b);

            if(!uiHeld && Arena.Contains(mouse))
            {
                var c=Tint(field.Mode);
                if(field.Mode!=Force.Free)
                {
                    float t=Mathf.Repeat(field.Tick/52f,1);
                    float r=field.Mode==Force.Push ? 16+54*t : 70-54*t;
                    Arc(mouse,r,Fade(c,Mathf.Sin(t*Mathf.PI)*.6f),1.8f);
                }
                Arc(mouse,14,Fade(Ink,.87f),0);
                Arc(mouse,14,c,1.8f);
                Arc(mouse,3,c,0,1,0,12);
                for(int i=0;i<4;i++)
                {
                    V a=Rot(i*Mathf.PI*.5f);
                    Line(mouse+17*a,mouse+21*a,c,1.6f);
                }
            }
        }

        void DrawSword(LabField.Sword b)
        {
            V p=Origin+Vec(b.Position), d=Vec(b.Facing);
            V n=new V(-d.y,d.x);
            float heat=Mathf.Min(1,b.Velocity.Length()/1600f);
            Color col=Color.Lerp(Dim,field.Mode==Force.Push ? Amber : Aqua,Mathf.Min(1,heat*3));
            if(b.Pinned)
            {
                col=Amber;
                V normal=Vec(b.ImpactNormal);
                V along=new V(-normal.y,normal.x);
                V foot=p-normal*8;
                Line(foot-along*9,foot+along*9,Amber,3);
                Line(foot,foot+normal*9,Fade(Amber,.6f),2);
                Arc(p,14,Fade(Amber,.09f),0,1,0,12);
            }
            else if (heat>.15f)
                Line(p-d*11,p+d*10,Fade(col,.16f*heat),11);
            var tip=p+d*(12+4*heat);
            Tri(tip,p-d*7+n*4.6f,p-d*4,Color.Lerp(col,White,.28f+heat*.6f));
            Tri(tip,p-d*7-n*4.6f,p-d*4,col);
            Line(p-d*4,p-d*10,col,1.9f);
        }

        void Trim()
        {
            Fill(new Rect(-5000,-5000,10000,5088),Ink);
            Fill(new Rect(-5000,688,10000,5000),Ink);
            Fill(new Rect(-5000,88,5040,600),Ink);
            Fill(new Rect(1240,88,5000,600),Ink);
            Frame(Arena,Color.Lerp(Rim,Accent,.32f),1.6f);
            for(int k=0;k<4;k++)
            {
                float x=k%2==0?1:-1, y=k<2?1:-1;
                V corner=new V(x>0?40:1240,y>0?88:688);
                Line(corner,corner+V.right*x*21,Accent,3);
                Line(corner,corner+V.up*y*21,Accent,3);
            }
            for(int i=0;i<3;i++)
            {
                V p=new V(47+i*9,30);
                Tri(p+new V(7,-11),p+new V(-3,11),p+new V(6,7),Fade(Aqua,1-i*.23f));
            }
            Fill(BounceButton,pinning ? Soft : Aqua);
            Fill(PinButton,pinning ? Amber : Soft);
            if(BounceButton.Contains(mouse)||PinButton.Contains(mouse))
                Frame(BounceButton.Contains(mouse)?BounceButton:PinButton,White,1.5f);
            Frame(ResetButton,ResetButton.Contains(mouse)?White:Rim,1.5f);
            Frame(DefaultButton,DefaultButton.Contains(mouse)?White:Rim,1.5f);
            int hover=HoverSlider();
            for(int i=0;i<6;i++)
            {
                float x=StartX(i),w=181*field.Settings.Normalized(Parameter(i));
                var c=i==1 ? Amber : i==5 ? Accent : i<2 ? Aqua : Blue;
                bool focus=i==hover || i==dragging;
                Fill(new Rect(x,735,181,4),Rim);
                Fill(new Rect(x,735,w,4),c);
                Arc(new V(x+w,737),focus?7:5.5f,focus?White:c,0,1,0,18);
                if (i==selected) Fill(new Rect(x,750,19,2),c);
            }
        }

        static readonly string[] Names = {"引力强度","斥力强度","径向阻力","切向阻力","滑行阻力","反弹保速","召回保速"};
        static readonly string[] Tips =
        {
            "调大后收剑更快，绕圈所需的时间也更短",
            "调大后更容易把近处的飞剑推到场地边缘",
            "调大后收剑更稳，调小后飞剑会来回穿过中心",
            "调小后更容易保持旋转，调大后剑群更快聚拢",
            "调小后松手滑得更远，也会影响排斥时的速度",
            "调大后反弹更强，只改变垂直墙面的速度",
            "调大后拔剑更快，蓄力来自撞墙时的速度"
        };

        void DrawLabels()
        {
            const TextAnchor left=TextAnchor.MiddleLeft, mid=TextAnchor.MiddleCenter;
            Label(82,9,95,41,"FLUX",27,White,left,true);
            Label(178,10,196,41,"物理实验场",20,White,left,true);
            int active=dragging>=0 ? dragging : HoverSlider();
            string help=active>=0 ? Tips[(int)Parameter(active)] :
                pinning ? (field.Pinned>0 ? "移动鼠标调整剑尖方向，重新按下左键召回" : "右键排斥    撞墙钉住    左键召回") :
                "左键吸引    画圈起旋    松手甩出    右键排斥";
            Label(42,47,475,28,help,16,active>=0 ? White : Dim);
            Label(324,10,185,40,active>=0 ? "拖动滑块或滚轮微调" :
                  field.Mode==Force.Free ? "自由滑行" : field.Mode==Force.Pull ? "吸引" : "排斥",
                  14,active>=0||field.Mode==Force.Free ? Dim : Tint(field.Mode));
            Label(512,12,80,25,"飞行",14,Dim);
            Label(512,34,80,38,(LabField.Count-field.Pinned).ToString("00"),23,Aqua,left,true);
            Label(598,12,80,25,"已钉墙",14,Dim);
            Label(598,34,80,38,field.Pinned.ToString("00"),23,field.Pinned>0?Amber:Dim,left,true);
            Label(693,12,110,25,"当前最高速",14,Dim);
            Label(693,34,110,38,field.PeakSpeed.ToString("0"),23,White,left,true);
            Label(811,22,92,44,"反弹",17,pinning?Dim:Ink,mid,true);
            Label(903,22,92,44,"钉墙",17,pinning?Ink:Dim,mid,true);
            Label(1013,22,112,44,"重置剑群  R",15,White,mid);
            Label(1137,22,103,44,"还原参数",15,White,mid);
            for(int i=0;i<6;i++)
            {
                var k=Parameter(i);
                var x=StartX(i);
                Label(x,696,117,30,Names[(int)k],16,selected==i?White:Dim,left,selected==i);
                float value=field.Settings[k];
                string number=i==5 ? (value*100).ToString("0")+"%" : value.ToString(i<2?"0":"0.##");
                Label(x+92,696,89,30,number,16,White,TextAnchor.MiddleRight,true);
            }
        }

        void OnPostRender()
        {
            if(!flat) return;
            flat.mainTexture=Texture2D.whiteTexture;
            if(!flat.SetPass(0)) return;
            GL.PushMatrix();
            GL.LoadPixelMatrix(-margin.x/scale,(Screen.width-margin.x)/scale,
                (Screen.height-margin.y)/scale,-margin.y/scale);
            GL.Begin(GL.TRIANGLES);
            DrawArena();
            Trim();
            GL.End();
            DrawLabels();
            GL.PopMatrix();
        }
    }
}
