using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace LocalWatch
{
    // All points are physical desktop coordinates. Background EVE clients remain valid.
    sealed class WindowGuard
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint mode);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder title,int capacity);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int capacity);
        internal readonly HashSet<IntPtr> Demos=new HashSet<IntPtr>();
        readonly StringBuilder name=new StringBuilder(100);
        struct ClientEntry {internal uint Pid;internal long Until;internal bool Allowed;}
        readonly Dictionary<IntPtr,ClientEntry> clients=new Dictionary<IntPtr,ClientEntry>();
        long resumeAt;
        internal bool Settling(long now,bool switching)
        {
            if(switching)resumeAt=now+800;
            return now<resumeAt;
        }
        internal bool Switching(long now)
        {
            name.Clear();
            GetClassName(GetForegroundWindow(),name,name.Capacity);
            string active=name.ToString();
            return Settling(now,(GetAsyncKeyState(0x12)<0 && GetAsyncKeyState(0x09)<0)||
                active=="MultitaskingViewFrame"||active=="TaskSwitcherWnd"||active=="TaskSwitchWnd");
        }
        static IntPtr Root(int x,int y)
        {
            return GetAncestor(WindowFromPoint(new Point(x,y)),2);
        }
        bool IsClient(IntPtr root)
        {
            if(root==IntPtr.Zero)return false;
            if(Demos.Contains(root))return true;
            uint pid;
            if(GetWindowThreadProcessId(root,out pid)==0 || pid==0)return false;
            long now=Stopwatch.GetTimestamp();
            ClientEntry entry;
            if(clients.TryGetValue(root,out entry) && entry.Pid==pid && now<entry.Until)return entry.Allowed;
            try{
                using(var p=Process.GetProcessById((int)pid))
                    entry=new ClientEntry{Pid=pid,Until=now+Stopwatch.Frequency/2,Allowed=String.Equals(p.ProcessName,"exefile",StringComparison.OrdinalIgnoreCase)};
                if(clients.Count>=64)clients.Clear();
                clients[root]=entry;
                return entry.Allowed;
            }catch(ArgumentException){return false;}
             catch(InvalidOperationException){return false;}
             catch(System.ComponentModel.Win32Exception){return false;}
        }
        internal static IntPtr VisibleRoot(Zone z,Func<int,int,IntPtr> at,Func<IntPtr,bool> allowed)
        {
            int left=z.X+2,top=z.Y+2,right=z.X+z.Width-3,bottom=z.Y+z.Height-3;
            var root=at(left,top);
            if(root==IntPtr.Zero||!allowed(root))return IntPtr.Zero;
            // Sample the tag, name and right edge as well as the interior of wide lists.
            int text=Math.Min(right,left+z.NameStart+8);
            for(int y=top;;y=Math.Min(bottom,y+24)){
                if(at(left,y)!=root||at(right,y)!=root)return IntPtr.Zero;
                for(int x=text;x<right;x+=64)if(at(x,y)!=root)return IntPtr.Zero;
                if(y==bottom)break;
            }
            return root;
        }
        internal IntPtr Visible(Zone z){return VisibleRoot(z,Root,IsClient);}
        internal static string PilotFromTitle(string title)
        {
            const string prefix="EVE - ";
            if(String.IsNullOrEmpty(title) || !title.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return "";
            var pilot=title.Substring(prefix.Length).Trim();
            return pilot.Length<=37?pilot:"";
        }
        // Never query titles of other applications. A client can change pilot without changing HWND.
        internal string ClientPilot(IntPtr root)
        {
            if(!IsClient(root) || Demos.Contains(root))return null;
            var title=new StringBuilder(128);
            GetWindowText(root,title,title.Capacity);
            return PilotFromTitle(title.ToString());
        }
        internal static IntPtr Foreground {get{return GetForegroundWindow();}}
    }

    // Use a header when one was calibrated or repeatedly detected. Headerless lists
    // and lists scrolled past the local character are supported too.
    sealed class RosterGuard
    {
        int headerFrames;
        double pitch;
        internal string Inspect(Zone z,Reading read)
        {
            if(!z.NoPopulation){
                if(z.Population!=null && !read.HeaderInk)return "人数框不可见";
                if(z.Population==null){
                    if(read.CountBox.IsEmpty){
                        if(z.HasHeader||headerFrames>=2)return "名单表头不可见";
                        headerFrames=0;
                    }else if(headerFrames<2)headerFrames++;
                }
            }
            if(read.Rows.Count==0)return "未识别到名单";
            if(read.SelfCount>1)return "多个名字缺少图标";
            var rows=read.Rows;
            if(rows.Count>1){
                var gaps=new double[rows.Count-1];
                for(int i=0;i<gaps.Length;i++)
                    gaps[i]=(rows[i+1].Top+rows[i+1].Bottom-rows[i].Top-rows[i].Bottom)*.5;
                var step=pitch>0?pitch:gaps.OrderBy(x=>x).ElementAt(gaps.Length/2);
                if(gaps.Length>=3 || pitch>0){
                    if(gaps.Any(g=>g<step*.60 || g>step*1.5))return "名单行距异常";
                    if(pitch==0 && step>=10 && step<=65)pitch=step;
                }
            }
            return null;
        }
    }

    // Require a continuous lower bound on local threat count. Roster reordering
    // cannot restart the timer, and a brief count spike cannot bypass the delay.
    sealed class LocalDelay
    {
        const long Delay=2200;
        readonly Queue<Tuple<long,int>> samples=new Queue<Tuple<long,int>>();
        long last;
        internal int Audible {get;private set;}
        internal void Reset(){samples.Clear();Audible=0;}
        internal bool Tick(int count,long now)
        {
            if(count==0||now-last>1400||now<last)Reset();
            last=now;
            if(count==0)return false;
            int was=Audible;
            samples.Enqueue(Tuple.Create(now,count));
            while(samples.Count>1 && samples.ElementAt(1).Item1<=now-Delay)samples.Dequeue();
            Audible=samples.Peek().Item1<=now-Delay?samples.Min(s=>s.Item2):0;
            return Audible>was;
        }
    }

    // Detect sudden local population spikes (e.g. >10 pilots entering within 15s)
    // immediately without waiting for the 2.2s standing confirmation delay.
    sealed class SpikeTracker
    {
        const long WindowMs=15000,StaleMs=10000;
        readonly Dictionary<string,Queue<Tuple<long,int>>> history=new Dictionary<string,Queue<Tuple<long,int>>>(StringComparer.OrdinalIgnoreCase);
        public void Clear(){history.Clear();}
        public void Reset(string key){if(!String.IsNullOrEmpty(key))history.Remove(key);}
        public int Check(string key,int population,long nowMs,int threshold)
        {
            if(String.IsNullOrEmpty(key) || population<0)return 0;
            Queue<Tuple<long,int>> q;
            if(!history.TryGetValue(key,out q)){
                q=new Queue<Tuple<long,int>>();
                q.Enqueue(Tuple.Create(nowMs,population));
                history[key]=q;
                return 0;
            }
            if(q.Count>0 && nowMs-q.Last().Item1>StaleMs){
                q.Clear();
                q.Enqueue(Tuple.Create(nowMs,population));
                return 0;
            }
            while(q.Count>0 && nowMs-q.Peek().Item1>WindowMs)q.Dequeue();
            if(q.Count==0){
                q.Enqueue(Tuple.Create(nowMs,population));
                return 0;
            }
            int minPop=q.Min(x=>x.Item2);
            q.Enqueue(Tuple.Create(nowMs,population));
            int delta=population-minPop;
            if(delta>threshold){
                q.Clear();
                q.Enqueue(Tuple.Create(nowMs,population));
                return delta;
            }
            return 0;
        }
    }
}
