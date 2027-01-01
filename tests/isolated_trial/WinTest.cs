using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Diagnostics;
public class WinTest{
public delegate bool E(IntPtr h,IntPtr a);
[DllImport("user32")] public static extern bool EnumThreadWindows(int t,E e,IntPtr a);
[DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder b,int s);
[DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h,StringBuilder b,int s);
[DllImport("user32")]public static extern bool IsWindowVisible(IntPtr h);
[DllImport("user32")]public static extern bool PostMessage(IntPtr h,int m,int w,int l);
public static IntPtr Find(Process p,bool close){
IntPtr sel=IntPtr.Zero;
foreach(ProcessThread t in p.Threads) EnumThreadWindows(t.Id,delegate(IntPtr h,IntPtr a){
if(IsWindowVisible(h)){
var b=new StringBuilder(200);GetWindowText(h,b,200);var c=new StringBuilder(200);GetClassName(h,c,200);
Console.WriteLine(h+" "+c+" "+b);
if(b.ToString().Contains("自定义安装")||c.ToString().StartsWith("HwndWrapper[")){
sel=h;if(close)PostMessage(h,16,0,0);
}}
return true;},IntPtr.Zero);
return sel;
}
}
