// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Threading;
using System.IO;
using Pt=System.Drawing.Point;
namespace YiShi {
 internal static class RightShotProof {
 static void Wait(int ms){
 var f=new DispatcherFrame();var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
 t.Tick+=delegate{t.Stop();f.Continue=false;};t.Start();Dispatcher.PushFrame(f);
 }
 [STAThread]static int Main(){
 var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
 var w=new Wand();bool on=false;int menus=0,shots=0;
 w.RightClick=delegate{menus++;};w.RightShot=delegate{shots++;};w.AllowRightShot=delegate{return on;};
 Action<int,int> click=(m,x)=>{w.Pointer(m,new Pt(x,150),false);w.Pointer(0x205,new Pt(x,150),false);};
 int delay=System.Windows.Forms.SystemInformation.DoubleClickTime+110;
 using(var log=new StreamWriter("checks.txt")){
 Action<int,int,string> check=(m,s,str)=>{if(menus!=m||shots!=s)throw new Exception(str); log.WriteLine("PASS "+str);log.Flush();};
 click(0x204,10);check(1,0,"translation off immediate menu");
 on=true;click(0x204,10);check(1,0,"no premature menu");click(0x206,10);Wait(delay);check(1,1,"native double-click one shot only");
 click(0x204,20);click(0x204,20);Wait(delay);check(1,2,"repeated press one shot only");
 click(0x204,20);Wait(delay);check(2,2,"single click one menu");
 click(0x204,5);click(0x204,55);Wait(delay);check(3,2,"different positions no shot");
 click(0x204,12);w.CancelRight();Wait(delay);check(3,2,"cancelled gesture never opens menu");
 }
 w.Close();return 0;
 }
 }
}
