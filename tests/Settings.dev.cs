// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Text;
using System.IO;
namespace YiShi {
    internal static class SettingsTest {
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var settings=new Options{Source="fr",Target="de",X=-52,Y=400,Follow=false,Pos=true};
            Console.WriteLine(Options.FileName);
            for(int i=0;i<3;i++){
                settings.X+=2;
                Console.WriteLine("Save "+settings.Save());
                if(File.Exists(Options.FileName)) Console.WriteLine(File.ReadAllText(Options.FileName));
                var reloaded=Options.Load();
                Console.WriteLine("Read: "+reloaded.X+"/"+reloaded.Source);
                if(reloaded.X!=settings.X || reloaded.Source!="fr")return 1;
            }
            return 0;
        }
    }
}
