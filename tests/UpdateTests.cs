using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    partial class Tests
    {
        static void UpdateChecks(Universe atlas)
        {
            var settings=new Settings();
            var board=new Dashboard(settings,false,atlas);
            var about=board.CreateAboutDialog();
            var action=about.Get<Button>("UpdateAction");
            var badge=board.Main.Get<Button>("UpdateBadge");
            Func<bool> groupVisible=()=>badge.Visibility==Visibility.Visible && ((string)badge.Content).Contains("反馈群 1134050509");
            Check(groupVisible() && badge.IsEnabled && ((string)badge.Content).Contains("检查更新"),"idle badge offers check alongside feedback group");
            var release=new Updater.ReleaseInfo{IsNewer=true,Tag="v99.0.0",Version="99.0.0"};
            int checks=0;
            Func<Task<Updater.ReleaseInfo>> check=()=>{checks++;return Task.FromResult(release);};
            board.PrepareUpdate(check,null).GetAwaiter().GetResult();
            Check(checks==0,"no update network before acceptance");
            settings.FirstRunSeen=true;
            bool checking=false,downloading=false;
            board.PrepareUpdate(()=>{checking=groupVisible() && !badge.IsEnabled && !action.IsEnabled;throw new IOException("HTTP 403 匿名请求已限流");},null).GetAwaiter().GetResult();
            Check(checking && groupVisible() && badge.IsEnabled && badge.ToolTip.ToString().Contains("HTTP 403 匿名请求已限流") && action.Content.ToString()=="重试","check failure shows cause, group and retry");
            board.PrepareUpdate(()=>Task.FromResult<Updater.ReleaseInfo>(null),null).GetAwaiter().GetResult();
            Check(groupVisible() && badge.IsEnabled && ((string)badge.Content).Contains("最新") && about.Get<TextBlock>("AboutUpdate").Text.Contains("最新"),"no release is distinct from offline");
            board.PrepareUpdate(check,(r,p,t)=>{downloading=groupVisible() && !badge.IsEnabled && !action.IsEnabled;throw new InvalidDataException("SHA-256");}).GetAwaiter().GetResult();
            Check(downloading && groupVisible() && action.Content.ToString()=="重试" && badge.ToolTip.ToString().Contains("SHA-256") && badge.ToolTip.ToString().Contains(Dashboard.SourceWarning),"bad archive never offers install");
            board.PrepareUpdate(check,(r,p,t)=>Task.FromResult("digest")).GetAwaiter().GetResult();
            Check(groupVisible() && badge.IsEnabled && action.Content.ToString()=="重启更新" && badge.Content.ToString().Contains(release.Tag),"verified download waits for user");
            board.PrepareUpdate(check,null).GetAwaiter().GetResult();
            Check(checks==2,"no second download while pending");
            about.Close();board.Main.Close();

            string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"VIT-Rollback-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                string current=Path.Combine(dir,"VIT.exe"),candidate=UpdateInstall.Candidate(current);
                File.Copy(Assembly.GetExecutingAssembly().Location,current);
                var before=UpdateHash(File.ReadAllBytes(current));
                // Stand-in PE with a later version, never executed. Only the injected callback is called.
                string fixture=Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(),"csc.exe");
                File.Copy(fixture,candidate);
                string version=System.Diagnostics.FileVersionInfo.GetVersionInfo(candidate).ProductVersion;
                string hash=UpdateHash(File.ReadAllBytes(candidate));
                RejectUpdate<InvalidDataException>(()=>UpdateInstall.Replace(current,candidate,version,"wrong",null),"tampered candidate cannot install");
                RejectUpdate<IOException>(()=>UpdateInstall.Replace(current,candidate,version,hash,p=>{throw new IOException();}),"launch failure reported");
                Check(before==UpdateHash(File.ReadAllBytes(current)),"failed restart restores original binary");
                File.Copy(fixture,candidate);
                bool started=false;
                string backup=UpdateInstall.Replace(current,candidate,version,hash,p=>started=p==current);
                Check(started && UpdateHash(File.ReadAllBytes(backup))==before && UpdateHash(File.ReadAllBytes(current))==hash,"verified swap preserves backup");
            }finally{Directory.Delete(dir,true);}
        }
    }
}
