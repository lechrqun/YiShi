// SPDX-License-Identifier: GPL-3.0-only
// Local fixtures only. No installation, registry, system settings or shortcuts.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace YiShi {
    internal static class IntegrityProof {
        static int checks;
        static void Check(bool cond,string name){if(!cond)throw new Exception(name);checks++;}
        static string Digest(string f){
            using(var c=new SHA256Cng())using(var b=File.OpenRead(f))return BitConverter.ToString(c.ComputeHash(b)).Replace("-","");
        }
        static bool Pass(string root){return Package.Inspect(root,new HashSet<string>(StringComparer.OrdinalIgnoreCase));}
        [STAThread]static int Main(){
            string folder=Path.GetFullPath("tests/state/package-"+Guid.NewGuid().ToString("N"));
            string a=Path.Combine(folder,"engine"),manifest=Path.Combine(folder,"files.sha256"),
                item=Path.Combine(a,"fixture.txt"),user=Path.Combine(folder,"options.json"),
                extra=Path.Combine(a,"extra.txt"),rootExtra=Path.Combine(folder,"fixture.pth");
            try{
                Directory.CreateDirectory(a);
                File.WriteAllText(item,"offline",new UTF8Encoding(false));
                string digest=Digest(item),prefix=digest+"  ",line=prefix+"engine/fixture.txt\n",value;
                foreach(string path in new[]{"","/root","C:/app","C:app","name:tail","./foo","dir/../fixture","dir/./file",
                    "a/b/","a//b","./","a\\b","x.\u0020","a/ name","x?y","x*z","nul","LPT1.x","com9","COM¹.exe","con.foo","AUX","a\rb","end."})
                    Check(!Package.FileLine(prefix+path,out value),"Unclear entry accepted");
                foreach(string path in new[]{"一式.exe","models/vision/配置.json","engine/python312._pth","models.lock.json","motion/00.yclip"})
                    Check(Package.FileLine(prefix+path,out value) && value==path,"Good path rejected");
                Check(!Package.FileLine(new string('G',64)+"  engine.txt",out value),"Invalid digest");
                File.WriteAllText(manifest,line);Check(Pass(folder),"Clean fixture");
                File.WriteAllText(user,"{}");Check(Pass(folder),"Local preferences");
                File.WriteAllText(extra,"changed");Check(!Pass(folder),"Unlisted runtime data");File.Delete(extra);
                File.WriteAllText(rootExtra,"");Check(!Pass(folder),"Unlisted root module path");File.Delete(rootExtra);
                File.WriteAllText(manifest,line+line);Check(!Pass(folder),"Repeated entry");
                File.WriteAllText(manifest,line+line.ToUpperInvariant());Check(!Pass(folder),"Repeated case variant");
                File.WriteAllText(manifest,line);File.WriteAllText(item,"incomplete");Check(!Pass(folder),"Damage");
                File.WriteAllText(manifest,"");Check(!Pass(folder),"Empty list");
                Console.WriteLine("PASS "+checks+" paths, file integrity, settings and extra files");
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
            finally{
                foreach(string path in new[]{manifest,item,user,extra,rootExtra})if(File.Exists(path))File.Delete(path);
                if(Directory.Exists(a))Directory.Delete(a,false);
                if(Directory.Exists(folder))Directory.Delete(folder,false);
            }
        }
    }
}