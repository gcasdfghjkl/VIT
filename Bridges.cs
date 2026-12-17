using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    static partial class BridgeSource
    {
        static readonly Regex exportHeader=new Regex(@"(?i)^from[,\t]to\r?(\n|$)",RegexOptions.Compiled);
        static readonly Regex exportLine=new Regex(@"(?m)^[ \t]*(?:\d+[ \t]+)?([^\r\n»]+?)[ \t]*»[ \t]*([^\r\n»]+?)(?:[ \t]+-[ \t]+[^\r\n]*)?\r?$",RegexOptions.Compiled);
        static BridgeSource(){NetConfig.Init();}
        // Alliance exports are independent of ESI. Never send a bearer token or follow a login redirect.
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
            MaxResponseContentBufferSize=512*1024,Timeout=TimeSpan.FromSeconds(15)};
        public static Uri ValidateUrl(string value)
        {
            Uri url;
            if(!Uri.TryCreate(value,UriKind.Absolute,out url)||url.Scheme!=Uri.UriSchemeHttps||
                url.UserInfo.Length!=0||url.IsLoopback||url.Fragment.Length!=0||value.Length>2048)
                throw new FormatException("请填写可直接下载的 HTTPS 线路表地址");
            return url;
        }
        public static async Task<string> Download(Universe map,string url,CancellationToken token)
        {
            using(var request=new HttpRequestMessage(HttpMethod.Get,ValidateUrl(url))){
                request.Headers.UserAgent.ParseAdd(Brand.Agent);
                using(var response=await client.SendAsync(request,token)){
                    if(!response.IsSuccessStatusCode)throw new InvalidOperationException("订阅返回 HTTP "+(int)response.StatusCode);
                    var body=await response.Content.ReadAsStringAsync();
                    return await Task.Run(()=>ParseFeed(map,body),token);
                }
            }
        }
        static Star Endpoint(Universe map,object item)
        {
            string value=Convert.ToString(item);
            Star star;int id;
            if(Int32.TryParse(value,out id)&&map.Stars.TryGetValue(id,out star))return star.Plotted?star:null;
            return map.Find(value);
        }
        public static string ParseFeed(Universe map,string body)
        {
            var text=(body??"").TrimStart('\uFEFF').Trim();
            if(text.Length==0||text.StartsWith("<"))throw new FormatException("订阅为空或返回了网页");
            if(text.StartsWith("[")||text.StartsWith("{")){
                object json;
                try{json=new JavaScriptSerializer{RecursionLimit=12}.DeserializeObject(text);}
                catch(Exception){throw new FormatException("订阅 JSON 无法解析");}
                var root=json as Dictionary<string,object>;
                if(root!=null)root.TryGetValue("bridges",out json);
                var items=json as object[];
                if(items==null)throw new FormatException("需要线路数组或 bridges 字段");
                var rows=new List<string>();
                if(items.Length>6000)throw new FormatException("订阅线路过多");
                foreach(var item in items){
                    var pair=item as Dictionary<string,object>;
                    if(pair==null||!pair.ContainsKey("from")||!pair.ContainsKey("to"))
                        throw new FormatException("线路缺少 from / to");
                    if(pair.ContainsKey("disabled")&&Object.Equals(pair["disabled"],true))continue;
                    var a=Endpoint(map,pair["from"]);var b=Endpoint(map,pair["to"]);
                    if(a==null||b==null)throw new FormatException("订阅含未知星系");
                    rows.Add(a.Name+" ↔ "+b.Name);
                }
                text=String.Join("\n",rows);
            }else{
                if(text.Count(c=>c=='\n')>6000||text.Split('\n').Any(line=>line.Length>512))throw new FormatException("线路行过长");
                text=exportHeader.Replace(text,"");
                text=exportLine.Replace(text,"$1 ↔ $2");
            }
            var links=Routes.Parse(map,text);
            if(links.Count==0)throw new FormatException("没有可用线路");
            return String.Join("\n",links.Select(p=>p.Item1.Name+" ↔ "+p.Item2.Name));
        }
        public static string FromStructure(Universe map,Dictionary<string,object> data)
        {
            if(!data.ContainsKey("type_id")||Convert.ToInt64(data["type_id"])!=35841)return null;
            Star from;
            if(!map.Stars.TryGetValue(Convert.ToInt32(data["solar_system_id"]),out from)||!from.Plotted)return null;
            var parts=Convert.ToString(data["name"]).Split('»');
            if(parts.Length!=2||map.Find(parts[0])!=from)return null;
            var words=parts[1].Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            for(int i=Math.Min(words.Length,4);i>0;i--){
                var to=map.Find(String.Join(" ",words.Take(i)));
                if(to!=null&&to.Plotted&&to!=from)return from.Name+" ↔ "+to.Name;
            }
            return null;
        }
    }
    partial class EsiLocation
    {
        const string BridgeScopes="esi-search.search_structures.v1 esi-universe.read_structures.v1";
        internal async Task<Place> ConnectBridges(string client,CancellationToken token)
        {
            var p=new Place();string verifier=RandomText();
            var code=await Authorize(client,verifier,token,BridgeScopes);token.ThrowIfCancellationRequested();
            await Token(p,client,code,verifier,BridgeScopes);return p;
        }
        internal async Task<string> Discover(Place p,Universe map,Action save,Action<string> progress,CancellationToken token)
        {
            if(access==null||DateTime.UtcNow>=expires){await Token(p,p.Client,null,null,BridgeScopes);save();}
            var url=Esi+"characters/"+p.Character+"/search?categories=structure&search="+Uri.EscapeDataString(" » ")+"&strict=false";
            var data=Data(await Request(url,null,access));
            if(!data.ContainsKey("structure")||data["structure"]==null)throw new InvalidOperationException("未返回建筑列表，请核对角色权限");
            var ids=((System.Collections.IEnumerable)data["structure"]).Cast<object>().Select(x=>Convert.ToInt64(x)).Where(n=>n>0).Distinct().ToList();
            var rows=new HashSet<string>();int count=0,denied=0;
            foreach(long id in ids){
                token.ThrowIfCancellationRequested();
                if(count%5==0)progress("正在核对建筑 "+count+" / "+ids.Count);
                count++;
                if(DateTime.UtcNow>=expires){await Token(p,p.Client,null,null,BridgeScopes);save();}
                try{
                    var row=BridgeSource.FromStructure(map,Data(await Request(Esi+"universe/structures/"+id,null,access)));
                    if(row!=null)rows.Add(row);
                }catch(InvalidOperationException ex){
                    if((!ex.Message.EndsWith("403")&&!ex.Message.EndsWith("404"))||++denied>=8)throw;
                }
                await Task.Delay(200,token);
            }
            if(rows.Count==0)throw new InvalidOperationException("未发现可见且名称可识别的跳桥");
            return String.Join("\n",Routes.Parse(map,String.Join("\n",rows)).Select(r=>r.Item1.Name+" ↔ "+r.Item2.Name));
        }
    }
    partial class Tactical
    {
        EsiLocation bridgeEsi=new EsiLocation();
        string bridgeStatus="等待同步";
        bool syncing,fetching;
        string subStatus="未订阅";
        Button subscribe,unsubscribe;
        TextBlock subLine;
        internal static bool Fresh(long stamp,int minutes)
        {
            long age=DateTime.UtcNow.Ticks-stamp;
            return age>=0&&age<TimeSpan.FromMinutes(minutes).Ticks;
        }
        static string LastUpdate(long stamp)
        {
            return new DateTime(stamp,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm");
        }
        static string CacheState(long stamp)
        {
            return Fresh(stamp,1440)?"沿用 "+LastUpdate(stamp)+" 缓存":"无时效内线路";
        }
        string personal="",personalStatus="未加载个人清单";
        internal string LoadPersonal(string path)
        {
            try{
                var file=new System.IO.FileInfo(path);
                if(!file.Exists){personal="";return personalStatus="未找到 JumpBridges.txt";}
                if(file.Length>512*1024)throw new FormatException("文件超过 512 KB");
                var pairs=Routes.Parse(Map,System.IO.File.ReadAllText(path));
                personal=String.Join("\n",pairs.Select(p=>p.Item1.Name+" ↔ "+p.Item2.Name));
                return personalStatus="个人清单 "+pairs.Count+" 条";
            }catch(Exception ex){
                return personalStatus="读取失败，保留上次结果 "+(ex is FormatException?ex.Message:"请检查文件权限");
            }
        }
        static string PersonalPath {get{return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JumpBridges.txt");}}
        string AutoLinks()
        {
            return personal+"\n"+(Fresh(config.BridgeUpdated,1440)?config.EsiBridges:"")+"\n"+
                (Fresh(config.FeedUpdated,1440)?config.FeedBridges:"");
        }
        TextBlock syncLine;
        TextBox autoRows;
        Button connectButton,fetchButton,forgetButton;
        string BridgeList()
        {
            return config.Bridges+"\n"+AutoLinks();
        }
        void SyncStatus(string text)
        {
            bridgeStatus=text;
            var p=config.BridgePilot;
            string detail=(p.HasEsi()?p.Pilot+"  ":"")+text;
            Get<Button>("Bridges").ToolTip=detail+"\n在线线路表 "+subStatus+"\n"+personalStatus+"\n作者版："+authorStatus+"\n点击管理跳桥数据源";
            if(syncLine==null)return;
            authorLine.Text=authorStatus;personalLine.Text=personalStatus;
            chooseAuthor.IsEnabled=!authorBusy;
            syncLine.Text=detail;
            subLine.Text=subStatus;
            subscribe.IsEnabled=!fetching;
            unsubscribe.IsEnabled=!fetching&&!String.IsNullOrEmpty(config.BridgeUrl);
            connectButton.IsEnabled=fetchButton.IsEnabled=!syncing;
            forgetButton.IsEnabled=p.HasEsi()&&!syncing;
            var pairs=Routes.Parse(Map,AutoLinks());
            autoRows.Text=String.Join(Environment.NewLine,pairs.Select(k=>k.Item1.Name+" ↔ "+k.Item2.Name));
        }
        async void SyncSubscription(string url,bool force)
        {
            if(fetching||String.IsNullOrEmpty(url)||closed)return;
            Uri current;
            if(!force&&Fresh(config.FeedUpdated,30)&&Uri.TryCreate(url,UriKind.Absolute,out current)){
                subStatus="已订阅 "+current.Host+" "+LastUpdate(config.FeedUpdated);
                return;
            }
            fetching=true;
            subStatus="正在验证线路表…";SyncStatus(bridgeStatus);
            try{
                string routes=await BridgeSource.Download(Map,url,lifetime.Token);
                if(closed)return;
                config.BridgeUrl=url;config.FeedBridges=routes;config.FeedUpdated=DateTime.UtcNow.Ticks;
                subStatus=new Uri(url).Host+" "+routes.Split('\n').Length+" 条 "+LastUpdate(config.FeedUpdated);
                board.Save();
            }catch(Exception ex){
                subStatus=(ex is FormatException||ex is InvalidOperationException?ex.Message:"在线表请求失败")+" "+CacheState(config.FeedUpdated);
            }finally{
                fetching=false;
                if(!closed){RebuildRoutes();SyncStatus(bridgeStatus);}
            }
        }
        async void SyncBridges(bool force=false)
        {
            SyncAuthor(false,force);
            if(closed||syncing)return;
            SyncSubscription(config.BridgeUrl,force);
            syncing=true;
            try{
                if(!config.BridgePilot.HasEsi()){
                    bridgeStatus="授权 ESI 可自动发现角色可见的跳桥";
                    return;
                }
                if(!force&&Fresh(config.BridgeUpdated,30)){
                    bridgeStatus="上次同步 "+LastUpdate(config.BridgeUpdated);
                    return;
                }
                SyncStatus("正在通过 ESI 同步跳桥…");
                var rows=await bridgeEsi.Discover(config.BridgePilot,Map,board.Save,SyncStatus,lifetime.Token);
                if(closed)return;
                config.EsiBridges=rows;config.BridgeUpdated=DateTime.UtcNow.Ticks;
                bridgeStatus="同步完成 "+DateTime.Now.ToString("HH:mm");
                board.Save();RebuildRoutes();
            }catch(Exception ex){bridgeStatus="ESI 同步失败 "+CacheState(config.BridgeUpdated)+" "+ex.Message;RebuildRoutes();}
            finally{syncing=false;if(!closed)SyncStatus(bridgeStatus);}
        }
        internal string AppendBridge(string existing,string source,string destination)
        {
            var a=Map.Find(source);var b=Map.Find(destination);
            if(a==null||!a.Plotted)throw new FormatException("请填写有效的起点星系");
            if(b==null||!b.Plotted)throw new FormatException("请填写有效的终点星系");
            if(a==b)throw new FormatException("起点和终点不能相同");
            var known=Routes.Parse(Map,existing+"\n"+AutoLinks());
            if(known.Any(pair=>(pair.Item1==a&&pair.Item2==b)||(pair.Item1==b&&pair.Item2==a)))
                throw new FormatException("该线路或反向线路已存在");
            string next=(existing.TrimEnd()+Environment.NewLine+a.Name+" ↔ "+b.Name).TrimStart();
            if(next.Length>32000)throw new FormatException("手动线路表已满");
            return next;
        }
        void EditBridges()
        {
            var dialog=CreateBridgeDialog();
            dialog.Owner=Window;dialog.ShowDialog();
        }
        internal Window CreateBridgeDialog()
        {
            var dialog=new Window{Title="跳桥网络",Width=616,Height=Math.Min(725,SystemParameters.WorkArea.Height),MinWidth=540,MinHeight=500,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=Window.Resources,
                Background=UI.Ink("#18181C"),Foreground=UI.Ink("#E3E9EB"),FontFamily=Window.FontFamily};
            var panel=new DockPanel{Margin=new Thickness(16)};dialog.Content=new Border{Background=dialog.Background,Child=panel};
            var head=new StackPanel();
            var scroll=new ScrollViewer{Content=head,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            Func<string,TextBlock> label=t=>new TextBlock{Text=t,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,6)};
            Func<string,TextBox> field=t=>new TextBox{Text=t??"",Foreground=dialog.Foreground,Background=UI.Ink("#0D0D10"),
                BorderBrush=UI.Ink("#3F3F46"),CaretBrush=Brushes.White,Padding=new Thickness(8),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            head.Children.Add(label("EVE 在线发现   /   每 30 分钟自动刷新，缓存最多使用 24 小时"));
            var tip=label("EVE 应用 Client ID（使用与定位相同的回调地址）\nesi-search.search_structures.v1   +   esi-universe.read_structures.v1");
            tip.Foreground=UI.Ink("#A4BBD0");tip.FontSize=12;head.Children.Add(tip);
            var client=field(config.BridgePilot.HasEsi()?config.BridgePilot.Client:config.ClientId);
            head.Children.Add(client);
            var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,3)};
            connectButton=new Button{Content="授权并同步 ESI",Background=UI.Ink("#075985")};
            fetchButton=new Button{Content="立即同步",Margin=new Thickness(7,0,7,0)};
            forgetButton=new Button{Content="解除授权并清空 ESI"};
            tools.Children.Add(connectButton);tools.Children.Add(fetchButton);tools.Children.Add(forgetButton);head.Children.Add(tools);
            syncLine=label("");syncLine.Foreground=UI.Ink("#7DD3FC");syncLine.FontSize=12;head.Children.Add(syncLine);
            head.Children.Add(label("联盟在线线路表（可选） / HTTPS 直链（文本、CSV 或 JSON）"));
            var source=new DockPanel();
            var address=field(config.BridgeUrl);
            address.ToolTip="填写可信的公开直链，地址将保存在本机。请勿包含登录凭据或密钥。";
            subscribe=new Button{Content="验证并订阅",Margin=new Thickness(6,0,6,0)};
            unsubscribe=new Button{Content="取消订阅"};
            DockPanel.SetDock(unsubscribe,Dock.Right);DockPanel.SetDock(subscribe,Dock.Right);
            source.Children.Add(unsubscribe);source.Children.Add(subscribe);source.Children.Add(address);head.Children.Add(source);
            subscribe.Click+=delegate{
                if(String.IsNullOrWhiteSpace(address.Text)){subLine.Text="请填写 HTTPS 直链";return;}
                SyncSubscription(address.Text.Trim(),true);
            };
            unsubscribe.Click+=delegate{
                address.Text=config.BridgeUrl=config.FeedBridges="";config.FeedUpdated=0;
                subStatus="已取消订阅";board.Save();RebuildRoutes();SyncStatus(bridgeStatus);
            };
            subLine=label("");subLine.Foreground=UI.Ink("#7DD3FC");subLine.FontSize=12;head.Children.Add(subLine);
            head.Children.Add(label("JumpBridges.txt  /  作者个人维护，可自行修改。请在游戏内核实通行权限。"));
            var personalBar=new DockPanel{Margin=new Thickness(0,2,0,4)};
            var reload=new Button{Content="重读清单",Height=25,ToolTip="从程序目录读取 JumpBridges.txt，每行两个以空格分开的星系"};
            personalLine=label(personalStatus);personalLine.ToolTip=PersonalPath;
            DockPanel.SetDock(reload,Dock.Right);personalBar.Children.Add(reload);personalBar.Children.Add(personalLine);
            head.Children.Add(personalBar);
            reload.Click+=delegate{LoadPersonal(PersonalPath);RebuildRoutes();SyncStatus(bridgeStatus);};
            AddAuthorControls(head,label);
            head.Children.Add(label("已同步线路   /   含个人清单，相同端点自动合并"));
            autoRows=field("");autoRows.Height=76;autoRows.IsReadOnly=true;head.Children.Add(autoRows);
            head.Children.Add(label("添加跳桥    /    输入中文或英文星系名，按双向线路计算"));
            var pairBar=new DockPanel{Margin=new Thickness(0,2,0,5)};
            var add=new Button{Content="添加",Background=UI.Ink("#075985"),Margin=new Thickness(8,0,0,0)};
            DockPanel.SetDock(add,Dock.Right);pairBar.Children.Add(add);
            var entry=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            var from=field("");var to=field("");
            from.ToolTip="起点星系";to.ToolTip="终点星系";
            foreach(var input in new[]{from,to}){
                var part=new DockPanel();
                var prompt=label(input==from?"起点":"↔  终点");
                prompt.Margin=new Thickness(input==from?0:9,0,7,0);
                part.Children.Add(prompt);part.Children.Add(input);entry.Children.Add(part);
            }
            pairBar.Children.Add(entry);head.Children.Add(pairBar);
            head.Children.Add(label("手动线路 可批量粘贴或删除，点「保存并启用」生效"));
            var row=new DockPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(row,Dock.Bottom);panel.Children.Add(row);
            var save=new Button{Content="保存并启用"};DockPanel.SetDock(save,Dock.Right);row.Children.Add(save);
            var cancel=new Button{Content="关闭",IsCancel=true,Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(cancel,Dock.Right);row.Children.Add(cancel);
            var error=label("仅规划路径，通行权限及在线状态需在游戏核对。");error.FontSize=12;row.Children.Add(error);
            var box=field(config.Bridges);box.MaxLength=32000;box.AcceptsReturn=true;box.Height=110;
            head.Children.Add(box);panel.Children.Add(scroll);
            Action append=()=>{
                string next=AppendBridge(box.Text,from.Text,to.Text);
                box.Text=next;box.ScrollToEnd();from.Clear();to.Clear();from.Focus();
                error.Text="已加入手动线路，保存后生效";
            };
            add.Click+=delegate{
                try{append();}catch(FormatException ex){error.Text=ex.Message;}
            };
            from.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;to.Focus();}};
            to.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
            var cancelLogin=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            cancelLogin.CancelAfter(TimeSpan.FromMinutes(10));
            connectButton.Click+=async delegate{
                if(syncing)return;
                syncing=true;SyncStatus("正在等待 EVE 授权…");
                try{
                    var candidate=new EsiLocation();
                    var p=await candidate.ConnectBridges(client.Text.Trim(),cancelLogin.Token);
                    if(cancelLogin.IsCancellationRequested)return;
                    bridgeEsi=candidate;config.BridgePilot=p;config.EsiBridges="";config.BridgeUpdated=0;
                    board.Save();RebuildRoutes();syncing=false;SyncBridges(true);
                }catch(Exception ex){syncing=false;if(!closed)SyncStatus("授权未完成 "+ex.Message);}
            };
            fetchButton.Click+=delegate{SyncBridges(true);};
            forgetButton.Click+=delegate{
                config.BridgePilot=new Place();config.BridgeUpdated=0;config.EsiBridges="";bridgeEsi=new EsiLocation();
                board.Save();RebuildRoutes();SyncStatus("已解除跳桥授权");
            };
            save.Click+=delegate{
                try{
                    if(!String.IsNullOrWhiteSpace(from.Text)||!String.IsNullOrWhiteSpace(to.Text))append();
                    var pairs=Routes.Parse(Map,box.Text);
                    config.Bridges=String.Join(Environment.NewLine,pairs.Select(p=>p.Item1.Name+" ↔ "+p.Item2.Name));
                    config.UseBridges=personal.Length>0||syncing||fetching||config.BridgePilot.HasEsi()||!String.IsNullOrEmpty(config.BridgeUrl)||pairs.Count>0;
                    Get<CheckBox>("UseBridges").IsChecked=config.UseBridges;
                    RebuildRoutes();board.Save();dialog.DialogResult=true;
                }catch(FormatException ex){error.Text=ex.Message;}
            };
            SyncStatus(bridgeStatus);
            dialog.Closed+=delegate{
                syncLine=subLine=null;autoRows=null;
                authorLine=personalLine=null;chooseAuthor=null;
                subscribe=unsubscribe=connectButton=fetchButton=forgetButton=null;
                cancelLogin.Cancel();cancelLogin.Dispose();
            };
            return dialog;
        }
    }
}
