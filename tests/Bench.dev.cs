// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.IO;
namespace YiShi {
    internal class Bench {
        public static Frame Render(string[] lines,string face,int size,int width,bool dark) {
            var rect=new Rectangle(0,0,width,lines.Length*(size+22)+76);
            using(Bitmap b=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppArgb)){
                using(Graphics g=Graphics.FromImage(b)) using(Font f=new Font(face,size,GraphicsUnit.Pixel)){
                    g.Clear(dark?Color.FromArgb(31,35,42):Color.White);
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    for(int i=0;i<lines.Length;i++)g.DrawString(lines[i],f,dark?Brushes.White:Brushes.Black,40,32+i*(size+22));
                }
                var raw=b.LockBits(rect,ImageLockMode.ReadOnly,b.PixelFormat);
                byte[] bytes=new byte[rect.Width*rect.Height*4];Marshal.Copy(raw.Scan0,bytes,0,bytes.Length);b.UnlockBits(raw);
                return new Frame(rect,bytes);
            }
        }
        public static readonly string[] Examples={"A quiet afternoon on the coast","File    Edit    View    Tools    Settings    Help","Recent projects","Select a folder to continue.","Save changes before closing this window?", "Did you remember to bring the tickets?", "Your download will begin automatically.","Press the button to start a new game.","打开网页以查看完整内容", "本地识别・显示设置・你好，世界！","E:\\Projects\\new_file.txt   2026-12-27", "Open         Cancel         Apply"};
        [STAThread]
        static void Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            var s=Screen.PrimaryScreen.Bounds;
            Console.WriteLine(s.ToString());
            foreach (int size in new[]{16,21,25}){
                var input=Render(Examples,"Microsoft YaHei UI",size,1480,size!=16);
                foreach(var code in new[]{"en","zh"}){
                    var w=Stopwatch.StartNew();
                    var rows=SystemReader.Read(input,code);
                    Console.WriteLine("{0} {1}px {2}ms",code,size,w.ElapsedMilliseconds);
                    foreach(var r in rows)Console.WriteLine("{0} | {1}",r.Rect,r.text);
                }
            }
        }
    }
}
