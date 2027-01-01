// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
namespace YiShi {
    internal static class InkTest {
        [STAThread]static void Main(){
            var timer=System.Diagnostics.Stopwatch.StartNew();
            SumiPainting.Prepare();Console.WriteLine("Material preparation "+timer.ElapsedMilliseconds+"ms");
            File.WriteAllBytes("tests/brushframes.png",Preview.Paint(1240,620,1,d=>{
                d.DrawRectangle(Ink.B("E7E7E7"),null,new Rect(0,0,1240,620));
                for(int i=0;i<8;i++)SumiPainting.Draw(d,155+i%4*310,155+i/4*310,.87,new[]{.10,.175,.286,.396,.515,.695,.91,1}[i],false,i==7?.6:0);
            }));
            File.WriteAllBytes("tests/monochrome.png",Preview.Paint(1152,654,1.12,d=>{
                d.DrawRectangle(Ink.Fade(.92,"EDEFF3","D1D3D6","82868F","525864"),null,new Rect(0,0,1152,654));
                for(int j=0;j<2;j++){
                    double x=288+576*j;
                    Magic.Seal(d,x,288,1.69,1,1,0,j==1);
                    Magic.Button(d,j==0?Magic.TaoId:Magic.InkId,x-103,600,1,false,0,0,0);
                    Magic.Button(d,j==0?Magic.TaoId:Magic.InkId,x,600,1.64,false,0,0,0);
                    Magic.Button(d,j==0?Magic.TaoId:Magic.InkId,x+103,600,1,true,0,0,0);
                }
            }));
        }
    }
}
