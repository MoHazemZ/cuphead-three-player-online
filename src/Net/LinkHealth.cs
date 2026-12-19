// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;

namespace CupheadOnline.Net
{
    public sealed partial class Connection
    {
        internal const int HistorySize=30;
        private readonly int[] lag=new int[HistorySize];
        private double assessAt, nextSceneRequest;
        private int badSeconds,goodSeconds,autoInterval=1;
        internal int SuggestedInterval {get {return autoInterval;}}
        internal int JitterMs {get;private set;}
        internal string Diagnosis {get;private set;}
        internal bool AllowSceneRequest()
        {
            double now=Now;
            if(now<nextSceneRequest)return false;
            nextSceneRequest=now+5;
            return true;
        }
        // Wall-clock buckets. Grey represents unsampled time, e.g. a suspended
        // process. Never report an unmeasured interval as zero latency or loss.
        internal void History(int[] values,double now)
        {
            if(values==null || values.Length<HistorySize)throw new ArgumentException("History requires 30 buckets.");
            for(int i=0;i<HistorySize;i++)values[i]=-3;
            for(int i=0;i<probes.Length;i++) {
                double age=now-probes[i];
                if(probes[i]<=0 || age<0 || age>=HistorySize)continue;
                int bucket=HistorySize-1-(int)age;
                values[bucket]=answered[i]?lag[i]:age>=3?-1:-2;
            }
        }
        internal void Assess(double now)
        {
            if(now<assessAt)return;
            assessAt=now+1;
            int misses=0,success=0,prior=-1,variation=0,high=0;
            for(int t=1;t<=probes.Length;t++) {
                int i=(nextProbe-t+probes.Length)%probes.Length;
                double age=now-probes[i];
                if(probes[i]<=0 || age<0 || age>9.1)continue;
                if(!answered[i]) {if(age>=3)misses++;continue;}
                int value=lag[i];
                if(prior>=0)variation+=Math.Abs(prior-value);
                if(value>=220)high++;
                prior=value;success++;
            }
            JitterMs=success>1?variation/(success-1):0;
            bool silent=lastReceive>0 && now-lastReceive>1.75;
            bool blocked=PendingReliableCount>=96;
            bool uneven=success>=4 && JitterMs>=65;
            bool missed=misses>=2;
            Diagnosis=silent?"No reply":blocked?"Updates queued":missed?"Missed checks":uneven?"Uneven timing":
                high>=3?"High latency":success+misses<3?"Measuring":"Steady";
            // A long but stable route isn't evidence of congestion. Automatic
            // pacing changes only when explicitly selected by the host.
            if(silent || blocked || uneven || missed) {
                goodSeconds=0;
                if(++badSeconds>=3){autoInterval=Math.Min(3,autoInterval+1);badSeconds=0;}
            } else {
                badSeconds=0;
                if(success<4 || misses!=0 || JitterMs>32)goodSeconds=0;
                else if(++goodSeconds>=9){autoInterval=Math.Max(1,autoInterval-1);goodSeconds=0;}
            }
        }
    }
}
