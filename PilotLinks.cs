using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Tactical
    {
        bool verifyWatches,checking,openingPilot;
        void ReviewFromChart(string name)
        {
            if(closed || Settings.FavoriteName(name)=="")return;
            if(!config.AutoCovertReview){
                ShowReviewPanel();
                Write("Hover","未启动 · 请在隐投预警面板开启「自动隐投核验」，再单击角色旁的「未触发」。");return;
            }
            var now=DateTime.UtcNow;
            CovertRecord record;
            config.Covert.TryGetValue(name,out record);
            if(record!=null && record.ReviewStatus!="")return;
            if(record!=null && record.ActiveAt(now)){
                if(!RequestReview(name,record))return;
            }else{
                // Review-only rows have a short request lifetime, never a ledger sighting.
                CovertRecord pending;
                if(Chart.ReviewOnly.TryGetValue(name,out pending) && pending.ActiveAt(now) && pending.ReviewStatus!="")return;
                Chart.ReviewOnly[name]=new CovertRecord{ManualReview=true,ReviewReason="手动核验",SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(5).Ticks};
            }
            UpdateOverlay();Write("Hover",name+" · 已请求手动核验");
        }
        internal enum ReviewRule { None, Manual, Horkkisen, Bare, KnownHull, UnknownHull }
        // Authorize the original trigger, not a different rule that happened to
        // become true while the request was running (notably after ESI found an ID).
        internal bool ReviewAllowed(ReviewRule rule,string name,CovertRecord r,DateTime now)
        {
            if(!r.ActiveAt(now))return false;
            if(rule==ReviewRule.Manual)return true;
            if(!config.AutoCovertReview)return false;
            switch(rule){
                case ReviewRule.Horkkisen:return config.ReviewHorkkisen && r.HorkReviewAt(now);
                case ReviewRule.Bare:return config.ReviewBare && r.BareCount>=config.ReviewBareCount;
                case ReviewRule.KnownHull:return config.ReviewKnownHull && r.HullTicks==r.SeenTicks && CovertRules.ReviewHull(r.Hull) && (r.PilotId>0 || Lookup.KnownId(name)>0);
                case ReviewRule.UnknownHull:return config.ReviewUnknownHull && r.DirectReviewHull && r.HullTicks==r.SeenTicks && CovertRules.StrongReviewHull(r.Hull);
                default:return false;
            }
        }
        ReviewRule AutoRule(string name,CovertRecord r,DateTime now,out string reason)
        {
            if(!r.ActiveAt(now)){reason="目击已结束";return ReviewRule.None;}
            if(!config.AutoCovertReview){reason="自动隐投核验已关闭";return ReviewRule.None;}
            if(ReviewAllowed(ReviewRule.Horkkisen,name,r,now)){reason="霍尔吉森 · 明确角色";return ReviewRule.Horkkisen;}
            if(ReviewAllowed(ReviewRule.Bare,name,r,now)){reason="连续无舰型报告 · 已达 "+config.ReviewBareCount+" 次";return ReviewRule.Bare;}
            if(r.HullTicks==r.SeenTicks && CovertRules.ReviewHull(r.Hull)){
                if(r.PilotId>0 || Lookup.KnownId(name)>0){
                    if(config.ReviewKnownHull){reason="已知 ID · "+r.Hull;return ReviewRule.KnownHull;}
                    reason="已知 ID 线索舰型核验已关闭";
                }else if(ReviewAllowed(ReviewRule.UnknownHull,name,r,now)){
                    reason="未知 ID · 首次明确高危舰型 · "+r.Hull;return ReviewRule.UnknownHull;
                }else reason=r.DirectReviewHull && CovertRules.StrongReviewHull(r.Hull)?"未知 ID 高危舰型解析已关闭":"未知 ID · 未明确报告高危舰型";
            }else if(r.HorkReviewAt(now))reason="霍尔吉森核验已关闭";
            else if(r.BareCount>0)reason="连续无舰型报告 · "+r.BareCount+" / "+config.ReviewBareCount+" 次";
            else if(!config.ReviewBare && r.HullTicks!=r.SeenTicks)reason="连续无舰型核验已关闭";
            else reason="本次未明确报告隐投线索舰型";
            return ReviewRule.None;
        }
        internal bool CanAutoReview(string name,CovertRecord record,DateTime now)
        {
            string reason;
            return AutoRule(name,record,now,out reason)!=ReviewRule.None;
        }
        CancellationTokenSource reviewCancellation;
        Func<bool> reviewCurrent;
        CovertRecord runningReview;
        void RefreshReviewPermissions(DateTime now)
        {
            if(reviewCurrent!=null && !reviewCurrent()){
                if(runningReview.Reviewing)runningReview.ResetReview();
                reviewCancellation.Cancel();
            }
            foreach(var pair in config.Covert){
                var r=pair.Value;
                if(!config.AutoCovertReview || !config.ReviewBare)r.ClearBare();
                string reason;
                r.AutoReviewEligible=AutoRule(pair.Key,r,now,out reason)!=ReviewRule.None;
                if(!r.ManualReview && !r.Reviewing && r.CheckUntil<=now)r.ReviewReason=reason;
            }
        }
        internal bool RequestReview(string name,CovertRecord record)
        {
            CovertRecord current;
            if(closed || !config.Covert.TryGetValue(name,out current) || current!=record || !record.ActiveAt(DateTime.UtcNow) ||
                record.ManualReview || record.Reviewing)return false;
            record.ResetReview();record.ManualReview=true;record.ReviewReason="手动核验";return true;
        }
        internal IEnumerable<string> Candidates()
        {
            var now=DateTime.UtcNow;
            foreach(var pair in Chart.ReviewOnly.ToArray()){
                CovertRecord live;
                if(!pair.Value.ActiveAt(now) || (config.Covert.TryGetValue(pair.Key,out live) && live.ActiveAt(now)))Chart.ReviewOnly.Remove(pair.Key);
            }
            return config.Covert.Concat(Chart.ReviewOnly).Where(p=>!String.IsNullOrWhiteSpace(p.Key) && p.Value.ActiveAt(now) && !p.Value.Reviewing && p.Value.CheckUntil<=now &&
                (p.Value.ManualReview || CanAutoReview(p.Key,p.Value,now)))
                .OrderByDescending(p=>p.Value.ManualReview).ThenByDescending(p=>config.ReviewHorkkisen && p.Value.HorkReviewAt(now)).ThenByDescending(p=>p.Value.Priority).ThenBy(p=>p.Value.CheckUntil)
                .ThenByDescending(p=>p.Value.SeenTicks).Select(p=>p.Key);
        }
        bool StillTracking(string name,CovertRecord record,ReviewRule rule,bool transient)
        {
            CovertRecord current;
            if(transient && config.Covert.TryGetValue(name,out current) && current.ActiveAt(DateTime.UtcNow))return false;
            return !closed && (transient?Chart.ReviewOnly:config.Covert).TryGetValue(name,out current) && current==record &&
                record.Reviewing && ReviewAllowed(rule,name,record,DateTime.UtcNow);
        }
        async void VerifyNext()
        {
            checking=true;
            try{
                while(!closed){
                    var name=Candidates().FirstOrDefault();
                    if(name==null)return;
                    CovertRecord record;
                    bool transient=Chart.ReviewOnly.TryGetValue(name,out record);
                    if(!transient)record=config.Covert[name];
                    string reason="手动核验";
                    var rule=record.ManualReview?ReviewRule.Manual:AutoRule(name,record,DateTime.UtcNow,out reason);
                    if(rule==ReviewRule.None)continue;
                    record.ResetReview();record.Verification="ESI 核验中";record.ReviewReason=reason;
                    runningReview=record;
                    reviewCancellation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    var token=reviewCancellation.Token;
                    reviewCurrent=()=>!token.IsCancellationRequested && StillTracking(name,record,rule,transient);
                    string status="ESI 查询失败";
                    DateTime retry=default(DateTime);
                    try{
                        RefreshReviewPanel();
                        var names=Lookup.Names(name);
                        var pilots=rule==ReviewRule.Manual?await Lookup.Resolve(names):await Lookup.Resolve(names,reviewCurrent);
                        if(!reviewCurrent())continue;
                        var p=pilots.SingleOrDefault();
                        if(p==null || !p.Found)status="ESI 未匹配";
                        else if(!String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase) || (record.PilotId!=0 && record.PilotId!=p.Id))status="ESI 身份不符";
                        else{
                            record.Verification="zKB 核验中";status="zKB 核验失败";
                            if(record.PilotId==0){record.PilotId=p.Id;if(!transient)board.Save();UpdateOverlay();}
                            if(!reviewCurrent())continue;
                            RefreshReviewPanel();
                            var result=await Threat.ReviewHistory(p.Id,p.Name,token);
                            if(!reviewCurrent())continue;
                            var tags=result.Tags;record.VerificationDetail=result.Detail;
                            status=result.Status;retry=tags.RecheckAt;
                            record.Merge(tags);
                            if(tags.Known && !transient)board.Save();
                        }
                    }catch(Exception ex){
                        if(closed)return;
                        if(status=="ESI 查询失败"){
                            if(ex is OperationCanceledException)status="ESI 查询超时";
                            else if(ex is InvalidOperationException && ex.Message.StartsWith("ESI 返回 429，",StringComparison.Ordinal))status="ESI 限流";
                        }
                    }
                    finally{
                        if(reviewCurrent()){
                            record.Verification=status;
                            record.CheckUntil=retry==default(DateTime)?DateTime.UtcNow.AddMinutes(2):retry;
                        }else if(record.Reviewing)record.ResetReview();
                        reviewCurrent=null;runningReview=null;
                        reviewCancellation.Dispose();reviewCancellation=null;
                    }
                    UpdateOverlay();
                    await Task.Delay(1250,lifetime.Token);
                }
            }catch(OperationCanceledException){}finally{checking=false;}
        }
        async void OpenPilot(string name)
        {
            if(openingPilot || closed)return;
            openingPilot=true;
            try{
                Write("Hover","正在查询 "+name);
                var pilot=(await Lookup.Resolve(Lookup.Names(name))).Single();
                if(closed)return;
                if(!pilot.Found){Write("Hover","ESI 未匹配 "+name);return;}
                Write("Hover","zKillboard "+pilot.Name+" "+pilot.Number);
                Open(pilot.Link());
            }catch(Exception){if(!closed)Write("Hover","角色查询失败，请稍后重试");}
            finally{openingPilot=false;}
        }
    }

    partial class StarChart
    {
        internal Action<string> PilotChosen,ToggleDropper;
        internal readonly Dictionary<string,CovertRecord> ReviewOnly=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase);
        internal Action<string,PilotTag> SetPilotTag;
        internal HashSet<string> Marked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Dictionary<string,PilotTag> PilotTags=new Dictionary<string,PilotTag>(StringComparer.OrdinalIgnoreCase);
        internal readonly List<Tuple<Rect,string>> MarkButtons=new List<Tuple<Rect,string>>();
        internal readonly List<Tuple<Rect,string,PilotTag>> TagButtons=new List<Tuple<Rect,string,PilotTag>>();
        internal readonly List<Tuple<Rect,string>> TagMenuButtons=new List<Tuple<Rect,string>>();
        static readonly PilotTag[] MenuTags={PilotTag.Solo,PilotTag.Bucket,PilotTag.Whaler,PilotTag.GateCamper};
        internal static string TagName(PilotTag tag)
        {
            switch(tag){
                case PilotTag.Dropper:return "投子";
                case PilotTag.Solo:return "单浪";
                case PilotTag.Gang:return "小队";
                case PilotTag.Harmless:return "无威胁";
                case PilotTag.Bucket:return "踢桶人";
                case PilotTag.Whaler:return "捕鲸者";
                case PilotTag.GateCamper:return "堵门党";
                case PilotTag.None:return "";
                default:return String.Join("、",PilotTagSet.Items.Where(t=>(tag&t)!=0).Select(TagName));
            }
        }
        internal PilotTag GetTag(string name)
        {
            if(String.IsNullOrEmpty(name))return PilotTag.None;
            PilotTag tag;PilotTags.TryGetValue(name,out tag);
            return Marked.Contains(name)?tag|PilotTag.Dropper:tag;
        }
        internal string MarkAt(Point at)
        {
            foreach(var link in MarkButtons)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        internal Tuple<string,PilotTag> TagAt(Point at)
        {
            foreach(var link in TagButtons)if(link.Item1.Contains(at))return Tuple.Create(link.Item2,link.Item3);
            return null;
        }
        internal string TagMenuAt(Point at)
        {
            foreach(var link in TagMenuButtons)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        internal ContextMenu CreatePilotTagMenu(string name)
        {
            var menu=new ContextMenu{PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
            var owner=Window.GetWindow(this);
            if(owner!=null)menu.Resources=owner.Resources;
            var current=GetTag(name);
            foreach(var tag in MenuTags){
                var item=new MenuItem{Header=TagName(tag),Tag=tag,IsCheckable=true,StaysOpenOnClick=true,IsChecked=(current&tag)!=0};
                item.Click+=delegate{
                    if(SetPilotTag!=null)SetPilotTag(name,tag);
                    item.IsChecked=(GetTag(name)&tag)!=0;
                };
                menu.Items.Add(item);
            }
            return menu;
        }
        string pressTagMenu;
        Tuple<string,PilotTag> pressTag;
        internal readonly List<Tuple<Rect,string>> PilotLinks=new List<Tuple<Rect,string>>();
        string pressPilot,overPilot;
        internal string PilotAt(Point at)
        {
            foreach(var link in PilotLinks)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
    }
}
