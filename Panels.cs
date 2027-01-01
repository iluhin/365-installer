using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Iluhin {
    partial class Window {
        // Both the elevated installer and the selector use the same themed surfaces.
        sealed class Surface : Form {
            public readonly float ScaleUI;
            public readonly Color Ink,Muted,Gold,Border,Paper;
            public readonly bool Light;
            public int D(int x) {return (int)Math.Round(x*ScaleUI);}
            protected override CreateParams CreateParams {
                get {var p=base.CreateParams;if(Windows) p.ClassStyle|=0x20000;return p;}
            }
            public Surface(bool light,float scale) {
                Light=light; ScaleUI=scale;
                Ink=Hex(light?"18191c":"f1efea");Muted=Hex(light?"52555c":"c1bfbc");
                Gold=Hex(light?"925700":"ffb627");Border=Color.FromArgb(light?48:55,Ink);
                Paper=Hex(light?"f9fafc":"212125");
                FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
                BackColor=Paper;DoubleBuffered=true;ShowInTaskbar=false;
                BackgroundImageLayout=ImageLayout.None;
            }
            public void LayoutPanel(int width,int height,int radius,Action<Graphics> draw) {
                ClientSize=new Size(D(width),D(height));
                using(var path=new GraphicsPath()) {
                    int d=D(radius*2);
                    path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d,0,d,d,270,90);
                    path.AddArc(Width-d,Height-d,d,d,0,90);path.AddArc(0,Height-d,d,d,90,90);
                    path.CloseFigure();Region=new Region(path);
                }
                var bmp=new Bitmap(Width,Height);
                using(var g=Graphics.FromImage(bmp)) {
                    g.Clear(Paper);Prepare(g);g.ScaleTransform(ScaleUI,ScaleUI);
                    draw(g);
                    Box(g,.6f,.6f,width-1.2f,height-1.2f,radius,Color.Transparent,Border);
                }
                BackgroundImage=bmp;
            }
            public Button Item(string label,int x,int y,int width,int height,Action<Graphics,bool> draw,Action click) {
                var b=new Tile { AccessibleName=label,ScaleFactor=ScaleUI,Render=draw,TabIndex=Controls.Count,
                    Bounds=Rectangle.FromLTRB(D(x),D(y),D(x+width),D(y+height)) };
                b.Click+=(s,e)=>click(); Controls.Add(b);
                return b;
            }
            public Button Command(string text,int x,int y,int width,bool primary,DialogResult result) {
                return Item(text,x,y,width,46,(g,h)=>{
                    var c=primary ? Hex(h?"ffc752":"ffb627") : Color.FromArgb(h?32:8,Ink);
                    Box(g,1,1,width-2,44,14,c,primary?Color.Transparent:Border);
                    Label(g,text,0,23,width,15,primary?Hex("211702"):Ink,true,true);
                },()=>DialogResult=result);
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys key) {
                if(key==Keys.Escape) {Close();return true;}
                if(key==Keys.Down || key==Keys.Up) {
                    SelectNextControl(ActiveControl,key==Keys.Down,true,true,true);return true;
                }
                return base.ProcessCmdKey(ref msg,key);
            }
            protected override void Dispose(bool disposing) {
                if(disposing && BackgroundImage!=null) {
                    var bmp=BackgroundImage;BackgroundImage=null;bmp.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        void Choose(int field) {
            var anchor=fields[field];
            string[] options=field==0?Plan.Editions : field==1?Plan.Languages : new[]{Ui.T("64 бита","64-bit"),Ui.T("32 бита","32-bit")};
            int selected=field==0?plan.Product : field==1?plan.Language : plan.Bits==64?0:1;
            int width=new[]{328,236,188}[field], row=42, height=row*options.Length+16;
            var menu=new Surface(light,zoom){StartPosition=FormStartPosition.Manual,Text=anchor.AccessibleName};
            menu.LayoutPanel(width,height,17,g=>{});
            var pt=anchor.PointToScreen(Point.Empty);
            var screen=Screen.FromControl(anchor).WorkingArea;
            int y=pt.Y-menu.Height-Px(7);
            if(y<screen.Top) y=pt.Y+anchor.Height+Px(7);
            menu.Location=new Point(Math.Max(screen.Left,Math.Min(pt.X,screen.Right-menu.Width)),
                Math.Max(screen.Top,Math.Min(y,screen.Bottom-menu.Height)));
            for(int i=0;i<options.Length;i++) {
                int index=i;
                bool chosen=index==selected;
                var b=menu.Item(options[i],8,8+row*i,width-16,row,(g,over)=>{
                    if(chosen || over) Box(g,1,1,width-18,row-2,11,
                        chosen?Color.FromArgb(light?57:32,Accent):Color.FromArgb(20,Ink),Color.Transparent);
                    Label(g,options[index],13,21,width-69,15,chosen?Highlight:Ink,chosen);
                    if(chosen) Line(g,Highlight,2.2f,width-48,21,width-44,25,width-36,17);
                },()=>{
                    if(field==0) plan.Product=index;
                    if(field==1) plan.Language=index;
                    if(field==2) plan.Bits=index==0?64:32;
                    menu.Close();RefreshState();anchor.Focus();
                });
                if(chosen) {menu.ActiveControl=b;b.AccessibleName+=Ui.T(", выбрано",", selected");}
            }
            menu.Deactivate+=(s,e)=>{if(!menu.IsDisposed && menu.Visible) menu.BeginInvoke(new Action(menu.Close));};
            menu.Show(this);
        }

        static string ExcludedNames(Plan p) {
            return string.Join(", ",p.Excluded.Select(id=>{
                switch(id) {
                    case "Lync":return Ui.T("Skype для бизнеса","Skype for Business");
                    case "OutlookForWindows":return Ui.T("новый Outlook","new Outlook");
                    case "M365Copilot":return "Microsoft 365 Copilot";
                    case "M365Companion":return "Microsoft 365 Companions";
                    default:return id;
                }
            }));
        }
        internal static DialogResult ConfirmInstall(Plan p,bool light,string local=null) {
            string body=Ui.T("Исключить из пакета\n","Excluded from Office\n")+ExcludedNames(p)+"\n\n"+
                (p.Existing?Ui.T("Неотмеченные приложения пакета могут быть удалены. Сохраните документы и закройте Office.\n\n","Unselected Office apps may be removed. Save your documents and close Office.\n\n"):"")+
                (local==null?Ui.T("Файлы Office загрузятся с серверов Microsoft. Для временных файлов понадобится несколько ГБ.","Microsoft will download Office. Temporary files require several GB."):Ui.T("Папка с файлами Office — ","Office source — ")+local)+
                Ui.T(" Автообновления включены. Для активации нужна лицензия."," Automatic updates will be enabled. Activation requires a license.");
            return ShowNotice(null,light,p.Existing?Ui.T("Изменить состав Office?","Change Office apps?"):Ui.T("Установить Microsoft 365?","Install Microsoft 365?"),body,false,p,
                local==null?Ui.T("С диска…","From disk…"):null);
        }
        void Report(string message,bool warning=false,string title=null) {
            ShowNotice(this,light,title??(warning?Ui.T("Обратите внимание","Please check"):"Microsoft 365"),message,warning,null);
        }
        static void Logo(Graphics g,string icon,int x,int y,int size) {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(icon+".png"))
            using(var image=new Bitmap(stream)) g.DrawImage(image,x,y,size,size);
        }
        internal static DialogResult ShowNotice(Window owner,bool light,string title,string message,bool warning,Plan plan,
            string alternative=null,string primary=null) {
            const int width=554, margin=28, lineWidth=width-2*margin;
            bool confirm=plan!=null;
            float scale;
            using(var screen=Graphics.FromHwnd(IntPtr.Zero)) scale=owner==null?screen.DpiX/96f:owner.zoom;
            int count=confirm?Enumerable.Range(0,Plan.Apps.Length).Count(plan.Has):0;
            int bodyY=confirm?(count>3?214:173):94;
            int bodyHeight;
            using(var font=new Font(Typeface,15,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic)) {
                using(var sample=new Bitmap(1,1))
                using(var g=Graphics.FromImage(sample)) {
                    Prepare(g);
                    bodyHeight=(int)Math.Ceiling(g.MeasureString(message,font,lineWidth-10,fmt).Height)+12;
                }
                int visible=Math.Min(395,bodyHeight),height=bodyY+visible+96;
                var area=owner==null?Screen.PrimaryScreen.WorkingArea:Screen.FromControl(owner).WorkingArea;
                scale=Math.Min(scale,Math.Min((area.Height-20f)/height,(area.Width-20f)/width));
                using(var popup=new Surface(light,scale)) {
                    popup.Text=title;popup.AccessibleDescription=(confirm?plan.Selected+"\n":"")+message;
                    popup.StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
                    popup.ShowInTaskbar=owner==null;
                    if(Windows) popup.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    popup.LayoutPanel(width,height,22,g=>{
                        Aura(g,485,0,275,Color.FromArgb(light?46:28,Hex("ffb627")));
                        Logo(g,"m365_48x1",25,21,48);
                        Label(g,confirm?Plan.Products[plan.Product]:"MICROSOFT 365",86,31,440,12,popup.Gold,true);
                        Label(g,title,85,56,440,23,popup.Ink,true);
                        if(confirm) {
                            Label(g,Plan.Editions[plan.Product]+"   ·   "+plan.Bits+Ui.T(" бита   ·   ","-bit   ·   ")+
                                (plan.Existing?Ui.T("Текущие языки","Installed languages"):Plan.Languages[plan.Language]),margin,97,lineWidth,15,popup.Muted);
                            int item=0;
                            for(int i=0;i<Plan.Apps.Length;i++) if(plan.Has(i)) {
                                int x=margin+(item%3)*168,y=118+(item/3)*41;
                                Box(g,x,y,160,36,11,Color.FromArgb(light?40:23,Hex("ffb627")),Color.FromArgb(100,popup.Gold));
                                Logo(g,Plan.Apps[i].ToLowerInvariant(),x+10,y+6,24);
                                Label(g,Plan.Apps[i],x+42,y+18,113,14,popup.Ink,true);
                                item++;
                            }
                        }
                        if(warning) Line(g,popup.Gold,2,margin,81,width-margin,81);
                        if(bodyHeight<=visible) using(var brush=new SolidBrush(popup.Ink))
                            g.DrawString(message,font,brush,new RectangleF(margin,bodyY,lineWidth,visible),fmt);
                        Line(g,popup.Border,1,margin,height-83,width-margin,height-83);
                    });
                    if(bodyHeight>visible) {
                        var details=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,
                            BackColor=popup.Paper,ForeColor=popup.Ink,Font=new Font(Typeface,15*scale,GraphicsUnit.Pixel),
                            ScrollBars=ScrollBars.Vertical,Text=message.Replace("\r","").Replace("\n","\r\n"),
                            Bounds=new Rectangle(popup.D(margin),popup.D(bodyY),popup.D(lineWidth),popup.D(visible))};
                        popup.Controls.Add(details);
                    }
                    int yBtn=height-65;
                    var ok=popup.Command(primary??(confirm?(plan.Existing?Ui.T("Применить","Apply"):Ui.T("Установить","Install")):Ui.T("Понятно","Got it")),
                        363,yBtn,163,true,DialogResult.OK);
                    if(confirm || alternative!=null) {
                        var cancel=popup.Command(Ui.T("Отмена","Cancel"),220,yBtn,132,false,DialogResult.Cancel);
                        popup.CancelButton=cancel;popup.ActiveControl=cancel;
                    } else {popup.AcceptButton=ok;popup.ActiveControl=ok;}
                    if(alternative!=null) popup.Command(alternative,28,yBtn,171,false,DialogResult.Retry);
                    return owner==null ? popup.ShowDialog() : popup.ShowDialog(owner);
                }
            }
        }
    }
}
