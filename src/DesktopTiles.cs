// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Accessibility;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // A desktop tile contains an icon and a *single* caption. Windows can
    // wrap that caption across two physical lines. Never pass the icon,
    // its badge, or fragments of its caption to the paragraph recognizer.
    internal sealed class DesktopTiles {
        internal sealed class Tile {
            internal Box Bounds,Caption;
            internal int Lines;
            internal double Em;
            internal string Name;
        }
        internal readonly List<Tile> Items=new List<Tile>();
        internal static readonly DesktopTiles Empty=new DesktopTiles();
        [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr child,string kind,string title);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr handle,uint relation);
        [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,int wait,out IntPtr value);
        [DllImport("oleacc.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IAccessible root);
        [DllImport("oleacc.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int AccessibleChildren(IAccessible root,int start,int requested,
            [Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)]object[] ids,out int n);
        static IntPtr ListView(){
            IntPtr host=GetShellWindow();
            if(host==IntPtr.Zero)return IntPtr.Zero;
            var def=FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null);
            if(def==IntPtr.Zero){
                var worker=IntPtr.Zero;
                while((worker=FindWindowEx(IntPtr.Zero,worker,"WorkerW",null))!=IntPtr.Zero){
                    def=FindWindowEx(worker,IntPtr.Zero,"SHELLDLL_DefView",null);
                    if(def!=IntPtr.Zero)break;
                }
            }
            return def==IntPtr.Zero?IntPtr.Zero:FindWindowEx(def,IntPtr.Zero,"SysListView32",null);
        }
        static bool ShellPoint(IntPtr list,IntPtr host,Pt p){
            var at=Win.WindowFromPoint(p);
            return at==list || (at!=IntPtr.Zero && GetAncestor(at,2)==host);
        }
        static bool Visible(IntPtr list,IntPtr host,Box r){
            int l=r.Left+1,m=r.Left+r.Width/2,z=r.Right-2;
            int t=r.Top+1,b=r.Bottom-2,c=(t+b)/2;
            return ShellPoint(list,host,new Pt(m,c)) && ShellPoint(list,host,new Pt(l,t)) &&
                ShellPoint(list,host,new Pt(z,t)) && ShellPoint(list,host,new Pt(l,b)) &&
                ShellPoint(list,host,new Pt(z,b)) && ShellPoint(list,host,new Pt(m,t)) &&
                ShellPoint(list,host,new Pt(m,b));
        }
        // Only selected app captures opt in to this call. Tests, movie frames
        // and external images do not enumerate the user's desktop.
        internal static DesktopTiles VisibleOn(Box area,EditMap shield){
#if DEV
            return Empty;
#else
            try{
                IntPtr list=ListView();
                if(list==IntPtr.Zero || !Win.IsWindowVisible(list))return Empty;
                IntPtr host=GetAncestor(list,2),spacing;
                if(host==IntPtr.Zero)return Empty;
                // Do nothing on a covered desktop. A background application
                // must never supply its titles as an overlay on the foreground.
                bool seen=false;
                for(int y=0;y<=6 && !seen;y++)for(int x=0;x<=10;x++){
                    var p=new Pt(area.Left+(area.Width-1)*x/10,area.Top+(area.Height-1)*y/6);
                    if(ShellPoint(list,host,p)){seen=true;break;}
                }
                if(!seen || SendMessageTimeout(list,0x1033,IntPtr.Zero,IntPtr.Zero,2,45,out spacing)==IntPtr.Zero)return Empty;
                int gridH=(int)(spacing.ToInt64()>>16)&65535;
                if(gridH<=0)return Empty;
                var edit=FindWindowEx(list,IntPtr.Zero,"Edit",null);
                Box rename=edit!=IntPtr.Zero && Win.IsWindowVisible(edit)?Win.WindowBox(edit):Box.Empty;
                return Read(list,area,shield,gridH,rename,r=>Visible(list,host,r));
            }catch(Exception){return Empty;}
#endif
        }
        internal static DesktopTiles Read(IntPtr list,Box area,EditMap shield,int gridH,Box rename,Func<Box,bool> exposed){
            // Read access only. No opening directories, inspecting paths,
            // constructing a shell command or changing the names on disk.
            var result=new DesktopTiles();
            Guid guid=typeof(IAccessible).GUID;
            IAccessible root=null;
            try{
                if(AccessibleObjectFromWindow(list,0xfffffffc,ref guid,out root)<0 || root==null)return result;
                int count=Math.Min(1024,Math.Max(0,root.accChildCount)),n;
                var ids=new object[count];
                if(count==0 || AccessibleChildren(root,0,count,ids,out n)<0)return result;
                for(int i=0;i<n;i++){
                    object id=ids[i];
                    if(!(id is int) || (int)id<=0)continue;
                    try{
                        int x,y,w,h;
                        root.accLocation(out x,out y,out w,out h,id);
                        var box=new Box(x,y,w,h);
                        var hit=Box.Intersect(box,area);
                        if(hit.Width<3 || hit.Height<3 || w<22 || h<18 || w>800 || h>1000)continue;
                        if(!exposed(hit)){
                            // Do not overlap another window or request the text
                            // of an item under it. Suppress only exposed pixels.
                            continue;
                        }
                        if(Convert.ToInt32(root.get_accRole(id))!=34)continue;
                        double dpi=Win.Scale(Win.Center(box));
                        var tile=Geometry(box,gridH,dpi);
                        if(area.Contains(tile.Caption) && !tile.Caption.IntersectsWith(rename) &&
                            !shield.Bounds.Any(b=>b.IntersectsWith(tile.Caption)) && exposed(tile.Caption) &&
                            (Convert.ToInt32(root.get_accState(id))&0x018000)==0)
                            tile.Name=root.get_accName(id);
                        result.Items.Add(tile);
                    }catch(COMException){}catch(ArgumentException){}catch(InvalidCastException){}
                }
            }finally{
                if(root!=null && Marshal.IsComObject(root))Marshal.ReleaseComObject(root);
            }
            return result;
        }
        internal static Tile Geometry(Box bounds,int spacingHeight,double dpi){
            // Desktop large-icon spacing includes the reserved third line.
            // Both the caption and the icon grid use physical coordinates.
            int row=Math.Max(9,Win.Px(16*dpi));
            int count=Win.Clamp(3-Win.Px((spacingHeight-bounds.Height)/(double)row),1,3);
            int occupied=Math.Min(row*count,bounds.Height-4);
            int inset=Math.Max(1,Win.Px(dpi));
            return new Tile{
                Bounds=bounds,Lines=count,Em=12*dpi,
                Caption=new Box(bounds.Left+inset,bounds.Bottom-occupied,bounds.Width-2*inset,occupied)
            };
        }
        internal void Filter(Frame f,List<Row> rows){
            if(Items.Count==0)return;
            var cells=Items.Select(t=>EditMap.Local(f.Area,t.Bounds)).ToArray();
            rows.RemoveAll(r=>cells.Any(cell=>r.Rect.IntersectsWith(cell)));
        }
        internal void Add(Frame f,List<Row> rows,string source){
            if(Items.Count==0)return;
            foreach(var item in Items){
                if(!f.Area.Contains(item.Caption) || String.IsNullOrWhiteSpace(item.Name))continue;
                var slot=EditMap.Local(f.Area,item.Caption);
                if(slot.Width<10 || slot.Height<8 || f.Shield.Blocks(f.Area,slot) ||
                    rows.Any(r=>r.Fit.Slot.IntersectsWith(slot)))continue;
                string name=item.Name.Trim(),suffix;
                if(!DesktopCaption.Candidate(ref name,source,out suffix))continue;
                var caption=new DesktopCaption(item.Lines,suffix);
                var line=new Row(slot,name);
                line.Fit=new LineFit{Slot=slot,Ink=slot,Align=1,Cy=slot.Y+slot.Height*.5,Em=item.Em,
                    Anchor=slot.X,Paper=caption.Sample(f,slot),Color=Colors.White,Desktop=caption};
                rows.Add(line);
            }
        }
    }


    internal sealed class DesktopCaption {
        internal readonly int Lines;
        internal readonly string Suffix;
        BitmapSource cover;
        internal uint BackgroundKey;
        static readonly Regex SuffixPattern=new Regex(@"(\s*\(\d{1,4}\)|\s+(?:19|20)\d\d)$");
        static readonly Regex Identifier=new Regex(@"[\\/:_*<>|@#~{}=\r\n]|(?:^|\s)v?\d+(\.\d+)+|(?:\.\w{1,12})$|[a-z][A-Z][a-z]|^[A-Z0-9\-\s]{2,}$|(?:\S+\.\S+\.\S+)");
        static readonly Regex NonLatin=new Regex(@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af\u0400-\u04ff]");
        static readonly Regex Brand=new Regex(@"^(?:OneDrive|Microsoft|Windows|Google|Adobe|Blender|Office|WPS|QQ|WeChat|Visual Studio|VS Code|Notion|GitHub|ChatGPT|Claude|Git|Unity|Unreal Engine|Codex|Steam|NVIDIA|Firefox|Edge|Photoshop|Zoom|YiShi|OBS|Word|Excel|PowerPoint|Teams|Discord|Slack|Telegram|WhatsApp|Python|IntelliJ|Android Studio|Docker|Spotify|VLC|YouTube|TikTok)(?:\s|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal DesktopCaption(int lines,string suffix){Lines=lines;Suffix=suffix;}
        internal static bool Candidate(ref string name,string language,out string suffix){
            suffix="";
            if(name.Length>130 || name.Length==0 || name.StartsWith(".") || name.EndsWith("…") ||
                name.EndsWith("...") || Brand.IsMatch(name))return false;
            Match version=SuffixPattern.Match(name);
            if(version.Success){suffix=version.Value;name=name.Substring(0,version.Index).TrimEnd();}
            if(name.Length==0 || Identifier.IsMatch(name) || Regex.IsMatch(name,@"\d"))return false;
            if(Language.Chinese(language))return Regex.IsMatch(name,@"[\u3400-\u9fff]") && !Regex.IsMatch(name,@"[a-zA-Z\u3040-\u30ff]");
            if(language=="ja")return Regex.IsMatch(name,@"[\u3040-\u30ff\u3400-\u9fff]");
            if(language=="ko")return Regex.IsMatch(name,@"[\uac00-\ud7af]");
            if(language=="ru" || language=="uk")return Regex.IsMatch(name,@"[\u0400-\u04ff]");
            return !NonLatin.IsMatch(name) && Regex.IsMatch(name,@"[a-zA-Z\u00c0-\u024f]{2,}");
        }
        // Reconstruct only the glyphs and their original shadow. Interpolate
        // pixels just above and below each column. The wallpaper outside that
        // silhouette stays live, with no opaque rectangle or neighbouring icon.
        // Estimate missing background along the most consistent direction,
        // preserving an edge that runs obliquely behind the old lettering.
        static readonly int[] dx={0,1,1,-1,1,-1,2,-2},dy={1,0,1,1,2,2,1,1};
        static int End(Frame f,Box r,byte[] mask,int x,int y,int vx,int vy,out int reach){
            int w=r.Width,h=r.Height;
            reach=0;
            for(;;){
                x+=vx;y+=vy;reach++;
                if(x<0 || x>=w || y<0 || y>=h || mask[y*w+x]<20 || reach>=75)break;
            }
            x=Win.Clamp(r.X+x,Math.Max(0,r.Left-1),Math.Min(f.Width-1,r.Right));
            y=Win.Clamp(r.Y+y,Math.Max(0,r.Top-1),Math.Min(f.Height-1,r.Bottom));
            return (y*f.Width+x)*4;
        }
        static void Restore(Frame f,Box r,byte[] mask,byte[] rgba,int i,int alpha){
            var raw=f.Data;
            int x=i%r.Width,y=i/r.Width;
            double red=0,green=0,blue=0,total=0;
            for(int q=0;q<dx.Length;q++){
                int l,u;
                int a=End(f,r,mask,x,y,dx[q],dy[q],out l);
                int b=End(f,r,mask,x,y,-dx[q],-dy[q],out u);
                int gap=Math.Abs(raw[a]-raw[b])+Math.Abs(raw[a+1]-raw[b+1])+Math.Abs(raw[a+2]-raw[b+2]);
                int span=l+u;
                double cost=(1+.035*gap)*(2+span*(q<2?1:q<4?1.414:2.236));
                double weight=1/(cost*cost);
                double t=l/(double)span;
                blue+=weight*(raw[a]+t*(raw[b]-raw[a]));
                green+=weight*(raw[a+1]+t*(raw[b+1]-raw[a+1]));
                red+=weight*(raw[a+2]+t*(raw[b+2]-raw[a+2]));
                total+=weight;
            }
            int p=i*4;double scale=alpha/(255*total);
            rgba[p]=(byte)Win.Px(blue*scale);rgba[p+1]=(byte)Win.Px(green*scale);
            rgba[p+2]=(byte)Win.Px(red*scale);rgba[p+3]=(byte)alpha;
        }
        internal Color Sample(Frame f,Box r){
            int w=r.Width,h=r.Height;
            int top=Math.Max(0,r.Top-1),bot=Math.Min(f.Height-1,r.Bottom);
            var rgba=new byte[4*w*h];
            var mask=new byte[w*h];
            double scale=h/(16.0*Math.Max(1,Lines));
            int grow=Win.Clamp(Win.Px(scale*3.47),4,11);
            uint key=17;
            int red=0,green=0,blue=0;
            for(int x=0;x<w;x++){
                int upper=4*(top*f.Width+r.Left+x),lower=4*(bot*f.Width+r.Left+x);
                for(int y=0;y<h;y++){
                    int k=y*w+x,p=k*4,j=4*((r.Top+y)*f.Width+r.Left+x);
                    double v=(y+1.0)/(h+1);
                    int diff=0;
                    for(int c=0;c<3;c++){
                        int value=Win.Px((1-v)*f.Data[upper+c]+v*f.Data[lower+c]);
                        rgba[p+c]=(byte)value;
                        diff+=Math.Abs(value-f.Data[j+c]);
                    }
                    blue+=rgba[p];green+=rgba[p+1];red+=rgba[p+2];
                    byte b=f.Data[j],g=f.Data[j+1],a=f.Data[j+2];
                    int hi=Math.Max(a,Math.Max(b,g)),lo=Math.Min(a,Math.Min(b,g));
                    if((lo>161 && hi-lo<66 && diff>31) || diff>251 || (diff>92 && hi<98))
                        mask[k]=255;
                    unchecked{key=key*31+(uint)(rgba[p]+rgba[p+1]*2+rgba[p+2]);}
                }
            }
            // A short distance transform creates a clean edge including the
            // native ClearType fringe and the two-pixel Explorer drop shadow.
            int step=Win.Px(255.0/(grow+1));
            for(int i=0;i<w*h;i++){
                int value=mask[i];
                if(i%w>0)value=Math.Max(value,mask[i-1]-step);
                if(i>=w)value=Math.Max(value,mask[i-w]-step);
                mask[i]=(byte)value;
            }
            for(int i=w*h-1;i>=0;i--){
                int value=mask[i];
                if(i%w<w-1)value=Math.Max(value,mask[i+1]-step);
                if(i<w*(h-1))value=Math.Max(value,mask[i+w]-step);
                mask[i]=(byte)value;
            }
            for(int i=0;i<w*h;i++){
                if(mask[i]==0){int j=4*i;rgba[j]=rgba[j+1]=rgba[j+2]=0;continue;}
                Restore(f,r,mask,rgba,i,Math.Min(255,mask[i]*3));
            }
            BackgroundKey=key;
            cover=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,rgba,w*4);
            cover.Freeze();
            int total=w*h;
            return Color.FromRgb((byte)(red/total),(byte)(green/total),(byte)(blue/total));
        }
        internal static bool Same(DesktopCaption a,DesktopCaption b){
            return a==b || (a!=null && b!=null && a.Lines==b.Lines && a.BackgroundKey==b.BackgroundKey);
        }
        static FormattedText Words(string text,double size,Brush tint,FontFamily font){
            return Ink.Words(text,size,tint,false,1,font);
        }
        // Use the same physical rows and scale for painting and text hit testing.
        internal string[] Layout(Label label,FontFamily family,out double compressed){
            var r=label.Rect;
            string value=label.Value;
            int n=1;
            double em=label.Fit.Em;
            double width=r.Width-2;
            double length=Words(value,em,Brushes.White,family).Width;
            if(Lines>1 && length>width)n=Math.Min(Lines,(int)Math.Ceiling(length/width));
            if(Lines==2 && value.Length>=4 && Regex.IsMatch(value,@"^[\u3400-\u9fff]+$"))n=2;
            var parts=LineBreaks.Flow(value,Enumerable.Repeat(r.Width,n).ToArray());
            if(n>1 && Suffix.Length>0 && value.EndsWith(Suffix,StringComparison.Ordinal)){
                string stem=value.Substring(0,value.Length-Suffix.Length).Trim();
                if(Words(stem,em,Brushes.White,family).Width<=width)
                    parts=new[]{stem,Suffix.Trim()};
            }
            double peak=parts.Max(part=>Words(part,em,Brushes.White,family).Width);
            compressed=Win.Limit(width/Math.Max(1,peak),.873,1);
            return parts;
        }
        internal void Draw(DC d,Label label,FontFamily family,bool dark){
            var r=label.Rect;
            var clip=new Rect(r.Left,r.Top,r.Width,r.Height);
            var fit=label.Fit;
            d.PushClip(new RectangleGeometry(clip));
            if(dark)d.DrawRectangle(Ink.B("14192C"),null,clip);
            else if(cover!=null)d.DrawImage(cover,clip);
            string value=label.Value;
            if(!String.IsNullOrWhiteSpace(value)){
                double em=fit.Em,line=r.Height/(double)Lines,compressed;
                double width=r.Width-2;
                var parts=Layout(label,family,out compressed);
                double edge=Math.Max(.65,em*.059);
                for(int i=0;i<parts.Length;i++){
                    var text=parts[i];
                    if(text.Length==0)continue;
                    double cy=r.Top+line*(i+.5);
                    var glyphs=Words(text,em,Brushes.White,family);
                    glyphs.MaxTextWidth=width/compressed;glyphs.MaxLineCount=1;
                    glyphs.Trimming=TextTrimming.CharacterEllipsis;
                    glyphs.TextAlignment=TextAlignment.Center;
                    double top=cy-glyphs.Height*.5;
                    d.PushTransform(new TranslateTransform(r.X+1,top));
                    d.PushTransform(new ScaleTransform(compressed,1));
                    // Thin dark contour leaves white type legible on both
                    // bright clouds and a nearly black wallpaper.
                    var outline=glyphs.BuildGeometry(new P(0,0));
                    d.PushTransform(new TranslateTransform(0,edge*.76));
                    d.DrawGeometry(null,Ink.Pen("8C0B101C",edge*2.84),outline);
                    d.Pop();
                    d.DrawGeometry(null,Ink.Pen("D3202330",edge*1.12),outline);
                    d.DrawText(glyphs,new P());
                    d.Pop();d.Pop();
                }
            }
            d.Pop();
        }
    }
}
