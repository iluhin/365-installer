using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Iluhin {
    enum Step { Elevate, Confirm, Download, Verify, Prepare, OfficeDownload, Stream, Configure, Diagnose, Decision, Cleanup, Audit, Image, Mount }

    // One-way progress reports. Only the installer process's exit code triggers an audit.
    static class ProgressChannel {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd,int message,IntPtr step,IntPtr percent);
        public static readonly int Message=Environment.OSVersion.Platform==PlatformID.Win32NT ?
            RegisterWindowMessage("iluh.in.365.Progress.1"):0;

        public static int Run(string[] args) {
            if(args.Length==9) Ui.English=args[7]=="1";
            if(args.Length!=9 || (args[7]!="0" && args[7]!="1") ||
               (args[8]!="-" && (args[8].Length!=1 || args[8][0]<'A' || args[8][0]>'Z')) || (args[6]!="0" && args[6]!="1")) throw new ArgumentException(Ui.T("Неверные параметры запуска.","Invalid launch parameters."));
            var plan=Plan.Parse(args.Take(5).ToArray());
            using(var owner=Process.GetProcessById(int.Parse(args[5]))) {
                var hwnd=owner.MainWindowHandle;
                return Install.Run(plan,args[6]=="1",args[8],(step,percent)=>{
                    if(hwnd!=IntPtr.Zero && Message!=0 && !owner.HasExited)
                        PostMessage(hwnd,Message,new IntPtr((int)step),new IntPtr(percent));
                });
            }
        }
    }

    partial class Window {
        readonly Timer animation=new Timer{Interval=40};
        readonly Stopwatch elapsed=new Stopwatch();
        Step step;
        int progress=-1,shownSecond=-1;

        protected override void WndProc(ref Message m) {
            if(busy && ProgressChannel.Message!=0 && m.Msg==ProgressChannel.Message) {
                long code=m.WParam.ToInt64(), value=m.LParam.ToInt64();
                if(code>=(int)Step.Confirm && code<=(int)Step.Cleanup && (int)step<=(int)Step.Cleanup && value>=-1 && value<=100)
                    SetStep((Step)code,(int)value);
                return;
            }
            base.WndProc(ref m);
        }
        string Operation {
            get {
                switch(step) {
                    case Step.Image:return "IMG"+(progress<0?"…":"  ·  "+progress+"%");
                    case Step.Mount:return Ui.T("Подключение","Mounting image");
                    case Step.Elevate:return Ui.T("Запрос прав","Admin access");
                    case Step.Confirm:return Ui.T("Подтверждение","Confirmation");
                    case Step.Download:return progress<0 ? Ui.T("Загрузка ODT","Downloading ODT") : Ui.T("Загрузка · ","Download · ")+progress+"%";
                    case Step.Verify:return Ui.T("Проверка подписи","Verifying signature");
                    case Step.Prepare:return Ui.T("Подготовка","Preparing");
                    case Step.OfficeDownload:return Ui.T("Загрузка Office","Getting Office");
                    case Step.Diagnose:return Ui.T("Диагностика","Diagnostics");
                    case Step.Decision:return Ui.T("Ожидаем выбор","Awaiting input");
                    case Step.Stream:
                    case Step.Configure:return Ui.T("Установка Office","Installing Office");
                    case Step.Cleanup:return Ui.T("Очистка","Cleaning up");
                    default:return Ui.T("Проверка Office","Checking Office");
                }
            }
        }
        string Detail {
            get {
                switch(step) {
                    case Step.Image:return Ui.T("Скачиваем образ Office с officecdn.microsoft.com","Downloading the Office image from officecdn.microsoft.com");
                    case Step.Mount:return Ui.T("Подключаем образ в режиме чтения","Mounting the disk image as read-only");
                    case Step.Elevate:return Ui.T("Подтвердите запрос прав администратора в окне Windows","Approve the Windows administrator prompt");
                    case Step.Confirm:return Ui.T("Проверьте выбранные приложения и подтвердите установку","Review your selection and confirm installation");
                    case Step.Download:return Ui.T("Скачиваем Office Deployment Tool с сервера Microsoft","Downloading the Office Deployment Tool from Microsoft");
                    case Step.Verify:return Ui.T("Проверяем цифровую подпись и издателя установщика","Verifying the installer signature and publisher");
                    case Step.Prepare:return Ui.T("Готовим конфигурацию и список исключений","Preparing configuration and exclusions");
                    case Step.OfficeDownload:return Ui.T("Скачиваем файлы Office. Это может занять несколько минут","Downloading Office files. This may take a few minutes");
                    case Step.Configure:return Ui.T("Устанавливаем выбранные приложения из файлов на диске","Installing selected apps from local media");
                    case Step.Diagnose:return Ui.T("Проверяем свободное место и доступность файлов Office","Checking available space and Office file availability");
                    case Step.Decision:return Ui.T("Выберите действие в окне диагностики","Choose an action in the diagnostics window");
                    case Step.Stream:return Ui.T("Microsoft загружает файлы и устанавливает приложения Office","Microsoft is downloading and installing Office");
                    case Step.Cleanup:return Ui.T("Удаляем временные файлы установщика","Removing temporary installation files");
                    default:return Ui.T("Сверяем установленные приложения и исключения","Checking installed apps and update exclusions");
                }
            }
        }
        void SetStep(Step current,int percent=-1) {
            step=current;progress=percent;
            install.AccessibleName=Operation;
            Invalidate(new Rectangle(Px(32),Px(390),Px(788),Px(40)));
            install.Invalidate();
        }
        void TickProgress(object sender,EventArgs e) {
            install.Invalidate();
            int seconds=(int)elapsed.Elapsed.TotalSeconds;
            if(seconds!=shownSecond) {
                shownSecond=seconds;
                export.Invalidate();
            }
        }
        void DrawProgress(Graphics g,bool primary) {
            if(!primary && step==Step.Image) {
                Label(g,Ui.T("Пауза","Pause"),0,16,161,15,Ink,true,true);
                Label(g,elapsed.Elapsed.ToString(@"hh\:mm\:ss"),0,37,161,13,Soft,false,true);
                return;
            }
            if(!primary) {
                Label(g,Ui.T("Прошло","Elapsed"),0,15,161,13,Soft,false,true);
                Label(g,elapsed.Elapsed.ToString(elapsed.Elapsed.TotalHours<1 ? @"mm\:ss":@"hh\:mm\:ss"),0,37,161,18,Ink,true,true);
                return;
            }
            var color=Hex("211702");
            using(var track=new Pen(Color.FromArgb(52,color),2.6f))
            using(var arc=new Pen(color,2.6f){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}) {
                g.DrawEllipse(track,17,19,18,18);
                bool measured=(step==Step.Download || step==Step.Image) && progress>=0;
                g.DrawArc(arc,17,19,18,18,measured ? -90f:(float)(elapsed.Elapsed.TotalMilliseconds*.35%360),
                    measured ? Math.Max(5,progress*3.6f):110f);
            }
            Label(g,Operation,40,28,177,15.5f,color,true,true);
        }
        void SetBusy(bool active) {
            busy=active;
            open.Visible=!active;
            theme.Enabled=info.Enabled=!active;
            if(active) {
                elapsed.Restart(); shownSecond=-1;
                SetStep(Step.Elevate);
                animation.Start();
            } else {
                animation.Stop();elapsed.Stop();
            }
            RefreshState();
        }
        async Task BeginInstall(string drive) {
            if(conflict!=null) {Report(conflict,true);return;}
            if(plan.Mask==0) return;
            if(!Windows) {Report(Ui.T("Установка доступна только в Windows.","Installation is available only on Windows."),true);return;}
            // StartSource blocks duplicate clicks. A mounted image continues the same operation.
            if(busy) SetStep(Step.Elevate);
            else SetBusy(true);
            try {
                string args=plan.Arguments+" "+Process.GetCurrentProcess().Id+(light ? " 1":" 0")+(Ui.English?" 1 ":" 0 ")+drive;
                var start=new ProcessStartInfo(Application.ExecutablePath,args) {
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,ErrorDialog=false
                };
                int code=await Task.Run(()=>{
                    using(var child=Process.Start(start)) {
                        child.WaitForExit();return child.ExitCode;
                    }
                });
                if(code==1 || code==2) return; // the worker displayed an error or the user cancelled
                if(code!=0) throw new InvalidOperationException(Ui.T("Процесс установки прерван. Код ","Installation interrupted. Exit code ")+code+".");
                SetStep(Step.Audit);
                var inv=await Task.Run(()=>Inventory.Scan());
                var notes=inv.Check(plan);
                if(inv.Found && inv.Product==plan.Product && inv.Bits==plan.Bits) plan.Existing=true;
                conflict=inv.Conflict;
                SetBusy(false);
                Backdrop();
                if(notes.Count==0) Report(plan.Selected+Ui.T("\n\nСостав приложений и исключения проверены. Автообновления включены.","\n\nApps and exclusions verified. Automatic updates are enabled."),false,Ui.T("Microsoft 365 установлен","Microsoft 365 installed"));
                else Report(string.Join("\n",notes),true,Ui.T("Проверьте установку","Check installation"));
            } catch(System.ComponentModel.Win32Exception ex) {
                SetBusy(false);
                if(ex.NativeErrorCode!=1223) Report(ex.Message,true);
            } catch(Exception ex) {
                SetBusy(false);Report(ex.Message,true);
            } finally {if(busy) SetBusy(false);}
        }
    }
}
