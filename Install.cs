using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;


namespace Iluhin {
    internal static class Install {
        internal const string Source="https://officecdn.microsoft.com/pr/wsus/setup.exe";
        internal const string Title="Microsoft 365  ·  iluh.in";

        // Windows Authenticode verification must succeed before inspecting the publisher.
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        class FileInfoWin {
            public uint Size=(uint)Marshal.SizeOf(typeof(FileInfoWin));
            [MarshalAs(UnmanagedType.LPWStr)] public string Path;
            public IntPtr Handle=IntPtr.Zero, KnownSubject=IntPtr.Zero;
        }
        [StructLayout(LayoutKind.Sequential)]
        class TrustData {
            public uint Size=(uint)Marshal.SizeOf(typeof(TrustData));
            public IntPtr Policy=IntPtr.Zero, Client=IntPtr.Zero;
            public uint UIChoice=2, Revocation=1, UnionChoice=1;
            public IntPtr File;
            public uint StateAction=0;
            public IntPtr State=IntPtr.Zero, Url=IntPtr.Zero;
            public uint Flags=0x80, Context=0;
            public IntPtr SignatureSettings=IntPtr.Zero;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int WinVerifyTrust(IntPtr window,ref Guid action,[In] TrustData data);

        static void Verify(string file) {
            var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var info=new FileInfoWin{Path=file};
            var ptr=Marshal.AllocHGlobal(Marshal.SizeOf(info));
            try {
                Marshal.StructureToPtr(info,ptr,false);
                int result=WinVerifyTrust(new IntPtr(-1),ref action,new TrustData{File=ptr});
                if(result!=0) throw new InvalidDataException("Windows не подтвердила подпись Office Deployment Tool (0x"+
                    result.ToString("X8")+"). Проверьте подключение к Интернету и дату на ПК.");
            } finally {
                Marshal.DestroyStructure(ptr,typeof(FileInfoWin));
                Marshal.FreeHGlobal(ptr);
            }
            using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(file))) {
                if(cert.GetNameInfo(X509NameType.SimpleName,false)!="Microsoft Corporation" ||
                    !string.Equals(FileVersionInfo.GetVersionInfo(file).OriginalFilename,"bootstrapper.exe",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Не удалось подтвердить издателя или тип установщика Microsoft.");
            }
        }
        static void GetTool(string file,Action<Step,int> notify) {
            notify(Step.Download,-1);
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var req=(HttpWebRequest)WebRequest.Create(Source);
            req.AllowAutoRedirect=false;
            req.Timeout=60000;
            req.ReadWriteTimeout=60000;
            using(var response=(HttpWebResponse)req.GetResponse()) {
                if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Сервер Microsoft не вернул установщик.");
                using(var input=response.GetResponseStream())
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    byte[] buf=new byte[65536];
                    int n, last=-1;
                    while((n=input.Read(buf,0,buf.Length))>0) {
                        if(output.Length+n>64*1024*1024) throw new IOException("Неверный размер установщика.");
                        output.Write(buf,0,n);
                        if(response.ContentLength>0) {
                            int percent=(int)Math.Min(100,output.Length*100/response.ContentLength);
                            if(last!=percent) notify(Step.Download,last=percent);
                        }
                    }
                }
            }
        }
        static bool ObtainTool(string setup,bool light,Action<Step,int> notify) {
            while(true) {
                try {GetTool(setup,notify);return true;}
                catch(WebException ex) {
                    if(File.Exists(setup)) File.Delete(setup);
                    notify(Step.Decision,-1);
                    var answer=Window.ShowNotice(null,light,"Сбой загрузки ODT",
                        "Сервер officecdn.microsoft.com не вернул установщик. "+ex.Message+
                        "\n\nПовторите загрузку или выберите setup.exe, извлечённый из официального Office Deployment Tool. Перед запуском проверим цифровую подпись Microsoft.",
                        true,null,"Выбрать ODT…","Повторить");
                    if(answer==DialogResult.OK) continue;
                    if(answer!=DialogResult.Retry) return false;
                    using(var pick=new OpenFileDialog{Title="Office Deployment Tool",Filter="Office Deployment Tool|setup.exe",RestoreDirectory=true}) {
                        if(pick.ShowDialog()!=DialogResult.OK) return false;
                        if(new FileInfo(pick.FileName).Length>64*1024*1024) throw new InvalidDataException("Неверный размер установщика.");
                        File.Copy(pick.FileName,setup,false);
                        return true;
                    }
                }
            }
        }
        internal static string MediaFolder(string index,int bits) {
            var data=Directory.GetParent(index);
            if(data==null || data.Parent==null || data.Parent.Parent==null ||
               !data.Name.Equals("Data",StringComparison.OrdinalIgnoreCase) ||
               !data.Parent.Name.Equals("Office",StringComparison.OrdinalIgnoreCase) ||
               !Path.GetFileName(index).Equals("v"+bits+".cab",StringComparison.OrdinalIgnoreCase) ||
               !File.Exists(index) || !Directory.EnumerateDirectories(data.FullName,"16.*").Any(folder=>
                   File.Exists(Path.Combine(folder,bits==32?"stream.x86.x-none.dat":"stream.x64.x-none.dat"))))
                throw new InvalidDataException("Не найден полный дистрибутив Office ("+bits+" бита). Выберите файл v"+
                    bits+".cab в папке Office\\Data официального образа или папки загрузки ODT.");
            return data.Parent.Parent.FullName;
        }
        static string PickSource(Plan plan,bool light) {
            string name="v"+plan.Bits+".cab";
            using(var pick=new OpenFileDialog{Title="Выберите Office\\Data\\"+name+" на носителе Microsoft",
                Filter="Office ("+name+")|"+name,FileName=name,RestoreDirectory=true}) {
                if(pick.ShowDialog()!=DialogResult.OK) return null;
                string path=MediaFolder(pick.FileName,plan.Bits);
                return Window.ConfirmInstall(plan,light,path)==DialogResult.OK?path:null;
            }
        }
        static int RunTool(string setup,string config,bool download) {
            using(var p=Process.Start(new ProcessStartInfo(setup,(download?"/download":"/configure")+" \""+config+"\""){
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(setup),CreateNoWindow=true})) {
                p.WaitForExit();return p.ExitCode;
            }
        }
        static string CdnTest(int bits) {
            // Probe the small Current Channel catalog only on failures. A successful response
            // does not imply access to larger payloads or to another update channel.
            try {
                var req=(HttpWebRequest)WebRequest.Create("https://officecdn.microsoft.com/pr/492350f6-3a01-4f97-b9c0-c7c6ddf67d60/Office/Data/v"+bits+".cab");
                req.Timeout=10000;req.ReadWriteTimeout=10000;req.AllowAutoRedirect=false;
                using(var response=(HttpWebResponse)req.GetResponse())
                using(var stream=response.GetResponseStream()) {
                    if(response.StatusCode!=HttpStatusCode.OK) return "HTTP "+(int)response.StatusCode;
                    foreach(byte b in new byte[]{77,83,67,70}) if(stream.ReadByte()!=b) return "получен неверный файл";
                    return "каталог доступен";
                }
            } catch(WebException ex) {
                using(var response=ex.Response as HttpWebResponse)
                    return response==null ? ex.Status.ToString() : "HTTP "+(int)response.StatusCode;
            } catch(IOException) {return "ошибка чтения";}
        }
        static string Diagnostics(Plan plan,string dir,int code,string local) {
            var disk=new DriveInfo(Path.GetPathRoot(dir));
            string result=(code==-1?"В загрузке отсутствуют обязательные файлы Office.":"Код завершения ODT — "+code+" (0x"+code.ToString("X8")+").")+"\n"+
                Plan.Products[plan.Product]+"  ·  "+plan.Bits+" бита  ·  "+(plan.Existing?"текущие языки":Plan.Languages[plan.Language])+
                "\nСвободно на "+disk.Name+" — "+(disk.AvailableFreeSpace/1073741824d).ToString("0.0")+" ГБ.";
            if(local==null) result+="\nКаталог Office для текущего канала — "+CdnTest(plan.Bits)+".";
            else result+="\nИсточник — "+local+".";
            return result+"\n\n"+(local==null?
                "Проверьте доступ к officecdn.microsoft.com и место на диске. Можно повторить попытку или выбрать «С диска» и указать Office\\Data\\v"+plan.Bits+".cab из дистрибутива Microsoft.":
                "Проверьте версию, язык и разрядность дистрибутива. Закройте другие установщики Office.")+
                "\n\nЖурналы Microsoft находятся в папке %TEMP%.";
        }
        // Only identifiers cross elevation. A local source is chosen in this elevated process.
        public static int Run(Plan plan,bool light,Action<Step,int> notify) {
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                throw new UnauthorizedAccessException("Для установки нужны права администратора.");
            Inventory.Scan().CheckTarget(plan);
            notify(Step.Confirm,-1);
            var choice=Window.ConfirmInstall(plan,light);
            string local=null;
            if(choice==DialogResult.Retry) {
                local=PickSource(plan,light);
                if(local==null) return 2;
            } else if(choice!=DialogResult.OK) return 2;

            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"ILUHIN-ODT-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try {
                string setup=Path.Combine(dir,"setup.exe"),config=Path.Combine(dir,"selection.xml");
                if(!ObtainTool(setup,light,notify)) return 2;
                notify(Step.Verify,-1);
                Verify(setup);
                while(true) {
                    notify(Step.Prepare,-1);
                    Inventory.Scan().CheckTarget(plan);
                    // MatchInstalled is not supported with /download. Existing installs use
                    // /configure directly to retain all installed languages and their channel.
                    bool download=local==null && !plan.Existing;
                    var xml=plan.Xml();
                    if(download || local!=null) xml.Element("Add").SetAttributeValue("SourcePath",local??dir);
                    xml.Save(config);
                    int code=0;
                    if(download) {
                        notify(Step.OfficeDownload,-1);
                        code=RunTool(setup,config,true);
                        if(code==0) {
                            try {MediaFolder(Path.Combine(dir,"Office","Data","v"+plan.Bits+".cab"),plan.Bits);}
                            catch(InvalidDataException) {code=-1;}
                        }
                    }
                    bool failedDownload=code!=0;
                    if(!failedDownload) {
                        Inventory.Scan().CheckTarget(plan);
                        notify(local!=null||download ? Step.Configure:Step.Stream,-1);
                        code=RunTool(setup,config,false);
                        if(code==0) return 0;
                    }
                    notify(Step.Diagnose,-1);
                    var details=Diagnostics(plan,dir,code,local);
                    notify(Step.Decision,-1);
                    var result=Window.ShowNotice(null,light,failedDownload?"Не удалось скачать Office":"Сбой установки Office",
                        details,true,null,"С диска…","Повторить");
                    if(result==DialogResult.Retry) {
                        local=PickSource(plan,light);
                        if(local==null) return 2;
                    } else if(result!=DialogResult.OK) return 2;
                }
            } finally {
                notify(Step.Cleanup,-1);
                try { Directory.Delete(dir,true); }
                catch(IOException) {}
                catch(UnauthorizedAccessException) {}
            }
        }
    }
}
