// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Globalization;
namespace YiShi {
    internal sealed partial class LocalEngine {
        // Budget per worker, never change the user's Windows power profile.
        internal struct Budget {
            internal int Threads;
            internal bool Lean,UseCuda;
            internal int QuietSeconds;
        }
        internal static Budget Plan(int logical,ulong total,ulong free,ulong commit){
            int n=Math.Max(1,logical);
            bool tight=free<1280||commit<2560;
            bool lean=tight||total<=9216||n<=4||free<2304||commit<4096;
            int threads=n<=2?1:n<=5?2:n<=8?3:5;
            if(tight)threads=Math.Min(threads,2);
            else if(lean)threads=Math.Min(threads,3);
            return new Budget{Threads=threads,Lean=lean,
                UseCuda=free>=1152 && commit>=3328 && total>=5800,
                QuietSeconds=tight?4:lean?12:45};
        }
        internal static Budget CurrentBudget(){
            var m=Snapshot();
            return Plan(Environment.ProcessorCount,m.total>>20,m.available>>20,m.freePage>>20);
        }
        internal static bool Conserve{get{return CurrentBudget().Lean;}}
        internal static int IdleMs{get{return CurrentBudget().QuietSeconds*1000;}}
        internal bool TalkSender;
        void SetCompute(ProcessStartInfo args){
            var plan=CurrentBudget();
            var env=args.EnvironmentVariables;
            env.Remove("YISHI_CUDA_DIR");
            env.Remove("YISHI_TALK_REUSE");
            if(TalkSender){
                var m=Snapshot();
                if(m.available>=(1536UL<<20) && m.freePage>=(2304UL<<20) && m.total>=(5600UL<<20))
                    env["YISHI_TALK_REUSE"]="1";
            }
            env["YISHI_THREADS"]=plan.Threads.ToString(CultureInfo.InvariantCulture);
            env["YISHI_LEAN"]=plan.Lean?"1":"0";
            if(!BriefText && actorMode==null && plan.UseCuda && !CudaKit.Disabled && CudaKit.Driver && CudaKit.Ready)
                env["YISHI_CUDA_DIR"]=CudaKit.Folder;
        }
    }
}
