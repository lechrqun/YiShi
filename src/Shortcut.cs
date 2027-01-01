// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace YiShi { internal static class UserShortcut {
    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int cch,IntPtr data,uint flags);
        void GetIDList(out IntPtr value);
        void SetIDList(IntPtr value);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder value,int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string path);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder args,int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int cmd);
        void SetShowCmd(int cmd);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int cch,out int icon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int icon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,int reserved);
        void Resolve(IntPtr h,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern void SHChangeNotify(int e,uint flags,string item,IntPtr second);

    public static void Save(string filename,string path){
        IShellLinkW shell=(IShellLinkW)new ShellLink();
        try{
            shell.SetPath(path);shell.SetWorkingDirectory(Path.GetDirectoryName(path));
            shell.SetDescription("一式 · 本地屏幕翻译。单击悬浮球翻译，右键切换语言与外观。");
            shell.SetIconLocation(path,0);
            ((IPersistFile)shell).Save(filename,true);
        }finally{Marshal.FinalReleaseComObject(shell);}
    }
    public static string Read(string filename){
        IShellLinkW shell=(IShellLinkW)new ShellLink();
        try{
            ((IPersistFile)shell).Load(filename,0);
            var result=new StringBuilder(2048);var args=new StringBuilder(2048);
            shell.GetPath(result,2048,IntPtr.Zero,4);
            shell.GetArguments(args,args.Capacity);
            return args.Length==0?result.ToString():"";
        }finally{Marshal.FinalReleaseComObject(shell);}
    }
    static bool PointsTo(string file,string exe){
        try{
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
            return String.Equals(Read(file),exe,StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    internal static string Desktop(){
        // Respects Windows folder redirection, including OneDrive.
        string dir=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(!Directory.Exists(dir))throw new DirectoryNotFoundException("请检查当前账户的桌面位置。");
        return dir;
    }
    internal static string CreateDesktop(string exe){
        return CreateIn(Desktop(),exe,true);
    }
    internal static string CreateIn(string dir,string exe,bool update=false){
        if(!File.Exists(exe)||!Directory.Exists(dir))throw new IOException("没有找到一式或目标文件夹。");
        exe=Path.GetFullPath(exe);
        string target=null,previous=null;
        for(int i=0;i<100;i++){
            string f=Path.Combine(dir,i==0?"一式.lnk":"一式 ("+(i+1)+").lnk");
            if(File.Exists(f)){
                if(PointsTo(f,exe))return f;
                if(update && previous==null && Locations.Local(f)){
                    try{
                        string old=Read(f);
                        if(Path.GetFileName(old)=="一式.exe" && ExistingTrial.Known(Path.GetDirectoryName(old)))previous=f;
                    }catch{}
                }
            }else if(target==null && !Directory.Exists(f))target=f;
        }
        if(previous!=null)target=previous;
        if(target==null)throw new IOException("已有过多同名文件，请检查桌面。");
        string tmp=Path.Combine(dir,".YiShi-"+Guid.NewGuid().ToString("N")+".lnk");
        try{
            Save(tmp,exe);
            if(!PointsTo(tmp,exe))throw new IOException("未能验证快捷方式。");
            if(previous!=null)File.Replace(tmp,target,null);else File.Move(tmp,target);
            if(!PointsTo(target,exe))throw new IOException("快捷方式没有保存成功。");
            SHChangeNotify(2,0x0005|0x2000,target,IntPtr.Zero);
            return target;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
}
