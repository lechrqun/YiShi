// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    // Whole illustrations. Only a uniform transform is permitted on a character.
    // No puppet warping or time-dependent deformation. A single source supplies
    // the full-size reference, the overlay and its small translated state.
    internal static class Portraits {
        internal const int Count=10;
        internal static readonly string[] Labels={"奶糖猫","垂耳兔","小熊猫","青玉龙","九尾狐","桂月兔","晴雨云","焦糖布丁","糯米团","圣诞驯鹿"};
        internal static readonly string[] Colors={"F7BD57","F3A29F","E79454","75BB9E","F69782","EDC057","9EA8E9","EB9A49","A4B862","CE5D4B"};
        internal static readonly string[] Wash={"FFF1CB","FFE6E5","FFE7CF","D3EFE3","FFE6DA","FFF3C9","E4E7FD","FFEDCF","EDF1D6","FEE5DC"};
        static readonly object locker=new object();
        static readonly BitmapImage[,] cache=new BitmapImage[Count,3];
        static readonly Rect[] artbox=new Rect[Count];
        static BitmapImage Get(int n,int lod){
            lock(locker){
                if(cache[n,lod]!=null)return cache[n,lod];
                string file="YiShi.Portrait."+n+".png";
                var img=new BitmapImage();
                using(var stream=ResourceStore.Art(file)){
                    if(stream==null)throw new FileNotFoundException(file);
                    img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
                    img.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                    if(lod==0)img.DecodePixelWidth=144;
                    else if(lod==1)img.DecodePixelWidth=672;
                    img.StreamSource=stream;img.EndInit();img.Freeze();
                }
                if(artbox[n].IsEmpty || artbox[n].Width<.1){
                    // The bounding rectangle ignores non-visual alpha outside
                    // the illustration. It never crops the source.
                    var bitmap=new FormatConvertedBitmap(img,PixelFormats.Bgra32,null,0);
                    int w=img.PixelWidth,h=img.PixelHeight;
                    var rgba=new byte[w*h*4];bitmap.CopyPixels(rgba,w*4,0);
                    int l=w,t=h,r=-1,b=-1;
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                        if(rgba[4*(y*w+x)+3]<122)continue;
                        if(x<l)l=x;if(y<t)t=y;if(x>r)r=x;if(y>b)b=y;
                    }
                    if(l>=r || t>=b)throw new InvalidDataException(file);
                    artbox[n]=new Rect(l/(double)w,t/(double)h,(r+1-l)/(double)w,(b+1-t)/(double)h);
                }
                cache[n,lod]=img;return img;
            }
        }
        internal static void Prime(int n,bool detailed){
            if(n<0 || n>=Count)return;
            Get(n,detailed?1:0);
        }
        internal static Rect Draw(DC dc,int n,double centerX,double centerY,double maxSide,int lod){
            BitmapImage img=Get(n,lod);
            Rect tile=artbox[n];
            double s=maxSide/Math.Max(tile.Width*img.PixelWidth,tile.Height*img.PixelHeight);
            double w=img.PixelWidth*s,h=img.PixelHeight*s;
            Rect target=new Rect(centerX-(tile.X+tile.Width*.5)*w,centerY-(tile.Y+tile.Height*.5)*h,w,h);
            var group=new DrawingGroup();
            // The PNG canvas includes extra transparent padding. Confine the
            // WPF drawing bounds to the visible portrait with a small bleed.
            double margin=maxSide*.034;
            group.ClipGeometry=new RectangleGeometry(new Rect(centerX-maxSide*.5-margin,centerY-maxSide*.5-margin,maxSide+2*margin,maxSide+2*margin));
            RenderOptions.SetBitmapScalingMode(group,BitmapScalingMode.HighQuality);
            using(var context=group.Open())context.DrawImage(img,target);
            group.Freeze();dc.DrawDrawing(group);
            return new Rect(target.X+tile.X*w,target.Y+tile.Y*h,tile.Width*w,tile.Height*h);
        }
    }
}
