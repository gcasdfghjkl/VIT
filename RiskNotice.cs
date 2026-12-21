using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace LocalWatch
{
    internal static class RiskNotice
    {
        // Only the inline forms used by the embedded, approved notice.
        static readonly Regex Markup=new Regex(@"\*\*(?<bold>[^*]+)\*\*|\*(?<italic>[^*]+)\*|`(?<code>[^`]+)`|\[(?<label>[^\]]+)\]\((?<url>https://[^)\s]+)\)");

        static Hyperlink Link(string label,string url)
        {
            var link=new Hyperlink(new Run(label)){NavigateUri=new Uri(url),ToolTip=url};
            link.SetResourceReference(TextElement.ForegroundProperty,"InkInfo");
            link.RequestNavigate+=delegate(object sender,System.Windows.Navigation.RequestNavigateEventArgs e){
                e.Handled=true;
                try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(System.ComponentModel.Win32Exception){MessageBox.Show("无法打开浏览器，请手动访问：\n"+url,"VIT");}
            };
            return link;
        }

        static void AddInlines(TextBlock block,string line)
        {
            int start=0;
            foreach(Match match in Markup.Matches(line)){
                if(start<match.Index)block.Inlines.Add(new Run(line.Substring(start,match.Index-start)));
                var parts=match.Groups;
                if(parts["bold"].Success)block.Inlines.Add(new Bold(new Run(parts["bold"].Value)));
                else if(parts["italic"].Success)block.Inlines.Add(new Italic(new Run(parts["italic"].Value)));
                else if(parts["code"].Success)block.Inlines.Add(new Run(parts["code"].Value){FontFamily=new FontFamily("Consolas")});
                else block.Inlines.Add(Link(parts["label"].Value,parts["url"].Value));
                start=match.Index+match.Length;
            }
            if(start<line.Length)block.Inlines.Add(new Run(line.Substring(start)));
        }

        internal static void Populate(StackPanel body)
        {
            body.Children.Clear();
            var current=new TextBlock{Text=Updater.CurrentVersion+" 当前说明\n已移除账号绑定、Client ID、登录回调、令牌保存、私有位置和私有建筑查询。旧配置载入后不再保存这些旧授权字段。自动隐投核验默认关闭，升级保留你的总开关。未知 ID 高危舰型解析另行选择，默认关闭；开启后可能额外向 ESI 提交角色名，再向 zKillboard 提交 ID。手动查询、星系与击毁核验仍可能联网。下方为 2.9.2 风险须知定稿原文，旧账号绑定与自动核验条件仅反映当时版本，其余账号与隐私风险仍需完整阅读。",TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=23,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14)};
            current.SetResourceReference(TextBlock.ForegroundProperty,"InkWarn");body.Children.Add(current);
            using(var reader=new StreamReader(typeof(RiskNotice).Assembly.GetManifestResourceStream("risk-notice.md"))){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(String.IsNullOrWhiteSpace(line))continue;
                    int level=line.StartsWith("# ")?1:line.StartsWith("## ")?2:line.StartsWith("### ")?3:0;
                    var block=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=23,Margin=new Thickness(0,0,0,10)};
                    if(level>0){
                        line=line.Substring(level+1);
                        block.FontSize=level==1?19:level==2?17:15;
                        block.FontWeight=FontWeights.Bold;
                        block.LineHeight=block.FontSize+9;
                        block.Margin=new Thickness(0,level==1?0:level==2?14:6,0,8);
                    }else if(line.StartsWith("- "))line="•  "+line.Substring(2);
                    block.SetResourceReference(TextBlock.ForegroundProperty,level==1?"InkDanger":level==2?"AccentSoft":"TextBrush");
                    AddInlines(block,line);
                    body.Children.Add(block);
                }
            }
        }

        internal static Window Create(Window owner)
        {
            var window=new Window{Title="VIT · 风险须知",Icon=Brand.Mark,Resources=owner.Resources,ShowInTaskbar=false,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,UseLayoutRounding=true,
                Width=Math.Min(760,SystemParameters.WorkArea.Width-24),Height=Math.Min(720,SystemParameters.WorkArea.Height-24),
                MinWidth=400,MinHeight=300};
            if(owner.IsVisible)window.Owner=owner;
            window.SetResourceReference(Control.BackgroundProperty,"CardBg");
            window.SetResourceReference(Control.FontFamilyProperty,"UiFont");
            var dock=new DockPanel{Margin=new Thickness(22,18,16,16)};
            var close=new Button{Content="关闭",IsCancel=true,Width=96,Height=34,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,6,0)};
            DockPanel.SetDock(close,Dock.Bottom);
            dock.Children.Add(close);
            var body=new StackPanel{Margin=new Thickness(0,0,12,0)};
            Populate(body);
            dock.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
            window.Content=dock;
            return window;
        }

        internal static void Show(Window owner){Create(owner).ShowDialog();}
    }
}
