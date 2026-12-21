using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

namespace LocalWatch
{
    static partial class Updater
    {
        static readonly Regex versionShape=new Regex(@"^([0-9]+)\.([0-9]+)\.([0-9]+)(?:\.([0-9]+))?(?:-beta\.?(?<beta>[0-9]+))?$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        public const string RepoApi="https://api.github.com/repos/gcasdfghjkl/VIT/releases/latest";
        public const string ReleasesPage="https://github.com/gcasdfghjkl/VIT/releases";
        public const string ReleasesPageUrl=ReleasesPage;
        static Updater(){NetConfig.Init();}
        public sealed class ReleaseInfo
        {
            public string Version,Tag,Url;
            public bool IsNewer;
            internal string ArchiveDigest,ChecksumDigest;
        }
        public static string CurrentVersion
        {
            get{
                var attr=Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute),false)
                    .OfType<AssemblyInformationalVersionAttribute>().FirstOrDefault();
                return attr!=null && !String.IsNullOrWhiteSpace(attr.InformationalVersion)?attr.InformationalVersion.Trim():"3.0.1-beta.2";
            }
        }
        static int[] ParseParts(string ver,out bool isBeta,out int betaNum)
        {
            isBeta=false;betaNum=0;
            string s=(ver??"").Trim().TrimStart('v','V');
            var m=versionShape.Match(s);
            if(!m.Success)return null;
            var parts=new int[4]; // Legacy three-part releases have revision zero.
            for(int i=0;i<parts.Length;i++){
                var part=m.Groups[i+1];
                if(part.Success && !Int32.TryParse(part.Value,out parts[i]))return null;
            }
            isBeta=m.Groups["beta"].Success;
            if(isBeta && !Int32.TryParse(m.Groups["beta"].Value,out betaNum))return null;
            return parts;
        }
        public static int CompareVersions(string a,string b)
        {
            bool ba,bb;int na,nb;
            var pa=ParseParts(a,out ba,out na);
            var pb=ParseParts(b,out bb,out nb);
            if(pa==null && pb==null)return 0;
            if(pa==null)return -1;
            if(pb==null)return 1;
            for(int i=0;i<pa.Length;i++)if(pa[i]!=pb[i])return pa[i].CompareTo(pb[i]);
            if(ba!=bb)return ba?-1:1; // stable > beta of the same numeric version
            return na.CompareTo(nb);
        }
        public static ReleaseInfo ParseLatest(string json,string currentVersion)
        {
            if(String.IsNullOrWhiteSpace(json))return null;
            var items=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(json);
            if(items==null)return null;
            bool betaChannel=versionShape.Match((currentVersion??"").Trim().TrimStart('v','V')).Groups["beta"].Success;
            ReleaseInfo best=null;
            foreach(var row in items){
                if(row==null)continue;
                object draftObj;
                if(row.TryGetValue("draft",out draftObj) && draftObj is bool && (bool)draftObj)continue;
                object tagObj;
                if(!row.TryGetValue("tag_name",out tagObj) || !(tagObj is string))continue;
                string tag=((string)tagObj).Trim();
                string ver=tag.TrimStart('v','V');
                object preview;
                if(!betaChannel && ((row.TryGetValue("prerelease",out preview) && true.Equals(preview)) ||
                    versionShape.Match(ver).Groups["beta"].Success))continue;
                if(CompareVersions(ver,currentVersion)<=0)continue;
                if(best==null || CompareVersions(ver,best.Version)>0){
                    best=new ReleaseInfo{Version=ver,Tag=tag,Url=ReleasesPage+"/tag/"+tag,IsNewer=true};
                }
            }
            return best;
        }
    }

    static class Brand
    {
        public const string Title="Vale Intel Tool";
        public const string Agent="ValeIntelTool/3.0.1-beta.2";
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
        internal static double WindowExtent(double saved,double fallback,double minimum,double work)
        {
            return Math.Max(minimum,Math.Min(saved>0 && !Double.IsInfinity(saved)?saved:fallback,work-8));
        }
        void SetupWindowSize()
        {
            var work=SystemParameters.WorkArea;
            Main.Width=WindowExtent(config.WindowWidth,1618,Main.MinWidth,work.Width);
            Main.Height=WindowExtent(config.WindowHeight,960,Main.MinHeight,work.Height);
            restoreState=config.WindowMaximized?WindowState.Maximized:WindowState.Normal;
            Main.WindowState=restoreState;
            Action updateState=delegate{
                if(Main.WindowState!=WindowState.Minimized)restoreState=Main.WindowState;
                config.WindowMaximized=restoreState==WindowState.Maximized;
                var maxBtn=Main.Get<Button>("WinMax");
                maxBtn.Content=config.WindowMaximized?"\uE923":"\uE922";
                maxBtn.ToolTip=config.WindowMaximized?"向下还原":"最大化";
            };
            updateState();
            Main.StateChanged+=delegate{updateState();};
            // RestoreBounds is available only while the native window still exists.
            Main.Closing+=delegate{RememberWindowSize();};
        }
        internal void RememberWindowSize()
        {
            var bounds=Main.RestoreBounds;
            config.WindowWidth=bounds.IsEmpty?Main.Width:bounds.Width;
            config.WindowHeight=bounds.IsEmpty?Main.Height:bounds.Height;
        }
        internal bool HasTray {get{return tray!=null && tray.Visible;}}
        internal void SetupTray()
        {
            try{
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("VIT.ico"))
                    trayIcon=new System.Drawing.Icon(stream,32,32);
                trayMenu=new Forms.ContextMenuStrip();
                trayMenu.Items.Add("打开 Vale Intel Tool",null,delegate{RestoreMain();});
                var mute=trayMenu.Items.Add("静音",null,delegate{Mute();});
                var history=trayMenu.Items.Add("事件记录",null,delegate{SetHistory(!config.ShowHistory);});
                trayMenu.Items.Add(new Forms.ToolStripSeparator());
                var quit=trayMenu.Items.Add("退出 VIT",null,delegate{if(!editing&&Main.IsEnabled)Main.Close();});
                trayMenu.Opening+=delegate{
                    mute.Text=muted?"恢复声音":"静音";
                    history.Text=config.ShowHistory?"收起事件记录":"显示事件记录";
                    history.Enabled=quit.Enabled=!editing&&Main.IsEnabled;
                };
                tray=new Forms.NotifyIcon{Icon=trayIcon,Text="VIT Vale Intel Tool",ContextMenuStrip=trayMenu};
                tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)RestoreMain();};
                tray.Visible=true;
                Main.StateChanged+=delegate{
                    if(Main.WindowState==WindowState.Minimized && HasTray&&!editing&&!exiting)Main.Hide();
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
