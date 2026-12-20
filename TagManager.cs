using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace LocalWatch
{
    sealed class MarkRow
    {
        public string Name,Label,Source;
        public bool Automatic,Pending,Ledger;
        public PilotTag Tag;
    }
    partial class Tactical
    {
        bool RememberBucket(string name,long ticks)
        {
            long previous;
            if(config.AutoBuckets.TryGetValue(name,out previous)){
                if(previous>=ticks)return false;
            }else if((Chart.GetTag(name)&PilotTag.Bucket)!=0)return false;
            config.AutoBuckets[name]=ticks;
            StorePilotTags(name,Chart.GetTag(name)|PilotTag.Bucket);
            return true;
        }
        void RemoveAutoBucket(string name)
        {
            if(!config.AutoBuckets.Remove(name))return;
            StorePilotTags(name,Chart.GetTag(name)&~PilotTag.Bucket);
        }
        internal List<MarkRow> ManagedMarks()
        {
            var rows=new List<MarkRow>();
            // One row per source and identity: removing a row cannot clear siblings.
            foreach(var p in Chart.PilotTags)foreach(var tag in PilotTagSet.Items){
                if((p.Value&tag)==0)continue;
                bool auto=tag==PilotTag.Bucket && config.AutoBuckets.ContainsKey(p.Key);
                CovertRecord r;
                string label=StarChart.TagName(tag);
                if(tag==PilotTag.Dropper && config.Covert.TryGetValue(p.Key,out r))label=r.Rank==3?"确认投子":"疑似投子";
                rows.Add(new MarkRow{Name=p.Key,Tag=tag,Label=label,Automatic=auto,Source=auto?"频道关键词 · MTU / 踢桶":"角色标记"});
            }
            foreach(var p in config.Covert){
                var r=p.Value;
                if(r.Rank<1 || (r.Manual && (Chart.GetTag(p.Key)&PilotTag.Dropper)!=0))continue;
                rows.Add(new MarkRow{Name=p.Key,Ledger=true,Tag=r.Rank==1?PilotTag.None:PilotTag.Dropper,
                    Label=r.Rank==3?"确认投子":r.Rank==2?"疑似投子":"火力",Automatic=!r.Manual,Source=r.Source});
            }
            foreach(string name in config.UnverifiedMarks)rows.Add(new MarkRow{Name=name,Pending=true,Tag=PilotTag.Dropper,Label="旧版投子",Source="早期版本未记录来源"});
            return rows.OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal void EditMark(MarkRow row,PilotTag next)
        {
            if(next!=PilotTag.None){
                if(!PilotTagSet.Items.Contains(next))return;
                bool manual=(Chart.GetTag(row.Name)&next)!=0 && !(next==PilotTag.Bucket && config.AutoBuckets.ContainsKey(row.Name));
                ApplyPilotTag(row.Name,next,!manual);
            }else if(row.Pending || row.Ledger){
                if(row.Pending)config.UnverifiedMarks.RemoveAll(n=>String.Equals(n,row.Name,StringComparison.OrdinalIgnoreCase));
                else{
                    CovertRecord record;
                    if(!config.Covert.TryGetValue(row.Name,out record) || row.Automatic==record.Manual ||
                        record.Rank<1 || (record.Rank==1)!=(row.Tag==PilotTag.None))return;
                    if(record.Rank==1)record.Firepower=false;
                    SetIdentity(row.Name,0);
                }
                board.Save();UpdateOverlay();Chart.InvalidateVisual();
            }else if((Chart.GetTag(row.Name)&row.Tag)!=0 && (row.Tag!=PilotTag.Bucket || row.Automatic==config.AutoBuckets.ContainsKey(row.Name)))
                ApplyPilotTag(row.Name,row.Tag,false);
        }
        internal void ClearAutomaticMarks()
        {
            config.AutoMarksSince=DateTime.UtcNow.Ticks;
            foreach(var name in config.AutoBuckets.Keys.ToArray())RemoveAutoBucket(name);
            foreach(var p in config.Covert.Where(p=>!p.Value.Manual)){
                p.Value.Rank=0;p.Value.Source="";p.Value.Firepower=false;
                p.Value.PairSeenTicks=0;p.Value.BeforePair=0;
                p.Value.DismissedTicks=config.AutoMarksSince;
                p.Value.ResetReview();
            }
            beforeSightings.Clear();board.Save();UpdateOverlay();Chart.InvalidateVisual();
        }
        void OpenTagManager(){CreateTagManager().ShowDialog();}
        internal Window CreateTagManager()
        {
            Func<string,Brush> ink=key=>(Brush)Window.FindResource(key);
            var dialog=new Window{
                Owner=Window.IsLoaded?Window:null,Title="管理角色标记",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Resources=Window.Resources,FontFamily=Window.FontFamily,FontSize=14,ShowInTaskbar=false,
                Background=ink("CanvasBg"),Foreground=ink("TextBrush"),
                Width=720,MinWidth=590,Height=Math.Min(580,SystemParameters.WorkArea.Height),MinHeight=370
            };
            var root=new DockPanel{Margin=new Thickness(18,16,18,14)};
            dialog.Content=root;
            Action<UIElement,Dock> dock=(element,side)=>{DockPanel.SetDock(element,side);root.Children.Add(element);};
            var tools=new DockPanel();
            dock(tools,Dock.Top);
            tools.Children.Add(new TextBlock{Text="搜索角色",Margin=new Thickness(0,0,10,0)});
            var filters=new StackPanel{Orientation=Orientation.Horizontal};
            DockPanel.SetDock(filters,Dock.Right);
            tools.Children.Add(filters);
            var search=new TextBox{Height=30,Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,10,0)};
            tools.Children.Add(search);
            var count=new TextBlock{Foreground=ink("Dim"),Margin=new Thickness(0,10,0,8)};
            dock(count,Dock.Top);

            var footer=new DockPanel{Margin=new Thickness(0,14,0,0),LastChildFill=false};
            dock(footer,Dock.Bottom);
            var clear=new Button{Foreground=ink("DangerFg"),Background=ink("DangerBg"),BorderBrush=ink("DangerLine")};
            footer.Children.Add(clear);
            var close=new Button{Content="关闭",IsCancel=true,MinWidth=72};
            DockPanel.SetDock(close,Dock.Right);
            footer.Children.Add(close);
            var edits=new WrapPanel();
            dock(edits,Dock.Bottom);
            var remove=new Button{Content="取消本条标记",Foreground=ink("InkWarn"),Margin=new Thickness(0,4,0,0)};
            var target=new TextBlock{Margin=new Thickness(0,12,0,6),TextTrimming=TextTrimming.CharacterEllipsis};
            dock(target,Dock.Bottom);

            // Project the field-based rows into bindable properties so only visible rows need controls.
            var list=new ListBox{Background=ink("CardBg"),Foreground=ink("TextBrush"),BorderBrush=ink("LineBrush")};
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            VirtualizingStackPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            var line=new FrameworkElementFactory(typeof(DockPanel));
            var label=new FrameworkElementFactory(typeof(TextBlock));
            label.SetValue(DockPanel.DockProperty,Dock.Right);
            label.SetValue(TextBlock.ForegroundProperty,ink("AccentSoft"));
            label.SetValue(FrameworkElement.MarginProperty,new Thickness(12,0,4,0));
            label.SetBinding(TextBlock.TextProperty,new Binding("Label"));
            line.AppendChild(label);
            var detail=new FrameworkElementFactory(typeof(StackPanel));
            foreach(string field in new[]{"Name","Source"}){
                var text=new FrameworkElementFactory(typeof(TextBlock));
                text.SetBinding(TextBlock.TextProperty,new Binding(field));
                text.SetBinding(FrameworkElement.ToolTipProperty,new Binding(field));
                text.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
                if(field=="Source"){
                    text.SetValue(TextBlock.ForegroundProperty,ink("Dim"));
                    text.SetValue(TextBlock.FontSizeProperty,12.0);
                }
                detail.AppendChild(text);
            }
            line.AppendChild(detail);
            list.ItemTemplate=new DataTemplate{VisualTree=line};
            list.SelectedValuePath="Row";
            root.Children.Add(list);

            int filter=0;
            string[] modes={"全部","自动","手动","待核对"};
            Action refresh=delegate{
                var selected=list.SelectedValue as MarkRow;
                var rows=ManagedMarks();
                int automatic=rows.Count(r=>r.Automatic);
                clear.Content="清除全部自动标记（"+automatic+"）";
                clear.IsEnabled=automatic>0;
                string query=search.Text.Trim();
                var visible=rows.Where(r=>(filter==0 || filter==(r.Pending?3:r.Automatic?1:2)) &&
                    r.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                    .Select(r=>new{Row=r,r.Name,r.Label,Source=(r.Pending?"待核对":r.Automatic?"自动":"手动")+
                        (String.IsNullOrWhiteSpace(r.Source)?"":"  ·  "+r.Source)}).ToList();
                list.ItemsSource=visible;
                if(selected!=null){
                    list.SelectedItem=visible.FirstOrDefault(v=>v.Row.Tag==selected.Tag && v.Row.Pending==selected.Pending && v.Row.Ledger==selected.Ledger && String.Equals(v.Name,selected.Name,StringComparison.OrdinalIgnoreCase));
                    if(list.SelectedItem==null)list.SelectedItem=visible.FirstOrDefault(v=>String.Equals(v.Name,selected.Name,StringComparison.OrdinalIgnoreCase));
                    if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
                }
                count.Text=(rows.Count==0?"暂无角色标记":visible.Count==0?"没有匹配的角色":"显示 "+visible.Count+" / "+rows.Count+" 条标记")+
                    "    ·    自动 "+automatic+"    手动 "+rows.Count(r=>!r.Pending&&!r.Automatic)+"    待核对 "+rows.Count(r=>r.Pending);
                for(int i=0;i<modes.Length;i++){
                    var button=(Button)filters.Children[i];
                    button.Background=ink(i==filter?"ActiveBg":"RaisedBg");
                    button.Foreground=ink(i==filter?"AccentSoft":"SubText");
                    button.BorderBrush=ink(i==filter?"Accent":"LineBrush");
                }
            };
            foreach(string mode in modes){
                var button=new Button{Content=mode,Margin=new Thickness(4,0,0,0)};
                button.Click+=delegate{filter=filters.Children.IndexOf(button);refresh();};
                filters.Children.Add(button);
            }
            search.TextChanged+=delegate{refresh();};
            foreach(PilotTag tag in PilotTagSet.Items){
                var option=new CheckBox{Content=StarChart.TagName(tag),Tag=tag,Margin=new Thickness(0,4,14,0),
                    ToolTip="勾选添加手动身份，取消勾选只移除该身份。自动或待核对的同项会转为手动。"};
                option.Click+=delegate{
                    var row=list.SelectedValue as MarkRow;
                    if(row==null)return;
                    EditMark(row,tag);
                    refresh();
                };
                edits.Children.Add(option);
            }
            edits.Children.Add(remove);
            remove.Click+=delegate{
                var row=list.SelectedValue as MarkRow;
                if(row==null)return;
                EditMark(row,PilotTag.None);
                list.SelectedItem=null;
                refresh();
            };
            Action selection=delegate{
                var row=list.SelectedValue as MarkRow;
                target.Text=row==null?"选中角色后，可多选手动身份或仅取消选中条目":"手动身份（可多选）："+row.Name+
                    ((row.Automatic || row.Pending) && row.Tag!=PilotTag.None?"  ·  勾选“"+StarChart.TagName(row.Tag)+"”转为手动":"");
                remove.IsEnabled=row!=null;
                remove.ToolTip=row==null?"仅取消选中条目":"仅取消本条："+row.Label;
                var manual=row==null?PilotTag.None:Chart.GetTag(row.Name);
                if(row!=null && config.AutoBuckets.ContainsKey(row.Name))manual&=~PilotTag.Bucket;
                foreach(var option in edits.Children.OfType<CheckBox>()){
                    option.IsEnabled=row!=null;
                    option.IsChecked=(manual&(PilotTag)option.Tag)!=0;
                }
            };
            list.SelectionChanged+=delegate{selection();};
            clear.Click+=delegate{
                if(MessageBox.Show(dialog,"清除全部自动标记，包括当前筛选未显示的角色？\n手动标记和特别关注不会被清除。",
                    "确认清除自动标记",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                ClearAutomaticMarks();
                refresh();
            };
            refresh();
            selection();
            dialog.Loaded+=delegate{search.Focus();};
            return dialog;
        }
    }
}
