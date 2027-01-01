// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Media;

namespace YiShi {
    // Built-in instrumental or optional local excerpts. No capture APIs, speech device,
    // external file or volume controls. Fast modes cue from a later phrase
    // so that the star is always struck by the same bell, at its original pitch.
    internal sealed class HolidayCue : IDisposable {
        static readonly Lazy<byte[]> take=new Lazy<byte[]>(Read);
        System.Threading.CancellationTokenSource localPlay;
        internal bool Engaged {get{return localPlay!=null;}}
        static byte[] Read(){
            using(var input=ResourceStore.Art("YiShi.SnowLetter.wav")){
                if(input==null || input.Length!=1113644)throw new InvalidDataException("Missing snow cue");
                var data=new byte[(int)input.Length];
                int n=0;
                while(n<data.Length){
                    int q=input.Read(data,n,data.Length-n);if(q==0)throw new EndOfStreamException();n+=q;
                }
                if(BitConverter.ToUInt32(data,0)!=0x46464952 || BitConverter.ToUInt32(data,8)!=0x45564157 ||
                   BitConverter.ToInt32(data,16)!=16 || BitConverter.ToInt16(data,20)!=1 ||
                   BitConverter.ToInt16(data,22)!=2 || BitConverter.ToInt32(data,24)!=48000 ||
                   BitConverter.ToInt16(data,32)!=4 || BitConverter.ToInt16(data,34)!=16 ||
                   BitConverter.ToUInt32(data,36)!=0x61746164 || BitConverter.ToInt32(data,40)!=data.Length-44)
                    throw new InvalidDataException("Unknown music format");
                return data;
            }
        }
        internal const double Original=5.8,Chime=2.825;
        internal static double Cue(double span){
            return Math.Max(0,Chime*(1-span/Original));
        }
        static void Patch(byte[] data,int index,int value){Buffer.BlockCopy(BitConverter.GetBytes(value),0,data,index,4);}
        // Copy the smallest playable PCM fragment. Fade any interrupted
        // attack or tail in the copy, leaving the complete take untouched.
        internal static byte[] Fragment(double duration,double position){
            if(!(duration>0 && duration<=Original+.001 && position>=0 && position<duration))return null;
            int start=(int)Math.Round((Cue(duration)+position)*48000);
            int frames=Math.Min(278400-start,(int)Math.Round((duration-position)*48000));
            if(frames<=960)return null;
            var sound=take.Value;
            var copy=new byte[44+frames*4];
            Buffer.BlockCopy(sound,0,copy,0,44);Buffer.BlockCopy(sound,44+4*start,copy,44,4*frames);
            Patch(copy,4,copy.Length-8);Patch(copy,40,copy.Length-44);
            if(start==0 && frames==278400)return copy;
            int rise=start==0?0:Math.Min(1536,frames/3);
            int fall=Math.Min(7680,frames/3);
            for(int i=0;i<rise+fall;i++){
                int j=i<rise?i:(frames-1-(i-rise));
                double x=i<rise?i/(double)rise:(i-rise)/(double)fall;
                x=x*x*(3-2*x);
                for(int c=0;c<2;c++){
                    int off=44+4*j+2*c;
                    short y=(short)Math.Round(x*BitConverter.ToInt16(copy,off));
                    copy[off]=(byte)y;copy[off+1]=(byte)(y>>8);
                }
            }
            return copy;
        }
        internal static bool HasCue(int k){return k==Friends.Noel;}
        internal static bool LocalSong {get{return false;}}
        internal static byte[] Music(double duration,double position){return Fragment(duration,position);}
        internal bool Play(int role,bool enabled,double length,double at){
            Stop();
            if(!enabled || !HasCue(role))return false;
            try{
                var data=Music(Math.Min(length,Original),at);if(data==null)return false;
                var pcm=new byte[data.Length-44];Buffer.BlockCopy(data,44,pcm,0,pcm.Length);
                var token=(localPlay=new System.Threading.CancellationTokenSource()).Token;
#if !DEV
                System.Threading.Tasks.Task.Run(delegate{
                    try{CoreSound.PlaySequence(CoreSound.Speaker("").Id,pcm,BitConverter.ToInt32(data,24),token,null,null,2);}catch{}
                });
#endif
                return true;
            }catch(Exception){Stop();return false;}
        }
        internal void Stop(){
            if(localPlay!=null){localPlay.Cancel();localPlay.Dispose();localPlay=null;}
        }
        public void Dispose(){Stop();}
    }
}
