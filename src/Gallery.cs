// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using U=YiShi.StudioUI;

namespace YiShi {
    internal static class ShotStore {
        internal static string Folder(Options opt){
            if(!String.IsNullOrEmpty(opt.ShotLocation) && Locations.Local(opt.ShotLocation))return opt.ShotLocation;
            var root=Package.Preview?AppDomain.CurrentDomain.BaseDirectory:
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YiShi");
            return Path.Combine(root,"译文截图");
        }
        internal static string[] List(string folder){
            if(!Directory.Exists(folder))return new string[0];
            return Directory.EnumerateFiles(folder,"一式-*.png",SearchOption.TopDirectoryOnly)
                .Where(p=>Regex.IsMatch(Path.GetFileName(p),@"^一式-[0-9]{8}-[0-9]{6}-[0-9]{3}\.png$") && Regular(p))
                .OrderByDescending(p=>p,StringComparer.Ordinal).ToArray();
        }
        internal static string Bin(string root){return Path.Combine(root,"一式-最近删除");}
        internal static string Change(string root,string file,bool restore,bool permanent=false){
            string bin=Bin(root);
            string from=restore?bin:root,into=restore?root:bin;
            if(!Locations.Local(root)||!Locations.Local(bin)||!Regular(file)||
               !Locations.Same(Path.GetDirectoryName(file),from) ||
               !Regex.IsMatch(Path.GetFileName(file),@"^一式-[0-9]{8}-[0-9]{6}-[0-9]{3}\.png$"))
                throw new IOException("仅处理一式相册中的图片");
            if(permanent){
                if(!restore)throw new IOException();
                File.Delete(file);return null;
            }
            Directory.CreateDirectory(into);
            string dest=Path.Combine(into,Path.GetFileName(file));
            File.Move(file,dest);return dest;
        }
        static bool Regular(string path){
            try{
                var file=new FileInfo(path);return file.Exists && (file.Attributes&System.IO.FileAttributes.ReparsePoint)==0 && file.Length>8 && file.Length<=200*1024*1024;
            }catch{return false;}
        }
        internal static BitmapSource Load(string path,int width){
            if(!Regular(path))throw new IOException();
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                var meta=BitmapFrame.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(meta.PixelWidth<=0 || meta.PixelHeight<=0 || (long)meta.PixelWidth*meta.PixelHeight>48000000L)throw new InvalidDataException();
                f.Position=0;
                var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
                if(width>0 && meta.PixelWidth>width)b.DecodePixelWidth=width;
                b.StreamSource=f;b.EndInit();b.Freeze();return b;
            }
        }
        internal static System.Windows.DataObject ClipboardImage(string path){
            var data=new System.Windows.DataObject();
            data.SetImage(Load(path,0));
            data.SetData("PNG",new MemoryStream(File.ReadAllBytes(path),false),false);
            foreach(string name in new[]{"ExcludeClipboardContentFromMonitorProcessing","CanIncludeInClipboardHistory","CanUploadToCloudClipboard"})
                data.SetData(name,new MemoryStream(new byte[4]),false);
            return data;
        }
        internal static void Reveal(string path,bool select){
            if(select && !Regular(path))throw new FileNotFoundException();
            if(!select)Directory.CreateDirectory(path);
            var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                (select?"/select,":"")+"\""+Path.GetFullPath(path)+"\""){UseShellExecute=false};
            using(var p=Process.Start(info)){}
        }
    }
    internal sealed class ShareSheet:IDisposable {
        [ComImport,Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDesktopShare {
            IntPtr GetForWindow(IntPtr owner,[In] ref Guid iid);
            void ShowShareUIForWindow(IntPtr owner);
        }
        DataTransferManager transfer;
        StorageFile source;
        internal void Show(IntPtr hwnd,StorageFile file){
            Dispose();source=file;
            var factory=(IDesktopShare)System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(DataTransferManager));
            Guid iid=new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");
            IntPtr raw=factory.GetForWindow(hwnd,ref iid);
            if(raw==IntPtr.Zero)throw new InvalidOperationException();
            try{transfer=(DataTransferManager)Marshal.GetObjectForIUnknown(raw);}finally{Marshal.Release(raw);}
            transfer.DataRequested+=Request;
            factory.ShowShareUIForWindow(hwnd);
        }
        void Request(DataTransferManager sender,DataRequestedEventArgs args){
            try{
                if(source==null)throw new InvalidOperationException();
                var data=args.Request.Data;data.Properties.Title=I18n.T("一式 · 译文截图");
                data.RequestedOperation=DataPackageOperation.Copy;
                data.SetStorageItems(new IStorageItem[]{source},true);
                data.SetBitmap(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(source));
            }catch{args.Request.FailWithDisplayText("请返回一式，复制图片或另存后分享。");}
        }
        public void Dispose(){
            if(transfer!=null){try{transfer.DataRequested-=Request;}catch{}transfer=null;}
            source=null;
        }
    }
    internal sealed partial class DeskPanel {
        readonly ShareSheet share=new ShareSheet();
        bool zoomed,deletedShots;
        string currentShot;
        internal string CurrentShot{get{return currentShot;}}
        void CloseGallery(){share.Dispose();}
        void ShotHistory(int page){
            string folder=ShotStore.Folder(opt);
            if(deletedShots)folder=ShotStore.Bin(folder);
            string[] shots;
            try{shots=ShotStore.List(folder);}catch{Note("目录暂时不可用",true);return;}
            const int count=8;int last=Math.Max(0,(shots.Length-1)/count);page=Win.Clamp(page,0,last);
            var back=U.Btn("返回相册",delegate{deletedShots=false;currentShot=null;Gallery();},"ghost",null,32);
            var toggle=U.Btn(deletedShots?"截图历史":"最近删除",delegate{deletedShots=!deletedShots;ShotHistory(0);},"",null,32);
            var list=U.Stack(U.Row(new UIElement[]{U.Line((deletedShots?"最近删除":"截图历史")+"  ·  "+shots.Length+" 张",15,U.Main,true),toggle,null,back},0,98,6,90),U.Gap(7));
            if(shots.Length==0)list.Children.Add(Info(deletedShots?"最近删除为空":"尚未保存截图。"));
            foreach(string shot in shots.Skip(page*count).Take(count)){
                var thumb=new Image{Width=66,Height=40,Stretch=Stretch.Uniform};
                try{thumb.Source=ShotStore.Load(shot,140);}catch{}
                string name=Path.GetFileNameWithoutExtension(shot).Substring(3);
                DateTime dt;
                if(DateTime.TryParseExact(name,"yyyyMMdd-HHmmss-fff",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out dt))name=dt.ToString("yyyy-MM-dd  HH:mm:ss");
                var open=U.Btn(name,delegate{currentShot=shot;zoomed=false;Gallery();},"ghost",null,36,13);
                var action=U.Btn(deletedShots?"恢复":"删除",delegate{ChangeShot(shot,false,page);},"",null,32,12.5);
                var erase=U.Btn("彻底删除",delegate{ConfirmErase(shot,page);},"alert",null,32,12);
                var row=U.Row(new UIElement[]{thumb,null,open,null,action,null,deletedShots?erase:null},70,6,0,6,66,5,82);
                row.Margin=new Thickness(0,2,0,3);list.Children.Add(row);
            }
            var prev=U.Btn("上一页",delegate{ShotHistory(page-1);},"",null,33);
            var next=U.Btn("下一页",delegate{ShotHistory(page+1);},"",null,33);
            prev.IsEnabled=page>0;next.IsEnabled=page<last;
            var middle=U.Line((page+1)+" / "+(last+1),13,U.Soft);middle.TextAlignment=TextAlignment.Center;
            list.Children.Add(U.Gap(7));list.Children.Add(U.Row(new UIElement[]{prev,middle,next},110,0,110));
            Body(list);Note(deletedShots?"删除的图片保留在本机，可恢复或彻底删除。":"点日期看大图。删除后可到「最近删除」恢复。");
        }
        void ConfirmErase(string file,int page){
            Body(Card(U.Line("永久删除这张截图？",17,U.Main,true),U.Gap(12),Info(Path.GetFileName(file)+"  将无法恢复。"),U.Gap(16),
                U.Row(new UIElement[]{U.Btn("取消",delegate{ShotHistory(page);}),null,U.Btn("确认彻底删除",delegate{ChangeShot(file,true,page);},"alert")},0,12,0)));
        }
        void ChangeShot(string file,bool permanent,int page){
            try{
                var dest=ShotStore.Change(ShotStore.Folder(opt),file,deletedShots,permanent);
                currentShot=null;zoomed=false;
                if(page>=0)ShotHistory(page);
                else if(deletedShots){deletedShots=false;currentShot=dest;Gallery();}
                else Gallery();
                Note(permanent?"已永久删除":dest!=null && Locations.Same(Path.GetDirectoryName(dest),ShotStore.Folder(opt))?"已恢复到相册":"已移入最近删除，可在历史中恢复。");
            }catch{Note("未更改图片。请检查文件位置、同名文件或权限",true);}
        }
        void Gallery(){
            string folder=ShotStore.Folder(opt);
            if(deletedShots)folder=ShotStore.Bin(folder);
            string[] photos;
            try{photos=ShotStore.List(folder);}catch{photos=new string[0];Note("请检查相册目录的读取权限",true);}
            int i=Math.Max(0,Array.IndexOf(photos,currentShot));
            string file=currentShot=photos.Length>0?photos[i]:null;
            var refresh=U.Btn("刷新",delegate{currentShot=null;Gallery();},"ghost",null,30);
            var reveal=U.Btn(file==null?"打开截图目录":"显示文件位置",delegate{PhotoAction("location",file??folder);},"",null,32,12.6);
            var history=U.Btn(deletedShots?"返回列表":"历史",delegate{ShotHistory(i/8);},"active",null,32,12.5);
            var remove=U.Btn(deletedShots?"恢复":"删除",delegate{if(file!=null)ChangeShot(file,false,-1);},"",null,32,12.5);
            remove.IsEnabled=file!=null;
            var title=U.Row(new UIElement[]{U.Line((deletedShots?"最近删除":"译文截图")+"  ·  "+photos.Length+" 张",13.2,U.Main,true),refresh,history,null,remove,null,reveal},0,54,76,5,59,6,111);
            if(file==null){
                var blank=U.Stack(U.Gap(64),U.Line("截好图，回到这里看",20,U.Main,true),U.Gap(14),
                    Info("1    开启屏幕翻译，等译文出现。"),U.Gap(9),Info("2    "+I18n.T("译文截图")+"  ·  "+Hotkeys.Name(opt.Shortcuts[7])+"   →   Ctrl + V"),U.Gap(9),
                    Info("3    截图保留在相册。打开「历史」能恢复删除的图。"),U.Gap(25),
                    U.Btn("去屏幕翻译",delegate{ui.GoDesk("screen");},"primary",null,38),U.Gap(54));
                blank.Margin=new Thickness(42,0,42,0);Body(U.Stack(title,U.Gap(15),Card(blank)));
                if(Status=="")Note("相册只读取本机保存的译文截图。分享前请核对图片内容。");return;
            }
            BitmapSource image=null;
            try{image=ShotStore.Load(file,zoomed?0:1430);}catch{Note("图片可能损坏或已移动，请刷新。",true);}
            var preview=new Image{Source=image,Stretch=zoomed?Stretch.None:Stretch.Uniform,Cursor=Cursors.Hand};
            RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.HighQuality);
            preview.ToolTip=zoomed?"点按恢复整图":"点按以原始尺寸查看";
            preview.MouseLeftButtonDown+=delegate{zoomed=!zoomed;Gallery();};
            var view=new ScrollViewer{Content=preview,Height=230,HorizontalScrollBarVisibility=zoomed?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=zoomed?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled};
            var newer=U.Btn("上一张",delegate{currentShot=photos[i-1];Gallery();},"",null,31,12.5);newer.IsEnabled=i>0;
            var older=U.Btn("下一张",delegate{currentShot=photos[i+1];Gallery();},"",null,31,12.5);older.IsEnabled=i+1<photos.Length;
            var stamp=U.Line((i+1)+" / "+photos.Length+"     "+Path.GetFileNameWithoutExtension(file).Substring(3),12.6,U.Soft);
            stamp.TextAlignment=TextAlignment.Center;
            var toggle=U.Btn(zoomed?"整图":"放大",delegate{zoomed=!zoomed;Gallery();},"ghost",null,31,12.5);
            var bar=U.Row(new UIElement[]{newer,stamp,toggle,null,older},74,0,59,6,74);
            var copy=U.Btn("复制图片",delegate{PhotoAction("copy",file);},"active",null,38);
            var send=U.Btn("分享…",delegate{PhotoAction("share",file);},"primary",null,38);
            var save=U.Btn("另存为…",delegate{PhotoAction("save",file);},"",null,38);
            copy.IsEnabled=send.IsEnabled=save.IsEnabled=image!=null;
            LocalInput.FileTarget(save,dir=>PhotoAction("save",file,dir),s=>Note(s,true));
            var actions=U.Row(new UIElement[]{copy,null,save,null,send},0,8,0,8,0);
            var film=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            for(int k=Math.Max(0,Math.Min(i-2,photos.Length-5));k<Math.Min(photos.Length,Math.Max(i+3,5));k++){
                string path=photos[k];var frame=new Image{Width=81,Height=42,Stretch=Stretch.Uniform};
                try{frame.Source=ShotStore.Load(path,155);}catch{}
                var thumb=U.B(frame,U.Card,7,3,path==file?U.Accent:U.BorderInk);thumb.Margin=new Thickness(3,0,3,0);
                thumb.Cursor=Cursors.Hand;thumb.ToolTip=Path.GetFileName(path);
                thumb.MouseLeftButtonDown+=delegate{currentShot=path;zoomed=false;Gallery();};film.Children.Add(thumb);
            }
            Body(U.Stack(title,U.Gap(8),Card(view,U.Gap(8),bar),U.Gap(8),film,U.Gap(12),actions));
            if(image!=null)Note("仅分享当前这张图片。发送前请核对图中的个人信息。");
        }
