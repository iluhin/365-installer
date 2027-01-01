using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using System.Xml;
using Microsoft.Win32;

namespace Iluhin {
    internal static class Ui {
        internal static bool English {get;set;}
        public static string T(string ru,string en) { return English?en:ru; }
    }

    // All values consumed by the elevated process come from this closed list.
    internal class Plan {
        public static readonly string[] Apps = {"Word","Excel","PowerPoint","Outlook","OneNote","Access"};
        public static readonly string[] Files = {"WINWORD","EXCEL","POWERPNT","OUTLOOK","ONENOTE","MSACCESS"};
        public static readonly string[] Extra = {"Publisher","Lync","Teams","Groove","OneDrive",
                                                "OutlookForWindows","Bing","M365Copilot","M365Companion"};
        public static readonly string[] Products = {"O365HomePremRetail","O365BusinessRetail","O365ProPlusRetail",
            "O365BusinessEEANoTeamsRetail","O365ProPlusEEANoTeamsRetail"};
        public static string[] Editions { get {return new string[]{Ui.T("Для дома и семьи","Personal & Family"),Ui.T("Для бизнеса","Business"),Ui.T("Для предприятий","Enterprise"),
            Ui.T("Бизнес без Teams","Business without Teams"),Ui.T("Предприятие без Teams","Enterprise without Teams")};} }
        public static readonly string[] LanguageIds = {"ru-ru","en-us","de-de","fr-fr","es-es","it-it","uk-ua","pl-pl","kk-kz"};
        public static string[] Languages { get {return Ui.English?new[]{"Russian","English","German","French","Spanish","Italian","Ukrainian","Polish","Kazakh"}:new[]{"Русский","English","Deutsch","Français","Español","Italiano","Українська","Polski","Қазақша"};} }
        public int Mask = 7, Product, Language, Bits = Environment.Is64BitOperatingSystem ? 64 : 32;
        public bool Existing;
        public bool Has(int i) { return (Mask & (1<<i)) != 0; }
        public string Selected { get { return string.Join(", ",Apps.Where((app,i)=>Has(i))); } }
        public IEnumerable<string> Excluded {
            get { return Apps.Where((app,i)=>!Has(i)).Concat(Extra); }
        }
        public string Arguments {
            get { return string.Join(" ",new int[]{Mask,Product,Language,Bits,Existing ? 1:0}); }
        }
        public static Plan Parse(string[] args) {
            if (args.Length != 5) throw new ArgumentException();
            int[] n = args.Select(int.Parse).ToArray();
            if(n[4]!=0 && n[4]!=1) throw new ArgumentException();
            var plan = new Plan{Mask=n[0],Product=n[1],Language=n[2],Bits=n[3],Existing=n[4]==1};
            plan.Validate();
            return plan;
        }
        public void Validate() {
            if(Mask < 1 || Mask >= (1<<Apps.Length) || Product<0 || Product>=Products.Length ||
               Language<0 || Language>=Languages.Length || (Bits!=32 && Bits!=64) ||
               (Bits==64 && !Environment.Is64BitOperatingSystem))
                throw new ArgumentException(Ui.T("Проверьте параметры установки и выберите хотя бы одно приложение.","Check the settings and select at least one app."));
        }
        // Treat saved XML as a selection only. Never pass a user-provided document to setup.
        public static Plan Restore(Stream input) {
            var cfg=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,
                MaxCharactersInDocument=65536,IgnoreWhitespace=true};
            XElement root;
            using(var reader=XmlReader.Create(input,cfg)) root=XElement.Load(reader);
            var add=root.Element("Add");
            var product=add==null ? null:add.Element("Product");
            var lang=product==null ? null:product.Element("Language");
            if(lang!=null) {
                var p=new Plan { Product=Array.IndexOf(Products,(string)product.Attribute("ID")),
                    Bits=(int?)add.Attribute("OfficeClientEdition") ?? 0, Mask=0,
                    Existing=(string)lang.Attribute("ID")=="MatchInstalled" };
                if(!p.Existing) p.Language=Array.IndexOf(LanguageIds,(string)lang.Attribute("ID"));
                var excluded=product.Elements("ExcludeApp").Select(e=>(string)e.Attribute("ID")).ToArray();
                for(int i=0;i<Apps.Length;i++) if(!excluded.Contains(Apps[i])) p.Mask|=1<<i;
                if(XNode.DeepEquals(root,p.Xml())) return p;
            }
            throw new InvalidDataException(Ui.T("Выберите XML, сохранённый этой версией программы.","Choose an XML profile saved by this app."));
        }
        public XElement Xml() {
            Validate();
            var id = Products[Product];
            // Reconfiguring just one language can merge stale exclusions. Match the entire installed set.
            var lang = Existing ? new XElement("Language",new XAttribute("ID","MatchInstalled"),new XAttribute("TargetProduct",id))
                                : new XElement("Language",new XAttribute("ID",LanguageIds[Language]));
            return new XElement("Configuration",
                new XElement("Add", new XAttribute("OfficeClientEdition",Bits),
                    Existing ? null : new XAttribute("Channel","Current"),
                    new XElement("Product", new XAttribute("ID", id),lang,
                        Excluded.Select(app=>new XElement("ExcludeApp",new XAttribute("ID",app))))),
                new XElement("Updates",new XAttribute("Enabled","TRUE")),
                new XElement("Display",new XAttribute("Level","Full"),new XAttribute("AcceptEULA","FALSE")));
        }
    }

    internal class Inventory {
        const string Key = @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration";
        internal int Product=-1, Bits, Mask;
        internal string Conflict, Version, UpdateState;
        internal HashSet<string> Exclusions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Found { get { return Product>=0; } }
        static string Read(RegistryKey key,string name) { return Convert.ToString(key.GetValue(name,"")).Trim(); }
        static string[] Split(string s) {
            return s.Split(new char[]{',',';',' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        }
        public static Inventory Scan() {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT) return new Inventory();
            foreach(var view in Environment.Is64BitOperatingSystem ? new[]{RegistryView.Registry64,RegistryView.Registry32}
                                                                  : new[]{RegistryView.Registry32}) {
                using(var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
                using(var k=root.OpenSubKey(Key)) {
                    if(k==null) continue;
                    var ids=Split(Read(k,"ProductReleaseIds"));
                    if(ids.Length==0) continue;
                    var inv=new Inventory();
                    var suites=ids.Where(s=>!s.StartsWith("Visio",StringComparison.OrdinalIgnoreCase) &&
                        !s.StartsWith("Project",StringComparison.OrdinalIgnoreCase) &&
                        !s.Equals("LanguagePack",StringComparison.OrdinalIgnoreCase) &&
                        !s.Equals("ProofingTools",StringComparison.OrdinalIgnoreCase)).ToArray();
                    if(suites.Length==1) inv.Product=Array.FindIndex(Plan.Products,id=>id.Equals(suites[0],StringComparison.OrdinalIgnoreCase));
                    var platform=Read(k,"Platform").ToLowerInvariant();
                    inv.Bits=platform=="x64" ? 64 : platform=="x86" ? 32 : 0;
                    if(!inv.Found || inv.Bits==0) return new Inventory{Conflict=Ui.T("Обнаружена другая или несовместимая конфигурация Office (","A different or incompatible Office configuration was detected (")+
                        string.Join(", ",ids)+Ui.T("). Изменения не внесены. Доступен экспорт XML для другого компьютера.","). No changes made. You can export XML for another PC.")};
                    inv.UpdateState=Read(k,"UpdatesEnabled");
                    inv.Version=Read(k,"VersionToReport");
                    inv.Exclusions.UnionWith(Split(Read(k,Plan.Products[inv.Product]+".ExcludedApps")));
                    var path=Read(k,"InstallationPath");
                    if(string.IsNullOrEmpty(path)) path=Path.Combine(Environment.GetFolderPath(inv.Bits==32 &&
                        Environment.Is64BitOperatingSystem ? Environment.SpecialFolder.ProgramFilesX86 :
                        Environment.SpecialFolder.ProgramFiles),"Microsoft Office");
                    for(int i=0;i<Plan.Files.Length;i++)
                        if(File.Exists(Path.Combine(path,"root","Office16",Plan.Files[i]+".EXE"))) inv.Mask|=1<<i;
                    return inv;
                }
            }
            return new Inventory();
        }
        public void ApplyProfile(Plan target,Plan saved) {
            saved.Validate();
            if(Found) {
                if(saved.Product!=Product || saved.Bits!=Bits)
                    throw new InvalidOperationException(Ui.T("Подписка или разрядность профиля не совпадает с установленным Office.","The subscription or architecture in the profile differs from your Office installation."));
                target.Existing=true;
            } else {
                if(saved.Existing) throw new InvalidOperationException(Ui.T("В этом профиле используются языки уже установленного Office. Нужна соответствующая установка.","This profile requires an existing Office installation with matching languages."));
                target.Language=saved.Language;
                target.Existing=false;
            }
            target.Product=saved.Product;
            target.Bits=saved.Bits;
            target.Mask=saved.Mask;
        }
        public void CheckTarget(Plan p) {
            p.Validate();
            if(Conflict!=null) throw new InvalidOperationException(Conflict);
            if(Found!=p.Existing || (Found && (Product!=p.Product || Bits!=p.Bits)))
                throw new InvalidOperationException(Ui.T("Конфигурация Office изменилась. Откройте программу заново.","Office configuration has changed. Reopen this app."));
        }
        public List<string> Check(Plan p) {
            var issues=new List<string>();
            if(!Found || Product!=p.Product || Bits!=p.Bits) {
                issues.Add(Conflict ?? Ui.T("Не обнаружена выбранная редакция Microsoft 365.","Selected Microsoft 365 edition not found.")); return issues;
            }
            foreach(var i in Enumerable.Range(0,Plan.Apps.Length)) {
                if(p.Has(i) != ((Mask & (1<<i))!=0))
                    issues.Add((p.Has(i) ? Ui.T("Не найдено приложение ","Missing app — ") : Ui.T("Осталось приложение ","Unexpected app — "))+Plan.Apps[i]);
                if(p.Has(i) && Exclusions.Contains(Plan.Apps[i])) issues.Add(Ui.T("В списке исключений есть ","Exclusion list contains ")+Plan.Apps[i]);
            }
            var missing=p.Excluded.Where(x=>!Exclusions.Contains(x)).ToArray();
            if(missing.Length!=0) issues.Add(Ui.T("Не удалось подтвердить исключения для обновлений — ","Could not confirm update exclusions for ")+string.Join(", ",missing)+".");
            if(!string.Equals(UpdateState,"true",StringComparison.OrdinalIgnoreCase) && UpdateState!="1")
                issues.Add(Ui.T("Не удалось подтвердить включение автообновлений.","Could not confirm automatic updates are enabled."));
            return issues;
        }
    }
}
