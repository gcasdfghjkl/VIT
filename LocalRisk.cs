using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LocalWatch
{
    sealed class LocalRiskDialog : Window
    {
        internal readonly Button Accept=new Button{MinWidth=180,Height=36,IsEnabled=false};
        const int WaitMs=5000;
        internal static bool ConfirmBoth(Func<int,bool> ask){return ask(1) && ask(2);}
        internal static int Remaining(long elapsed){return (int)Math.Ceiling(Math.Max(0,WaitMs-elapsed)/1000.0);}
        internal LocalRiskDialog(Window main,int step)
        {
            Resources=main.Resources;FontFamily=main.FontFamily;Icon=Brand.Mark;
            if(main.IsVisible)Owner=main;
            Title="本地监控 · 账号风险确认  "+step+" / 2";
            WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
            ResizeMode=ResizeMode.NoResize;Width=500;SizeToContent=SizeToContent.Height;
            Background=(Brush)Resources["CardBg"];
            var body=new StackPanel{Margin=new Thickness(26,22,26,22)};
            Content=body;
            body.Children.Add(new TextBlock{Text="本地监控     /     风险确认  0"+step+"  /  02",FontSize=13,Foreground=(Brush)Resources["SubText"]});
            body.Children.Add(new TextBlock{Text=step==1?"自动读屏可能导致账号被封禁":"请确认你愿意承担账号风险",FontSize=21,
                FontWeight=FontWeights.Bold,Foreground=(Brush)Resources["InkDanger"],Margin=new Thickness(0,12,0,12)});
            body.Children.Add(new TextBlock{Text=step==1?
                "VIT 并非 CCP 官方产品。本地监控会定期截取所选的本地名单，识别人数和角色并发出预警。这类自动监控可能违反游戏规则，导致账号受限或封禁。\n\n请先查阅 EVE EULA 和 CCP 第三方开发政策。有疑虑请取消，仍可使用星图。":
                "选区截图只在内存中处理，不保存或上传。配置会保存框选坐标。仅在本机处理并不代表 CCP 允许这项功能。\n\n确认后将记住本次选择。若勾选「启动时监控」，今后启动时会自动监控已启用的选区。你可以随时停止监控。",
                TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=23,Foreground=(Brush)Resources["TextBrush"]});
            var bar=new ProgressBar{Maximum=WaitMs,Height=4,Margin=new Thickness(0,20,0,18),Foreground=(Brush)Resources["InkWarn"],Background=(Brush)Resources["WellBg"]};
            body.Children.Add(bar);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var notice=new Button{Content="风险须知全文",Height=36,Padding=new Thickness(8,0,8,0),Margin=new Thickness(0,0,10,0)};
            notice.Click+=delegate{RiskNotice.Show(this);};
            actions.Children.Add(notice);
            var cancel=new Button{Content="取消",IsCancel=true,Height=36,Width=88,Margin=new Thickness(0,0,10,0)};
            actions.Children.Add(cancel);actions.Children.Add(Accept);body.Children.Add(actions);
            var elapsed=new Stopwatch();
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
            string caption=step==1?"我已阅读，下一步":"我愿意承担风险";
            Action update=()=>{
                long ms=elapsed.ElapsedMilliseconds;
                int remaining=Remaining(ms);
                bar.Value=Math.Min(ms,WaitMs);
                Accept.Content=remaining==0?caption:caption+"（"+remaining+" 秒）";
                if(remaining==0){tick.Stop();Accept.IsEnabled=true;}
            };
            update();
            ContentRendered+=delegate{if(!elapsed.IsRunning){elapsed.Start();tick.Start();}};
            tick.Tick+=delegate{update();};
            Accept.Click+=delegate{if(elapsed.ElapsedMilliseconds>=WaitMs)DialogResult=true;};
            Closed+=delegate{tick.Stop();};
        }
    }

    partial class Dashboard
    {
        bool confirmingLocalRisk;
        bool ConfirmLocalRisk(Window owner=null)
        {
            if(config.LocalAllowed())return true;
            Main.Get<Grid>("OptionsBar").Visibility=Visibility.Visible;
            Main.Get<CheckBox>("LocalPreview").Focus();
            Log("请先在声音与预警设置中勾选「启用本地预警功能（灰度）」。",true);
            return false;
        }
        internal bool SetLocalPreview(bool enable,Func<int,bool> ask)
        {
            if(exiting || !config.FirstRunSeen || confirmingLocalRisk)return false;
            confirmingLocalRisk=true;
            try{
                if(enable && !(config.PreviewAccepted && config.LocalRiskAccepted) &&
                    (!LocalRiskDialog.ConfirmBoth(step=>!exiting && ask(step)) || exiting)){
                    if(!exiting)Log("未确认账号风险，本地监控未启动。",true);
                    return false;
                }
                if(enable)config.PreviewAccepted=config.LocalRiskAccepted=true;
                config.LocalPreview=enable;
                if(!enable){
                    if(running)Toggle();
                    else{foreach(var area in Areas)area.Clear();ResetIntel();}
                    var banner=Main.Get<Border>("HorkBanner");
                    if((banner.Tag as string??"").StartsWith("local/"))banner.Visibility=Visibility.Collapsed;
                }
                else RefreshReport();
                UpdatePreviewControls();Save();return true;
            }finally{confirmingLocalRisk=false;}
        }
        void UpdatePreviewControls()
        {
            bool allowed=config.LocalAllowed();
            Main.Get<CheckBox>("LocalPreview").IsChecked=allowed;
            Main.Get<CheckBox>("AutoMonitor").IsEnabled=allowed;
            var visibility=allowed?Visibility.Visible:Visibility.Collapsed;
            Main.Get<StackPanel>("LocalMonitorPanel").Visibility=visibility;
            Main.Get<Button>("ManageZones").Visibility=visibility;
            SetRosterSplitter(allowed);
            SetZones(allowed && !AnyZone(),false);
            Main.Get<Button>("Toggle").ToolTip="启动或停止本地名单监控";
            if(!running)SetState(allowed?"未启动":"灰度关闭","#99ABC4");
        }
    }
}
