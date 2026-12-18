using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Dashboard
    {
        readonly NameCache names=new NameCache();
        internal readonly SpikeTracker Spikes=new SpikeTracker();
        bool intelReady;
        int pinnedArea;
        string selected="",lastDisplay="";
        List<string> choices=new List<string>();
        Report current=new Report();
        long latest,feedbackUntil;
        string originalMessage="";
        IntPtr lastClient;
        string lastPilot="";
        bool selectClient;
        internal void ObserveClient(IntPtr window)
        {
            if(window==IntPtr.Zero || window==handle)return;
            string pilot=windows.ClientPilot(window);
            if(pilot!=null)RememberClient(window,pilot);
        }
        internal void RememberClient(IntPtr window,string pilot)
        {
            if(lastClient==window && lastPilot==pilot)return;
            lastClient=window;lastPilot=pilot;selectClient=true;
        }
        Star FocusLocation()
        {
            if(Tactical==null || lastClient==IntPtr.Zero)return null;
            var area=Areas.FirstOrDefault(a=>a.Source==lastClient && a.Zone.Enabled && a.Live!=null && !a.Failed);
            var local=area==null?null:Tactical.Map.Find(GroupKey(area));
            if(local!=null && area.Zone.Location!=null && area.Zone.Location.Box!=null)return local;
            return Tactical.PilotLocation(lastPilot)??local;
        }
        void MessageState()
        {
            var box=Main.Get<TextBox>("Message");
            Main.Get<Button>("ResetMessage").IsEnabled=!box.IsReadOnly && box.Text!=originalMessage;
            Main.Get<Button>("CopyAlert").IsEnabled=Fresh() && !box.IsReadOnly && !String.IsNullOrWhiteSpace(box.Text);
        }

        bool Zoning {get{return Main.Get<StackPanel>("ZoneManager").Visibility==Visibility.Visible;}}
        void SetZones(bool open)
        {
            CloseDeletion();
            Main.Get<StackPanel>("ZoneManager").Visibility=open?Visibility.Visible:Visibility.Collapsed;
            Main.Get<Button>("ManageZones").ToolTip=open?"收起选区管理":"选区管理 新增、校准或删除选区";
            Main.Get<Button>("ManageZones").Background=UI.Ink(open?Themes.Current.Active:"Transparent");
            SizeRoster();
            Main.Get<Button>("NoAreas").Visibility=open||AnyZone()?Visibility.Collapsed:Visibility.Visible;
            Main.Get<Grid>("OptionsBar").Visibility=Visibility.Collapsed;
            Main.Get<Button>("NoAreas").Content=open?"＋ 新增选区":"打开选区管理";
        }
        void SetDrawer(bool visible)
        {
            Main.Get<Border>("Drawer").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            Main.Get<Button>("LookupTab").ToolTip=visible?"收起查询":"角色查询";
            Main.Get<Button>("LookupTab").Background=UI.Ink(visible?Themes.Current.Active:"Transparent");
            Main.Get<Grid>("OptionsBar").Visibility=Visibility.Collapsed;
        }
        void SetUpIntel()
        {
            Main.Get<Button>("NoAreas").Click+=delegate{
                if(Zoning)Edit(null,true);else SetZones(true);
            };
            Main.Get<Button>("ManageZones").Click+=delegate{SetZones(!Zoning);};
            Main.Get<Button>("CloseDrawer").Click+=delegate{SetDrawer(false);};
            Main.Get<Button>("SettingsBar").Click+=delegate{
                var bar=Main.Get<Grid>("OptionsBar");
                bar.Visibility=bar.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
            };
            Main.Get<Button>("LookupTab").Click+=delegate{SetDrawer(Main.Get<Border>("Drawer").Visibility!=Visibility.Visible);};
            Main.Get<Button>("Prev").Click+=delegate{Step(-1);};
            Main.Get<Button>("Next").Click+=delegate{Step(1);};
            Main.Get<TextBox>("Message").TextChanged+=delegate{MessageState();};
            Main.Get<Button>("ResetMessage").Click+=delegate{Main.Get<TextBox>("Message").Text=originalMessage;};
            Main.Get<Button>("SetPlace").Click+=delegate{
                var target=Areas.FirstOrDefault(a=>a.Zone.Enabled && a.Zone.Id==pinnedArea)??Areas.FirstOrDefault(a=>a.Zone.Enabled)??Areas.FirstOrDefault();
                if(target!=null)ConfigurePlace(target);
                else SetZones(true);
            };
            Main.Get<Button>("CopyAlert").Click+=delegate{CopyReport(false);};
            Main.Get<Button>("CopyNames").Click+=delegate{CopyReport(true);};
            Main.Get<Button>("UseNames").Click+=delegate{
                if(busy){Feedback("上次查询尚未完成");return;}
                if(!Fresh() || current.Names.Length==0)return;
                input.Text=String.Join(Environment.NewLine,current.Names);SetDrawer(true);
                AnalyzeNames();
            };
            intelReady=true;ResetIntel();
        }
        void Step(int by)
        {
            if(choices.Count<2)return;
            Pick(choices[(choices.IndexOf(selected)+by+choices.Count)%choices.Count]);
        }
        void Pick(string key)
        {
            if(!choices.Contains(key))return;
            selectClient=false;
            selected=key;
            pinnedArea=Areas.First(a=>a.Zone.Enabled && String.Equals(GroupKey(a),selected,StringComparison.OrdinalIgnoreCase)).Zone.Id;
            feedbackUntil=0;RefreshReport();
            if(!key.StartsWith("#"))Tactical.Track(Areas.First(a=>a.Zone.Id==pinnedArea));
        }
        void ResetIntel()
        {
            foreach(var area in Areas)
            {
                area.InvalidateReading();
                area.Locator.Reset();
            }
            Spikes.Clear();
            latest=-10000;feedbackUntil=0;RefreshReport();
        }
        void Observe(RegionView area,Bitmap bmp,Reading reading)
        {
            names.Collect(bmp,area.Zone,reading,watch.ElapsedMilliseconds);
            string stamp=GroupKey(area)+"|"+String.Join(",",reading.Rows.Where(r=>r.Threat(false)).Select(r=>((int)r.Kind)+r.Signature));
            area.Stable=area.Live!=null && area.Previous==stamp;
            area.Live=reading;area.Previous=stamp;
            latest=watch.ElapsedMilliseconds;
        }
        bool Fresh()
        {
            return !editing && !current.Incomplete && watch.ElapsedMilliseconds-latest<3000;
        }
        void Feedback(string text)
        {
            Main.Get<TextBlock>("Feedback").Text=text;Main.Get<TextBlock>("Feedback").ToolTip=text;
            feedbackUntil=watch.ElapsedMilliseconds+2800;
            Log(text,false);
        }
        void CopyReport(bool list)
        {
            string value=list?String.Join(Environment.NewLine,current.Names):current.Message==""?"":Main.Get<TextBox>("Message").Text.Trim();
            if(!Fresh() || value==""){Feedback("暂无有效情报，剪贴板未更改。");return;}
            try{Clipboard.SetText(value);Feedback(list?"已复制 "+current.Names.Length+" 个已读名字":"已复制 "+value);}
            catch{Feedback("剪贴板忙，请再试一次。");}
        }
        string GroupKey(RegionView a)
        {
            var name=a.Locator.Value(a.Zone.Location);
            if(name=="" && (a.Zone.Location==null || a.Zone.Location.Box==null))name=a.ClientSystem;
            return name==""?"#"+a.Zone.Id:name;
        }
        Report Summarize(string key,List<RegionView> views)
        {
            var contacts=views.Where(a=>a.Live!=null).SelectMany(a=>a.Live.Rows.Where(r=>r.Threat(false))
                .Select(r=>new Contact{Kind=r.Kind,Area=a.Zone.Id,Key=r.Signature,Name=names.Name(r.Signature)}));
            var result=Report.Merge(key.StartsWith("#")?"":key,contacts);
            var totals=views.Where(a=>a.Live!=null && a.Live.Population.HasValue).Select(a=>a.Live.Population.Value).Distinct().ToList();
            result.PopulationConflict=totals.Count>1;
            if(totals.Count==1 && totals[0]>=result.Members.Count)result.Population=totals[0];
            result.Incomplete=views.Count==0 || views.Any(a=>a.Live==null || !a.Stable || a.Failed) ||
                (views.Count>1 && result.Members.Any(c=>c.Name==null));
            return result;
        }
        string stripStamp;
        void ShowGroups(List<IGrouping<string,RegionView>> groups,Dictionary<string,Report> reports)
        {
            var counts=new Dictionary<int,int>();
            foreach(var report in reports.Values){
                if(Tactical==null || report.Incomplete || report.Members.Count==0 || report.SystemName=="")continue;
                var star=Tactical.Map.Find(report.SystemName);
                if(star!=null)counts[star.Id]=report.Members.Count;
            }
            if(Tactical!=null)Tactical.Chart.SetLocal(counts);
            Main.Get<TextBlock>("ZoneCount").ToolTip=String.Join("\n",groups.Select(g=>g.Key+"   本地 "+(reports[g.Key].Population.HasValue?reports[g.Key].Population.ToString():"—")+"  非友善 "+(reports[g.Key].Incomplete?"等待有效名单":reports[g.Key].Members.Count+" 人")));
            var missing=Main.Get<Button>("NoAreas");
            missing.Visibility=groups.Count==0&&!Zoning?Visibility.Visible:Visibility.Collapsed;
            missing.Content=Zoning?"＋ 新增选区":"打开选区管理";
            var strip=Main.Get<System.Windows.Controls.Primitives.UniformGrid>("GroupStrip");
            foreach(string name in new[]{"Prev","Next"}){
                var arrow=Main.Get<Button>(name);
                arrow.IsEnabled=groups.Count>1;
                arrow.Visibility=groups.Count>2?Visibility.Visible:Visibility.Collapsed;
            }
            int first=groups.Count<=2?0:Math.Min(groups.Count-2,choices.IndexOf(selected)/2*2);
            var visible=groups.Skip(first).Take(2).ToArray();
            var stamp=selected+"|"+String.Join("|",visible.Select(g=>g.Key+String.Join(",",g.Select(a=>a.Zone.Id+"/"+a.Zone.Device+"/"+a.Failed+"/"+a.Paused+"/"+a.Stable+"/"+(a.Live!=null)))+
                ":"+reports[g.Key].Population+":"+reports[g.Key].PopulationConflict+":"+reports[g.Key].Members.Count+":"+reports[g.Key].Enemies+":"+reports[g.Key].Incomplete));
            if(stamp==stripStamp)return;
            stripStamp=stamp;strip.Children.Clear();
            foreach(var group in visible){
                string key=group.Key;
                var report=reports[key];
                bool active=key==selected,failed=group.Any(a=>a.Failed),valid=group.All(a=>a.Live!=null);
                string value=group.Any(a=>a.Paused!="")?"暂缓":failed?"检查":!valid?"—":report.Incomplete?"…":report.Members.Count.ToString();
                bool hot=report.Members.Count>0,light=Themes.Current.Light;
                string color=failed?(light?"#B45309":"#FFC875"):!valid?(light?"#475569":"#90A4C0"):hot?(report.Enemies>0?(light?"#B91C1C":"#FF8997"):(light?"#B45309":"#FFD17D")):(light?"#047857":"#68E4BD");
                var content=new Grid();
                string devices=String.Join(" / ",group.Select(a=>a.Zone.Device.Replace(@"\\.\DISPLAY","")).Distinct());
                var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,39,0)};
                labels.Children.Add(new TextBlock{Text=key.StartsWith("#")?"区域 "+key.Substring(1):key,FontWeight=FontWeights.SemiBold,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=UI.Ink(light?Themes.Current.Text:(active?"#FFFFFF":"#BDCDDF"))});
                labels.Children.Add(new TextBlock{Text="屏幕 "+devices+"  本地 "+(report.PopulationConflict?"待核对":report.Population.HasValue?report.Population.ToString():"—"),FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=UI.Ink(light?Themes.Current.Sub:"#ABC0D4")});
                content.Children.Add(labels);
                content.Children.Add(new TextBlock{Text=value,FontSize=failed?13:22,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,9,0),Foreground=UI.Ink(color)});
                var tile=new Border{Height=45,Background=UI.Ink(active?(hot?(light?"#FEE2E2":"#392533"):Themes.Current.Active):Themes.Current.Raised),CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(2,0,0,0),BorderBrush=UI.Ink(active?color:Themes.Current.Line),Child=content};
                var button=new Button{Tag=key,Height=45,Padding=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent,Margin=new Thickness(2,0,2,0),Content=tile,
                    ToolTip=key+"  非友善 "+value+"\n"+String.Join("\n",group.Select(a=>a.Label+"  "+a.Locator.Source(a.Zone.Location)+"  "+a.Card.Get<TextBlock>("Info").Text))};
                button.SizeChanged+=(sender,args)=>tile.Width=Math.Max(1,args.NewSize.Width);
                button.Click+=delegate{Pick(key);};
                strip.Children.Add(button);
            }
        }
        internal int CheckGroupSpikes(string key,int population,long? nowMs=null)
        {
            var star=Tactical==null?null:Tactical.Map.Find(key);
            bool isHork=star!=null && star.Id==ChannelIntel.HorkkisenId;
            if(!config.SpikeAlert && !isHork)return 0;
            bool excluded=IsExcludedSystem(key);
            int limit=isHork?3:(excluded?config.ExcludedSpikeThreshold:config.SpikeThreshold);
            long now=nowMs??watch.ElapsedMilliseconds;
            int delta=Spikes.Check(key,population,now,limit);
            if(delta>0){
                if(star!=null)Tactical.NoteAreaWarning(star,DateTime.UtcNow);
                if(isHork){
                    string title="霍尔吉森 隐投队伍加人 (+"+delta+" → "+population+" 人)";
                    string detail=title+" 本地人数突增，请关注隐投集结/出发动向";
                    var banner=Main.Get<Border>("HorkBanner");
                    banner.Tag="local/"+now;
                    Main.Get<TextBlock>("HorkText").Text=detail;
                    banner.Visibility=Visibility.Visible;
                    NotifyHorkkisen(title,detail,now);
                }else NotifyMassEntry(key,delta,population,excluded,now);
            }
            return delta;
        }
        internal void RefreshReport()
        {
            var enabled=Areas.Where(a=>a.Zone.Enabled).ToList();
            foreach(var area in Areas)
            {
                var z=area.Zone;var place=z.Location;
                var title=area.Card.Get<TextBlock>("Title");
                string sys=area.Locator.Value(place);
                bool fromLog=sys=="" && area.ClientSystem!="" && (place==null || place.Box==null);
                if(fromLog)sys=area.ClientSystem;
                title.Text=sys==""?"待定位":sys;
                title.ToolTip=(fromLog?"角色本地日志":area.Locator.Source(place))+"  "+z.Device+"   "+z.Width+" × "+z.Height+"   ("+z.X+", "+z.Y+")\n"+
                    (place==null?"点击「设星系」配置定位":place.Pilot+" "+area.Locator.Esi.Error+" "+area.Locator.ScreenError);
            }
            var groups=enabled.GroupBy(GroupKey,StringComparer.OrdinalIgnoreCase).ToList();
            choices=groups.Select(g=>g.Key).ToList();
            // Select an entire matching roster, never substitute a different system in its text.
            if(selectClient){
                var box=Main.Get<TextBox>("Message");
                var match=enabled.FirstOrDefault(a=>a.Source==lastClient && a.Live!=null && !a.Failed);
                if(match==null){
                    var at=FocusLocation();
                    if(at!=null)match=enabled.FirstOrDefault(a=>Tactical.Map.Find(GroupKey(a))==at);
                }
                if(match!=null){
                    if(box.IsReadOnly || (box.Text==originalMessage && !box.IsKeyboardFocusWithin))pinnedArea=match.Zone.Id;
                    selectClient=false;
                }
            }
            var anchor=enabled.FirstOrDefault(a=>a.Zone.Id==pinnedArea);
            if(anchor!=null)selected=choices.First(k=>String.Equals(k,GroupKey(anchor),StringComparison.OrdinalIgnoreCase));
            else {selected=choices.FirstOrDefault()??"";pinnedArea=enabled.Count>0?enabled[0].Zone.Id:0;}
            var group=groups.FirstOrDefault(g=>g.Key==selected);
            var views=group==null?new List<RegionView>():group.ToList();
            bool located=selected!="" && !selected.StartsWith("#");
            bool available=views.Any(a=>a.Live!=null);
            var summaries=groups.ToDictionary(g=>g.Key,g=>Summarize(g.Key,g.ToList()));
            if(running){
                foreach(var grp in groups){
                    var rep=summaries[grp.Key];
                    if(rep.PopulationConflict || !rep.Population.HasValue || grp.Any(a=>a.Failed || a.Paused!="")){
                        Spikes.Reset(grp.Key);continue;
                    }
                    CheckGroupSpikes(grp.Key,rep.Population.Value);
                }
            }
            current=group==null?new Report{Incomplete=true}:summaries[selected];
            ShowGroups(groups,summaries);
            bool waitingForNames=views.Count>1 && current.Members.Any(c=>c.Name==null);
            string titleText=located?selected:selected==""?"未选择区域":selected+" 未定位";
            Main.Get<TextBlock>("SystemName").Text=titleText;
            var setPlace=Main.Get<Button>("SetPlace");
            setPlace.Visibility=views.Count>0?Visibility.Visible:Visibility.Collapsed;
            setPlace.Content=located?"更改星系":"设置星系";
            setPlace.Background=UI.Ink(located?Themes.Current.Raised:Themes.Current.Active);
            setPlace.BorderBrush=UI.Ink(located?Themes.Current.Line:Themes.Current.Accent);
            setPlace.Foreground=UI.Ink(located?Themes.Current.Dim:Themes.Current.AccentSoft);
            Main.Get<Button>("Prev").IsEnabled=Main.Get<Button>("Next").IsEnabled=choices.Count>1;
            string hint=views.Count==0?"无图标按本人排除":
                String.Join("  ",views.Select(a=>"#"+a.Zone.Id+" "+a.Locator.Source(a.Zone.Location)))+
                (choices.Count>1?"    "+(choices.IndexOf(selected)+1)+" / "+choices.Count:"");
            var caption=Main.Get<TextBlock>("RosterHint");
            var self=views.Where(a=>a.Live!=null).SelectMany(a=>a.Live.Rows.Where(r=>r.Kind==Relation.Self)).ToList();
            var paused=views.FirstOrDefault(a=>a.Paused!="");
            caption.Text=paused!=null?"选区暂缓":views.Any(a=>a.Failed)?"检查选区":views.Any(a=>a.Live!=null && a.Live.SelfCount>1)?"检查图标列":
                self.Count==0?hint:"本人  "+(names.Name(self[0].Signature)??"已排除");
            caption.ToolTip=hint+"\n无图标行按本人排除，请确保完整框入图标列。";
            var pop=Main.Get<TextBlock>("Population");
            pop.Text="本地 "+(current.PopulationConflict?"待核对":current.Population.HasValue?current.Population.ToString():"—");
            pop.ToolTip=current.PopulationConflict?"同星系选区读到的人数不同，暂不采用。":"小人头图标旁的总人数。未读出时显示 —，可在校准中手动框选数字。";
            Main.Get<TextBlock>("Total").Text="非友善 "+(available?current.Members.Count.ToString():"—");
            Main.Get<TextBlock>("Hostiles").Text="红橙  "+(available?current.Enemies.ToString():"—");
            Main.Get<TextBlock>("Others").Text="白黄  "+(available?(current.Members.Count-current.Enemies).ToString():"—");
            var empty=Main.Get<TextBlock>("RosterEmpty");
            empty.Visibility=current.Members.Count==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=paused!=null?paused.Paused+"，可见后自动恢复":available?"当前可见名单中没有非友善角色":views.Any(a=>a.Failed)?"未读到名单，请检查选区":"监控开始后，这里会显示非友善角色名";
            string display=String.Join("|",current.Members.Select(c=>c.Source+c.Label+c.Display));
            if(lastDisplay!=display){Main.Get<ListBox>("Roster").ItemsSource=current.Members;lastDisplay=display;}
            string preview=current.Message;
            if(preview=="")preview=views.Count==0?"请先框选并启用本地名单":views.Any(a=>a.Failed)?views.First(a=>a.Failed).Card.Get<TextBlock>("Info").Text:!located?"点击上方「设置星系」配置地名":!available?"等待有效名单":waitingForNames?"正在识别名字并跨区去重":current.Incomplete?"等待名单稳定或恢复识别":
                current.Members.Count==0?"当前无需预警":"等待识别至少一个角色名";
            var editor=Main.Get<TextBox>("Message");
            editor.IsReadOnly=current.Message=="" || !Fresh();
            if(originalMessage!=preview || editor.IsReadOnly){
                originalMessage=preview;
                if(editor.Text!=preview)editor.Text=preview;
                editor.IsUndoEnabled=false;editor.IsUndoEnabled=true;
            }
            MessageState();
            Main.Get<Button>("CopyNames").IsEnabled=Main.Get<Button>("UseNames").IsEnabled=Fresh() && current.Names.Length>0;
            if(watch.ElapsedMilliseconds>=feedbackUntil)
            {
                var note=Main.Get<TextBlock>("Feedback");
                note.Text=views.Count==0?"仅统计屏幕可见的名单":names.Error!=""?"英语 OCR 不可用，请检查语言包":current.Members.Count>current.Names.Length?
                    "部分名字未读出，人数仍包含这些行":"仅复制文本，粘贴前请核对地名和角色名";
                note.ToolTip=names.Error==""?note.Text:names.Error;
            }
        }

        internal string DefaultLocationSystem(Place draft)
        {
            var client=FocusLocation();
            if(client!=null)return client.Name;
            if(lastClient!=IntPtr.Zero)return draft==null?"":(draft.Manual??"");
            var focused=Tactical==null?null:(Tactical.LastFocusedStar??Tactical.Chart.Selected??Tactical.Chart.Home);
            if(focused!=null && !String.IsNullOrWhiteSpace(focused.Name))return focused.Name;
            return draft==null?"":(draft.Manual??"");
        }

        async void ConfigurePlace(RegionView area)
        {
            if(editing)return;
            if(area.Locator.Esi.Busy){Log("正在更新位置，请稍后打开星系设置。",false);return;}
            editing=true;timer.Stop();CloseEdges();Main.Hide();
            var cancel=new CancellationTokenSource();
            try
            {
                await Task.Delay(180);
                var draft=(area.Zone.Location??new Place()).Copy();
                var d=UI.Read<Window>("Location.xaml");
                d.Resources=Main.Resources;d.WindowStartupLocation=WindowStartupLocation.CenterScreen;
                d.MaxHeight=Math.Max(420,SystemParameters.WorkArea.Height-25);
                d.Get<TextBlock>("Heading").Text=area.Label+" 星系定位";
                var client=d.Get<TextBox>("Client");
                var manual=d.Get<TextBox>("Manual");
                var note=d.Get<TextBlock>("Note");
                var save=d.Get<Button>("Save");
                var connect=d.Get<Button>("Connect");
                client.Text=draft.HasEsi()?draft.Client:config.ClientId;
                string defaultSystem=DefaultLocationSystem(draft);
                manual.Text=defaultSystem;
                d.Get<TextBox>("Callback").Text=EsiLocation.Callback;
                var location=new Locator();
                bool esiDisabled=EsiLocation.EsiTrackingDisabled;
                if(esiDisabled){
                    client.IsEnabled=false;connect.IsEnabled=false;connect.Content="已停用";
                    d.Get<Button>("Portal").IsEnabled=false;
                }
                string error=area.Locator.ScreenError;
                if(!esiDisabled)error=(area.Locator.Esi.Error+" "+error).Trim();
                if(error.Trim()!="")note.Text="上次定位提示  "+error.Trim();
                else if(defaultSystem!="" && !String.Equals(defaultSystem,draft.Manual,StringComparison.OrdinalIgnoreCase))
                    note.Text=(String.IsNullOrWhiteSpace(draft.Manual)?"":"原设定 "+draft.Manual+"  ")+(lastClient!=IntPtr.Zero?"上次聚焦的游戏客户端：":"上次聚焦的星图位置：")+defaultSystem;
                Action update=()=>{
                    d.Get<TextBlock>("Pilot").Text=esiDisabled?(draft.HasEsi()?"旧绑定："+draft.Pilot:"没有已绑定的角色"):
                        (draft.HasEsi()?"已绑定 "+draft.Pilot:"尚未授权，可直接框选或手填");
                    d.Get<Button>("Forget").IsEnabled=draft.HasEsi();
                    d.Get<TextBlock>("Box").Text=draft.Box==null?"尚未框选":draft.Box.Width+" × "+draft.Box.Height+" px";
                    d.Get<Button>("ClearBox").IsEnabled=draft.Box!=null;
                    manual.IsEnabled=(esiDisabled || !draft.HasEsi()) && draft.Box==null;
                };
                update();
                d.Get<Button>("Portal").Click+=delegate{if(!esiDisabled)Browse("https://developers.eveonline.com/applications");};
                d.Get<Button>("Forget").Click+=delegate{draft.Forget();location=new Locator();update();};
                d.Get<Button>("ClearBox").Click+=delegate{draft.Box=null;update();};
                d.Get<Button>("Select").Click+=async delegate{
                    if(!ConfirmLocalRisk(d))return;
                    d.Opacity=0;d.IsHitTestVisible=false;save.IsEnabled=false;
                    try
                    {
                        await Task.Delay(160);
                        using(var picker=new Picker(false,new Zone[0]))
                        {
                            picker.ShowDialog();
                            if(picker.Result==null)return;
                            var box=picker.Result[0];draft.Box=box;update();
                            await Task.Delay(200);
                            using(var bmp=Reader.Capture(box))
                            {
                                d.Opacity=1;
                                string name=await Task.Run(()=>Place.Clean(NameOcr.Recognize(new[]{bmp})[0]));
                                note.Text=name==""?"未读出星系，请重新框选。":"识别结果为 "+name+"，请核对。";
                            }
                        }
                    }
                    catch(Exception ex){note.Text=ex.GetBaseException().Message;}
                    finally{d.Opacity=1;d.IsHitTestVisible=true;save.IsEnabled=true;d.Activate();}
                };
                connect.Click+=async delegate{
                    if(esiDisabled){note.Text="ESI 登录追踪功能当前已停用。";return;}
                    save.IsEnabled=connect.IsEnabled=d.Get<Button>("Select").IsEnabled=client.IsEnabled=false;
                    d.Get<Button>("Forget").IsEnabled=false;
                    note.Text="请在浏览器登录 EVE 并授权位置权限。";
                    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token))
                    {
                        timeout.CancelAfter(TimeSpan.FromMinutes(3));
                        try
                        {
                            var auth=new EsiLocation();
                            await auth.Connect(draft,client.Text.Trim(),timeout.Token);
                            location.Esi=auth;note.Text="授权完成，请保存。";
                        }
                        catch(Exception ex){note.Text=timeout.IsCancellationRequested?"授权已取消或超时":ex.GetBaseException().Message;}
                        finally{save.IsEnabled=connect.IsEnabled=d.Get<Button>("Select").IsEnabled=client.IsEnabled=true;update();}
                    }
                };
                save.Click+=delegate{
                    string raw=manual.Text.Trim();
                    var resolved=raw!="" && Tactical!=null?Tactical.Map.Find(raw):null;
                    draft.Manual=resolved!=null?resolved.Name:Place.Clean(raw);
                    if(manual.IsEnabled && raw!="" && draft.Manual==""){note.Text="请输入已知的中英文星系名，例如 Jita 或 4-HWWF";return;}
                    if(esiDisabled && draft.HasEsi())draft.Forget();
                    d.DialogResult=true;
                };
                if(d.ShowDialog()==true)
                {
                    area.Zone.Location=draft;area.Locator=location;
                    if(draft.HasEsi())config.ClientId=draft.Client;
                    pinnedArea=area.Zone.Id;selected=GroupKey(area);Save();
                    Log(area.Label+" 星系设置已保存。",false);
                }
            }
            catch(Exception ex){Log("星系设置失败 "+ex.Message,true);}
            finally
            {
                cancel.Cancel();cancel.Dispose();
                editing=false;
                if(!exiting){Main.Show();Main.Activate();ResetIntel();if(running)timer.Start();}
            }
        }
    }
}
