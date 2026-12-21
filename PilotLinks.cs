using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Tactical
    {
        bool verifyWatches,checking,openingPilot;
        internal static bool CanAutoReview(bool enabled,string name,CovertRecord record,DateTime now)
        {
            return enabled && record.ActiveAt(now) && (record.HorkReviewAt(now) || record.RepeatedBare ||
                (record.HullTicks==record.SeenTicks && CovertRules.ReviewHull(record.Hull) && (record.PilotId>0 || Lookup.KnownId(name)>0)));
        }
        internal bool RequestReview(string name,CovertRecord record)
        {
            CovertRecord current;
            if(closed || !config.Covert.TryGetValue(name,out current) || current!=record || !record.ActiveAt(DateTime.UtcNow) ||
                record.ManualReview || record.Verification.EndsWith("核验中",StringComparison.Ordinal))return false;
            record.ResetReview();record.ManualReview=true;return true;
        }
        internal IEnumerable<string> Candidates()
        {
            var now=DateTime.UtcNow;
            return config.Covert.Where(p=>!String.IsNullOrWhiteSpace(p.Key) && p.Value.ActiveAt(now) && p.Value.CheckUntil<=now &&
                (p.Value.ManualReview || CanAutoReview(config.AutoCovertReview,p.Key,p.Value,now)))
                .OrderByDescending(p=>p.Value.ManualReview).ThenByDescending(p=>p.Value.HorkReviewAt(now)).ThenByDescending(p=>p.Value.Priority).ThenBy(p=>p.Value.CheckUntil)
                .ThenByDescending(p=>p.Value.SeenTicks).Select(p=>p.Key);
        }
        bool StillTracking(string name,CovertRecord record,bool manual)
        {
            CovertRecord current;
            return !closed && config.Covert.TryGetValue(name,out current) && current==record &&
                record.Verification!="" && record.ActiveAt(DateTime.UtcNow) && (manual || CanAutoReview(config.AutoCovertReview,name,record,DateTime.UtcNow));
        }
        async void VerifyNext()
        {
            checking=true;
            try{
                while(!closed){
                    var name=Candidates().FirstOrDefault();
                    if(name==null)return;
                    var record=config.Covert[name];
                    bool manual=record.ManualReview;
                    record.ResetReview();record.Verification="ESI 核验中";
                    string status="ESI 查询失败";
                    DateTime retry=default(DateTime);
                    try{
                        var p=(await Lookup.Resolve(Lookup.Names(name))).Single();
                        if(!StillTracking(name,record,manual))continue;
                        if(!p.Found)status="ESI 未匹配";
                        else if(!String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase) || (record.PilotId!=0 && record.PilotId!=p.Id))status="ESI 身份不符";
                        else{
                            record.Verification="zKB 核验中";status="zKB 核验失败";
                            if(record.PilotId==0){record.PilotId=p.Id;board.Save();UpdateOverlay();}
                            if(!StillTracking(name,record,manual))continue;
                            var result=await Threat.ReviewHistory(p.Id,p.Name,lifetime.Token);
                            if(!StillTracking(name,record,manual))continue;
                            var tags=result.Tags;record.VerificationDetail=result.Detail;
                            status=result.Status;retry=tags.RecheckAt;
                            record.Merge(tags);
                            if(tags.Known)board.Save();
                        }
                    }catch(Exception ex){
                        if(closed)return;
                        if(status=="ESI 查询失败"){
                            if(ex is OperationCanceledException)status="ESI 查询超时";
                            else if(ex is InvalidOperationException && ex.Message.StartsWith("ESI 返回 429，",StringComparison.Ordinal))status="ESI 限流";
                        }
                    }
                    finally{
                        if(StillTracking(name,record,manual)){
                            record.Verification=status;
                            record.CheckUntil=retry==default(DateTime)?DateTime.UtcNow.AddMinutes(2):retry;
                        }else record.ResetReview();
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
