using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Linq;
using System.Xml.Linq;

namespace Iluhin {
    internal static class Media {
        public static string Help {
            get { return "https://support.microsoft.com/"+Ui.T("ru-ru","en-us")+"/office/f0a85fe7-118f-41cb-a791-d59cef96ad1c"; }
        }
        const string Base="https://officecdn.microsoft.com/pr/492350f6-3a01-4f97-b9c0-c7c6ddf67d60/media/";
        public static string Url(Plan p) {
            if(p.Product>2 || p.Existing) return null;
            return Base+Plan.LanguageIds[p.Language]+"/"+Plan.Products[p.Product]+".img";
        }
        // Use the build on this medium for installation only. Never pin Updates.TargetVersion.
        public static XElement Configuration(Plan p,string root) {
            var xml=p.Xml();
            if(root==null) return xml;
            var add=xml.Element("Add");
            add.SetAttributeValue("SourcePath",root);
            add.SetAttributeValue("AllowCdnFallback","FALSE");
            if(p.Existing) return xml;
            var data=Path.Combine(root,"Office","Data");
            string arch=p.Bits==32?"x86":"x64";
            var versions=Directory.EnumerateDirectories(data,"16.*").Select(d=>Path.GetFileName(d))
                .Where(name=>{
                    Version v;
                    if(!Version.TryParse(name,out v) || v.Major!=16 || v.Revision<0 || v.ToString()!=name) return false;
                    var prefix=Path.Combine(data,name,"stream."+arch+".");
                    return File.Exists(prefix+"x-none.dat") && File.Exists(prefix+Plan.LanguageIds[p.Language]+".dat") &&
                        File.Exists(Path.Combine(data,"v"+p.Bits+"_"+name+".cab"));
                }).Select(n=>new Version(n)).OrderByDescending(v=>v).ToArray();
            if(versions.Length==0) throw new InvalidDataException(Ui.T(
                "На носителе нет полной сборки для выбранного языка и разрядности. Проверьте язык Office и образ.",
                "No complete build for this language and architecture. Check the Office language and image."));
            add.SetAttributeValue("Version",versions[0].ToString());
            return xml;
        }
        public static void CheckImage(string path) {
            using(var f=File.OpenRead(path)) {
                if(f.Length>=34816 && f.Length%2048==0) {
                    var bytes=new byte[5];
                    for(int i=16;i<24;i++) {
                        f.Position=2048*i+1;
                        if(f.Read(bytes,0,5)!=5) break;
                        string tag=Encoding.ASCII.GetString(bytes);
                        if(tag=="CD001" || tag=="BEA01") return;
                    }
                }
            }
            throw new InvalidDataException(Ui.T("Файл не похож на полный образ диска Microsoft. Проверьте загрузку.",
                "This does not look like a complete Microsoft disk image. Check the download."));
        }
        static HttpWebRequest Request(string url) {
            var r=(HttpWebRequest)WebRequest.Create(url);
            r.Timeout=30000;r.ReadWriteTimeout=60000;r.AllowAutoRedirect=false;
            r.AutomaticDecompression=DecompressionMethods.None;
            return r;
        }
        public static void Fetch(Plan plan,string dest,Action<int> report,CancellationToken cancel) {
            string url=Url(plan);
            if(url==null) throw new InvalidOperationException();
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            Download(url,dest,report,cancel);
        }
        // Only Fetch selects the network address. Tests exercise interruption on a loopback server.
        internal static void Download(string url,string dest,Action<int> report,CancellationToken cancel) {
            string part=dest+".part",meta=part+".info";
            if(File.Exists(dest)) throw new IOException(Ui.T("Образ уже существует. Выберите «Открыть IMG».","Image already exists. Choose Open IMG."));
            long length;
            string etag;
            var head=Request(url);head.Method="HEAD";
            using(cancel.Register(head.Abort))
            using(var response=(HttpWebResponse)head.GetResponse()) {
                length=response.ContentLength;
                etag=response.Headers["ETag"];
                if(response.StatusCode!=HttpStatusCode.OK || length<34816 || length%2048!=0 || string.IsNullOrEmpty(etag) || etag.StartsWith("W/"))
                    throw new InvalidDataException(Ui.T("Не удалось проверить размер и версию IMG на сервере Microsoft.","Could not verify IMG size and version on Microsoft servers."));
            }
            string stamp=url+"\n"+etag+"\n"+length.ToString(CultureInfo.InvariantCulture);
            cancel.ThrowIfCancellationRequested();
            if(File.Exists(meta)) {
                if(File.ReadAllText(meta)!=stamp) throw new InvalidDataException(Ui.T("Образ на сервере изменился. Укажите другое имя для новой загрузки.","Image version changed. Choose a different filename."));
            } else {
                if(File.Exists(part)) throw new IOException(Ui.T("Выберите другое имя файла.","Choose a different file name."));
                using(var writer=new StreamWriter(new FileStream(meta,FileMode.CreateNew,FileAccess.Write))) writer.Write(stamp);
            }
            using(var f=new FileStream(part,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)) {
                f.Position=f.Length;
                if(f.Length>length) throw new InvalidDataException(Ui.T("Неверный размер частичной загрузки.","Invalid partial download size."));
                var root=Path.GetPathRoot(dest);
                if(root.Length>=2 && root[1]==':') {
                    var drive=new DriveInfo(root);
                    if(drive.AvailableFreeSpace<length-f.Length || (length>uint.MaxValue && drive.DriveFormat=="FAT32"))
                        throw new IOException(Ui.T("Выберите диск NTFS или exFAT с местом для образа.","Choose an NTFS or exFAT drive with enough free space."));
                }
                byte[] buffer=new byte[256*1024];
                int failures=0,last=-1;
                report((int)(f.Position*100/length));
                while(f.Position<length) {
                    cancel.ThrowIfCancellationRequested();
                    long start=f.Position;
                    long end=Math.Min(start+32L*1024*1024,length)-1;
                    var req=Request(url);
                    req.AddRange(start,end);
                    req.Headers[HttpRequestHeader.IfMatch]=etag;
                    try {
                        using(cancel.Register(req.Abort))
                        using(var res=(HttpWebResponse)req.GetResponse()) {
                            bool full=res.StatusCode==HttpStatusCode.OK && start==0 && res.ContentLength==length;
                            string range=string.Format(CultureInfo.InvariantCulture,"bytes {0}-{1}/{2}",start,end,length);
                            if(res.Headers["ETag"]!=etag || (!full && (res.StatusCode!=HttpStatusCode.PartialContent ||
                               res.Headers["Content-Range"]!=range || res.ContentLength!=end-start+1)))
                                throw new InvalidDataException(Ui.T("Сервер не подтвердил нужную часть образа. Скачайте IMG по прямой ссылке.","The server did not confirm the requested image range. Use the direct link instead."));
                            if(full) end=length-1;
                            using(var input=res.GetResponseStream()) {
                                while(f.Position<=end) {
                                    cancel.ThrowIfCancellationRequested();
                                    int n=input.Read(buffer,0,(int)Math.Min(end+1-f.Position,buffer.Length));
                                    if(n==0) throw new EndOfStreamException();
                                    f.Write(buffer,0,n);
                                    int percent=(int)(100*f.Position/length);
                                    if(percent!=last) report(last=percent);
                                }
                            }
                        }
                        failures=0;
                    } catch(Exception ex) {
                        cancel.ThrowIfCancellationRequested();
                        var web=ex as WebException;
                        if(web!=null && web.Response!=null) web.Response.Close();
                        if((web==null && !(ex is IOException)) || ++failures>3) throw;
                        cancel.WaitHandle.WaitOne(1000*failures);
                    }
                }
                f.Flush(true);
            }
            cancel.ThrowIfCancellationRequested();
            CheckImage(part);
            File.Move(part,dest);
            File.Delete(meta);
        }
    }

