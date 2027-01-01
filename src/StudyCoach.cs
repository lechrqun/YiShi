// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace YiShi {
    // A short, explicitly submitted English exercise. No reference to screen,
    // call history, microphone buffers, or the rest of the learning library.
    internal sealed class StudyCoach : IDisposable {
        internal const int TextLimit=120,DailyLimit=8,ReplyTokens=64;
        readonly SecureString secret;
        internal readonly Uri Endpoint;
        internal readonly string Model;
        internal readonly int Limit;
        internal int Sent {get;private set;}
        internal StudyCoach(string address,string model,SecureString key,int limit){
            Uri endpoint;
            if(!Uri.TryCreate(address,UriKind.Absolute,out endpoint) || address.Length>320 ||
               !(endpoint.Scheme==Uri.UriSchemeHttps || (endpoint.Scheme==Uri.UriSchemeHttp && endpoint.IsLoopback)) ||
               !String.IsNullOrEmpty(endpoint.UserInfo) || address.IndexOfAny(new[]{'#','?','\\','@'})>=0 ||
               !endpoint.AbsolutePath.EndsWith("/chat/completions",StringComparison.Ordinal) ||
               !Regex.IsMatch(model??"",@"^[a-zA-Z0-9][\w.:\-/]{0,95}$") ||
               limit<1 || limit>6 || key==null || key.Length>512 || (!endpoint.IsLoopback && key.Length==0))
                throw new ArgumentException();
            Endpoint=endpoint;Model=model;Limit=limit;secret=key.Copy();secret.MakeReadOnly();
        }
        public void Dispose(){secret.Dispose();}

        // Reserve before sending. Timeouts and unsuccessful responses count
        // because the remote model may have processed the request already.
        static int DayCount(bool reserve){
            var path=StudyLibrary.StudyPath("quota.txt");
            if(!File.Exists(path) && !reserve)return 0;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                string today=DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
                int used=0;
                if(f.Length>0){
                    if(f.Length>32)throw new InvalidDataException();
                    byte[] bytes=new byte[(int)f.Length];
                    if(f.Read(bytes,0,bytes.Length)!=bytes.Length)throw new IOException();
                    string[] value=Encoding.ASCII.GetString(bytes).Split(' ');
                    if(value.Length!=2 || !Regex.IsMatch(value[0],"^[0-9]{8}$") ||
                       !Int32.TryParse(value[1],out used) || used<0 || used>DailyLimit)throw new InvalidDataException();
                    if(String.CompareOrdinal(value[0],today)<0)used=0;
                }
                if(reserve && used<DailyLimit){
                    var data=Encoding.ASCII.GetBytes(today+" "+(used+1).ToString(CultureInfo.InvariantCulture));
                    f.Position=0;f.Write(data,0,data.Length);f.SetLength(data.Length);f.Flush(true);
                }
                return used;
            }
        }
        internal int Remaining {
            get{try{return Math.Min(Limit-Sent,DailyLimit-DayCount(false));}catch{return -1;}}
        }
        internal bool Reserve(){
            if(Sent>=Limit || DayCount(true)>=DailyLimit)return false;
            Sent++;return true;
        }
        internal SecureString RequestKey(){return secret.Copy();}
        internal byte[] Body(string prompt,string reply,string language="en"){
            if(String.IsNullOrWhiteSpace(reply) || reply.Length>TextLimit || String.IsNullOrWhiteSpace(prompt) || prompt.Length>TextLimit)
                throw new ArgumentException();
            if(Language.Find(language)==null)throw new ArgumentException();
            string code=language=="zt"?"zh-Hant":language=="zh"?"zh-Hans":language;
            var messages=new[]{
                new{role="system",content="Speaking partner. Reply only in "+code+". Gently recast any mistake, then ask a related question. 18 words max."},
                new{role="assistant",content=prompt},
                new{role="user",content=reply}
            };
            return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new{model=Model,messages=messages,max_tokens=ReplyTokens,stream=false}));
        }
        sealed class Response {public Choice[] choices{get;set;}}
        sealed class Choice {public Message message{get;set;}}
        sealed class Message {public string content{get;set;}}
        internal static string ReadResponse(Stream input){
            const int max=32768;
            byte[] buffer=new byte[max+1];int n=0;
            while(n<=max){
                int chunk=input.Read(buffer,n,buffer.Length-n);
                if(chunk==0)break;
                n+=chunk;
            }
            if(n>max || n==0)throw new InvalidDataException();
            var response=new JavaScriptSerializer{MaxJsonLength=max,RecursionLimit=12}
                .Deserialize<Response>(Encoding.UTF8.GetString(buffer,0,n));
            if(response==null || response.choices==null || response.choices.Length==0 ||
               response.choices[0]==null || response.choices[0].message==null)throw new InvalidDataException();
            string text=response.choices[0].message.content;
            if(String.IsNullOrWhiteSpace(text))throw new InvalidDataException();
            text=Regex.Replace(text,@"[\p{Cf}\p{Cc}\s]+"," ").Trim();
            if(String.IsNullOrEmpty(text))throw new InvalidDataException();
            // Keep the next prompt bounded. Prefer an intact follow-up question.
            if(text.Length>TextLimit){
                int cut=text.IndexOf(' ',text.Length-TextLimit);
                text=cut>0 && cut<text.Length-10?text.Substring(cut+1):text.Substring(0,TextLimit).TrimEnd();
            }
            return text;
        }
        internal string Ask(byte[] body,SecureString key,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            var req=(HttpWebRequest)WebRequest.Create(Endpoint);
            req.Method="POST";req.ContentType="application/json; charset=utf-8";req.Accept="application/json";
            req.Proxy=null;req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
            req.Timeout=16000;req.ReadWriteTimeout=16000;req.KeepAlive=false;
            req.AllowWriteStreamBuffering=false;req.ContentLength=body.Length;
            if(key.Length>0){
                IntPtr p=Marshal.SecureStringToBSTR(key);
                try{
                    string token=Marshal.PtrToStringBSTR(p);
                    if(token.Any(ch=>ch<'!' || ch>'~'))throw new ArgumentException();
                    req.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
                }finally{Marshal.ZeroFreeBSTR(p);}
            }
            using(cancel.Register(req.Abort)){
                cancel.ThrowIfCancellationRequested();
                using(var output=req.GetRequestStream())output.Write(body,0,body.Length);
                using(var response=(HttpWebResponse)req.GetResponse()){
                    if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
                    using(var stream=response.GetResponseStream())return ReadResponse(stream);
                }
            }
        }
    }
}
