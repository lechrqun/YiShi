// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Text;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;
using G=System.Drawing;
namespace YiShi {
    // An isolated Win32 report fixture. Exercise the Explorer accessibility
    // provider without enumerating the real desktop. No fixture takes focus.
    internal static class FolderTest {
        [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,uint message,IntPtr w,IntPtr p);
        sealed class Panel:Forms.Form {
            protected override bool ShowWithoutActivation { get{return true;} }
            protected override Forms.CreateParams CreateParams {
                get {var c=base.CreateParams;c.ExStyle|=0x08000080;return c;}
            }
        }
        static async Task Run(Application app){
            int failed=0;
            var initial=Win.GetForegroundWindow();
            try{
                var work=Forms.Screen.PrimaryScreen.WorkingArea;
                double dpi=Win.Scale(Win.Center(work));
                int ww=Win.Px(76.67*dpi),hh=Win.Px(98*dpi);
                var area=new Box(work.Right-4*ww-26,work.Bottom-hh-38,4*ww+8,hh+6);
                using(var form=new Panel{Text="一式 · 文件夹样例",ShowInTaskbar=false,Bounds=area,StartPosition=Forms.FormStartPosition.Manual,
                      TopMost=true,FormBorderStyle=Forms.FormBorderStyle.None,AutoScaleMode=Forms.AutoScaleMode.None})
                using(var pictures=new Forms.ImageList())
                using(var pic=new G.Bitmap(Win.Px(48*dpi),Win.Px(48*dpi)))
                using(var list=new Forms.ListView{View=Forms.View.LargeIcon,BackColor=G.Color.FromArgb(26,60,100),ForeColor=G.Color.White,
                    Dock=Forms.DockStyle.Fill,BorderStyle=Forms.BorderStyle.None,MultiSelect=false,Scrollable=false}){
                    using(var g=G.Graphics.FromImage(pic)){
                        g.Clear(G.Color.FromArgb(26,60,100));g.FillRectangle(G.Brushes.Goldenrod,3,10,pic.Width-6,pic.Height-21);
                    }
                    pictures.ImageSize=pic.Size;pictures.Images.Add(pic);
                    list.LargeImageList=pictures;
                    list.Font=new G.Font("Microsoft YaHei UI",(float)(12*dpi),G.GraphicsUnit.Pixel);
                    form.Controls.Add(list);
                    list.Items.Add("Downloads",0);list.Items.Add("新建文件夹",0);
                    list.Items.Add("Travel Photos",0);list.Items.Add("Setup.exe",0);
                    form.Show();
                    var control=list.Handle;
                    SendMessage(control,0x1035,IntPtr.Zero,new IntPtr(ww+hh*65536));
                    list.ArrangeIcons();await Task.Delay(97);
                    area=Win.WindowBox(control);
                    var map=await Task.Run(()=>DesktopTiles.Read(control,area,EditMap.Empty,hh,Box.Empty,b=>true));
                    Console.WriteLine("MSAA items={0}",map.Items.Count);
                    foreach(var cell in map.Items)Console.WriteLine("  {0}x{1}, {2}, {3} lines",cell.Bounds.Width,cell.Bounds.Height,cell.Name,cell.Lines);
                    if(map.Items.Count!=4 || !map.Items.Any(c=>c.Name=="Travel Photos"))failed++;
                    if(map.Items.Count==4){
                        var skip=map.Items[0].Caption;
                        var hidden=map.Items[2].Bounds;
                        var reduced=await Task.Run(()=>DesktopTiles.Read(control,area,EditMap.Empty,hh,skip,b=>!b.IntersectsWith(hidden)));
                        if(reduced.Items.Any(i=>i.Name=="Travel Photos" || i.Bounds.IntersectsWith(skip) && !String.IsNullOrEmpty(i.Name)))failed++;
                        Console.WriteLine("Visible, renamed and covered items checked");
                    }
                    if(initial!=Win.GetForegroundWindow())failed++;
                }
            }catch(Exception e){Console.WriteLine(e);failed++;}
            finally{Console.WriteLine("Folder fixture failures "+failed);app.Shutdown(failed);}
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}