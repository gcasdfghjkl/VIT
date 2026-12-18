using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Dashboard
    {
        ManualWindow manual;
        void OpenManual()
        {
            if(manual==null){
                manual=new ManualWindow(Main);
                manual.Closed+=delegate{manual=null;};
                manual.Show();
            }else{manual.WindowState=WindowState.Normal;manual.Activate();}
            manual.Search.Focus();manual.Search.SelectAll();
        }
    }

    sealed class ManualWindow:Window
    {
        internal readonly TextBox Search=new TextBox{Height=32,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="搜索章节或正文 · Ctrl+F"};
        internal readonly ListBox Contents=new ListBox{BorderThickness=new Thickness(0),FontSize=13};
        readonly StackPanel page=new StackPanel{Margin=new Thickness(20,0,16,20)};
        readonly ScrollViewer view=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        readonly List<List<string>> sections=new List<List<string>>();
        readonly TextBlock count=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0)};
        internal ManualWindow(Window owner)
        {
            Resources=owner.Resources;Icon=Brand.Mark;Title="VIT · 使用手册";
            if(owner.IsVisible)Owner=owner;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Width=Math.Min(960,SystemParameters.WorkArea.Width-24);Height=Math.Min(720,SystemParameters.WorkArea.Height-24);
            MinWidth=560;MinHeight=340;FontSize=14;
            SetResourceReference(BackgroundProperty,"CanvasBg");SetResourceReference(ForegroundProperty,"TextBrush");
            var dock=new DockPanel{Margin=new Thickness(18)};Content=dock;
            var header=new DockPanel{Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
            var heading=new TextBlock{Text="使用手册",FontSize=21,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,18,0)};
            header.Children.Add(heading);DockPanel.SetDock(count,Dock.Right);header.Children.Add(count);
            header.Children.Add(new TextBlock{Text="搜索",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});header.Children.Add(Search);
            Contents.Width=210;Contents.SetResourceReference(BackgroundProperty,"CardBg");Contents.SetResourceReference(ForegroundProperty,"TextBrush");
            ScrollViewer.SetHorizontalScrollBarVisibility(Contents,ScrollBarVisibility.Disabled);
            dock.Children.Add(Contents);view.Content=page;dock.Children.Add(view);
            using(var input=new StreamReader(typeof(ManualWindow).Assembly.GetManifestResourceStream("HELP.md"))){
                string raw;
                while((raw=input.ReadLine())!=null){
                    var line=raw.Trim();if(line.Length==0)continue;
                    if(line.StartsWith("# "))sections.Add(new List<string>{"概览",line.Substring(2)});
                    else if(line.StartsWith("## "))sections.Add(new List<string>{line.Substring(3)});
                    else sections.Last().Add(line.StartsWith("- ")?"•  "+line.Substring(2):line);
                }
            }
            Contents.SelectionChanged+=delegate{var target=Contents.SelectedItem as ListBoxItem;if(target!=null)((TextBlock)target.Tag).BringIntoView();};
            Search.TextChanged+=delegate{Filter();};
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){Search.Focus();Search.SelectAll();e.Handled=true;}
                if(e.Key==Key.Escape){if(Search.Text.Length>0)Search.Clear();else Close();e.Handled=true;}
            };
            Filter();
        }
        void Filter()
        {
            page.Children.Clear();Contents.Items.Clear();
            string term=Search.Text.Trim();
            Func<string,bool> hit=s=>s.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
            foreach(var section in sections){
                if(!section.Any(hit))continue;
                var title=new TextBlock{Text=section[0],FontSize=18,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,10)};
                title.SetResourceReference(TextBlock.ForegroundProperty,"AccentSoft");page.Children.Add(title);
                Contents.Items.Add(new ListBoxItem{Content=new TextBlock{Text=section[0],TextWrapping=TextWrapping.Wrap},Tag=title,Padding=new Thickness(9,6,6,6)});
                foreach(string line in section.Skip(1).Where(s=>hit(section[0])||hit(s)))
                    page.Children.Add(new TextBlock{Text=line,LineHeight=23,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
            }
            count.Text=Contents.Items.Count+" 节 · 离线";
            if(Contents.Items.Count==0)page.Children.Add(new TextBlock{Text="没有匹配的内容，请更换关键词或按 Esc 清空。",TextWrapping=TextWrapping.Wrap});
            view.ScrollToTop();
        }
    }
}
