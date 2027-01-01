using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Iluhin {
    enum Step { Elevate, Confirm, Download, Verify, Prepare, OfficeDownload, Stream, Configure, Diagnose, Decision, Cleanup, Audit }

    // One-way progress reports. Only the installer process's exit code triggers an audit.
    static class ProgressChannel {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd,int message,IntPtr step,IntPtr percent);
        public static readonly int Message=Environment.OSVersion.Platform==PlatformID.Win32NT ?
            RegisterWindowMessage("iluh.in.365.Progress.1"):0;

        public static int Run(string[] args) {
            if(args.Length!=7 || (args[6]!="0" && args[6]!="1")) throw new ArgumentException("Неверные параметры запуска.");
            var plan=Plan.Parse(args.Take(5).ToArray());
            using(var owner=Process.GetProcessById(int.Parse(args[5]))) {
                var hwnd=owner.MainWindowHandle;
                return Install.Run(plan,args[6]=="1",(step,percent)=>{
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
                if(code>=(int)Step.Confirm && code<=(int)Step.Cleanup && step!=Step.Audit && value>=-1 && value<=100)
                    SetStep((Step)code,(int)value);
                return;
            }
            base.WndProc(ref m);
        }
        string Operation {
            get {
                switch(step) {
                    case Step.Elevate:return "Запрос прав";
                    case Step.Confirm:return "Подтверждение";
                    case Step.Download:return progress<0 ? "Загрузка ODT" : "Загрузка · "+progress+"%";
                    case Step.Verify:return "Проверка подписи";
                    case Step.Prepare:return "Подготовка";
                    case Step.OfficeDownload:return "Загрузка Office";
                    case Step.Diagnose:return "Диагностика";
                    case Step.Decision:return "Ожидаем выбор";
                    case Step.Stream:
                    case Step.Configure:return "Установка Office";
                    case Step.Cleanup:return "Очистка";
                    default:return "Проверка Office";
                }
            }
        }
        string Detail {
            get {
                switch(step) {
                    case Step.Elevate:return "Подтвердите запрос прав администратора в окне Windows";
                    case Step.Confirm:return "Проверьте выбранные приложения и подтвердите установку";
                    case Step.Download:return "Скачиваем Office Deployment Tool с сервера Microsoft";
                    case Step.Verify:return "Проверяем цифровую подпись и издателя установщика";
                    case Step.Prepare:return "Готовим конфигурацию и список исключений";
                    case Step.OfficeDownload:return "Скачиваем файлы Office. Это может занять несколько минут";
                    case Step.Configure:return "Устанавливаем выбранные приложения из файлов на диске";
                    case Step.Diagnose:return "Проверяем свободное место и доступность файлов Office";
                    case Step.Decision:return "Выберите действие в окне диагностики";
                    case Step.Stream:return "Microsoft загружает файлы и устанавливает приложения Office";
                    case Step.Cleanup:return "Удаляем временные файлы установщика";
                    default:return "Сверяем установленные приложения и исключения";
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
            if(!primary) {
                Label(g,"Прошло",0,15,161,13,Soft,false,true);
                Label(g,elapsed.Elapsed.ToString(elapsed.Elapsed.TotalHours<1 ? @"mm\:ss":@"hh\:mm\:ss"),0,37,161,18,Ink,true,true);
                return;
            }
            var color=Hex("211702");
            using(var track=new Pen(Color.FromArgb(52,color),2.6f))
            using(var arc=new Pen(color,2.6f){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}) {
                g.DrawEllipse(track,17,19,18,18);
                bool measured=step==Step.Download && progress>=0;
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
        async void BeginInstall() {
            if(conflict!=null) {Report(conflict,true);return;}
            if(busy || plan.Mask==0) return;
            if(!Windows) {Report("Установка доступна только в Windows.",true);return;}
            SetBusy(true);
            try {
                string args=plan.Arguments+" "+Process.GetCurrentProcess().Id+(light ? " 1":" 0");
                var start=new ProcessStartInfo(Application.ExecutablePath,args) {
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,ErrorDialog=false
                };
                int code=await Task.Run(()=>{
                    using(var child=Process.Start(start)) {
                        child.WaitForExit();return child.ExitCode;
                    }
                });
                if(code==1 || code==2) return; // the worker displayed an error or the user cancelled
                if(code!=0) throw new InvalidOperationException("Процесс установки прерван. Код "+code+".");
                SetStep(Step.Audit);
                var inv=await Task.Run(()=>Inventory.Scan());
                var notes=inv.Check(plan);
                if(inv.Found && inv.Product==plan.Product && inv.Bits==plan.Bits) plan.Existing=true;
                conflict=inv.Conflict;
                SetBusy(false);
                Backdrop();
                if(notes.Count==0) Report(plan.Selected+"\n\nСостав приложений и исключения проверены. Автообновления включены.",false,"Microsoft 365 установлен");
                else Report(string.Join("\n",notes),true,"Проверьте установку");
            } catch(System.ComponentModel.Win32Exception ex) {
                SetBusy(false);
                if(ex.NativeErrorCode!=1223) Report(ex.Message,true);
            } catch(Exception ex) {
                SetBusy(false);Report(ex.Message,true);
            } finally {if(busy) SetBusy(false);}
        }
    }
}
