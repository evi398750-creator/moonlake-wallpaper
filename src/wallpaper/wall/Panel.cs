using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace Moonlake
{
    public sealed class Dashboard : Form
    {
        static readonly Color Night = Color.FromArgb(11, 20, 32);
        static readonly Color Gold = Color.FromArgb(249, 211, 148);
        static readonly Color Ink = Color.FromArgb(237, 243, 249);
        static readonly Color Subtle = Color.FromArgb(168, 187, 207);
        const int Wide = 600, High = 452;
        readonly Command toggle, quit, login;
        readonly Bitmap art;
        string state = "未启用", help = "";
        bool active;
        float scale;
        public Dashboard(Action toggle, Action quit, Action changeLogin)
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "月夜壁纸";
            BackColor = Night;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            art = LoadPicture();
            this.toggle = new Command("启用壁纸", 1, toggle, 0);
            this.quit = new Command("完全退出", 0, quit, 1);
            login = new Command("登录时自动运行", 2, changeLogin, 2);
            Controls.AddRange(new Control[] { this.toggle, this.quit, login });
            using (var screen = Graphics.FromHwnd(IntPtr.Zero)) SizeFor(screen.DpiX);
        }

        // Keep only the small preview while the dashboard is open.
        static Bitmap LoadPicture()
        {
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Moonlake.jpg");
            if (!File.Exists(file)) return null;
            try
            {
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var src = Image.FromStream(input))
                {
                    var result = new Bitmap(1200, 540, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(result))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        float s = Math.Max(1200f / src.Width, 540f / src.Height);
                        g.DrawImage(src, (1200 - src.Width * s) * .5f, (540 - src.Height * s) * .35f,
                                    src.Width * s, src.Height * s);
                    }
                    return result;
                }
            }
            catch { return null; }
        }

        public void RefreshState(bool active, bool autoStart, string state, string help)
        {
            state = state ?? "";
            help = help ?? "";
            if (this.state == state && this.help == help && active == this.active && autoStart == login.On) return;
            this.active = active;
            this.state = state;
            this.help = help;
            toggle.Text = active ? "停止壁纸" : "启用壁纸";
            login.On = autoStart;
            login.AccessibleDescription = autoStart ? "已开启" : "已关闭";
            login.Invalidate();
            Invalidate();
        }

        int Px(int v) { return (int)Math.Round(v * scale); }
        void SizeFor(float dpi)
        {
            scale = Math.Max(1f, dpi / 96f);
            ClientSize = new Size(Px(Wide), Px(High));
            login.SetBounds(Px(26), Px(270), Px(548), Px(56));
            quit.SetBounds(Px(318), Px(345), Px(112), Px(43));
            toggle.SetBounds(Px(442), Px(345), Px(128), Px(43));
        }
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x02E0 && login != null) SizeFor((int)(message.WParam.ToInt64() & 65535));
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && art != null) art.Dispose();
            base.Dispose(disposing);
        }
        static void Write(Graphics g, string text, Color color, float size, RectangleF box, bool center, bool title, bool wrap)
        {
            using (var f = new Font(title ? "SimSun" : "Microsoft YaHei UI", size,
                                    title ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(color))
            using (var fmt = new StringFormat())
            {
                fmt.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                fmt.LineAlignment = StringAlignment.Center;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                if (!wrap) fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, f, b, box, fmt);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(scale,scale);
            if (art != null) g.DrawImage(art, new Rectangle(0, 0, Wide, 270));
            else
            {
                using (var sky = new LinearGradientBrush(new Rectangle(-1,-1,Wide+2,272), Color.FromArgb(15,31,54), Color.FromArgb(35,68,105),45f))
                    g.FillRectangle(sky, 0, 0, Wide, 270);
                var random = new Random(88);
                for (int i = 0; i < 154; ++i)
                {
                    float r = .65f + i % 5 * .26f;
                    g.FillEllipse(Brushes.AliceBlue, random.Next(Wide), random.Next(244), r, r);
                }
                g.FillEllipse(Brushes.Cornsilk, 449, 54, 51, 51);
                using (var b = new SolidBrush(Color.FromArgb(31,59,92))) g.FillEllipse(b, 465, 48, 47, 47);
            }
            using (var shade = new LinearGradientBrush(new Rectangle(0, 0, Wide, 270), Color.Transparent, Night, 90f))
            {
                shade.InterpolationColors = new ColorBlend {
                    Colors = new[] {Color.FromArgb(0, Night), Color.FromArgb(18, Night), Color.FromArgb(180, Night), Night},
                    Positions = new[] {0f, .42f, .78f, 1f}
                };
                g.FillRectangle(shade, 0, 0, Wide, 270);
            }
            Write(g, "月夜壁纸", Color.FromArgb(255,228,175), 34, new RectangleF(25,173,535,47), false,true,false);
            Write(g, "全屏时继续播放。运行《无畏契约》、锁屏或播放登录动画时暂停。", Ink,14,new RectangleF(28,219,545,32),false,false,false);
            using (var p = new Pen(Color.FromArgb(44,61,78))) g.DrawLine(p,30,326,570,326);
            bool issue = state.Contains("失败") || state.Contains("错误") || state.Contains("无法");
            bool paused = state.Contains("暂停") || state.Contains("等待");
            Color dot = issue ? Color.FromArgb(253,161,124) : (paused ? Gold : (active ? Color.FromArgb(132,222,192) : Subtle));
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, 30,362,8,8);
            Write(g, state,Ink,14,new RectangleF(46,345,265,43),false,false,false);
            string note = String.IsNullOrWhiteSpace(help) ?
                (active ? "关闭此窗口后，仍可在系统托盘中管理壁纸。" : "停止播放后，桌面保留所选壁纸的静态画面。") : help;
            Write(g, note, Subtle,13,new RectangleF(28,396,544,44),false,false,true);
        }
        sealed class Command : Button
        {
            readonly int kind;
            bool over, down;
            internal bool On;
            public Command(string label, int type, Action run, int index)
            {
                Text = label;
                kind = type;
                AccessibleName = kind == 2 ? label : null;
                Cursor = Cursors.Hand;
                BackColor = Night;
                TabIndex = index;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                Click += delegate { if (run != null) run(); };
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
            static GraphicsPath Rounded(float x, float y, float w, float h, float r)
            {
                float d = r * 2;
                var path = new GraphicsPath();
                path.AddArc(x,y,d,d,180,90);
                path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);
                path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();
                return path;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Night);
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float w = kind == 2 ? 548 : (kind == 1 ? 128 : 112);
                float h = kind == 2 ? 56 : 43;
                g.ScaleTransform(Width/w, Height/h);
                if (kind == 2)
                {
                    Write(g, Text, over ? Gold : Ink,14,new RectangleF(2,0,360,h),false,false,false);
                    Color track = On ? Gold : (over ? Color.FromArgb(82,107,134) : Color.FromArgb(58,78,98));
                    using (var b = new SolidBrush(track))
                    using (var p = Rounded(w-45,17,41,22,11)) g.FillPath(b,p);
                    using (var b = new SolidBrush(On ? Night : Ink)) g.FillEllipse(b,On ? w-23 : w-42,20,16,16);
                }
                else
                {
                    Color fill = kind == 1 ? (over ? Color.FromArgb(255,225,180) : Gold)
                                           : (over ? Color.FromArgb(36,56,79) : Color.FromArgb(24,40,57));
                    if (down) fill = ControlPaint.Dark(fill, .07f);
                    using (var p = Rounded(.5f,.5f,w-1,h-1,6))
                    using (var b = new SolidBrush(fill))
                    using (var edge = new Pen(kind == 1 ? fill : Color.FromArgb(73,96,117)))
                    {
                        g.FillPath(b,p); g.DrawPath(edge,p);
                    }
                    Write(g,Text,kind == 1 ? Night : Ink,14,new RectangleF(0,0,w,h),true,false,false);
                }
                if (Focused && ShowFocusCues)
                    using (var p = new Pen(kind == 1 ? Night : Gold) { DashStyle = DashStyle.Dot })
                        g.DrawRectangle(p,3,3,w-6,h-6);
            }
        }
    }
}