#if DEV
        internal Action<string,string> PhotoSink;
#endif
        async void PhotoAction(string verb,string path,string directory=null){
            try{
#if DEV
                if(PhotoSink!=null){PhotoSink(verb,path);return;}
#endif
                if(verb=="location"){ShotStore.Reveal(path,currentShot!=null);return;}
                if(verb=="copy"){System.Windows.Clipboard.SetDataObject(ShotStore.ClipboardImage(path),true);Note("已复制图片，粘贴即可使用");return;}
                if(verb=="save"){
                    var dialog=new Microsoft.Win32.SaveFileDialog{Title=I18n.T("另存译文截图"),Filter="PNG 图片|*.png",FileName=Path.GetFileName(path),OverwritePrompt=true};
                    if(directory!=null)dialog.InitialDirectory=directory;
                    if(dialog.ShowDialog(ui.Menu)==true){
                        if(String.Equals(Path.GetFullPath(dialog.FileName),path,StringComparison.OrdinalIgnoreCase))return;
                        File.Copy(path,dialog.FileName,true);Note("已保存图片副本");
                    }
                    return;
                }
                var file=await DesktopVoice.WinTask(StorageFile.GetFileFromPathAsync(path),System.Threading.CancellationToken.None);
                if(left||currentShot!=path)return;
                share.Show(ui.Menu.Hwnd,file);Note("请在系统分享面板中选择接收应用");
            }catch{Note(verb=="share"?"当前系统无法打开分享面板，可复制图片或另存后分享。":"操作没有完成，请检查文件和目录权限。",true);}
        }
    }
}
