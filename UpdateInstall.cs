using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    // Keep the candidate on the same volume. ReplaceFile can rename a live Windows
    // executable; no external updater, command interpreter or elevation is needed.
    static class UpdateInstall
    {
        internal static string Candidate(string current)
        {
            return Path.Combine(Path.GetDirectoryName(current),".VIT-"+Guid.NewGuid().ToString("N")+".tmp");
        }
        internal static void Discard(string path)
        {
            if(path==null)return;
            try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static void Verify(string path,string version,string hash)
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 ||
                FileVersionInfo.GetVersionInfo(path).ProductVersion!=version)throw new InvalidDataException("程序版本不符");
            using(var input=File.OpenRead(path))using(var sha=SHA256.Create()){
                if(!String.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-",""),hash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("程序校验失败");
            }
        }
        internal static string Replace(string current,string candidate,string version,string hash,Action<string> start)
        {
            if(!Path.GetFileName(current).Equals("VIT.exe",StringComparison.OrdinalIgnoreCase) ||
                Path.GetDirectoryName(current)!=Path.GetDirectoryName(candidate) ||
                (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0 ||
                FileVersionInfo.GetVersionInfo(current).ProductVersion!=Updater.CurrentVersion ||
                Updater.CompareVersions(version,Updater.CurrentVersion)<=0)throw new InvalidOperationException("当前版本或路径已变化");
            Verify(candidate,version,hash);
            string backup=current+"."+Updater.CurrentVersion+"."+Guid.NewGuid().ToString("N")+".bak";
            try{File.Replace(candidate,current,backup);}
            catch{
                if(!File.Exists(current) && File.Exists(backup))File.Move(backup,current);
                throw;
            }
            try{
                // Verify again at the final path, holding the file against changes through launch.
                using(var locked=File.OpenRead(current)){
                    Verify(current,version,hash);
                    start(current);
                }
            }catch{
                File.Replace(backup,current,null);
                throw;
            }
            return backup;
        }
        internal static void Restart(string path)
        {
            using(var child=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)})){
                if(child==null)throw new InvalidOperationException("无法启动新版");
            }
        }
    }

    partial class Dashboard
    {
        internal const string SourceWarning="请勿下载任何他人/群提供/分享给你的VIT版本，仅使用Github Release和反馈群提供的最新版本。";
        const string GroupHelp="如无法下载，请加入反馈群 1134050509 获取最新版本。";
        enum UpdatePhase { Idle,Checking,Current,Downloading,Ready,Failed }
        UpdatePhase updatePhase;
        string candidatePath,candidateHash,updateError;
        Window updateAbout;
        readonly CancellationTokenSource updateStop=new CancellationTokenSource();
        void BindUpdateControls(Window about)
        {
            updateAbout=about;
            about.Closed+=delegate{if(updateAbout==about)updateAbout=null;};
            about.Get<Button>("UpdateAction").Click+=delegate{UpdateClicked(about);};
            RenderUpdate();
        }
        internal void ApplyUpdateInfo(Updater.ReleaseInfo info)
        {
            latestRelease=info;
            updatePhase=info!=null && info.IsNewer?UpdatePhase.Downloading:UpdatePhase.Current;
            RenderUpdate();
        }
        void RenderUpdate()
        {
            var badge=Main.Get<Button>("UpdateBadge");
            string status="当前版本 "+Updater.CurrentVersion,action="检查更新",title="检查更新";
            bool busyUpdate=updatePhase==UpdatePhase.Checking || updatePhase==UpdatePhase.Downloading;
            switch(updatePhase){
                case UpdatePhase.Checking:status="正在检查 GitHub…";title=action="检查中";break;
                case UpdatePhase.Current:status="已是最新版本 "+Updater.CurrentVersion;title="已是最新";break;
                case UpdatePhase.Downloading:title=status="正在下载 "+latestRelease.Tag;action="下载中";break;
                case UpdatePhase.Ready:status=latestRelease.Tag+" 已校验";title="重启更新 "+latestRelease.Tag;action="重启更新";break;
                case UpdatePhase.Failed:status=updateError;title="更新失败 · 重试";action="重试";break;
            }
            string hint=updatePhase==UpdatePhase.Failed?status+"。"+GroupHelp+"\n"+SourceWarning:status+(busyUpdate?"":" · 点击"+action);
            badge.Visibility=Visibility.Visible;
            badge.IsEnabled=!busyUpdate;badge.Content="反馈群 1134050509 · "+title;badge.ToolTip=hint;
            if(updateAbout==null)return;
            var label=updateAbout.Get<TextBlock>("AboutUpdate");
            label.Text=status;label.ToolTip=hint;
            var button=updateAbout.Get<Button>("UpdateAction");
            button.Content=action;button.IsEnabled=!busyUpdate;
        }
        void UpdateFailed(string reason)
        {
            updatePhase=UpdatePhase.Failed;updateError=reason;
            Log(reason+"。"+GroupHelp,true);RenderUpdate();
        }
        void StopUpdate()
        {
            updateStop.Cancel();UpdateInstall.Discard(candidatePath);
        }
        async void CheckForUpdatesAsync(Window owner=null)
        {
            await PrepareUpdate(()=>Updater.CheckWithCancellationAsync(updateStop.Token),Updater.DownloadAsync);
            if(exiting || owner==null)return;
            if(updatePhase==UpdatePhase.Current)Log("已是最新版本 "+Updater.CurrentVersion,false);
            if(updatePhase==UpdatePhase.Failed && owner.IsVisible)
                MessageBox.Show(owner,updateError+"。\n"+GroupHelp+"\n\n"+SourceWarning,"VIT 更新",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        internal async Task PrepareUpdate(Func<Task<Updater.ReleaseInfo>> check,
            Func<Updater.ReleaseInfo,string,CancellationToken,Task<string>> download)
        {
            if(exiting || !config.FirstRunSeen || updatePhase==UpdatePhase.Checking || updatePhase==UpdatePhase.Downloading || updatePhase==UpdatePhase.Ready)return;
            updatePhase=UpdatePhase.Checking;RenderUpdate();
            try{
                var release=await check();
                if(exiting)return;
                ApplyUpdateInfo(release);
                if(updatePhase!=UpdatePhase.Downloading)return;
                string path=UpdateInstall.Candidate(Assembly.GetExecutingAssembly().Location);
                string hash=await download(release,path,updateStop.Token);
                if(exiting){UpdateInstall.Discard(path);return;}
                candidateHash=hash;candidatePath=path;
                updatePhase=UpdatePhase.Ready;RenderUpdate();
                Log(release.Tag+" 已下载并校验。点击顶栏「重启更新」安装。",false);
            }catch(Exception ex){
                if(!exiting){
                    string stage=updatePhase==UpdatePhase.Checking?"检查更新失败":
                        ex is InvalidDataException?"更新包校验失败":ex is UnauthorizedAccessException?"更新目录不可写":"下载更新失败";
                    UpdateFailed(stage+"："+ex.Message.TrimEnd('。'));
                }
            }
        }
        void UpdateClicked(Window owner)
        {
            if(exiting || !interactive || !config.FirstRunSeen)return;
            if(updatePhase!=UpdatePhase.Ready){CheckForUpdatesAsync(owner);return;}
            if(MessageBox.Show(owner,"已校验 GitHub 正式版 "+latestRelease.Tag+"。现在安装并重启 VIT 吗？\n\n监控会短暂中断。保留旧版备份、设置和个人跳桥。\n\n"+SourceWarning,
                "VIT 更新",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{
                config.Save();
                UpdateInstall.Replace(Assembly.GetExecutingAssembly().Location,candidatePath,latestRelease.Version,candidateHash,UpdateInstall.Restart);
            }catch(Exception ex){
                UpdateInstall.Discard(candidatePath);candidatePath=null;
                UpdateFailed("无法安装更新："+ex.Message.TrimEnd('。'));
                MessageBox.Show(owner,updateError+"。请检查目录写入权限，或从 GitHub Release 手动更新。"+GroupHelp+"\n\n"+SourceWarning,"VIT 更新",MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            candidatePath=null;Main.Close();
        }
    }
}
