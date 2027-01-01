using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("ILUHIN · Microsoft 365")]
[assembly: AssemblyProduct("Выборочная установка Microsoft 365")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace Iluhin {
    partial class Window : Form {
        const int W=852,H=648;
        static readonly string[] Descriptions={"Документы","Таблицы","Презентации","Классическая почта","Заметки","Базы данных"};
        readonly Plan plan=new Plan();
        readonly ToolTip hint=new ToolTip{InitialDelay=380,ReshowDelay=100};
        readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>();
        readonly float zoom;
        bool light,busy;
        string conflict;
        Button install,export,open,selectAll,info,theme;
        readonly Button[] tiles=new Button[6];
        readonly Button[] fields=new Button[3];
        Color Ink { get {return Hex(light ? "16171a":"f1efea");} }
        Color Soft { get {return Hex(light ? "51545a":"b9b8b6");} }
        Color Edge { get {return Color.FromArgb(light ? 40:42,Ink);} }
        Color Accent { get {return Hex("ffb627");} }
        Color Highlight { get {return light ? Hex("a96100") : Accent;} }
        static Color Hex(string code) {return ColorTranslator.FromHtml("#"+code);}
        static readonly bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
        static readonly string Typeface=Windows ? "Segoe UI":"Liberation Sans";

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
        [STAThread] static int Main(string[] args) {
            try {
                if(Windows) SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if(args.Length>0) return ProgressChannel.Run(args);
                using(var window=new Window(Inventory.Scan())) Application.Run(window);
                return 0;
            } catch(Exception ex) {
                ShowNotice(null,args.Length==7 && args[6]=="1","Не удалось продолжить",ex.Message,true,null);
                return 1;
            }
        }

        // Owner-drawn buttons retain tab order, focus, Space and accessible names.
        class Tile : Button {
            public Action<Graphics,bool> Render;
            public float ScaleFactor;
            public Tile() {
                FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
                UseVisualStyleBackColor=false;
                SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer,true);
                Cursor=Cursors.Hand;
            }
            protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e); Invalidate();}
            protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e); Invalidate();}
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                var state=g.Save();
                try {
                    // The WinForms back buffer can still hold another button's pixels.
                    // Restore this tile in device pixels before drawing translucent layers.
                    var bg=Parent==null ? null : Parent.BackgroundImage;
                    if(bg==null) g.Clear(BackColor);
                    else {
                        g.InterpolationMode=InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        g.DrawImage(bg,ClientRectangle,Bounds,GraphicsUnit.Pixel);
                    }
                    g.ScaleTransform(ScaleFactor,ScaleFactor);
                    Prepare(g);
                    Render(g,Enabled && ClientRectangle.Contains(PointToClient(MousePosition)));
                    if(Focused && ShowFocusCues) Box(g,3,3,Width/ScaleFactor-6,Height/ScaleFactor-6,12,
                        Color.Transparent,Color.FromArgb(195,Color.DodgerBlue),2);
                } finally { g.Restore(state); }
            }
        }
        Button Add(string name,int x,int y,int w,int h,Action click,Action<Graphics,bool> paint) {
            var b=new Tile{AccessibleName=name,Render=paint,ScaleFactor=zoom,
                Bounds=Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h)),TabIndex=Controls.Count};
            b.Click+=(s,e)=>click(); Controls.Add(b);
            return b;
        }
        int Px(float n) {return (int)Math.Round(n*zoom);}
        static void Prepare(Graphics g) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        }
        static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,Color edge,float width=1) {
            using(var path=new GraphicsPath()) {
                float d=r*2;
                path.AddArc(x,y,d,d,180,90); path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90); path.AddArc(x,y+h-d,d,d,90,90); path.CloseFigure();
                using(var b=new SolidBrush(fill)) g.FillPath(b,path);
                if(edge.A!=0) using(var p=new Pen(edge,width)) g.DrawPath(p,path);
            }
        }
        static void Line(Graphics g,Color c,float width,params int[] pts) {
            var v=new Point[pts.Length/2];
            for(int i=0;i<v.Length;i++) v[i]=new Point(pts[i*2],pts[2*i+1]);
            using(var p=new Pen(c,width){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                g.DrawLines(p,v);
        }
        static void Label(Graphics g,string value,float x,float y,float w,float size,Color c,bool bold=false,bool center=false) {
            using(var font=new Font(Typeface,size,bold ? FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(c))
            using(var format=new StringFormat(StringFormat.GenericTypographic){
                Alignment=center ? StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,
                FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                g.DrawString(value,font,brush,new RectangleF(x,y-18,w,36),format);
        }
        void ImageAt(Graphics g,string name,int x,int y,int w,int h) {
            if(!images.ContainsKey(name)) {
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png"))
                using(var bmp=new Bitmap(stream)) images[name]=new Bitmap(bmp);
            }
            g.DrawImage(images[name],new Rectangle(x,y,w,h));
        }
        static void Aura(Graphics g,int x,int y,int r,Color color) {
            using(var path=new GraphicsPath()) {
                path.AddEllipse(x-r,y-r,r*2,r*2);
                using(var gradient=new PathGradientBrush(path){CenterColor=color,SurroundColors=new[]{Color.FromArgb(0,color)}})
                    g.FillPath(gradient,path);
            }
        }
        void Backdrop() {
            var old=BackgroundImage;
            var bmp=new Bitmap(ClientSize.Width,ClientSize.Height);
            using(var g=Graphics.FromImage(bmp)) {
                Prepare(g); g.ScaleTransform(zoom,zoom);
                g.Clear(Hex(light ? "eceef1":"151517"));
                Aura(g,684,30,440,Color.FromArgb(light ? 48:34,Accent));
                Aura(g,40,566,410,Color.FromArgb(light ? 21:15,Hex("6e82ff")));
                g.SetClip(new Rectangle(0,0,W,443));
                for(int i=0;i<360;i+=20) {
                    using(var brush=new LinearGradientBrush(new Point(690,-1),new Point(690,445),
                        Color.FromArgb(light ? 30:14,Accent),Color.FromArgb(0,Accent)))
                        g.FillPie(brush,-360,-1000,2000,2000,i,5);
                }
                g.ResetClip();
                // The square monogram and Oswald lettering follow iluh.in.
                var state=g.Save();
                g.TranslateTransform(32,16); g.ScaleTransform(.53f,.53f);
                using(var b=new SolidBrush(Accent)) g.FillRectangle(b,6,6,9,9);
                using(var b=new SolidBrush(Ink)) {
                    g.FillPolygon(b,new[]{new Point(22,6),new Point(58,6),new Point(58,58),new Point(6,58),new Point(6,22),
                        new Point(15,22),new Point(15,49),new Point(49,49),new Point(49,15),new Point(22,15)});
                    g.FillPolygon(b,new[]{new Point(22,22),new Point(42,22),new Point(42,42),new Point(34,42),
                        new Point(34,30),new Point(30,30),new Point(30,42),new Point(22,42)});
                }
                g.Restore(state);
                Label(g,"iluh.in",74,33,90,19,Ink,true);
                ImageAt(g,light ? "darktext":"title",34,78,364,48);
                Label(g,plan.Existing ? "Выберите нужные приложения Office" :
                    "Выберите приложения для установки",36,151,338,17,Soft);
                Line(g,Edge,1,382,144,382,159);

                ImageAt(g,"m365_48x1",593,36,141,141);
                Line(g,Edge,1,36,540,816,540);
                using(var p=new Pen(Edge,1)) g.DrawRectangle(p,0,0,W-1,H-1);
            }
            BackgroundImage=bmp;
            if(old!=null) old.Dispose();
            Invalidate(true);
        }
        void Card(Graphics g,int i,bool hover) {
            bool yes=plan.Has(i);
            var border=yes ? Color.FromArgb(hover ? 255:190,Highlight) : hover ? Soft : Edge;
            var fill=yes ? Color.FromArgb(light ? 55:23,Accent) :
                Color.FromArgb(light ? (hover?230:168):(hover?26:12),Color.White);
            Box(g,1,1,250,90,17,fill,border,yes?1.5f:1);
            ImageAt(g,Plan.Apps[i].ToLowerInvariant(),15,22,48,48);
            Label(g,Plan.Apps[i],76,34,132,18,Ink,true);
            Label(g,Descriptions[i],76,59,165,14,Soft);
            Box(g,213,16,21,21,10.5f,yes ? Accent : Color.Transparent,yes ? Accent : Color.FromArgb(112,Soft),1.4f);
            if(yes) Line(g,Hex("241904"),2.2f,219,26,222,29,228,23);
        }
        void Field(Graphics g,int i,bool hover) {
            int w=i==0 ? 328 : i==1 ? 236 : 188;
            string[] captions={"Подписка","Язык Office","Разрядность"};
            string value=i==0 ? Plan.Editions[plan.Product] : i==1 ? (plan.Existing ? "Текущие языки":Plan.Languages[plan.Language]) : plan.Bits+" бита";
            Box(g,1,1,w-2,70,15,Color.FromArgb(light ? 165:9,Color.White),hover ? Soft:Edge);
            Label(g,captions[i],17,21,w-43,13,Soft);
            Label(g,value,17,47,w-42,16,Ink,true);
            if(!plan.Existing && (i!=2 || Environment.Is64BitOperatingSystem))
                Line(g,Soft,1.8f,w-31,33,w-26,38,w-21,33);
            else {
                using(var pen=new Pen(Soft,1.5f)) g.DrawArc(pen,w-29,29,8,11,180,180);
                Box(g,w-31,34,12,10,2,Color.Transparent,Soft,1.3f);
            }
        }
        void HeaderButton(Graphics g,int i,bool hover) {
            if(hover) Box(g,1,1,36,36,12,i==2 ? Hex("cd3535") : Color.FromArgb(28,Ink),Color.Transparent);
            Color c=hover && i==2 ? Color.White:Ink;
            if(i==2) { Line(g,c,1.7f,13,13,25,25); Line(g,c,1.7f,25,13,13,25); }
            if(i==1) Line(g,c,1.7f,12,19,26,19);
            if(i==0) {
                using(var p=new Pen(c,1.65f)) {
                    if(light) {
                        using(var path=new GraphicsPath()) {

                            path.AddBezier(19,10,6,11,8,30,21,28);
                            path.AddBezier(21,28,25,27,28,24,28,20);
                            path.AddBezier(28,20,20,22,16,15,19,10);g.DrawPath(p,path);
                        }
                    } else {
                        g.DrawEllipse(p,14,14,10,10);
                        for(int j=0;j<8;j++) {
                            double t=j*Math.PI/4;
                            g.DrawLine(p,19+(float)Math.Cos(t)*8,19+(float)Math.Sin(t)*8,
                                         19+(float)Math.Cos(t)*10,19+(float)Math.Sin(t)*10);
                        }
                    }
                }
            }
        }
        void Notice(Graphics g,bool hover) {
            var c=hover ? Ink:Highlight;
            Line(g,c,2,14,12,25,16,25,24,23,30,19,34,14,37,9,34,5,30,3,24,3,16,14,12);
            Line(g,c,2,9,24,13,28,20,20);
            Label(g,"Обновления Office",38,14,305,15,Ink,true);
            Label(g,"Только выбранные приложения",38,37,305,14,Soft);
            using(var pen=new Pen(Soft,1.3f)) g.DrawEllipse(pen,199,7,14,14);
            Label(g,"i",199,14,14,11,Soft,true,true);
        }
        void ActionButton(Graphics g,bool primary,bool hover) {
            int w=primary ? 224:161;
            var fill=primary ? (hover ? Hex("ffc650"):Accent) : Color.FromArgb(hover ? 27:8,Ink);
            if(!busy && primary && (plan.Mask==0 || conflict!=null)) fill=Color.FromArgb(130,fill);
            Box(g,1,1,w-2,54,18,fill,primary ? Color.Transparent:Edge);
            if(busy) {DrawProgress(g,primary);return;}
            if(primary) {
                var c=Hex("211702");
                string title=conflict!=null ? "Проверить" : plan.Existing ? "Применить":"Установить";
                Label(g,title+(conflict==null ? "  ·  "+Enumerable.Range(0,Plan.Apps.Length).Count(plan.Has) : ""),6,28,178,17,c,true,true);
                Line(g,c,2,178,28,196,28); Line(g,c,2,189,21,196,28,189,35);
            } else {
                Line(g,Ink,1.7f,25,18,25,30); Line(g,Ink,1.7f,20,25,25,30,30,25);
                Line(g,Ink,1.7f,16,31,16,36,34,36,34,31);
                Label(g,"Сохранить XML",41,28,117,13.3f,Ink,true,true);
            }
        }

        internal Window(Inventory inv,float? scale=null) {
            animation.Tick+=TickProgress;
            Text=Install.Title;
            FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.None; DoubleBuffered=true; BackgroundImageLayout=ImageLayout.None;
            var area=Screen.PrimaryScreen.WorkingArea;
            using(var g=CreateGraphics()) zoom=scale ?? Math.Min(g.DpiX/96f,Math.Min((area.Height-18f)/H,(area.Width-18f)/W));
            ClientSize=new Size(Px(W),Px(H));
            if(Windows) Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            conflict=inv.Conflict;
            if(inv.Found) {
                plan.Product=inv.Product; plan.Existing=true; plan.Bits=inv.Bits; plan.Mask=inv.Mask;
            }
            for(int i=0;i<6;i++) {
                int k=i;
                tiles[i]=Add(Plan.Apps[k],36+264*(i%3),185+104*(i/3),252,92,
                    ()=>{plan.Mask^=1<<k;RefreshState();},(g,h)=>Card(g,k,h));
                tiles[i].AccessibleRole=AccessibleRole.CheckButton;
            }
            selectAll=Add("Выбрать все",391,132,126,37,()=>{plan.Mask=plan.Mask==63?0:63;RefreshState();},
                (g,h)=>Label(g,plan.Mask==63 ? "Снять выбор":"Выбрать все",8,19,118,14,h ? Ink:Highlight,true,true));
            for(int i=0;i<3;i++) {
                int k=i;
                int x=new int[]{36,378,628}[i],w=new int[]{328,236,188}[i];
                fields[i]=Add("",x,439,w,72,()=>Choose(k),(g,h)=>Field(g,k,h));
            }
            open=Add("Открыть XML",668,391,148,37,OpenProfile,(g,h)=>{
                var c=h ? Highlight:Soft;
                Line(g,c,1.5f,19,25,19,12,25,12,28,15,36,15,36,18);
                Line(g,c,1.5f,19,25,22,18,39,18,36,25,19,25);
                Label(g,"Открыть XML",47,19,101,13.5f,c,true);
            });
            hint.SetToolTip(open,"Загрузить сохранённый выбор и сравнить с установленным Office");
            info=Add("Как работают обновления",36,569,355,52,Explain,Notice);
            export=Add("Сохранить конфигурацию XML",417,566,161,56,Save,(g,h)=>ActionButton(g,false,h));
            install=Add("Установить",592,566,224,56,BeginInstall,(g,h)=>ActionButton(g,true,h));
            theme=Add("Сменить тему",693,13,38,38,()=>{ light=!light; Backdrop(); },(g,h)=>HeaderButton(g,0,h));
            hint.SetToolTip(theme,"Сменить тему");
            Add("Свернуть",755,13,38,38,()=>WindowState=FormWindowState.Minimized,(g,h)=>HeaderButton(g,1,h));
            Add("Закрыть",797,13,38,38,Close,(g,h)=>HeaderButton(g,2,h));
            hint.SetToolTip(info,"Как работают исключения и обновления Office");
            hint.SetToolTip(export,"Сохранить настройки Office Deployment Tool без установки");
            hint.SetToolTip(tiles[3],"Классический Outlook. Новый Outlook для Windows исключён.");
            MouseDown+=(s,e)=>{if(Windows && e.Button==MouseButtons.Left) {
                ReleaseCapture(); SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
            }};
            FormClosing+=(s,e)=>{if(busy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true;};
            RefreshState();
            Backdrop();
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=e.Graphics; var state=g.Save();
            g.ScaleTransform(zoom,zoom); Prepare(g);
            var status=busy ? Detail :
                conflict!=null ? "Другая версия Office. Доступен экспорт XML" :
                plan.Mask==0 ? "Выберите хотя бы одно приложение" :
                plan.Existing ? "Обнаружена установленная версия Microsoft 365" :
                "Параметры установки";
            Label(g,status,37,410,busy ? 773:630,15,conflict!=null || plan.Mask==0 ? Highlight:Ink,true);
            if(!busy && conflict==null && !plan.Existing && plan.Mask!=0) Line(g,Edge,1,255,411,660,411);
            g.Restore(state);
        }
        void RefreshState() {
            for(int i=0;i<6;i++) {
                tiles[i].Enabled=!busy;
                tiles[i].AccessibleName=Plan.Apps[i]+(plan.Has(i) ? ", выбрано":", не выбрано");
            }
            for(int i=0;i<3;i++) {
                fields[i].Enabled=!busy && !plan.Existing && (i!=2 || Environment.Is64BitOperatingSystem);
                fields[i].AccessibleName=i==0 ? "Подписка "+Plan.Editions[plan.Product] :
                    i==1 ? "Язык "+(plan.Existing?"текущий":Plan.Languages[plan.Language]) : plan.Bits+" бита";
            }
            selectAll.AccessibleName=plan.Mask==63 ? "Снять выбор":"Выбрать все";
            selectAll.Enabled=open.Enabled=!busy;
            install.Enabled=!busy && (plan.Mask!=0 || conflict!=null);
            export.Enabled=!busy && plan.Mask!=0;
            if(!busy) install.AccessibleName=conflict!=null ? "Подробнее о версии Office":"Установить "+plan.Selected;
            Invalidate(true);
        }
        void OpenProfile() {
            using(var dialog=new OpenFileDialog{Filter="ILUHIN 365 (*.xml)|*.xml"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                try {
                    Plan saved;
                    using(var input=dialog.OpenFile()) saved=Plan.Restore(input);
                    var inv=Inventory.Scan();
                    inv.ApplyProfile(plan,saved);
                    conflict=inv.Conflict;
                    Backdrop();
                    RefreshState();
                    if(inv.Found) {
                        var notes=inv.Check(plan);
                        Report("Сохранённый выбор — "+plan.Selected+"\n\n"+(notes.Count==0 ?
                            "Состав Office и исключения совпадают." : string.Join("\n",notes)+
                            "\n\nЧтобы вернуть сохранённый состав, нажмите «Применить»."),notes.Count!=0);
                    }
                } catch(Exception ex) {Report("Не удалось открыть профиль. "+ex.Message,true);}
            }
        }
        void Save() {
            using(var dialog=new SaveFileDialog{Filter="Office Deployment Tool (*.xml)|*.xml",FileName="Microsoft365.xml"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                try {plan.Xml().Save(dialog.FileName);}
                catch(Exception ex) {Report(ex.Message,true);}
            }
        }
        void Explain() {
            var inv=Inventory.Scan();
            string current=inv.Found ? "\n\nПроверка по текущему выбору ("+inv.Version+")\n"+
                string.Join("\n",inv.Check(plan).DefaultIfEmpty("Состав и исключения совпадают.")) : "";
            Report("Office сохраняет исключения Click-to-Run для обычных обновлений. Автообновления и общие файлы Office остаются.\n\n"+
                "Установка через Windows, Microsoft Store или политику организации управляется отдельно. Сохраните XML, чтобы сверить состав после обновления или восстановления через «Открыть XML».\n\n"+
                "Сейчас исключены\n"+ExcludedNames(plan)+current,false,"Обновления Office");
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                animation.Dispose();
                hint.Dispose();
                foreach(var image in images.Values) image.Dispose();
                if(BackgroundImage!=null) {var old=BackgroundImage;BackgroundImage=null;old.Dispose();}
            }
            base.Dispose(disposing);
        }
    }
}
