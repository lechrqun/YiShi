// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace YiShi {
    // Supply an owner for the WinForms directory chooser so its parent cannot
    // be activated or raised in front of the dialog during a running job.
    internal sealed class FolderOwner:System.Windows.Forms.IWin32Window {
        public IntPtr Handle{get;private set;}
        internal FolderOwner(Window window){Handle=new WindowInteropHelper(window).EnsureHandle();}
    }
    internal static class LocalInput {
        internal static string PathOf(IDataObject obj){
            try{
                if(obj==null)return null;
                string path="";
                if(obj.GetDataPresent(DataFormats.FileDrop)){
                    var items=obj.GetData(DataFormats.FileDrop) as string[];
                    if(items==null||items.Length!=1)return null;
                    path=items[0];
                }else if(obj.GetDataPresent(DataFormats.UnicodeText)){
                    path=(obj.GetData(DataFormats.UnicodeText) as string??"").Trim().Trim('"');
                }
                if(String.IsNullOrWhiteSpace(path)||path.Length>250||path.IndexOfAny(new[]{'\n','\r','\0'})>=0)return null;
                if(path.StartsWith("file:",StringComparison.OrdinalIgnoreCase)){
                    Uri u;if(!Uri.TryCreate(path,UriKind.Absolute,out u)||!u.IsFile||u.IsUnc)return null;
                    path=u.LocalPath;
                }
                if(path.Length<3||path[1]!=':'||(path[2]!='\\'&&path[2]!='/') || !Locations.Local(path))return null;
                path=Path.GetFullPath(path);
                return File.Exists(path)||Directory.Exists(path)?path:null;
            }catch{return null;}
        }
        internal static void Paste(Action<string> accept,Action<string> error){
            string path=null;
            try{path=PathOf(Clipboard.GetDataObject());}catch{}
            if(path==null){error("请先复制一个本地文件、文件夹或完整路径。");return;}
            accept(path);
        }
        internal static void Bind(UIElement area,Action<string> accept,Action<string> error,bool allowTextEdit=false){
            area.AllowDrop=true;
            DragEventHandler move=delegate(object sender,DragEventArgs e){
                e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.UnicodeText)?
                    DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            area.PreviewDragEnter+=move;area.PreviewDragOver+=move;
            area.PreviewDrop+=delegate(object sender,DragEventArgs e){
                e.Handled=true;e.Effects=DragDropEffects.None;string p=PathOf(e.Data);
                if(p==null){error("一次请拖入一个本地文件或目录。");return;}
                e.Effects=DragDropEffects.Copy;accept(p);
            };
            area.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key!=Key.V||Keyboard.Modifiers!=ModifierKeys.Control)return;
                if(allowTextEdit && Keyboard.FocusedElement is TextBox){
                    try{if(!Clipboard.ContainsFileDropList())return;}catch{return;}
                }
                e.Handled=true;Paste(accept,error);
            };
        }
        internal static string Folder(string path){
            if(path==null)return null;
            if(File.Exists(path))path=Path.GetDirectoryName(path);
            return Locations.Local(path)&&Directory.Exists(path)?path:null;
        }
        internal static void FileTarget(FrameworkElement button,Action<string> chosen,Action<string> error){
            button.ToolTip=I18n.T("拖入目录或按 Ctrl + V 指定另存位置，仍需确认文件名");
            Bind(button,delegate(string path){
                string target=Folder(path);
                if(target!=null)chosen(target);else error("请指定有效的本地文件夹");
            },error);
        }
    }
}
