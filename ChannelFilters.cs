using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Tactical
    {
        enum ChannelMode { 全部,隐投,轻拦,高价值,近距离,特别关注 }
        ChannelMode channelMode;
        TextBox channelSearch,contactSearch;
        CheckBox mergeReports;
        bool resettingChannelTools;

        internal bool ChannelFilterActive {get{return channelMode!=ChannelMode.全部 ||
            (channelSearch!=null && (!String.IsNullOrWhiteSpace(channelSearch.Text) || !String.IsNullOrWhiteSpace(contactSearch.Text)));}}

        TextBox AddChannelSearch(Grid bar,int column,string label,string help)
        {
            var box=new TextBox{Height=24,FontSize=12,Padding=new Thickness(6,0,6,0),VerticalContentAlignment=VerticalAlignment.Center,
                ToolTip=help,Margin=new Thickness(0,0,5,0),MaxLength=128};
            System.Windows.Automation.AutomationProperties.SetName(box,label);
            var prompt=new TextBlock{Text=label,FontSize=12,IsHitTestVisible=false,Margin=new Thickness(7,0,0,0)};
            prompt.SetResourceReference(TextBlock.ForegroundProperty,"Dim");
            Grid.SetColumn(box,column);Grid.SetColumn(prompt,column);
            bar.Children.Add(box);bar.Children.Add(prompt);
            box.TextChanged+=delegate{
                prompt.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                if(!resettingChannelTools)RefreshMessages();
            };
            return box;
        }

        internal void SetupChannelFilters()
        {
            if(channelSearch!=null)return;
            var tools=Get<StackPanel>("ChannelTools");
            var bar=new Grid{Margin=new Thickness(0,0,0,3)};
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            channelSearch=AddChannelSearch(bar,0,"频道","搜索频道全名或列表中的简称");
            contactSearch=AddChannelSearch(bar,1,"角色 / 星系","搜索目标、发言人、受害者或星系中英文名");
            mergeReports=new CheckBox{Content="合并",FontSize=12,Margin=new Thickness(2,0,7,0),
                ToolTip="合并同频道、同星系的重复报点，显示次数和最新一条的时间；不影响预警"};
            mergeReports.Click+=delegate{RefreshMessages();};
            var reset=new Button{Content="重置",Height=24,Padding=new Thickness(7,0,7,0),FontSize=12,ToolTip="清空搜索、分类和合并，不改变预警规则"};
            Grid.SetColumn(mergeReports,2);Grid.SetColumn(reset,3);
            bar.Children.Add(mergeReports);bar.Children.Add(reset);tools.Children.Add(bar);

            var modes=new Grid{Margin=new Thickness(0,0,0,4)};
            Action<ChannelMode> choose=mode=>{
                channelMode=mode;
                foreach(Button b in modes.Children){
                    bool active=(ChannelMode)b.Tag==mode;
                    b.SetResourceReference(Control.BackgroundProperty,active?"ActiveBg":"RaisedBg");
                    b.SetResourceReference(Control.ForegroundProperty,active?"AccentSoft":"SubText");
                    b.SetResourceReference(Control.BorderBrushProperty,active?"Accent":"SubtleLine");
                    b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
                }
            };
            foreach(ChannelMode mode in Enum.GetValues(typeof(ChannelMode))){
                string label=mode.ToString();
                var b=new Button{Tag=mode,Content=label,Height=23,FontSize=12,Padding=new Thickness(0),
                    Margin=new Thickness(modes.Children.Count==0?0:3,0,0,0)};
                if(mode==ChannelMode.近距离)b.ToolTip="距我跳数在紧急预警范围内（默认 0–2 跳），不含未知距离";
                if(mode==ChannelMode.隐投)b.ToolTip="有隐投线索或当前隐投关注的报点";
                if(mode==ChannelMode.特别关注)b.ToolTip="报点目标在特别关注名单中";
                b.Click+=delegate{choose(mode);RefreshMessages();};
                Grid.SetColumn(b,modes.Children.Count);
                modes.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(label.Length+1,GridUnitType.Star)});
                modes.Children.Add(b);
            }
            tools.Children.Add(modes);choose(ChannelMode.全部);
            reset.Click+=delegate{
                resettingChannelTools=true;
                try{channelSearch.Clear();contactSearch.Clear();mergeReports.IsChecked=false;choose(ChannelMode.全部);}
                finally{resettingChannelTools=false;}
                RefreshMessages();
            };
        }

        static bool ChannelContains(string value,string term)
        {
            return value!=null && value.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        }

        static bool ReportedTackle(Signal e)
        {
            return e.Kind=="危险" && e.HullMemoryAt==DateTime.MinValue && !String.IsNullOrEmpty(e.Hull) &&
                e.Hull.Split('/').Any(h=>Ships.Group(h.Trim())=="Interdictor");
        }

        // Operate on the final display projections only, after jump/expiry and badge stamping.
        internal List<Signal> FilterChannelRows(List<Signal> rows)
        {
            if(channelSearch==null || (!ChannelFilterActive && mergeReports.IsChecked!=true))return rows;
            string channel=channelSearch.Text.Trim(),contact=contactSearch.Text.Trim();
            var watched=channelMode==ChannelMode.隐投?
                new HashSet<string>(Chart.Intel.Watches.Select(w=>w.Latest.BubbleKey)):null;
            var found=rows.Where(e=>{
                if(channel!="" && !ChannelContains(e.Channel,channel) && !ChannelContains(e.SourceTag,channel))return false;
                if(contact!="" && !ChannelContains(e.Pilot,contact) && !ChannelContains(e.Victim,contact) &&
                    !e.Targets.Any(n=>ChannelContains(n,contact)) && (e.At==null ||
                    (!ChannelContains(e.At.Name,contact) && !ChannelContains(e.At.Zh,contact))))return false;
                switch(channelMode){
                    case ChannelMode.隐投:return e.Kind=="危险" && (!String.IsNullOrEmpty(e.WatchReason) || watched.Contains(e.BubbleKey));
                    case ChannelMode.轻拦:return ReportedTackle(e);
                    case ChannelMode.高价值:return e.HighValue;
                    case ChannelMode.近距离:return e.Jumps>=0 && e.Jumps<=config.UrgentJumps;
                    case ChannelMode.特别关注:return e.Targets.Any(config.Favorites.ContainsKey);
                    default:return true;
                }
            });
            if(mergeReports.IsChecked!=true)return found.ToList();
            // Keep distinct kill links, scans, departures and ordinary chat individually actionable.
            return found.GroupBy(e=>e.Kind!="危险" || e.At==null || e.KillReport || e.Wormhole || e.EssTheft ||
                    e.Scan!=null || e.ScanId!=null || String.IsNullOrWhiteSpace(e.Text)?(object)e:
                    new {e.Channel,e.Local,e.At,e.IsExpired,e.Inferred,e.Hull,e.Quantity,e.WatchReason,
                        Targets=String.Join("\u001f",e.Targets),Text=e.Text.Trim()})
                .Select(g=>{
                    if(g.Count()==1)return g.First();
                    var latest=g.OrderByDescending(e=>e.Time).First().Clone();
                    latest.Summary="×"+g.Count()+" · "+(latest.Summary==""?latest.Detail:latest.Summary);
                    return latest;
                }).OrderByDescending(e=>e.Time).ToList();
        }

        static ScrollViewer ChannelScroller(DependencyObject root)
        {
            var viewer=root as ScrollViewer;
            if(viewer!=null)return viewer;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                viewer=ChannelScroller(VisualTreeHelper.GetChild(root,i));
                if(viewer!=null)return viewer;
            }
            return null;
        }

        // Anchor the visible report, not the old ItemsSource. Clears and expiry must still update under the mouse.
        internal void SetChannelRows(ListBox list,Signal[] rows)
        {
            var scroll=list.IsMouseOver?ChannelScroller(list):null;
            int anchor=-1;
            if(scroll!=null && scroll.CanContentScroll && list.Items.Count!=0){
                int first=(int)scroll.VerticalOffset;
                if(first>=0 && first<list.Items.Count){
                    string key=((Signal)list.Items[first]).BubbleKey;
                    anchor=Array.FindIndex(rows,e=>e.BubbleKey==key);
                }
            }
            list.ItemsSource=rows;
            if(anchor>=0)scroll.ScrollToVerticalOffset(anchor);
        }
    }
}
