using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    sealed class AuthorBridges
    {
        internal const string Url="https://raw.githubusercontent.com/gcasdfghjkl/VIT/main/JumpBridges.json";
        internal readonly string Text,Sha256;
        internal readonly int Count;
        internal readonly long Stamp;
        static readonly Encoding utf8=new UTF8Encoding(false,true);
        AuthorBridges(string text,string hash,int count,long stamp)
        {
            Text=text;Sha256=hash;Count=count;Stamp=stamp;
        }
        static string Normalize(string value)
        {
            return value.TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n').TrimEnd('\n')+"\n";
        }
        internal static string Hash(string text)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(utf8.GetBytes(Normalize(text)))).Replace("-","").ToLowerInvariant();
        }
        internal static AuthorBridges Embedded(Universe map)
        {
            using(var reader=new StreamReader(typeof(AuthorBridges).Assembly.GetManifestResourceStream("JumpBridges.json"),utf8))
                return Parse(map,reader.ReadToEnd());
        }
        internal static AuthorBridges Parse(Universe map,string json)
        {
            try{
                if(String.IsNullOrEmpty(json)||utf8.GetByteCount(json)>512*1024)throw new FormatException();
                var data=new JavaScriptSerializer{RecursionLimit=4}.DeserializeObject(json.TrimStart('\uFEFF')) as Dictionary<string,object>;
                if(data==null||data.Count!=4)throw new FormatException();
                var text=Normalize((string)data["text"]);
                var count=(int)data["count"];
                var digest=Hash(text);
                var utc=DateTime.ParseExact((string)data["updatedUtc"],"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal);
                if(utc.Year<2020||utc>DateTime.UtcNow.AddMinutes(5)||digest!=(string)data["sha256"]||count<1||text.Contains("\0"))throw new FormatException();
                var lines=text.Split('\n');
                if(lines.Length>6001||lines.Any(x=>x.Length>512)||lines.Count(x=>x.Split('#')[0].Trim().Length>0)!=count||Routes.Parse(map,text).Count!=count)
                    throw new FormatException();
                return new AuthorBridges(text,digest,count,utc.Ticks);
            }catch(Exception e){throw new FormatException("作者清单校验失败",e);}
        }
        internal bool Accepts(long stamp,string hash)
        {
            return Stamp>stamp||(Stamp==stamp&&Sha256==hash);
        }
        internal static bool Managed(string localHash,string savedHash,string embeddedHash)
        {
            return localHash==null||localHash==embeddedHash||(!String.IsNullOrEmpty(savedHash)&&savedHash==localHash);
        }
        internal static string LocalHash(string path)
        {
            try{
                var file=new FileInfo(path);
                if(file.Length>512*1024||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
                return Hash(utf8.GetString(File.ReadAllBytes(path)));
            }catch(FileNotFoundException){return null;}
        }
        // Recheck immediately before replacing: a player may edit the file during download or confirmation.
        internal string Install(string path,string expected)
        {
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            var backup=path+"."+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",CultureInfo.InvariantCulture)+".bak";
            try{
                File.WriteAllText(tmp,Text,utf8);
                if(LocalHash(path)!=expected)throw new IOException("本地清单已修改");
                if(expected==null){File.Move(tmp,path);return null;}
                File.Replace(tmp,path,backup);
                return Path.GetFileName(backup);
            }finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }

    static partial class BridgeSource
    {
        internal static async Task<AuthorBridges> DownloadAuthor(Universe map,CancellationToken token)
        {
            using(var request=new HttpRequestMessage(HttpMethod.Get,AuthorBridges.Url)){
                request.Headers.UserAgent.ParseAdd(Brand.Agent);
                using(var response=await client.SendAsync(request,token).ConfigureAwait(false)){
                    response.EnsureSuccessStatusCode();
                    var bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    return AuthorBridges.Parse(map,new UTF8Encoding(false,true).GetString(bytes));
                }
            }
        }
    }

    partial class Tactical
    {
        TextBlock authorLine,personalLine;
        Button chooseAuthor;
        bool authorBusy;
        long authorCheck;
        string authorStatus="等待检查";
        void AddAuthorControls(StackPanel panel,Func<string,TextBlock> label)
        {
            var controls=new DockPanel();
            var auto=new CheckBox{Content="自动更新作者清单（每 30 分钟）",IsChecked=config.AutoAuthorBridges,
                VerticalAlignment=VerticalAlignment.Center,Foreground=Window.Foreground,ToolTip=AuthorBridges.Url+"\n本地改动不会被自动替换。"};
            chooseAuthor=new Button{Content="选用作者版",ToolTip="检查更新并在确认后备份、替换 JumpBridges.txt"};
            DockPanel.SetDock(chooseAuthor,Dock.Right);controls.Children.Add(chooseAuthor);controls.Children.Add(auto);
            panel.Children.Add(controls);authorLine=label("");authorLine.FontSize=12;authorLine.Foreground=UI.Ink(Themes.Current.Info);panel.Children.Add(authorLine);
            if(!config.AutoAuthorBridges&&!authorBusy)authorStatus="已关闭自动更新";
            auto.Click+=delegate{
                config.AutoAuthorBridges=auto.IsChecked==true;board.Save();
                if(config.AutoAuthorBridges)SyncAuthor(false,true);
                else{authorStatus="已关闭自动更新";SyncStatus(bridgeStatus);}
            };
            chooseAuthor.Click+=delegate{SyncAuthor(true,true);};
        }
        async void SyncAuthor(bool manual,bool force)
        {
            if(closed||authorBusy)return;
            if(!manual&&!config.AutoAuthorBridges){authorStatus="已关闭自动更新";return;}
            if(!force&&Fresh(authorCheck,30))return;
            authorCheck=DateTime.UtcNow.Ticks;authorBusy=true;authorStatus="正在检查作者清单…";SyncStatus(bridgeStatus);
            try{
                var seed=AuthorBridges.Embedded(Map);
                AuthorBridges latest;
                string prefix="";
                try{latest=await BridgeSource.DownloadAuthor(Map,lifetime.Token);}
                catch(FormatException){throw;}
                catch(Exception){
                    // A failed check never replaces an existing list with the bundled copy.
                    if(!manual||!seed.Accepts(config.AuthorBridgeStamp,config.AuthorBridgeHash)){
                        authorStatus="网络不可用，保留本地线路";return;
                    }
                    latest=seed;prefix="离线 · 内置";
                }
                if(closed||(!manual&&!config.AutoAuthorBridges))return;
                if(!latest.Accepts(seed.Stamp,seed.Sha256)||!latest.Accepts(config.AuthorBridgeStamp,config.AuthorBridgeHash)){
                    authorStatus="作者清单版本过旧或时间冲突，保留本地线路";return;
                }
                var local=AuthorBridges.LocalHash(PersonalPath);
                string info=prefix+latest.Count+" 条 · "+new DateTime(latest.Stamp,DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+" UTC";
                string backup=null;
                if(local!=latest.Sha256){
                    var git=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".git");
                    if(!manual&&(!AuthorBridges.Managed(local,config.AuthorBridgeHash,seed.Sha256)||Directory.Exists(git)||File.Exists(git))){
                        authorStatus="保留本地修改 · 作者版 "+info;return;
                    }
                    if(manual){
                        var owner=chooseAuthor==null?null:System.Windows.Window.GetWindow(chooseAuthor);
                        if(owner==null||MessageBox.Show(owner,"选用作者版（"+info+"）？\n将替换程序目录下的 JumpBridges.txt，原文件会备份为同目录的 .bak。手动、ESI 和订阅线路不受影响。",
                            "选用作者跳桥清单",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){authorStatus="未替换本地清单";return;}
                    }
                    if(closed)return;
                    backup=latest.Install(PersonalPath,local);
                }
                if(closed)return;
                if(config.AuthorBridgeHash!=latest.Sha256||config.AuthorBridgeStamp!=latest.Stamp){
                    config.AuthorBridgeHash=latest.Sha256;config.AuthorBridgeStamp=latest.Stamp;board.Save();
                }
                string before=personal;LoadPersonal(PersonalPath);if(personal!=before)RebuildRoutes();
                authorStatus="已使用作者版 · "+info+(backup==null?"":" · 已备份 "+backup);
            }catch(FormatException){authorStatus="作者清单校验失败，保留本地线路";}
            catch(Exception){authorStatus="无法读写清单，请检查目录权限或文件编码";}
            finally{authorBusy=false;if(!closed)SyncStatus(bridgeStatus);}
        }
    }
}
