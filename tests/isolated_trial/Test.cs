// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Automation;
using System.Threading;
using System.Linq;
class Probe{
 static string here=AppDomain.CurrentDomain.BaseDirectory;
 static string temp;
 static void Log(string s){File.AppendAllText(Path.Combine(here,"test.log"),s+"\r\n");}
 static AutomationElement find(AutomationElement x,string name){return x.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.NameProperty,name),new PropertyCondition(AutomationElement.ControlTypeProperty,(name=="开机自启"||name=="创建桌面快捷方式")?ControlType.CheckBox:ControlType.Button)));}
 static void click(AutomationElement e){((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke();}
 static int Main(string[] a){
 var sample=Path.Combine(here,"验装"+DateTime.Now.ToString("HHmmss"));
 temp=Path.Combine(sample,"temp");Directory.CreateDirectory(temp);
 string app=Path.Combine(sample,"新的软件"),models=Path.Combine(sample,"资源位置");
 var launch=new ProcessStartInfo(Path.GetFullPath(a[0])){UseShellExecute=false};
 launch.EnvironmentVariables["TEMP"]=temp;launch.EnvironmentVariables["TMP"]=temp;
 Process child=null;
 using(var p=Process.Start(launch)){
 try{
 Log("Begin "+sample);
 IntPtr hw=IntPtr.Zero;
 for(int i=0;i<140;i++){
 if(p.HasExited)throw new Exception("installer exited "+p.ExitCode);
 foreach(var c in Process.GetProcessesByName("一式")){
 try{if(!c.MainModule.FileName.StartsWith(temp+"\\") )continue;
 child=c;hw=WinTest.Find(c,false);if(hw!=IntPtr.Zero)break;}catch{}
 }
 if(hw!=IntPtr.Zero)break;Thread.Sleep(125);}
 if(hw==IntPtr.Zero)throw new Exception("no wizard "+p.MainWindowTitle+" "+String.Join(",",Directory.GetFiles(temp,"*.exe",SearchOption.AllDirectories)));
 Thread.Sleep(1250);Log("title "+child.MainWindowTitle);
 var dialog=AutomationElement.FromHandle(hw);
 Log("Window "+dialog.Current.Name);
 var all=dialog.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
 if(all.Count!=2)throw new Exception("unexpected fields "+all.Count);
 foreach(string choice in new[]{"只装软件","轻量中英","中英通话","全部下载"})if(find(dialog,choice)==null)throw new Exception("selection "+choice);
 if(((TogglePattern)find(dialog,"开机自启").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState!=ToggleState.Off)throw new Exception("autostart");
 var link=(TogglePattern)find(dialog,"创建桌面快捷方式").GetCurrentPattern(TogglePattern.Pattern);
 if(link.Current.ToggleState!=ToggleState.On)throw new Exception("expected default checked");
 link.Toggle();Thread.Sleep(125);
 if(link.Current.ToggleState!=ToggleState.Off)throw new Exception("must be unchecked for isolated tests");
 foreach(string level in new[]{"只装软件","轻量中英","中英通话","全部下载"})
   if(!find(dialog,level).Current.IsEnabled)throw new Exception("unavailable "+level);
 if(a.Contains("online")&&Directory.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(a[0])),"Resources")))throw new Exception("unexpected local assets");
 if(a.Contains("full"))click(find(dialog,"全部下载"));
 else if(a.Contains("lite"))click(find(dialog,"轻量中英"));
 else if(!a.Contains("call")) click(find(dialog,"只装软件"));
 Thread.Sleep(160);
 for(int i=0;i<2;i++){
 var v=(ValuePattern)all[i].GetCurrentPattern(ValuePattern.Pattern);
 Log("Isolated destination "+(i+1));
 v.SetValue(i==0?app:models);
 if(v.Current.Value!=(i==0?app:models))throw new Exception("path");
 }
 if(((TogglePattern)find(dialog,"创建桌面快捷方式").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState!=ToggleState.Off)throw new Exception("shortcut refused for testing");
 if(((TogglePattern)find(dialog,"开机自启").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState!=ToggleState.Off)throw new Exception("startup refused for testing");
 Log("4 choices OK; desktop default ON, manually unchecked before test; startup OFF");
 click(find(dialog,"开始安装"));
 for(int n=0;n<29000;n++){
 Thread.Sleep(500);
 if(n%30==0){
    var text=dialog.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text));
    foreach(AutomationElement el in text)if(el.Current.Name.Contains("%"))Log(DateTime.UtcNow.ToString("HH:mm:ss")+" UTC "+el.Current.Name);
 }
 var end=dialog.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"完成"));if(end!=null&&end.Current.ControlType==ControlType.Text)end=TreeWalker.ControlViewWalker.GetParent(end);
 if(end!=null){click(end);break;}
 if(n>12 && find(dialog,"开始安装")!=null && find(dialog,"开始安装").Current.IsEnabled && find(dialog,"完成")==null){foreach(AutomationElement el in dialog.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)))Log(el.Current.Name);throw new Exception("not installed");}
 }
 if(!p.WaitForExit(6000)||p.ExitCode!=0)throw new Exception("wizard didn't finish");
 var dest=Path.Combine(app,"一式.exe");
 var src=File.ReadAllText(Path.Combine(app,"preview.origin"));
 Log("Installer origin recorded");
 if(!String.Equals(Path.GetDirectoryName(src),Path.GetDirectoryName(Path.GetFullPath(a[0])),StringComparison.OrdinalIgnoreCase))throw new Exception("source path");
 using(var v=Process.Start(new ProcessStartInfo(dest,"--verify"){UseShellExecute=false,WorkingDirectory=app})){if(!v.WaitForExit(15000)||v.ExitCode!=0)throw new Exception("verify");}
 int k=Directory.Exists(models)?Directory.GetFiles(models,".ready",SearchOption.AllDirectories).Length:0;
 if(k!=(a.Contains("full")?40:a.Contains("lite")?9:a.Contains("call")?10:0))throw new Exception("resources "+k);
 Log("PASS "+a[1]+" installed executable verified, components "+k);return 0;
 }catch(Exception ex){
 Log("FAIL "+ex);
 if(child!=null&&!child.HasExited&&child.MainModule.FileName.StartsWith(temp+"\\")){child.Kill();}
 if(!p.WaitForExit(2500))p.CloseMainWindow();
 return 2;
 }
 }
 }
}






