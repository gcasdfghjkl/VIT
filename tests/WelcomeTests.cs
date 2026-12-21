using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        const string ExpectedSupport="请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology";
        static void RiskNoticeChecks(Window guide)
        {
            string source;
            using(var reader=new StreamReader(typeof(RiskNotice).Assembly.GetManifestResourceStream("risk-notice.md")))source=reader.ReadToEnd();
            var expected=Regex.Replace(source,@"\[([^\]]+)\]\(https://[^)]+\)","$1").Replace("*","").Replace("`","")
                .Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
                .Select(s=>Regex.Replace(Regex.Replace(s,@"^#{1,3} ",""),"^- ","•  ")).ToArray();
            var paragraphs=guide.Get<StackPanel>("RiskNoticeBody").Children.Cast<TextBlock>().ToArray();
            var shown=paragraphs.Select(p=>new TextRange(p.ContentStart,p.ContentEnd).Text).ToArray();
            Check(shown.Length==52 && shown[0].Contains("已移除账号绑定") && shown.Skip(1).SequenceEqual(expected),"current account removal note precedes every unchanged approved risk paragraph");
            Check(paragraphs.All(p=>p.ActualHeight>0 && p.TextWrapping==TextWrapping.Wrap),"all notice paragraphs laid out and wrapped");
            var links=paragraphs.SelectMany(p=>p.Inlines.OfType<Hyperlink>()).Select(l=>l.NavigateUri.AbsoluteUri).ToArray();
            Check(links.Length==3 && links.SequenceEqual(Regex.Matches(source,@"https://[^)]+\b").Cast<Match>().Select(m=>m.Value)),"EULA, policy and Team Security hyperlinks");
            Check(shown[shown.Length-5]=="Author’s Ramblings" && !shown.Skip(shown.Length-4).Any(p=>Regex.IsMatch(p,@"[\u4e00-\u9fff]")),"author section is English only");
            var final=paragraphs.Last().Inlines.LastInline as Bold;
            Check(final!=null && final.FontWeight==FontWeights.Bold && new TextRange(final.ContentStart,final.ContentEnd).Text==
                "Your account, Your risk, Your call. If you can live with it, use it. If you can’t, don’t.","bold author sign-off");

            var dialog=RiskNotice.Create(guide);
            Render(dialog,"risk");
            var view=((DockPanel)dialog.Content).Children.OfType<ScrollViewer>().Single();
            var end=((StackPanel)view.Content).Children.OfType<TextBlock>().Last();
            view.ScrollToBottom();view.UpdateLayout();
            Render(dialog,"risk-end");
            double top=end.TranslatePoint(new System.Windows.Point(),view).Y;
            Check(view.ScrollableHeight>0 && view.ScrollableWidth<1 && top>=0 && top+end.ActualHeight<=view.ActualHeight+1 &&
                new TextRange(end.ContentStart,end.ContentEnd).Text==shown.Last(),"full risk notice scrolls to the visible final paragraph");
            dialog.Close();
        }

        static void WelcomeChecks(Dashboard board,Settings settings)
        {
            Check(!settings.FirstRunSeen && !Settings.Parse("{}").FirstRunSeen,"welcome defaults off for new and upgraded settings");
            var pending=new Settings();
            pending.Zones.Add(new Zone{Device="one",Width=168,Height=174});
            var blocked=new Dashboard(pending,true,board.Tactical.Map);
            int captures=0;
            Func<Zone,Bitmap> capture=z=>{captures++;return Sample(1);};
            blocked.CreateWelcomeDialog().Close();
            blocked.Tactical.StartServices();
            blocked.StartOnce(capture);blocked.Poll(capture);
            Check(!pending.FirstRunSeen && !blocked.Main.IsEnabled && !blocked.Tactical.ServicesRunning && captures==0,"dismissal does not accept or permit background services or capture");
            pending.FirstRunSeen=true;blocked.Poll(capture);
            Check(captures==0 && !pending.LocalRiskAccepted,"welcome is not permission for local monitoring");
            pending.FirstRunSeen=false;
            blocked.Main.Close();
            Check(LocalRiskDialog.Remaining(0)==5 && LocalRiskDialog.Remaining(4999)==1 && LocalRiskDialog.Remaining(5000)==0,"each confirmation requires a full five seconds");
            string asks="";
            Check(!LocalRiskDialog.ConfirmBoth(n=>{asks+=n;return false;}) && asks=="1","cancel first step");
            Check(!LocalRiskDialog.ConfirmBoth(n=>n==1) && LocalRiskDialog.ConfirmBoth(n=>true),"cancel second step or explicitly agree twice");
            foreach(int step in new[]{1,2}){
                var warning=new LocalRiskDialog(board.Main,step){Height=408};
                Render(warning,"local-risk-"+step);
                Check(!warning.Accept.IsEnabled && warning.Accept.Content.ToString().Contains("5 秒") && warning.Title.Contains(step+" / 2"),"warning starts locked: "+step);
                warning.Close();
            }
            Render(board.Main,"feedback-main");
            var min=board.Main.Get<Button>("WinMin");
            var title=(StackPanel)min.Parent;
            var badge=board.Main.Get<Button>("UpdateBadge");Check(title.Children[title.Children.IndexOf(min)-1]==badge && badge.ActualHeight>15 && badge.Content.ToString().Contains("1134050509") && badge.IsHitTestVisible,"combined feedback and update button");
            var image=new RenderTargetBitmap((int)title.ActualWidth,(int)title.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            image.Render(title);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create("check/feedback-card.png"))encoder.Save(file);
            var guide=board.CreateWelcomeDialog();
            Check(!guide.Get<Button>("AcceptWelcome").IsEnabled && guide.Get<Button>("AcceptWelcome").Content.ToString().Contains("5 秒"),"single welcome countdown");
            guide.Get<Button>("AcceptWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!settings.FirstRunSeen,"welcome cannot be bypassed by early activation");
            var book=new ManualWindow(board.Main);
            Check(board.Main.Get<Button>("OpenManual")!=null && book.Contents.Items.Count>=20,"embedded offline module index");
            book.Search.Text="概率隐投";Check(book.Contents.Items.Count>0 && book.Contents.Items.Count<20,"search manual");
            book.Search.Clear();Render(book,"manual");book.Close();
            Check(guide.Get<Image>("WelcomeLogo").Source!=null && guide.Get<TextBlock>("WelcomeVersion").Text==ExpectedVersion && Updater.CurrentVersion==ExpectedVersion,"welcome branding and release version");
            Check(guide.Get<TextBlock>("WelcomeAuthor").Text=="冬玥喵" && guide.Get<TextBlock>("WelcomeGameId").Text=="black meow cat","welcome author and game ID");
            Check(guide.Get<Button>("WelcomeSmtLink")!=null && guide.Get<Button>("WelcomePolicyLink")!=null && guide.Get<Button>("AcceptWelcome")!=null,"welcome links and acceptance");
            Render(guide,"first-run");
            var output=new System.Text.StringBuilder();
            CollectText((DependencyObject)guide.Content,output);
            Check(output.ToString().Contains("反馈群 1134050509"),"welcome feedback group");
            Check(output.ToString().Contains(Dashboard.SourceWarning),"welcome identifies trusted sources");
            RiskNoticeChecks(guide);
            string text=output.ToString();
            foreach(string phrase in new[]{"VIT 使用前风险须知","临时限制或永久封禁账号","多开情报汇总","启用频道情报后的自动外发","请不要分享配置文件。",
                "三步快速上手","星系定位与跳桥星图","本地名单选区监控","频道情报与战术气泡","SMT"})
                Check(text.Contains(phrase),"welcome disclosure: "+phrase);
            guide.Get<Button>("AcceptWelcome").IsEnabled=true;
            guide.Get<Button>("AcceptWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(settings.FirstRunSeen && Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(settings)).FirstRunSeen,"welcome acceptance persists");
            Check(board.SetLocalPreview(true,n=>true),"test board enables local scans explicitly");
            Check(!settings.NeedsUpdateNotice() && !new Settings().NeedsUpdateNotice(),"fresh installs see only the welcome guide");
            var old=Settings.Parse("{\"FirstRunSeen\":true,\"Sidebar\":372}");
            Check(old.NeedsUpdateNotice() && old.Sidebar==408 && Settings.Parse("{\"Sidebar\":389}").Sidebar==389,"migrate only old sidebar default and show notes to existing users");
            Check(Settings.Parse("{\"LastSeenVersion\":\"2.7.1.3\",\"Sidebar\":372}").Sidebar==372,"manual resize back to 372 survives restart");
            var upgraded=new Dashboard(old,false,board.Tactical.Map);int displayed=0;
            Action<Window> show=win=>{
                displayed++;Render(win,"changes");
                var panel=(DockPanel)((Border)win.Content).Child;
                var changesView=panel.Children.OfType<ScrollViewer>().Single();
                changesView.ScrollToBottom();changesView.UpdateLayout();
                Check(changesView.ScrollableWidth<1 && changesView.VerticalOffset>=changesView.ScrollableHeight-1 && win.Get<Button>("CloseChanges").ActualHeight>0,"long update guide scrolls to risk and contact while keeping close available");
                var body=new System.Text.StringBuilder();CollectText((DependencyObject)win.Content,body);
                Check((string)win.Tag==Updater.CurrentVersion && body.ToString().Contains(Updater.CurrentVersion),"release guide must match this build");
                foreach(string phrase in new[]{ExpectedSupport,Dashboard.SourceWarning,"启用本地预警功能（灰度）","快速预警","最近 1 小时","记忆 3 天","堵门党","疑似投子","低嫌疑","待复核","播放两遍","受害者名","请禁用游戏频道的「浅色背景」。","风险须知","账号风险","反馈群 1134050509","使用感受","反馈 BUG"})Check(body.ToString().Contains(phrase),"update guide: "+phrase);
                foreach(string term in new[]{"未知 ID 高危舰型解析默认关闭","星图气泡","4-H 伞图","战术态势","确认投子","金色角标","合并重复报点","核验队列"})Check(body.ToString().Contains(term),"update guide: "+term);
                Check(win.Get<Button>("OpenRiskNotice")!=null,"release notes link to full risk notice");
                win.Get<Button>("CloseChanges").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            upgraded.ShowChangesOnce(show);upgraded.ShowChangesOnce(show);
            Check(displayed==1 && !Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(old)).NeedsUpdateNotice(),"update notice persists and never repeats on restart");
            old.LastSeenVersion="2.7.1.1";Check(old.NeedsUpdateNotice(),"new version re-arms notice");
            old.LastSeenVersion="9.0.0";Check(!old.NeedsUpdateNotice(),"no notice on rollback");
            upgraded.Main.Close();
            bool reopened=false;
            var about=Dashboard.CreateAbout(board.Main,null,delegate{reopened=true;});
            about.Get<Button>("OpenWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reopened,"About opens guide callback");
            about.Close();
            var aboutWin=board.CreateAboutDialog();
            Check(aboutWin.Get<TextBlock>("AboutVersion").Text==ExpectedVersion && aboutWin.Get<TextBlock>("AboutInspiration").Text.Contains("SMT") &&
                aboutWin.Get<Button>("OpenSmt")!=null && aboutWin.Get<Button>("OpenWelcome")!=null && aboutWin.Get<Button>("OpenRiskNotice")!=null,"About version, credit and guide links");
            Check(aboutWin.Get<TextBlock>("AboutAuthor").Text=="冬玥喵" && aboutWin.Get<TextBlock>("AboutGameId").Text=="black meow cat","About dialog shows author and game ID");
            Render(aboutWin,"about");
            var aboutText=new System.Text.StringBuilder();CollectText((DependencyObject)aboutWin.Content,aboutText);
            Check(aboutText.ToString().Contains("反馈群 1134050509"),"about feedback group");
            Check(aboutText.ToString().Contains(Dashboard.SourceWarning) && aboutWin.Get<Button>("UpdateAction").IsEnabled,"about update controls and source warning");
            Check(aboutWin.Get<Button>("OpenChanges")!=null && aboutText.ToString().Contains(ExpectedSupport),"About links to release notes and displays the exact contact");
        }
    }
}
