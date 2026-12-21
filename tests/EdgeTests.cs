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
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        static void CheckEdgeText(Border card,TextBlock text)
        {
            // Measure the full string without the card's height cap or ellipsis.
            var full=new TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize,
                FontWeight=text.FontWeight,FontStyle=text.FontStyle,Padding=text.Padding,
                LineHeight=text.LineHeight,LineStackingStrategy=text.LineStackingStrategy,TextWrapping=text.TextWrapping};
            full.Measure(new System.Windows.Size(text.TextWrapping==TextWrapping.NoWrap?double.PositiveInfinity:text.ActualWidth,double.PositiveInfinity));
            var bounds=text.TransformToAncestor(card).TransformBounds(new Rect(text.RenderSize));
            var clip=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(text);
            Check((clip==null || (clip.Bounds.Width+1>=text.ActualWidth && clip.Bounds.Height+1>=text.ActualHeight)) &&
                text.ActualWidth>0 && text.ActualWidth+1>=full.DesiredSize.Width && text.ActualHeight+1>=full.DesiredSize.Height &&
                bounds.Left>=-1 && bounds.Top>=-1 && bounds.Right<=card.ActualWidth+1 && bounds.Bottom<=card.ActualHeight+1,
                "edge fits full text inside card: "+text.Text);
        }
        static void EdgeLongCards()
        {
            var favorite=new EdgeItem(0,Cue.FavoritePilot,1,"Alexandria Nightfall  ·  4-HWWF",
                "侦察员报告特别关注角色已进入本地，同行舰队包括多艘重型拦截舰和后勤巡洋舰，请附近成员立即撤离并保持警戒。",
                distance:Signal.DistanceLabel(12,10,true));
            var battle=new EdgeItem(0,Cue.BattleReport,1,"4-HWWF  /  H-5GUI","战报已生成，点击右侧链接查看参战双方舰船及损失明细。",
                primary:"https://br.evetools.org/br/123",backup:"https://warbeacon.net/br/123");
            var panel=new StackPanel{Background=UI.Ink("#0B1421")};
            foreach(var item in new[]{favorite,battle}){
                var card=EdgeWindow.Card(item,item==battle);card.Margin=new Thickness(0,3,0,3);panel.Children.Add(card);
            }
            panel.Measure(new System.Windows.Size(312,double.PositiveInfinity));
            var preview=new Window{Content=panel,Width=330,Height=Math.Ceiling(panel.DesiredSize.Height)+40};
            Render(preview,"edge-long");
            foreach(Border card in panel.Children){
                var item=card==panel.Children[0]?favorite:battle;
                var body=(StackPanel)card.Child;
                var heading=(DockPanel)body.Children[0];var row=(DockPanel)body.Children[1];
                Check(card.ActualWidth==292 && card.ActualHeight>54 && body.ActualHeight<=card.ActualHeight+1,"edge long card grows vertically: "+item.Label);
                CheckEdgeText(card,heading.Children.OfType<TextBlock>().Single(t=>t.Text==item.Title));
                CheckEdgeText(card,row.Children.OfType<TextBlock>().Single(t=>t.Text==item.Detail));
                if(item==favorite){
                    var distance=heading.Children.OfType<TextBlock>().Single(t=>t.Text==item.Distance);
                    Check(DockPanel.GetDock(distance)==Dock.Top,"edge moves long title distance to its own line");
                    CheckEdgeText(card,distance);
                }
                else{
                    var strip=(StackPanel)body.Tag;
                    Check(DockPanel.GetDock(strip)==Dock.Bottom,"edge separates links from long battle text");
                    var links=strip.Children.OfType<TextBlock>().ToArray();
                    Check(links.Select(t=>t.Tag).SequenceEqual(new object[]{battle.Link,battle.BackupLink}),"edge keeps both BR link targets in order");
                    foreach(var link in links)CheckEdgeText(card,link);
                }
            }
            preview.Close();
            var capped=EdgeWindow.Card(new EdgeItem(0,Cue.Initial,1,new string('长',200),new string('文',300)));
            capped.Measure(new System.Windows.Size(292,double.PositiveInfinity));
            var rows=((StackPanel)capped.Child).Children.OfType<DockPanel>().ToArray();
            var title=rows[0].Children.OfType<TextBlock>().Last();var detail=rows[1].Children.OfType<TextBlock>().Single();
            Check(title.DesiredSize.Height==3*title.LineHeight && detail.DesiredSize.Height==5*detail.LineHeight,"edge caps very long content at three and five lines");
        }
        static void EdgeChecks()
        {
            var queue=new EdgeQueue();
            var local=new EdgeItem(0,Cue.Local,3,"4-HWWF","本地名单  ·  预警目标 2 人");
            queue.Add(local,0);
            for(int i=0;i<12;i++)queue.Add(new EdgeItem(0,Cue.Initial,1,"远距 "+i,"Test"),0);
            Check(queue.Items.Count==5 && queue.Folded==8 && queue.Items[0]==local && queue.Items[1].Title=="远距 8" && queue.Items.Last().Title=="远距 11","edge overflow keeps critical and newest ordinary");
            Check(local.Flash && local.Until==8000 && queue.Items.Last().Until==5000 && !queue.Expire(5199) && queue.Expire(5200) && queue.Items.Single()==local,"slide-out after 5s, longer local");
            Check(queue.Expire(8200) && queue.Folded==0 && queue.Items.Count==0,"idle stack resets");
            var trial=new EdgeItem(500,Cue.BigLoss,1,"test","test");
            Check(new EdgeItem(500,Cue.MassEntry,3,"test","test").Until==8500 && trial.Until==12500 && trial.Link==null,"mass entry and loss preview lifetime");
            var panel=new StackPanel{Background=UI.Ink("#0B1421"),Margin=new Thickness(10)};
            var entries=new[]{new EdgeItem(0,Cue.Initial,1,"7-K5EL","发现目标  ·  护卫舰 × 1",distance:Signal.DistanceLabel(6,2,true)),
                new EdgeItem(0,Cue.Details,2,"NFM-0V","补充舰型  ·  巡洋舰 × 2",distance:Signal.DistanceLabel(3,2,false)),
                new EdgeItem(0,Cue.Confirmed,3,"H-5GUI","CYNO  ·  历史活动标签",distance:Signal.DistanceLabel(1,1,true)),
                new EdgeItem(0,Cue.BigLoss,1,"夜神级  /  13.70 B ISK","吉他  ·  12 名攻击者",123456789),local};
            Check(entries[3].Link=="https://zkillboard.com/kill/123456789/" && entries[3].Until==12000 && local.Link==null && EdgeWindow.Card(local).CornerRadius.TopLeft<=1,"angular loss cards show only numeric kill links for twelve seconds");
            foreach(var item in entries){var card=EdgeWindow.Card(item);card.Margin=new Thickness(0,3,0,3);panel.Children.Add(card);}
            Check(entries[0].Color==Themes.Current.Info && entries[1].Color==Themes.Current.Warning &&
                entries[2].Color==Themes.Current.Covert && entries[3].Color==Themes.Current.Warning &&
                entries[4].Color==Themes.Current.Danger,"edge alerts use shared semantic cue colors");
            Check(new[]{Cue.Confirmed,Cue.Suspected,Cue.Horkkisen}.All(c=>new EdgeItem(100,c,3,"","",0).Color==Themes.Current.Covert) &&
                new[]{Cue.Local,Cue.MassEntry}.All(c=>new EdgeItem(100,c,3,"","",0).Color==Themes.Current.Danger),
                "edge covert cues retain covert color while entry alerts remain danger");
            var preview=new Window{Content=panel,Width=330,Height=360};Render(preview,"edge-preview");preview.Close();
            var heading=(DockPanel)((StackPanel)((Border)panel.Children[0]).Child).Children[0];
            var distance=heading.Children.OfType<TextBlock>().Single(t=>DockPanel.GetDock(t)==Dock.Right);
            var natural=new TextBlock{Text=distance.Text,FontFamily=distance.FontFamily,FontSize=distance.FontSize};
            natural.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
            Check(distance.Text=="距我6跳 / 我到2跳" && distance.ActualWidth+1>=natural.DesiredSize.Width && entries[1].Distance=="距我3跳","edge reserves a separate column for directional hops");
            EdgeLongCards();
            var mirror=new EdgeWindow(true);mirror.Enqueue(Cue.Wormhole,1,"4-HWWF","侦察员 WH");
            var leftCard=((Canvas)mirror.Content).Children.OfType<Border>().Single();
            Check(leftCard.Width==292 && leftCard.Height==54 && leftCard.BorderThickness.Right==4 && ((System.Windows.Media.TranslateTransform)leftCard.RenderTransform).X<0,"compact mirrored card enters from left");mirror.Close();
            var shell=new EdgeWindow();
            Check(shell.Topmost && !shell.ShowActivated && !shell.ShowInTaskbar && !shell.IsHitTestVisible && shell.Owner==null,"independent nonactivating surface");
            var handle=new System.Windows.Interop.WindowInteropHelper(shell).EnsureHandle();
            Check((GetWindowLong(handle,-20)&0x080000A0)==0x080000A0 && !shell.IsVisible,"native click-through, tool window and no activation");
            shell.Enqueue(Cue.Local,3,"4-HWWF","本地");
            for(int i=0;i<8;i++)shell.Enqueue(Cue.Initial,1,"远距 "+i,"预警");
            var host=(Canvas)shell.Content;
            var mixed=new EdgeWindow();var stack=(Canvas)mixed.Content;
            mixed.Enqueue(Cue.Local,3,"4-HWWF",new string('警',50),reportKey:"long");
            mixed.Enqueue(Cue.BigLoss,3,"夜神级","损失",123456789);
            for(int i=0;i<4;i++)mixed.Enqueue(Cue.Initial,1,"远距 "+i,"预警");
            var frame=new DispatcherFrame();
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
            tick.Tick+=delegate{tick.Stop();frame.Continue=false;};tick.Start();Dispatcher.PushFrame(frame);
            var transforms=host.Children.OfType<Border>().Select(card=>(System.Windows.Media.TranslateTransform)card.RenderTransform).ToArray();
            Check(transforms.Length==5 && transforms.All(t=>t.X==0) && transforms.Select(t=>t.Y).SequenceEqual(new double[]{0,60,120,180,240}) && Canvas.GetTop(host.Children.OfType<TextBlock>().Single())==300,"notifications fill downward and fold below");
            Check(host.Children.OfType<TextBlock>().Single().Text.Contains("4  条"),"actual fold label");shell.Close();
            var cards=stack.Children.OfType<Border>().ToArray();double top=0;
            Check(cards.Length==5 && cards[0].Height>54 && cards[1].Height==54,"mixed stack includes expanded and compact cards");
            foreach(var card in cards){
                var translation=(System.Windows.Media.TranslateTransform)card.RenderTransform;
                Check(translation.X==0 && translation.Y==top,"mixed stack settles at measured height plus gap");
                top+=card.Height+6;
            }
            Check(Canvas.GetTop(stack.Children.OfType<TextBlock>().Single())==top && stack.Height==top+30,"mixed fold follows measured stack");
            Check(EdgeWindow.FitScale(150,new Rectangle(-1024,0,1024,495),new DpiScale(1.5,1.5),stack.Height)<1,"expanded stack fits small high-DPI monitor");
            mixed.Retract(new System.Collections.Generic.HashSet<string>{"long"});
            Check(!mixed.IsVisible && stack.Height==270 && stack.Children.OfType<Border>().First()==cards[1] &&
                ((System.Windows.Media.TranslateTransform)cards[1].RenderTransform).X==0,"hidden stack shrinks without showing or replaying entry");mixed.Close();
            var oldPrefs=Settings.Parse("{}");Check(oldPrefs.EdgeAlerts && !oldPrefs.BigLossAlerts,"legacy preferences edge defaults");
            Check(oldPrefs.EdgeSeconds==5 && oldPrefs.EntrySeconds==8 && oldPrefs.LossSeconds==12,"legacy durations");
            Check(oldPrefs.EdgeScale==100 && Settings.Parse("{\"EdgeScale\":65}").EdgeScale==75 && Settings.Parse("{\"EdgeScale\":160}").EdgeScale==150,"legacy and bounded edge scale");
            var dpi=new DpiScale(1.5,1.5);
            Check(EdgeWindow.FitScale(150,new Rectangle(-1600,0,1600,900),dpi)==1.5 &&
                EdgeWindow.FitScale(150,new Rectangle(0,0,1024,495),dpi)==1 &&
                EdgeWindow.FitScale(75,new Rectangle(0,0,1024,495),dpi)==.75,"edge scale fits five cards and fold at monitor DPI");
            var timing=Settings.Parse("{\"EdgeSeconds\":-1,\"EntrySeconds\":17,\"LossSeconds\":80}");
            Check(new EdgeItem(100,Cue.Details,2,"","",0,timing).Until==1100 && new EdgeItem(100,Cue.BigLoss,1,"","",0,timing).Until==60100 &&
                new[]{Cue.MassEntry,Cue.Local}.All(c=>new EdgeItem(100,c,3,"","",0,timing).Until==17100),"adjustable bounded alert times");
            var work=new Rectangle(-1600,0,1600,900);var toggle=new Rectangle(-1030,825,32,32);
            var noZones=new Rectangle[0];var placed=Dashboard.PlaceHistory(toggle,work,474,308,6,noZones);
            Check(placed.Left==toggle.Right+6 && placed.Bottom==work.Bottom,"event menu follows anchor on left monitor");
            Check(Dashboard.PlaceHistory(toggle,work,474,308,6,new[]{placed}).Right==toggle.Left-6,"event menu avoids OCR");
            Check(Dashboard.PlaceHistory(new Rectangle(-52,100,32,32),work,474,308,6,noZones).Right==-58 && work.Contains(Dashboard.PlaceHistory(Rectangle.Empty,work,474,308,6,noZones)),"right edge and hidden history anchor");
            var prefs=Settings.Parse("{\"EdgeAlerts\":false,\"BigLossAlerts\":true}");
            Check(!prefs.EdgeAlerts && prefs.BigLossAlerts,"independent opt-in settings");
            var filter=new BigLossFilter();var now=DateTime.UtcNow;
            var loss=new Battle{Id=5000,SystemId=31000001,ShipId=585,Value=9999999999d,Npc=true,Time=now.AddMinutes(-15)};
            Check(!filter.Accept(loss,now),"loss below 10B");loss.Value=1e10;
            Check(filter.Accept(loss,now) && !filter.Accept(loss,now),"inclusive 10B and deduplicated in wormhole space");
            loss.Id++;loss.Value=double.PositiveInfinity;Check(!filter.Accept(loss,now),"invalid loss");
            loss.Value=1e11;Check(!filter.Accept(loss,now.AddMinutes(16)) && !filter.Accept(loss,now.AddMinutes(-17)),"stale and future losses");
            var board=new Dashboard(oldPrefs,false);
            var times=board.EdgeTimingDialog();times.Height=590;Render(times,"edge-timing");
            var sliders=((StackPanel)times.Content).Children.OfType<Slider>().ToArray();
            Check(sliders.Select(s=>s.Value).SequenceEqual(new double[]{5,8,12,100}) && sliders[3].Minimum==75 && sliders[3].Maximum==150 && board.Main.Get<Button>("EdgeTiming")!=null,"timing page defaults");
            sliders[1].Value=33;sliders[3].Value=150;
            var sample=(Border)((StackPanel)times.Content).Children.OfType<Grid>().Single().Children[0];
            Check(oldPrefs.EntrySeconds==8 && oldPrefs.EdgeScale==100 && sample.LayoutTransform.TransformBounds(new Rect(0,0,sample.Width,sample.Height)).Width==438,"live preview isolates pending settings");
            var buttons=((StackPanel)times.Content).Children.OfType<DockPanel>().Last().Children.OfType<Button>();
            buttons.Single(b=>b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(oldPrefs.EntrySeconds==33 && oldPrefs.EdgeScale==150,"timing and scale save");
            var pending=board.EdgeTimingDialog();var page=(StackPanel)pending.Content;
            page.Children.OfType<DockPanel>().Last().Children.OfType<Button>().Single(b=>!b.IsCancel && !b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(page.Children.OfType<Slider>().Select(s=>s.Value).SequenceEqual(new double[]{5,8,12,100}),"reset restores durations and scale together");
            pending.Close();Check(oldPrefs.EntrySeconds==33 && oldPrefs.EdgeScale==150,"closing without save cancels reset");
            oldPrefs.EntrySeconds=8;oldPrefs.EdgeScale=100;
            var leftOption=board.Main.Get<CheckBox>("EdgeLeft");
            var screenOption=board.Main.Get<ComboBox>("EdgeScreen");
            var screen=System.Windows.Forms.Screen.AllScreens.First();
            Check(screenOption.Items.Count>=2 && (string)screenOption.SelectedValue=="" && oldPrefs.AutoAuthorBridges,"screen follows main window by default");
            screenOption.SelectedValue=screen.DeviceName;
            Check(oldPrefs.EdgeScreen==screen.DeviceName && EdgeWindow.Destination(oldPrefs.EdgeScreen,IntPtr.Zero).DeviceName==screen.DeviceName && EdgeWindow.Destination("unplugged",IntPtr.Zero)!=null,"remember display and recover when disconnected");
            Check(!oldPrefs.EdgeLeft && !oldPrefs.LocalRiskAccepted && leftOption.IsChecked==false && board.Main.Get<Button>("TestWormhole")!=null,"right side by default; explicit local opt-in");
            leftOption.IsChecked=true;leftOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(oldPrefs.EdgeLeft && Settings.Parse("{\"LocalRiskAccepted\":true,\"EdgeLeft\":true}").LocalRiskAccepted,"side selection and local risk preference");
            Check(board.Main.Get<CheckBox>("EdgeAlerts").IsChecked==true && board.Main.Get<CheckBox>("BigLossAlerts").IsChecked==false && board.Main.Get<Button>("TestLocal")!=null && board.Main.Get<Button>("TestLoss")!=null,"preview controls and defaults");
            board.Main.Get<Button>("SettingsBar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            board.Main.Width=1618;board.Main.Height=960;Render(board.Main,"edge-settings");
            var bar=board.Main.Get<Grid>("OptionsBar");
            var testLocal=board.Main.Get<Button>("TestLocal");var testSpike=board.Main.Get<Button>("TestSpike");
            Check((string)testLocal.Content=="本地进人" && testLocal.Parent==testSpike.Parent && ((Panel)testLocal.Parent).Children.IndexOf(testLocal)+1==((Panel)testLocal.Parent).Children.IndexOf(testSpike),"local and spike tests adjacent");
            Check(board.Main.Get<CheckBox>("DScanEnabled").IsChecked==false && !oldPrefs.DScanEnabled,"reading third-party scan links requires opt in");
            Check(bar.IsMeasureValid && bar.ActualWidth>0 && board.Main.Get<Button>("TestLoss").ActualWidth>0 && bar.ActualWidth<1500,"new settings row fits the dashboard");
            board.Tactical.Add(loss);Check(board.History.Count==0,"no unsolicited entertainment cue");
            oldPrefs.BigLossAlerts=true;loss.Id++;board.Tactical.Add(loss);board.Tactical.Add(loss);
            Check(board.History.Count==1 && board.History[0].Distance=="全宇宙" && board.History[0].Note.Contains(loss.Link),"out-of-group zKB loss reaches history once");
            oldPrefs.ShowOutbound=false;
            var snapshot=new SoundEntry{Preferences=oldPrefs,Inbound=6,Outbound=2};
            Check(snapshot.DistanceRows=="距我6跳","history hides outbound without dropping snapshot");
            oldPrefs.ShowOutbound=true;
            Check(snapshot.DistanceRows=="距我6跳\n我到2跳" && snapshot.Detail.Contains("距我6跳 / 我到2跳"),"history restores both directions on separate lines and in tooltip");
            board.Main.Close();
        }
    }
}
