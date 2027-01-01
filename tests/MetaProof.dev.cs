#if DEV
using System;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static class MetaProof {
        static void Require(bool ok,string name){
            if(!ok)throw new Exception(name);
            File.AppendAllText("checks.txt","OK "+name+"\r\n",Encoding.UTF8);
        }
        [STAThread] public static int Main(){
            try{
                if(!File.Exists("preview.tag"))throw new Exception("Isolated trial only");
                var pixels=new byte[64*32*4];
                for(int i=0;i<pixels.Length;i+=4){pixels[i]=23;pixels[i+1]=67;pixels[i+2]=45;pixels[i+3]=255;}
                var image=BitmapSource.Create(64,32,96,96,PixelFormats.Bgra32,null,pixels,64*4);
                string src=Controller.SavePNG(image,"fixture");
                using(var stream=File.OpenRead(src)){
                    var frame=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    var info=(BitmapMetadata)frame.Metadata;
                    Require((string)info.GetQuery("/tEXt/{str=Software}")=="YiShi 1.0.0","PNG standard Software label");
                    var decoded=new byte[pixels.Length];new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0).CopyPixels(decoded,64*4,0);
                    Require(Convert.ToBase64String(pixels)==Convert.ToBase64String(decoded),"all synthetic screenshot pixels unchanged");
                }
                string warning="";
                using(var audio=new CallAudio("fixture/sample.wav",0,s=>warning=s)){
                    var a=new byte[3200];var b=new byte[3200];
                    for(int i=0;i<a.Length;i+=2){a[i]=18;b[i]=27;}
                    for(int t=100;t<=6400;t+=100){audio.Push(0,a,t);audio.Push(1,b,t);}
                }
                Require(warning=="","recording finished");
                var wav=File.ReadAllBytes("fixture/sample.wav");
                Require(wav.Length==44+409600+32&&BitConverter.ToInt32(wav,4)==wav.Length-8&&BitConverter.ToInt32(wav,40)==409600,"RIFF lengths exclude INFO from data");
                Require(Encoding.ASCII.GetString(wav,wav.Length-24,24).EndsWith("YiShi 1.0.0\0")&&Encoding.ASCII.GetString(wav,wav.Length-24,8)=="INFOISFT","WAV creation software label");
                for(int i=44;i<44+409600;i+=4)if(wav[i]!=18||wav[i+2]!=27||wav[i+1]!=0||wav[i+3]!=0)throw new Exception("PCM at "+i);
                Require(true,"102400 frames of dual-channel audio preserved");return 0;
            }catch(Exception ex){File.AppendAllText("checks.txt","FAIL "+ex,Encoding.UTF8);return 1;}
        }
    }
}
#endif