    // Only Microsoft's Storage cmdlets mount the ISO. Never execute Setup.exe from the image.
    internal sealed class MountedImage {
        readonly string file;
        bool attached;
        public MountedImage(string fileName) {file=fileName;}
        string Invoke(string script) {
            var exe=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var si=new ProcessStartInfo(exe,"-NoLogo -NoProfile -NonInteractive -Command \""+script+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
            };
            // The chosen path is data, never interpolated into a command or shell expression.
            si.EnvironmentVariables["ILUHIN_IMAGE_PATH"]=file;
            using(var p=Process.Start(si)) {
                string result=p.StandardOutput.ReadToEnd().Trim();p.WaitForExit();
                if(p.ExitCode!=0) throw new IOException(Ui.T(
                    "Windows не смогла подключить или отключить образ. Подключите его вручную в Проводнике и выберите «Через ODT» → «С диска…».",
                    "Windows could not mount or eject the image. Mount it in Explorer, then use Via ODT → From disk."));
                return result;
            }
        }
        const string MountScript=@"$ErrorActionPreference='Stop'; $p=$env:ILUHIN_IMAGE_PATH;
            $new=$false;
            try {
                $disk=Get-DiskImage -ImagePath $p -StorageType ISO -ErrorAction SilentlyContinue;
                if (!$disk.Attached) {
                    $disk=Mount-DiskImage -ImagePath $p -StorageType ISO -Access ReadOnly -PassThru;
                    $new=$true;
                };
                for ($i=0; $i -lt 24; $i++) {
                    $d=$disk | Get-Volume -ErrorAction SilentlyContinue | Where-Object DriveLetter | Select-Object -First 1;
                    if ($d.DriveLetter) { [Console]::Write(([int]$new).ToString()+$d.DriveLetter); exit 0 };
                    Start-Sleep -Milliseconds 500;
                };
                throw 'No drive'
            } catch {
                if ($new) { Dismount-DiskImage -ImagePath $p -StorageType ISO -ErrorAction SilentlyContinue };
                exit 1
            }";
        public string Mount() {
            Media.CheckImage(file);
            string result=Invoke(MountScript.Replace("\r"," ").Replace("\n"," "));
            if(result.Length!=2 || (result[0]!='1' && result[0]!='0') || result[1]<'A' || result[1]>'Z')
                throw new IOException(Ui.T("Нет буквы подключённого диска.","No mounted drive letter."));
            attached=result[0]=='1';
            return result.Substring(1);
        }
        public void Eject() {
            if(attached) Invoke("$ErrorActionPreference='Stop'; Dismount-DiskImage -ImagePath $env:ILUHIN_IMAGE_PATH -StorageType ISO");
        }
    }
}
