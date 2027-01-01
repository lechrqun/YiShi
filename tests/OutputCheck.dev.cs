// SPDX-License-Identifier: GPL-3.0-only
using System;
namespace YiShi {
internal static class OutputCheck {
[STAThread] static int Main(){
 var ports=CoreSound.Ports(false);
 foreach(var p in ports)if(!CoreSound.Follows(p.Id))
 Console.WriteLine((CoreSound.Resolve("",false)==p.Id?"Default ":"")+(CoreSound.Resolve("@communications",false)==p.Id?"Communications ":"")+(CablePair.IsCable(p)?"Cable ":"")+p.Name);
 return 0;
}
}
}