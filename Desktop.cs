using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

namespace LocalWatch
{
    static class Brand
    {
        public const string Title="Vale Intel Tool";
        public const string Agent="ValeIntelTool/2.4.1-beta.3";
        public static readonly DrawingImage Mark=Load("VIT.xaml"),Wordmark=Load("Wordmark.xaml");
        static DrawingImage Load(string resource)
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
                var image=(DrawingImage)System.Windows.Markup.XamlReader.Load(stream);
                image.Freeze();return image;
            }
        }
    }
    // Only format values at the view boundary. All source times and timers remain UTC.
    static class DisplayTime
    {
        public static bool Local=true;
        public static string Zone {get{return Local?"本地":"UTC";}}
        public static DateTime Convert(DateTime utc){return Local?utc.ToLocalTime():utc;}
        public static string Clock(DateTime utc){return Convert(utc).ToString("HH:mm:ss");}
        public static string Both(DateTime utc)
        {
            string local=utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" 本地";
            string eve=utc.ToString("yyyy-MM-dd HH:mm:ss")+" UTC";
            return Local?local+"   /   "+eve:eve+"   /   "+local;
        }
    }
    partial class Dashboard
    {
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip trayMenu;
        System.Drawing.Icon trayIcon;
        WindowState restoreState=WindowState.Normal;
        internal bool HasTray {get{return tray!=null && tray.Visible;}}
        internal void SetupTray()
        {
            try{
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("VIT.ico"))
                    trayIcon=new System.Drawing.Icon(stream,32,32);
                trayMenu=new Forms.ContextMenuStrip();
                trayMenu.Items.Add("打开 Vale Intel Tool",null,delegate{RestoreMain();});
                var mute=trayMenu.Items.Add("静音",null,delegate{Mute();});
                var history=trayMenu.Items.Add("响铃记录",null,delegate{SetHistory(!config.ShowHistory);});
                trayMenu.Items.Add(new Forms.ToolStripSeparator());
                var quit=trayMenu.Items.Add("退出 VIT",null,delegate{if(!editing&&Main.IsEnabled)Main.Close();});
                trayMenu.Opening+=delegate{
                    mute.Text=muted?"恢复声音":"静音";
                    history.Text=config.ShowHistory?"收起响铃记录":"显示响铃记录";
                    history.Enabled=quit.Enabled=!editing&&Main.IsEnabled;
                };
                tray=new Forms.NotifyIcon{Icon=trayIcon,Text="VIT  ·  Vale Intel Tool",ContextMenuStrip=trayMenu};
                tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)RestoreMain();};
                tray.Visible=true;
                Main.StateChanged+=delegate{
                    if(Main.WindowState!=WindowState.Minimized)restoreState=Main.WindowState;
                    else if(HasTray&&!editing&&!exiting)Main.Hide();
                };
                Main.Closed+=delegate{RemoveTray();};
            }catch(Exception){RemoveTray();Log("无法启用系统托盘，将保留任务栏按钮。",true);}
        }
        void RemoveTray()
        {
            if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
            if(trayMenu!=null){trayMenu.Dispose();trayMenu=null;}
            if(trayIcon!=null){trayIcon.Dispose();trayIcon=null;}
        }
        internal void RestoreMain()
        {
            if(exiting||editing||!Main.IsEnabled)return;
            if(Main.WindowState==WindowState.Minimized)Main.WindowState=restoreState;
            if(!Main.IsVisible)Main.Show();
            Main.Activate();
        }
        internal void ToggleTime()
        {
            config.LocalTime=DisplayTime.Local=!DisplayTime.Local;
            Tactical.RefreshTime();
            if(historyWindow!=null){
                historyWindow.Get<Button>("HistoryTime").Content=DisplayTime.Zone+"  ⇄";
                historyWindow.Get<ListBox>("HistoryRows").Items.Refresh();
            }
            foreach(TextBlock line in Main.Get<StackPanel>("Log").Children){
                if(line.Tag is DateTime){
                    var stamp=(DateTime)line.Tag;
                    line.Text=DisplayTime.Clock(stamp)+line.Text.Substring(8);
                    line.ToolTip=DisplayTime.Both(stamp);
                }
            }
            Save();
        }
    }
    partial class Tactical
    {
        void UpdateClock()
        {
            var now=DateTime.UtcNow;
            Write("Clock",DisplayTime.Zone+" "+DisplayTime.Clock(now));
            Get<Button>("TimeMode").ToolTip=DisplayTime.Both(now)+"\n点击切换本地时间与 EVE 时间";
        }
        internal void RefreshTime()
        {
            UpdateClock();
            // Refresh bindings without changing the current selection or route.
            Get<ListBox>("ChannelLog").Items.Refresh();
            Get<ListBox>("Battles").Items.Refresh();
            Get<Button>("Watchlist").ToolTip=String.Join("\n",Chart.Intel.Watches.Take(8).Select(w=>w.Detail));
            Chart.InvalidateVisual();
        }
    }
}
