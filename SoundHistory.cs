using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    sealed class SoundEntry
    {
        public DateTime Time;
        public string Clock {get{return DisplayTime.Clock(Time);}}
        public string Source {get;set;}
        public string Place {get;set;}
        public string Distance {get;set;}
        public string Level {get;set;}
        public string DarkTint,LightTint;
        public string Tint {get{return Themes.Current.Light?LightTint:DarkTint;}}
        public string Cause {get;set;}
        public string Note;
        public string Detail {get{return DisplayTime.Both(Time)+"\n"+Note;}}
    }
    partial class Dashboard
    {
        internal readonly ObservableCollection<SoundEntry> History=new ObservableCollection<SoundEntry>();
        Window historyWindow;
        // Snapshot changes independently of playback quotas, mute and edge visibility.
        Dictionary<string,SoundSite> eventSites=new Dictionary<string,SoundSite>();
        internal void RecordSiteEvents(List<SoundSite> sites)
        {
            foreach(var site in sites){
                SoundSite old;eventSites.TryGetValue(site.Place,out old);
                if(site.LocalCount>(old==null?0:old.LocalCount))
                    RecordSound(3,0,true,"本地进人",site,site.Place+"    本地预警目标 "+site.LocalCount+" 人");
                var report=site.Report??site.EssAlert;
                // Dedicated channel and Horkkisen notices already own these events.
                if(report==null || report.SpecialWatch || report.Wormhole || report.KillReport)continue;
                var previous=old==null?null:old.Report??old.EssAlert;
                bool first=previous==null;
                bool confirmed=site.Confirmed.Count>0 && (first || !site.Confirmed.IsSubsetOf(old.Confirmed));
                bool suspect=site.Suspects.Count>0 && (first || !site.Suspects.IsSubsetOf(old.Suspects));
                bool increase=!first && !site.Local && !old.Local && site.Count>old.Count;
                if(!confirmed && !suspect && !increase && !first && previous.BubbleKey==report.BubbleKey && site.Facts.IsSubsetOf(old.Facts))continue;
                string cause=confirmed?"确认隐投":suspect?"疑似隐投":report.EssTheft?"ESS 预警":first?"首次":increase?"人数增加":"补充详情";
                RecordSound(config.RangeTone(site.Hops),site.Hops,false,cause,site);
            }
            eventSites=sites.ToDictionary(s=>s.Place);
        }
        internal void RecordSound(int tone,int hops,bool local,string cause,SoundSite site=null,string note=null,string source=null)
        {
            string place,detail;
            if(site!=null && note!=null){place=site.Place;detail=note;}
            else if(site!=null){
                place=site.Place;
                detail=local?place+"    本地 "+site.LocalCount+" 人":
                    (Tactical.Chart.Home==null?"未定位":Tactical.Chart.Home.Name)+" → "+place+"  "+hops+" 跳";
                detail+="\n"+cause+"  "+String.Join(" ",site.Facts.Select(x=>x.Substring(x.IndexOf('/')+1)));
                var report=site.Report??site.EssAlert;
                if(report!=null && !String.IsNullOrEmpty(report.Quantity))detail+="  数量 "+report.Quantity;
                if(site.Evidence.Count>0)detail+="\n历史标签："+String.Join("、",site.Evidence);
            }else if(local){
                var active=Areas.Where(a=>a.Zone.Enabled && a.Delay.Audible>0).ToList();
                place=String.Join(" / ",active.Select(GroupKey).Distinct());
                detail=String.Join("\n",active.Select(a=>a.Label+"    "+GroupKey(a)+"    "+a.Delay.Audible+" 人"));
            }else{
                var star=Tactical.NearestStar;
                place=star==null?"未知星系":star.Name;
                detail=(Tactical.Chart.Home==null?"未定位":Tactical.Chart.Home.Name)+" → "+place+"  "+hops+" 跳";
            }
            var now=DateTime.UtcNow;
            bool clear=cause=="解除警报";
            bool burst=cause.StartsWith("战报激增");
            bool loss=cause.StartsWith("乐子提醒");
            bool spike=cause.StartsWith("大量进人") || cause=="人数大量增长";
            History.Insert(0,new SoundEntry{Time=now,Place=place,Source=source??(burst||loss?"zKB":local?"本地":"频道"),
                Distance=loss?"全宇宙":hops<0?(burst?"外围":"—"):hops+" 跳",Level=loss?"乐子":clear?"安全":burst?"激增":spike?"进人":tone==3?"紧急":tone==2?"中档":"轻提示",Cause=cause,
                LightTint=loss?"#854D0E":clear?"#047857":burst?"#9A3412":spike||tone==3?"#B91C1C":tone==2?"#92400E":"#1D4ED8",
                DarkTint=loss?"#FFDA76":clear?"#6AE6C5":burst?"#FDBA74":spike?"#FF576B":tone==3?"#FF8493":tone==2?"#FFBA6F":"#A9D6FC",Note=detail});
            if(History.Count>200)History.RemoveAt(200);
            RefreshHistory();
        }
        void RefreshHistory()
        {
            if(historyWindow==null)return;
            historyWindow.Get<TextBlock>("Count").Text=History.Count+" 条";
            historyWindow.Get<TextBlock>("HistoryEmpty").Visibility=History.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
        internal Window PrepareHistory()
        {
            if(historyWindow!=null)return historyWindow;
            var win=UI.Read<Window>("SoundHistory.xaml");historyWindow=win;
            win.Resources=Main.Resources;win.Icon=Brand.Mark;
            var time=win.Get<Button>("HistoryTime");
            time.Content=DisplayTime.Zone+"  ⇄";time.Click+=delegate{ToggleTime();};
            win.Get<ListBox>("HistoryRows").ItemsSource=History;
            win.Get<StackPanel>("Grip").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
            win.Get<Button>("ClearHistory").Click+=delegate{History.Clear();RefreshHistory();};
            win.Get<Button>("HideHistory").Click+=delegate{SetHistory(false);};
            win.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;SetHistory(false);}};
            RefreshHistory();return win;
        }
        void SetHistory(bool show)
        {
            config.ShowHistory=show;
            Main.Get<Button>("HistoryToggle").ToolTip=show?"收起事件记录":"事件记录";
            Main.Get<Button>("HistoryToggle").Background=UI.Ink(show?Themes.Current.Active:"Transparent");
            if(show){
                bool first=historyWindow==null;
                var win=PrepareHistory();
                win.Show();
                var ptr=new WindowInteropHelper(win).Handle;
                NativeRect bounds;
                if(GetWindowRect(ptr,out bounds)){
                    var work=System.Windows.Forms.Screen.FromHandle(first?handle:ptr).WorkingArea;
                    int w=bounds.Right-bounds.Left,h=bounds.Bottom-bounds.Top;
                    var rect=new Rectangle(first?work.Right-w-20:bounds.Left,first?work.Top+65:bounds.Top,w,h);
                    var zones=config.Zones.Where(z=>z.Enabled).SelectMany(z=>new[]{z,z.Location==null?null:z.Location.Box})
                        .Where(z=>z!=null).Select(z=>z.Bounds());
                    var target=PlaceWindow(rect,work,w,h,zones);
                    SetWindowPos(ptr,IntPtr.Zero,target.X,target.Y,w,h,0x0014);
                }
            }else if(historyWindow!=null)historyWindow.Hide();
            Save();
        }
    }
}
