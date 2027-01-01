// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Automation;
using U=YiShi.StudioUI;

namespace YiShi {
    // New installs keep the completion view. An active installation resumes after replacement.
    internal sealed class SetupComplete:Window {
        internal readonly Button open,later,exit;
        internal readonly string appPath;
        readonly TextBlock notice;
        readonly Border warning;
        readonly StackPanel sheet;
        bool starting;
        const double SheetWidth=532;
#if DEV
        internal static Action<SetupComplete> TestPresentation;
        internal static Action<string> TestOpen;
#endif
        internal static void Launch(string folder){StartApp(folder,"");}
        internal static void Reopen(string folder,bool tray){StartApp(folder,tray?"--resume-tray":"--settings");}
        static void StartApp(string folder,string arguments){
#if DEV
            if(TestOpen!=null){TestOpen(folder);return;}
#endif
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(folder,"一式.exe"),arguments){
                WorkingDirectory=folder,UseShellExecute=false})){
                if(p==null)throw new IOException();
            }
        }
        void EnterApp(){
            if(starting)return;
            starting=true;
            try{Launch(appPath);Close();}
            catch{
                starting=false;
                Alert("未能启动一式。请打开软件目录，双击「一式.exe」。");
            }
        }
        void Alert(string text){
            notice.Text=text;
            warning.Visibility=Visibility.Visible;
            Adjust();
        }
        void Explore(string folder){
            try{
                if(!Locations.Local(folder)||!Directory.Exists(folder))throw new IOException();
                using(var process=Process.Start(new ProcessStartInfo(folder){UseShellExecute=true})){}
            }catch{Alert("暂时无法打开此目录，请确认磁盘已连接。");}
        }
        static FrameworkElement Symbol(string geometry,string tone,double size){
            var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Stroke=Ink.B(tone),StrokeThickness=1.7,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            var field=new Canvas{Width=24,Height=24};field.Children.Add(path);
            return new Viewbox{Width=size,Height=size,Child=field,VerticalAlignment=VerticalAlignment.Center};
        }
        UIElement Location(string label,string folder,string detail,bool data){
            string icon=data?"M3,7 L12,2 21,7 12,12Z M3,12 L12,17 21,12 M3,17 L12,22 21,17":
                "M2,7 L2,6 Q2,4 4,4 L9,4 12,7 20,7 Q22,7 22,9 L22,18 Q22,20 20,20 L4,20 Q2,20 2,18Z M3,10 L21,10";
            var tile=U.B(Symbol(icon,data?"157D84":"2460B2",21),data?"E7F6F4":"EAF2FE",12,0);
            tile.Width=tile.Height=40;
            var text=U.Line(folder,13,"53657F");
            text.ToolTip=folder;
            ToolTipService.SetShowDuration(text,30000);
            var head=U.Flow(U.Line(label,14,"1C304B",true));
            if(detail!=""){
                var count=U.Line(detail,12.3,"167376");
                count.Margin=new Thickness(11,0,0,0);head.Children.Add(count);
            }
            var section=U.Stack(head,U.Gap(4),text);
            section.VerticalAlignment=VerticalAlignment.Center;
            Button explore=null;
            if(Directory.Exists(folder)){
                explore=U.Btn("",()=>Explore(folder),"ghost",null,34);
                explore.Content=Symbol("M11,5 L5,5 Q3,5 3,7 L3,19 Q3,21 5,21 L17,21 Q19,21 19,19 L19,13 M14,3 L21,3 21,10 M21,3 L10,14","4D6381",18);
                explore.ToolTip="打开"+label;AutomationProperties.SetName(explore,"打开"+label);
            }
            return U.Row(new UIElement[]{tile,null,section,null,explore},40,14,0,10,34);
        }
        void Adjust(){
            sheet.Measure(new Size(SheetWidth,Double.PositiveInfinity));
            double height=sheet.DesiredSize.Height;
            double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-38)/SheetWidth,
                (SystemParameters.WorkArea.Height-42)/height));
            Width=Math.Ceiling(SheetWidth*scale)+32;
            Height=Math.Ceiling(height*scale)+32;
        }
        internal SetupComplete(string app,string data,int count,bool upgrade,bool repair,bool keep,string backup,
                               bool shortcut,string warnings){
            appPath=app;
            string title=upgrade?"更新完成":repair?"资源已就绪":"安装完成";
            Title="一式 · "+title;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=Brushes.Transparent;ShowInTaskbar=true;Topmost=false;UseLayoutRounding=true;
            string lead=upgrade?(keep?"设置、截图和记录已保留。":"原有数据已保存在备份目录。"):
                repair?"重新打开一式，即可使用新资源。":
                shortcut?"桌面快捷方式已就绪。":count==0?"随时可以在资源管理中添加语种。":"已准备好，可以开始翻译了。";
            var hero=new Grid{Height=184,Clip=new RectangleGeometry(new Rect(0,0,SheetWidth,210),18,18)};
            var art=new Lake{IsHitTestVisible=false};
            hero.Children.Add(art);
            var name=U.Line("一式",17,"192E49",true);name.Margin=new Thickness(9,0,7,0);
            var brand=U.Flow(new Studio.StudioMark{Width=26,Height=26},name,U.Line("YiShi",13.5,"4C6482"));
            brand.HorizontalAlignment=HorizontalAlignment.Left;brand.VerticalAlignment=VerticalAlignment.Top;
            brand.Margin=new Thickness(30,24,0,0);
            hero.Children.Add(brand);
            var check=U.B(Symbol("M5,12 L10,17 19,7","FFFFFF",21),"117B74",15,0);
            check.Height=check.Width=29;check.Margin=new Thickness(0,3,12,0);
            var titleLine=U.Flow(check,U.Line(title,30,"102B49",true));
            var caption=U.Stack(titleLine,U.Gap(9),U.Line(lead,13.6,"3D5774"));
            caption.Margin=new Thickness(30,76,0,0);caption.VerticalAlignment=VerticalAlignment.Top;
            hero.Children.Add(caption);
            hero.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)try{DragMove();}catch(InvalidOperationException){}};
            exit=U.Btn("",Close,"ghost","close",32);
            exit.Width=32;exit.HorizontalAlignment=HorizontalAlignment.Right;exit.VerticalAlignment=VerticalAlignment.Top;
            exit.Margin=new Thickness(0,13,14,0);exit.ToolTip="关闭安装程序";AutomationProperties.SetName(exit,"关闭安装程序");
            var header=new Grid();header.Children.Add(hero);header.Children.Add(exit);
            var rows=U.Stack(Location("软件位置",app,"",false),U.Gap(17),
                Location("资源位置",data,count>0?count+" 组已就绪":"可按需下载",true));
            if(upgrade&&!keep&&!String.IsNullOrEmpty(backup)){
                rows.Children.Add(U.Gap(17));rows.Children.Add(Location("原数据备份",backup,"",false));
            }
            notice=U.T(warnings??"",12.6,"8C4E17");
            notice.TextWrapping=TextWrapping.Wrap;
            warning=U.B(notice,"FFF5E5",9,10);
            warning.Margin=new Thickness(0,16,0,0);
            warning.Visibility=String.IsNullOrWhiteSpace(warnings)?Visibility.Collapsed:Visibility.Visible;
            open=U.Btn("打开一式",EnterApp,"primary",null,43,14.4);open.IsDefault=true;
            var arrow=Symbol("M4,12 L20,12 M14,6 L20,12 14,18","FFFFFF",17);arrow.Margin=new Thickness(9,0,0,0);
            open.Content=U.Flow(U.Line("打开一式",14.4,"FFFFFF",true),arrow);
            later=U.Btn("稍后打开",Close,"muted",null,43,14);
            var foot=U.Row(new UIElement[]{U.Line("YiShi  "+ClientRelease.Number,12,"6A7B93"),later,null,open},0,112,12,166);
            var line=U.B(null,"E7EDF4",0,0);line.Height=1;
            var body=U.Stack(rows,warning,U.Gap(22),line,U.Gap(19),foot);
            body.Margin=new Thickness(30,21,30,25);
            sheet=U.Stack(header,body);sheet.Width=SheetWidth;
            var panel=U.B(sheet,"FFFFFF",18,0);
            var shadow=U.B(null,"FFFFFF",18,0);
            shadow.Effect=new DropShadowEffect{BlurRadius=19,ShadowDepth=4,Direction=270,Color=Ink.C("122D55"),Opacity=.21};
            var layers=new Grid();layers.Children.Add(shadow);layers.Children.Add(panel);
            var viewport=new Viewbox{Child=layers,Margin=new Thickness(16),Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};
            Content=viewport;
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;Close();}};
            Adjust();
        }
        internal void Present(SetupWindow installer){
#if DEV
            if(TestPresentation!=null){TestPresentation(this);return;}
#endif
            var application=Application.Current;
            Show();
            application.MainWindow=this;
            installer.Close();
            Activate();
        }
        // All art is scalable. The horizon, light on the lake and mountains are drawn once per size.
        sealed class Lake:FrameworkElement {
            static void Shape(DrawingContext d,Brush fill,string data){
                d.DrawGeometry(fill,null,Geometry.Parse(data));
            }
            static LinearGradientBrush Grad(string a,string b,bool across=false){
                return new LinearGradientBrush(Ink.C(a),Ink.C(b),across?0:90);
            }
            protected override void OnRender(DrawingContext d){
                d.DrawRectangle(Grad("C6E3FF","FFF4D9"),null,new Rect(0,0,532,184));
                d.DrawEllipse(new RadialGradientBrush(Ink.C("FFFEF2"),Ink.C("00FFF6DD")),null,new Point(405,82),108,93);
                d.DrawEllipse(Grad("FFB66D","FFE2AB"),null,new Point(407,86),24,24);
                Shape(d,Ink.Alpha("FFFFFF",.56),"M279,71 Q308,68 325,69 Q358,65 365,68 L394,70 349,71 Z M422,85 L452,83 491,85 451,86Z");
                Shape(d,Grad("90B3D4","E2F0F5"),"M131,139 L258,120 279,113 301,115 337,96 356,102 377,93 401,109 416,105 446,93 453,94 486,79 497,81 532,61 V147 H131Z");
                Shape(d,Grad("658FBF","D1E7ED"),"M226,137 Q263,130 284,114 L300,111 326,103 337,110 342,109 359,119 371,118 406,135 532,139 V151 H226Z");
                Shape(d,Grad("4882AD","ABD0DC"),"M350,140 Q377,136 396,124 L417,118 427,110 448,106 466,95 480,98 501,84 516,85 532,81 V146Z");
                Shape(d,Grad("225C89","77ABB9"),"M416,139 Q437,133 452,121 L468,119 487,108 500,106 532,88 V143Z");
                d.DrawRectangle(Grad("F3FAF7","93C7DF"),null,new Rect(0,138,532,46));
                Shape(d,Ink.Alpha("FFFFFF",.78),"M310,138 H501 L394,140Z M339,146 L474,145 418,147Z M291,156 L398,155 391,157Z M369,171 L446,169 403,172Z");
                for(int i=0;i<15;i++){
                    double y=140+i*2.6,half=2+(15-i)*.6+Math.Cos(i*3.6)*4,x=407+Math.Sin(i*7.9)*6;
                    d.DrawEllipse(Ink.Alpha("FFF1C6",.96-i*.045),null,new Point(x,y),half,.65);
                }
                Shape(d,Grad("3E74A4","83AFC4"),"M106,143 Q140,136 178,109 Q216,97 247,111 L269,111 309,131 320,131 350,143 H106Z");
                Shape(d,Grad("225781","5C8EAB"),"M423,148 Q473,140 495,127 L511,126 532,115 V148Z");
                Shape(d,Grad("17416A","326783"),"M458,167 Q476,160 485,159 L501,149 512,146 532,132 V168Z");
                for(int i=0;i<25;i++){
                    double x=488+i*1.98,y=159-(x-488)*.53,h=5+Math.Abs(Math.Sin(i*5.8))*(x-475)*.47;
                    d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(h*.05,h*.05));
                    Shape(d,Ink.B("235573"),"M0,-20 L-3,-12 -1,-13 -4,-7 -2,-8 -5,1 5,1 2,-8 4,-7 1,-13 3,-12Z");
                    d.Pop();d.Pop();
                }
                Shape(d,Ink.B("224665"),"M362,156 L390,156 385,159 367,159Z M375,130 H376 V156 H375Z");
                Shape(d,Ink.B("FFF8E5"),"M374,132 L374,154 362,154 Q371,144 374,132Z M377,136 Q385,145 385,154 H377Z");
                Shape(d,Ink.Alpha("204868",.34),"M366,161 L385,161 381,162 369,162Z M371,164 L386,164 377,165Z");
                foreach(var t in new[]{new[]{337d,57d,1.0},new[]{358d,48d,.72},new[]{363d,65d,.56}}){
                    d.PushTransform(new TranslateTransform(t[0],t[1]));d.PushTransform(new ScaleTransform(t[2],t[2]));
                    Shape(d,Ink.B("395E81"),"M-10,-4 Q-6,-5 0,-1 Q4,-6 11,-6 Q5,-5 0,1 Q-5,-3 -10,-4Z");
                    d.Pop();d.Pop();
                }
                var veil=Grad("F0F7FF","00F0F7FF",true);
                veil.GradientStops.Insert(1,new GradientStop(Ink.C("F0F7FF"),.33));
                veil.GradientStops.Insert(2,new GradientStop(Ink.C("EAF0F7FF"),.44));
                d.DrawRectangle(veil,null,new Rect(0,0,386,184));
            }
        }
    }
}
