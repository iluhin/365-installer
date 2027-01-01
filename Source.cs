using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Iluhin {
    partial class Window {
        CancellationTokenSource imageStop;

        DialogResult SourceDialog() {
            string url=Media.Url(plan);
            bool direct=url!=null;
            bool available=conflict==null && plan.Mask!=0;
            using(var box=new Surface(light,zoom)) {
                box.Text=Ui.T("Источник установки","Installation source");
                box.StartPosition=FormStartPosition.CenterParent;
                box.LayoutPanel(568,403,22,g=>{
                    Aura(g,485,0,270,Color.FromArgb(light?45:30,Accent));
                    Logo(g,"m365_48x1",25,21,48);
                    Label(g,box.Text,86,33,420,22,Ink,true);
                    Label(g,Plan.Editions[plan.Product]+"  ·  "+(plan.Existing?Ui.T("Текущие языки","Installed languages"):Plan.Languages[plan.Language])+
                        "  ·  "+plan.Bits+Ui.T(" бита","-bit"),87,60,449,14,Soft);
                    Box(g,26,91,516,103,15,Color.FromArgb(17,Accent),Color.FromArgb(85,Highlight));
                    Label(g,direct?"officecdn.microsoft.com":"support.microsoft.com",44,116,430,16,Ink,true);
                    Label(g,direct?Plan.Products[plan.Product]+".img":Ui.T("Автономный установщик Microsoft","Microsoft offline installer"),44,141,490,14,Soft);
                    Label(g,Ui.T("Установка из образа","Installing from an image"),28,224,502,16,Ink,true);
                    Label(g,direct?Ui.T("Сохраните IMG (около 5 ГБ) или откройте готовый образ.","Save the IMG (about 5 GB) or open an existing image."):
                        Ui.T("Скачайте подходящий образ в своей учётной записи Microsoft.","Get the matching image from your Microsoft account."),28,251,512,15,Soft);
                    Label(g,Ui.T("Подключим диск и установим только выбранные приложения.","We’ll mount it and install only your selected apps."),28,274,512,15,Soft);
                    Label(g,!available?Ui.T("Для установки проверьте выбор приложений и версию Office.","Check the selected apps and Office edition before installing."):
                        Ui.T("Образ может быть старее текущей версии. Обновите Office.","The image may be older. Update Office after installation."),28,297,512,14,Soft);
                    Line(g,Edge,1,28,321,540,321);
                });
                box.Item(Ui.T("Закрыть","Close"),510,13,38,38,(g,h)=>HeaderButton(g,2,h),()=>box.DialogResult=DialogResult.Cancel);
                Action<string> browse=target=>{
                    try {Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
                    catch(Exception ex){ShowNotice(null,light,"Microsoft",ex.Message,true,null);}
                };
                string link=Ui.T("Открыть ссылку","Open link");
                box.Item(link,39,153,147,32,(g,h)=>{
                    Label(g,link,5,16,121,13.4f,h?Ink:Highlight,true);
                    int arrow=Ui.English?82:125;
                    Line(g,Highlight,1.6f,arrow,20,arrow+9,11,arrow+9,19);
                    Line(g,Highlight,1.6f,arrow+1,11,arrow+9,11);
                },()=>browse(url??Media.Help));
                bool copied=false;
                var copy=box.Item(Ui.T("Копировать ссылку","Copy link"),193,153,150,32,
                    (g,h)=>Label(g,copied?Ui.T("Скопировано","Copied"):Ui.T("Копировать","Copy link"),0,16,150,14,h?Ink:Highlight,true),()=>{
                        try {Clipboard.SetText(url??Media.Help);copied=true;box.Invalidate(true);}
                        catch(Exception ex){ShowNotice(null,light,"Microsoft",ex.Message,true,null);}
                    });
                copy.AccessibleDescription=url??Media.Help;
                box.Item("Microsoft Support",362,153,174,32,(g,h)=>Label(g,Ui.T("Инструкция Microsoft","Microsoft guide"),0,16,174,14,h?Ink:Highlight,true),()=>browse(Media.Help));
                box.Command(Ui.T("Через ODT","Via ODT"),26,339,139,false,DialogResult.Ignore).Enabled=available;
                box.Command(Ui.T("Открыть IMG","Open IMG"),175,339,163,false,DialogResult.Retry).Enabled=available;
                var get=box.Command(direct?Ui.T("Скачать IMG","Download IMG"):Ui.T("Сайт Microsoft","Microsoft site"),348,339,194,true,DialogResult.OK);
                get.Enabled=!direct||available;
                return box.ShowDialog(this);
            }
        }

        void PauseImage() {
            if(imageStop!=null) imageStop.Cancel();
        }

        async void StartSource(bool explicitChoice) {
            if(busy) return;
            if(conflict!=null && !explicitChoice) {Report(conflict,true);return;}
            var choice=plan.Existing && !explicitChoice ? DialogResult.Ignore : SourceDialog();
            if(choice==DialogResult.Cancel) return;
            if(choice==DialogResult.Ignore) {await BeginInstall("-");return;}
            string path;
            bool fetch=choice==DialogResult.OK;
            if(fetch && Media.Url(plan)==null) {
                try {Process.Start(new ProcessStartInfo(Media.Help){UseShellExecute=true});}
                catch(Exception ex) {Report(ex.Message,true);}
                return;
            }
            if(!Windows){Report(Ui.T("Установка доступна только в Windows.","Installation is available only on Windows."),true);return;}
            if(fetch) {
                using(var save=new SaveFileDialog {Filter="Microsoft Office (*.img)|*.img",DefaultExt="img",
                    FileName=Plan.Products[plan.Product]+"-"+Plan.LanguageIds[plan.Language]+".img",
                    OverwritePrompt=false,RestoreDirectory=true}) {
                    if(save.ShowDialog(this)!=DialogResult.OK) return;
                    path=save.FileName;
                }
                if(File.Exists(path)) {
                    Report(Ui.T("Файл уже есть. Используйте «Открыть IMG» или укажите новое имя.","File already exists. Use Open IMG or choose another name."),true);return;
                }
            } else {
                using(var pick=new OpenFileDialog{Filter="Office (*.img, *.iso)|*.img;*.iso",RestoreDirectory=true}) {
                    if(pick.ShowDialog(this)!=DialogResult.OK) return;
                    path=pick.FileName;
                }
            }
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(ext!=".img" && (fetch || ext!=".iso")) {Report(Ui.T("Выберите IMG или ISO.","Choose an IMG or ISO file."),true);return;}
            var disk=new MountedImage(path);
            SetBusy(true);
            try {
                if(fetch) {
                    using(var stop=new CancellationTokenSource()) {
                        imageStop=stop;
                        SetStep(Step.Image);
                        export.Enabled=true;export.AccessibleName=Ui.T("Пауза","Pause");
                        hint.SetToolTip(export,Ui.T("Чтобы продолжить, выберите то же имя файла.","Select the same file name to resume."));
                        IProgress<int> feedback=new Progress<int>(n=>{if(imageStop==stop) SetStep(Step.Image,n);});
                        try {await Task.Run(()=>Media.Fetch(plan,path,feedback.Report,stop.Token));}
                        catch(Exception) {stop.Token.ThrowIfCancellationRequested();throw;}
                        finally {imageStop=null;export.Enabled=false;}
                    }
                }
                SetStep(Step.Mount);
                var letter=await Task.Run(()=>disk.Mount());
                await BeginInstall(letter);
            } catch(OperationCanceledException) {
                SetBusy(false);
                Report(Ui.T("Для продолжения выберите «Скачать IMG» и то же место сохранения.","Choose Download IMG and the same destination to resume."),false,
                    Ui.T("Загрузка приостановлена","Download paused"));
            } catch(Exception ex) {
                SetBusy(false);
                Report(ex.Message+(fetch && !File.Exists(path)?Ui.T("\n\nПовторите загрузку с тем же именем или откройте прямую ссылку Microsoft.","\n\nRetry with the same filename or open the direct Microsoft link."):""),true);
            } finally {
                if(busy) SetBusy(false);
                try {disk.Eject();} catch(Exception ex) {Report(ex.Message,true);}
            }
        }
    }
}
