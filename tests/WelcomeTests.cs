using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        const string ExpectedSupport="请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology";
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
            var badge=(Border)title.Children[title.Children.IndexOf(min)-1];
            var label=new System.Text.StringBuilder();CollectText(badge,label);
            Check(badge.ActualHeight>15 && label.ToString().Contains("1134050509") && !badge.IsHitTestVisible,"feedback beside minimize preserves caption dragging");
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
            book.Search.Text="CYNO";Check(book.Contents.Items.Count>0 && book.Contents.Items.Count<20,"search manual");
            book.Search.Clear();Render(book,"manual");book.Close();
            Check(guide.Get<Image>("WelcomeLogo").Source!=null && guide.Get<TextBlock>("WelcomeVersion").Text==ExpectedVersion && Updater.CurrentVersion==ExpectedVersion,"welcome branding and release version");
            Check(guide.Get<TextBlock>("WelcomeAuthor").Text=="冬玥喵" && guide.Get<TextBlock>("WelcomeGameId").Text=="black meow cat","welcome author and game ID");
            Check(guide.Get<Button>("WelcomeSmtLink")!=null && guide.Get<Button>("WelcomePolicyLink")!=null && guide.Get<Button>("AcceptWelcome")!=null,"welcome links and acceptance");
            Render(guide,"first-run");
            var output=new System.Text.StringBuilder();
            CollectText((DependencyObject)guide.Content,output);
            Check(output.ToString().Contains("反馈群 1134050509"),"welcome feedback group");
            Check(output.ToString().Contains(Dashboard.SourceWarning),"welcome identifies trusted sources");
            string text=output.ToString();
            foreach(string phrase in new[]{"账号合规与风险提示","自行评估并承担账号使用风险","本工具选区截图只在内存中处理，不保存或上传。","角色查询和威胁分析仅提交上面列出的名字或角色 ID。",
                "使用 ESI 定位时，角色名与角色 ID、手填星系名、框选坐标和 Client ID 可能写入配置，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。",
                "LocalThreat","可分享","GitHub","跳桥授权","请不要分享配置文件。","没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。","SMT"})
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
                Check(panel.Children.OfType<ScrollViewer>().Single().ScrollableHeight<1,"all changes, contact and risk fit at default size");
                var body=new System.Text.StringBuilder();CollectText((DependencyObject)win.Content,body);
                Check((string)win.Tag==Updater.CurrentVersion && body.ToString().Contains(Updater.CurrentVersion),"release guide must match this build");
                foreach(string phrase in new[]{ExpectedSupport,Dashboard.SourceWarning,"特别关注","重启更新","账号风险","反馈群 1134050509","使用感受","反馈 BUG"})Check(body.ToString().Contains(phrase),"update guide: "+phrase);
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
                aboutWin.Get<Button>("OpenSmt")!=null && aboutWin.Get<Button>("OpenWelcome")!=null,"About version, credit and guide links");
            Check(aboutWin.Get<TextBlock>("AboutAuthor").Text=="冬玥喵" && aboutWin.Get<TextBlock>("AboutGameId").Text=="black meow cat","About dialog shows author and game ID");
            Render(aboutWin,"about");
            var aboutText=new System.Text.StringBuilder();CollectText((DependencyObject)aboutWin.Content,aboutText);
            Check(aboutText.ToString().Contains("反馈群 1134050509"),"about feedback group");
            Check(aboutText.ToString().Contains(Dashboard.SourceWarning) && aboutWin.Get<Button>("UpdateAction").IsEnabled,"about update controls and source warning");
            Check(aboutWin.Get<Button>("OpenChanges")!=null && aboutText.ToString().Contains(ExpectedSupport),"About links to release notes and displays the exact contact");
        }
    }
}
