// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.IO;
namespace YiShi {
 internal static class PortsP {
    public static int Main(string[] args){
        if(!File.Exists("preview.tag"))return 1;
        Console.WriteLine("Windows default control available "+CoreSound.HasDefaultControl());
        foreach(bool input in new[]{false,true}){
            var d=Enumerable.Range(0,3).Select(i=>CoreSound.DefaultId(input,i)).ToArray();
            foreach(var p in CoreSound.Ports(input).Where(p=>!CoreSound.Follows(p.Id))){
                bool mute;int level=CoreSound.Volume(p.Id,out mute);
                Console.WriteLine((input?"IN  ":"OUT ")+p.Name+" roles="+String.Join(",",Enumerable.Range(0,3).Where(i=>d[i]==p.Id))+" virtual="+CoreSound.VirtualOutput(p)+" volume="+level+" muted="+mute);
            }
        }
        return 0;
    }
 }
}
