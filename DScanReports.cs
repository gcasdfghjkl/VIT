using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LocalWatch
{
    internal sealed class ScanBinding
    {
        internal Signal Report,Link;
        // The general parser deliberately does not turn bare digits into hostile counts.
        // Here a small explicit number beside 'nv' can only suppress a network request.
        static readonly Regex SmallGroup=new Regex(@"(?<![a-z0-9.-])[0-7]\s*(?:nv\b|neuts?\b|reds?\b|hostiles?\b|人|敌对)|(?:\bnv|\bneuts?|\bhostiles?|敌对)\s+[0-7](?![a-z0-9.-])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static bool CanRead(Signal report)
        {
            int count;
            if(SmallGroup.IsMatch(report.Text??""))return false;
            return !Int32.TryParse(report.Quantity.Trim('+'),out count) || count>7;
        }
        internal static List<ScanBinding> Match(IEnumerable<Signal> rows,DateTime now,int riskSeconds)
        {
            var senders=new Dictionary<string,Signal>(StringComparer.OrdinalIgnoreCase);
            var active=new Dictionary<int,Signal>();
            var attached=new Dictionary<Signal,Signal>();
            // OrderBy is stable: reports and links logged in the same second retain file order.
            foreach(var e in rows.Where(r=>!r.Local && r.Time<=now && r.Time>now.AddSeconds(-riskSeconds)).OrderBy(r=>r.Time)){
                if(String.IsNullOrWhiteSpace(e.Pilot) || String.IsNullOrWhiteSpace(e.Channel))continue;
                string sender=e.Channel+"\u001f"+e.Pilot;
                if(e.Kind=="安全"){
                    senders.Remove(sender);
                    if(e.At!=null)active.Remove(e.At.Id);
                    continue;
                }
                if(e.Kind=="危险"){
                    senders[sender]=e;
                    if(e.At!=null)active[e.At.Id]=e;
                }
                Signal previous;
                if(e.ScanId==null || (e.Kind!="扫描" && e.Kind!="危险" && e.Kind!="发言") ||
                    !senders.TryGetValue(sender,out previous) || previous.At==null ||
                    (e.Time-previous.Time).TotalSeconds>120 || !CanRead(previous))continue;
                attached[previous]=e;
            }
            return active.Values.Where(attached.ContainsKey).Select(e=>new ScanBinding{Report=e,Link=attached[e]})
                .OrderByDescending(b=>b.Link.Time).ToList();
        }
    }

    partial class Tactical
    {
        List<Signal> displayedIntel,displayedEvents,displayedHistory;
        string displayedStatus;
        List<ScanBinding> scanBindings=new List<ScanBinding>();
        readonly Dictionary<string,DScan> scanCache=new Dictionary<string,DScan>();
        readonly Queue<string> scanOrder=new Queue<string>();
        CancellationTokenSource fetchingScan;
        DateTime nextScan;

        internal void SetScanSource(LogBook source)
        {
            displayedIntel=source.Intel;displayedEvents=source.Events;displayedStatus=source.Status;
            displayedHistory=source.ReportHistory;
            clearOverflow=source.ClearOverflow;
            scanBindings=config.DScanEnabled?ScanBinding.Match(source.ScanRows,DateTime.UtcNow,config.RiskSeconds):new List<ScanBinding>();
        }
        void ClearScans()
        {
            if(fetchingScan!=null)fetchingScan.Cancel();
            scanBindings.Clear();scanCache.Clear();scanOrder.Clear();displayedIntel=null;displayedEvents=null;displayedHistory=null;
            clearOverflow=new List<Signal>();
        }
        internal void ResetScans()
        {
            if(logTimer.IsEnabled)ResetReports();else ClearScans();
        }
        internal void DisplayReports()
        {
            if(displayedIntel==null)return;
            var replacements=new Dictionary<Signal,Signal>();
            foreach(var binding in scanBindings){
                DScan data;
                if(!scanCache.TryGetValue(binding.Link.ScanId,out data) || data==null)continue;
                // Do not renew the danger timer or count neutral/friendly ships as hostiles.
                var row=binding.Report.Clone();row.Scan=data;
                replacements[binding.Report]=row;
            }
            Func<Signal,Signal> enrich=e=>{Signal copy;return replacements.TryGetValue(e,out copy)?copy:e;};
            ShowLog(replacements.Count==0?displayedEvents:displayedEvents.Select(enrich).ToList(),displayedStatus,
                replacements.Count==0?displayedIntel:displayedIntel.Select(enrich).ToList(),
                replacements.Count==0?displayedHistory:displayedHistory.Select(enrich).ToList());
        }
        async void ReadNextScan()
        {
            try{await ReadScanAsync(DScan.FetchAsync,DateTime.UtcNow);}
            catch(OperationCanceledException){}
            catch(Exception){if(!closed)board.Log("DScan 读取失败，保留原报点。",true);}
        }
        // Dispatcher owns the queue. Limit to one request at a time, with a 3s gap;
        // cache unsuccessful attempts too so polling never hammers a removed scan.
        internal async Task ReadScanAsync(Func<string,CancellationToken,Task<DScan>> fetch,DateTime now)
        {
            if(closed || reading || displayedIntel==null || !config.DScanEnabled || fetchingScan!=null || now<nextScan)return;
            var binding=scanBindings.FirstOrDefault(b=>b.Report.Time>now.AddSeconds(-config.RiskSeconds) &&
                displayedIntel.Contains(b.Report) && !scanCache.ContainsKey(b.Link.ScanId));
            if(binding==null)return;
            string id=binding.Link.ScanId;
            nextScan=now.AddSeconds(3);
            using(var request=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                fetchingScan=request;
                try{
                    DScan result;
                    try{result=await fetch(id,request.Token);}
                    catch(OperationCanceledException){return;}
                    catch(Exception){result=null;}
                    if(request.IsCancellationRequested || closed || !config.DScanEnabled)return;
                    scanCache[id]=result;scanOrder.Enqueue(id);
                    if(scanOrder.Count>128)scanCache.Remove(scanOrder.Dequeue());
                    if(result==null){board.Log("DScan 未获取到有效舰船列表，保留原报点。",false);return;}
                    if(reading)displayedIntel=null; // refresh from the next completed log snapshot
                    else if(scanBindings.Any(b=>b.Link.ScanId==id && b.Report.Time>DateTime.UtcNow.AddSeconds(-config.RiskSeconds)))DisplayReports();
                }finally{fetchingScan=null;}
            }
        }
    }
}
