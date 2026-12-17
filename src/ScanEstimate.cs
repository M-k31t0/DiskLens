using System;

namespace DiskLens {
    // Updated under the index's progress lock. The estimates never require a
    // second filesystem walk, and retain no paths or per-file history.
    internal sealed class ScanEstimate {
        internal const int MaxDepth = 210;
        // Opening a directory and fetching its first batch costs more than
        // decoding one entry in a batch. Use the same units on a repeat scan.
        internal const int FolderWeight = 24;
        private sealed class Level {
            internal int Pending, Completed;
            internal long CompletedWork;
        }
        private readonly Level[] levels = new Level[MaxDepth+2];
        private readonly long previousWork, volumeUsed;
        private int folders, deepest;
        private double rate, endTime, lastTime;
        private long lastWork;

        internal ScanEstimate(long previousWork, long volumeUsed) {
            this.previousWork=previousWork;
            this.volumeUsed=volumeUsed;
            for(int i=0;i<levels.Length;i++)levels[i]=new Level();
        }

        internal long Work(int entries) { return entries+(long)folders*FolderWeight; }

        internal void Discover(int depth,int count=1) {
            levels[depth].Pending+=count;
            deepest=Math.Max(deepest,depth);
        }

        internal void Begin(int depth) {
            if(depth!=0)levels[depth].Pending--;
            folders++;
        }
        internal void Reuse(int count){folders+=count;}
        internal void End(int depth, long subtreeWork) {
            var level=levels[depth];
            level.Completed++;
            level.CompletedWork+=subtreeWork;
        }

        private double Forecast(long work,long bytes) {
            // Pending sibling subtrees at different depths do not overlap.
            // Completed siblings tell us how much data lies below this level.
            double pending=0,minimum=0;
            double mean=(double)work/Math.Max(1,folders);
            for(int i=deepest;i>=1;i--){
                var level=levels[i];
                if(level.Completed>0)mean=(double)level.CompletedWork/level.Completed;
                pending+=level.Pending*mean;
                minimum+=level.Pending*FolderWeight;
            }
            if(previousWork>work) {
                // Prior count is a good predictor for unchanged trees. If the
                // tree grows past it, fall back to the live estimate.
                return Math.Max(minimum,previousWork-work);
            }
            if(volumeUsed>bytes&&bytes>0&&pending>0) {
                // Only a whole drive has a useful occupied-byte hint. Blend
                // with directory work, limiting the effect of large files.
                double byBytes=(double)work*(volumeUsed-bytes)/bytes;
                double ratio=Math.Max(1.0/64,Math.Min(64,byBytes/pending));
                pending*=Math.Pow(ratio,0.35);
            }
            return Math.Max(pending,minimum);
        }

        // Monotonic elapsed time in seconds. Null means not enough evidence
        // (for example a flat directory of unknown length on the first run).
        internal long? Seconds(double elapsed,int entries,long bytes) {
            long work=Work(entries);
            if(elapsed<1.2 || work<2*FolderWeight || elapsed<=lastTime)return null;
            double dt=elapsed-lastTime;
            double current=(work-lastWork)/dt;
            lastWork=work;
            lastTime=elapsed;
            rate=rate==0?current:rate+(current-rate)*(1-Math.Exp(-dt/5));
            double remaining=Forecast(work,bytes);
            if(remaining<=0 || rate<=0){endTime=0;return null;}
            double estimate=remaining/(rate*.65+work/elapsed*.35);
            // Smooth the predicted finish time, not a repeatedly reset
            // countdown. Keep it responsive if the scan changes pace.
            if(endTime<=elapsed||dt>6)endTime=elapsed+estimate;
            else endTime+=(elapsed+estimate-endTime)*(1-Math.Exp(-dt/2.8));
            double seconds=Math.Max(1,Math.Min(endTime-elapsed,estimate*2+3));
            return (long)Math.Ceiling(seconds);
        }
    }
}
