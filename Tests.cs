using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Iluhin;

static class Tests {
    static int checks;
    static void Check(bool ok,string message) {
        if(!ok) throw new Exception(message);
        checks++;
    }
    static void Reject(Action action) {
        try {action();} catch(Exception) { checks++;return; }
        throw new Exception("Invalid input accepted");
    }
    static Plan Read(string s) {
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(s))) return Plan.Restore(stream);
    }
    static void TestMedia() {
        string root=Path.Combine(Path.GetTempPath(),"ILUHIN-test-"+Guid.NewGuid().ToString("N"));
        const string version="16.0.17928.20148";
        var data=Path.Combine(root,"Office","Data");
        var dir=Path.Combine(data,version);
        Directory.CreateDirectory(dir);
        try {
            foreach(int bits in Environment.Is64BitOperatingSystem ? new[]{32,64} : new[]{32}) {
                var prefix="stream."+(bits==32?"x86":"x64")+".";
                foreach(string lang in new[]{"x-none","ru-ru","en-us"})
                    File.WriteAllText(Path.Combine(dir,prefix+lang+".dat"),"");
                File.WriteAllText(Path.Combine(data,"v"+bits+"_"+version+".cab"),"");
                Reject(()=>Media.Configuration(new Plan{Bits=bits,Language=2},root));
                foreach(int lang in new[]{0,1})
                for(int mask=1;mask<64;mask++) {
                    var p=new Plan{Language=lang,Bits=bits,Mask=mask};
                    var x=Media.Configuration(p,root);
                    var add=x.Element("Add");
                    Check((string)add.Attribute("Version")==version && (string)add.Attribute("SourcePath")==root &&
                          (string)add.Attribute("AllowCdnFallback")=="FALSE","local source");
                    Check((string)x.Element("Updates").Attribute("Enabled")=="TRUE" &&
                          x.Element("Updates").Attribute("TargetVersion")==null,"updates not pinned");
                    Check(p.Excluded.SequenceEqual(x.Descendants("ExcludeApp").Select(e=>(string)e.Attribute("ID"))),"local exclusions");
                }
            }
        } finally {Directory.Delete(root,true);}
    }
    static void Main() {
        TestMedia();
        var all="Word Excel PowerPoint Outlook OneNote Access Publisher Lync Teams Groove OneDrive OutlookForWindows Bing M365Copilot M365Companion".Split(' ');
        int cases=0;
        foreach(var bits in Environment.Is64BitOperatingSystem ? new[]{32,64} : new[]{32})
        foreach(var existing in new[]{false,true})
        for(int sku=0;sku<Plan.Products.Length;sku++)
        for(int lang=0;lang<(existing?1:Plan.LanguageIds.Length);lang++)
        for(int mask=1;mask<64;mask++) {
            var p=new Plan{Bits=bits,Existing=existing,Product=sku,Language=lang,Mask=mask};
            string link=existing || sku>2 ? null : "https://officecdn.microsoft.com/pr/492350f6-3a01-4f97-b9c0-c7c6ddf67d60/media/"+
                Plan.LanguageIds[lang]+"/"+Plan.Products[sku]+".img";
            Check(Media.Url(p)==link,"image URL");
            var xml=p.Xml();
            var add=xml.Element("Add");
            var product=add.Element("Product");
            Check((string)product.Attribute("ID")==Plan.Products[sku] && (int)add.Attribute("OfficeClientEdition")==bits,"product");
            Check((string)add.Attribute("Channel")== (existing?null:"Current"),"channel");
            Check((string)product.Element("Language").Attribute("ID")==(existing?"MatchInstalled":Plan.LanguageIds[lang]),"language");
            Check((string)product.Element("Language").Attribute("TargetProduct")==(existing?Plan.Products[sku]:null),"match target");
            Check((string)xml.Element("Updates").Attribute("Enabled")=="TRUE","updates");
            Check(!xml.Descendants("Remove").Any() && !xml.Descendants("RemoveMSI").Any(),"remove");
            var actual=product.Elements("ExcludeApp").Select(e=>(string)e.Attribute("ID")).ToArray();
            Check(actual.SequenceEqual(all.Where((id,i)=>i>=6 || (mask & 1<<i)==0)),"exclusions");
            Check(Plan.Parse(p.Arguments.Split(' ')).Arguments==p.Arguments,"round trip args");
            Check(Read(xml.ToString()).Arguments==p.Arguments,"round trip XML");
            var inv=new Inventory{Product=sku,Bits=bits,Mask=mask,UpdateState="True"};
            inv.Exclusions.UnionWith(actual.Select(s=>s.ToLowerInvariant()));
            Check(inv.Check(p).Count==0,"audit");
            inv.Mask^=1;
            Check(inv.Check(p).Count!=0,"drift");
            inv.Mask=mask;
            inv.Exclusions.Remove("teams");
            Check(inv.Check(p).Count!=0,"lost exclusions");
            var restored=new Plan();
            inv.ApplyProfile(restored,p);
            Check(restored.Existing && restored.Mask==p.Mask && restored.Product==sku && restored.Bits==bits,"existing");
            cases++;
        }
        foreach(string arg in new[]{"0 1 1 32 0","64 1 1 32 0","-1 0 0 32 0","2 99 0 32 0","2 1 -1 32 0","2 1 0 7 0","2 1 0 64 3","file.xml"})
            Reject(()=>Plan.Parse(arg.Split(' ')));
        string profile=new Plan().Xml().ToString();
        Reject(()=>Read(profile.Replace("<Add ","<Add SourcePath='C:\\invalid' ")));
        Reject(()=>Read(profile.Replace("</Configuration>","<Remove All='TRUE'/></Configuration>")));
        Reject(()=>Read("<!DOCTYPE x><x/>"));
        Reject(()=>Read(profile.Replace("Teams","Unknown")));
        Reject(()=>Read(new string(' ',70000)+profile));
        Reject(()=>new Inventory().ApplyProfile(new Plan(),new Plan{Existing=true}));
        Reject(()=>new Inventory{Product=2,Bits=32}.ApplyProfile(new Plan(),new Plan{Product=0,Bits=32}));
        Reject(()=>new Inventory{Conflict="Office"}.CheckTarget(new Plan()));
        Reject(()=>new Inventory{Product=2,Bits=32}.CheckTarget(new Plan()));
        Reject(()=>new Inventory{Product=2,Bits=32}.CheckTarget(new Plan{Product=1,Bits=32,Existing=true}));
        Console.WriteLine("OK: {0} configurations, {1} checks",cases,checks);
    }
}
