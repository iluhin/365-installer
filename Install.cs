using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Windows.Forms;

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
                    FileVersionInfo.GetVersionInfo(file).OriginalFilename.ToLowerInvariant()!="bootstrapper.exe")
                    throw new InvalidDataException("Не удалось подтвердить издателя или тип установщика Microsoft.");
            }
        }
        static void GetTool(string file) {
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
                    int n;
                    while((n=input.Read(buf,0,buf.Length))>0) {
                        if(output.Length+n>64*1024*1024) throw new IOException("Неверный размер установщика.");
                        output.Write(buf,0,n);
                    }
                }
            }
        }
        public static string Describe(Plan p) {
            return Plan.Editions[p.Product]+"  ·  "+p.Bits+" бит  ·  "+
                (p.Existing ? "Текущие языки" : Plan.Languages[p.Language])+"\n"+Plan.Products[p.Product];
        }
        // No arbitrary XML, executable, working directory or URL is accepted across elevation.
        public static int Run(Plan plan) {
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                throw new UnauthorizedAccessException("Для установки нужны права администратора.");
            var inv=Inventory.Scan();
            inv.CheckTarget(plan);
            var prompt=Describe(plan)+"\n\nУстановить или оставить\n"+plan.Selected+"\n\n"+
                "Исключить из установки и обновлений Office\n"+string.Join(", ",plan.Excluded)+"\n\n"+
                (inv.Found ? "Внимание! Неотмеченные приложения этого пакета Office могут быть удалены. Сохраните документы и закройте Office.\n\n" : "")+
                "Автообновления будут включены. Нужна соответствующая лицензия Microsoft 365. Продолжить?";
            if(MessageBox.Show(prompt,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return 2;

            // Program Files inherits administrator-only write access. Never execute from a shared temp folder.
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"ILUHIN-ODT-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try {
                string setup=Path.Combine(dir,"setup.exe"), config=Path.Combine(dir,"selection.xml");
                GetTool(setup);
                Verify(setup);
                Inventory.Scan().CheckTarget(plan);
                plan.Xml().Save(config);
                using(var p=Process.Start(new ProcessStartInfo(setup,"/configure \""+config+"\""){
                    UseShellExecute=false,WorkingDirectory=dir,CreateNoWindow=true})) {
                    p.WaitForExit();
                    if(p.ExitCode!=0) throw new InvalidOperationException("Office Deployment Tool завершился с кодом "+
                        p.ExitCode+". Проверьте сеть, лицензию, наличие других версий Office и журналы в %TEMP%.");
                }
            } finally {
                try { Directory.Delete(dir,true); }
                catch(IOException) {}
                catch(UnauthorizedAccessException) {}
            }
            return 0;
        }
    }
}
