using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    partial class EsiLocation
    {
        internal static string ParseCharacterName(string json,long id)
        {
            var rows=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(json);
            if(rows!=null)foreach(var row in rows){
                object number,category,name;
                if(row!=null && row.TryGetValue("id",out number) && (number is int || number is long) && Convert.ToInt64(number)==id &&
                    row.TryGetValue("category",out category) && (category as string)=="character" && row.TryGetValue("name",out name))
                    return Settings.FavoriteName(name as string);
            }
            return "";
        }
        internal static async Task<string> CharacterName(long id)
        {
            var body=new StringContent("["+id.ToString(CultureInfo.InvariantCulture)+"]",Encoding.UTF8,"application/json");
            return ParseCharacterName(await Request(Esi+"universe/names",body),id);
        }
    }

    internal sealed class FavoriteDraft
    {
        internal readonly Dictionary<string,string> Entries;
        internal FavoriteDraft(Settings config)
        {
            Entries=new Dictionary<string,string>(config.Favorites,StringComparer.OrdinalIgnoreCase);
        }
        internal async Task<string> Add(string raw,Func<long,Task<string>> resolve)
        {
            string text=(raw??"").Trim().Trim('\uFEFF','\u200B').Trim(),name,id="";
            if(text.Length>0 && text.All(Char.IsDigit)){
                id=Settings.FavoriteId(text);
                if(id=="")throw new ArgumentException("请输入有效的正整数角色 ID。");
                if(Entries.ContainsValue(id))return "";
                name=await resolve(Int64.Parse(id,CultureInfo.InvariantCulture));
                if(String.IsNullOrEmpty(name))throw new ArgumentException("该 ID 未匹配到角色，请核对后重试。");
            }else{
                name=Settings.FavoriteName(text);
                if(name=="")throw new ArgumentException("请输入一个完整角色名（最多 37 个字符）或数字角色 ID。");
            }
            if(Entries.ContainsKey(name))return "";
            Entries.Add(name,id);
            return name;
        }
    }

    internal sealed class WatchEditor : Window
    {
        readonly FavoriteDraft draft;
        readonly ListBox list=new ListBox();
        readonly TextBox input=new TextBox{Height=32,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center};
        readonly Button add=new Button{Content="添加",Width=82,Height=32,Margin=new Thickness(8,0,0,0)};
        readonly Button remove=new Button{Content="移除选中",MinWidth=88,IsEnabled=false};
        readonly Button save=new Button{Content="保存",Width=82,Margin=new Thickness(8,0,0,0)};
        readonly TextBlock status=new TextBlock{MinHeight=20,FontSize=12.5,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,10)};
        readonly TextBlock heading=new TextBlock{FontSize=18,FontWeight=FontWeights.Bold};
        bool closed;

        internal WatchEditor(Window owner,Settings config)
        {
            draft=new FavoriteDraft(config);
            Resources=owner.Resources;FontFamily=owner.FontFamily;Icon=Brand.Mark;
            if(owner.IsVisible)Owner=owner;
            Title="特别关注";WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
            Width=510;Height=490;MinWidth=400;MinHeight=350;
            Background=UI.Ink(Themes.Current.Canvas);Foreground=UI.Ink(Themes.Current.Text);
            var root=new DockPanel();
            heading.Foreground=Foreground;
            var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
            top.Children.Add(heading);
            top.Children.Add(new TextBlock{Text="完整角色名可离线添加。输入纯数字角色 ID 后，点击「添加」会将该 ID 提交至 ESI 查询角色名。",
                TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=UI.Ink(Themes.Current.Sub),Margin=new Thickness(0,6,0,12)});
            var bar=new DockPanel();DockPanel.SetDock(add,Dock.Right);
            System.Windows.Automation.AutomationProperties.SetName(input,"完整角色名或数字角色 ID");
            bar.Children.Add(add);bar.Children.Add(input);top.Children.Add(bar);top.Children.Add(status);

            var actions=new DockPanel{Margin=new Thickness(0,14,0,0)};
            DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
            save.Style=Resources["Primary"] as Style;
            DockPanel.SetDock(save,Dock.Right);actions.Children.Add(save);
            var cancel=new Button{Content="取消",Width=82,IsCancel=true};
            DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(cancel);
            remove.HorizontalAlignment=HorizontalAlignment.Left;actions.Children.Add(remove);
            list.Background=UI.Ink(Themes.Current.Card);list.Foreground=Foreground;list.BorderBrush=UI.Ink(Themes.Current.Line);
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            root.Children.Add(list);
            Content=new Border{Background=Background,Padding=new Thickness(20,16,20,18),Child=root};

            list.SelectionChanged+=delegate{remove.IsEnabled=list.SelectedItem!=null;};
            remove.Click+=delegate{
                var item=list.SelectedItem as ListBoxItem;
                if(item==null || !draft.Entries.Remove((string)item.Tag))return;
                RefreshList();Message("已移除 "+item.Tag+"，保存后生效。");
            };
            add.Click+=AddClicked;
            input.KeyDown+=(s,e)=>{
                if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;AddClicked(s,e);}
            };
            save.Click+=delegate{DialogResult=true;};
            Closed+=delegate{closed=true;if(DialogResult==true)config.Favorites=draft.Entries;};
            Loaded+=delegate{input.Focus();};
            RefreshList();Message("添加或移除后，点击「保存」生效。");
        }

        void RefreshList()
        {
            heading.Text="特别关注  ·  "+draft.Entries.Count+" 人";
            list.Items.Clear();
            foreach(var entry in draft.Entries.OrderBy(p=>p.Key,StringComparer.OrdinalIgnoreCase)){
                var row=new DockPanel();
                var id=new TextBlock{Text=entry.Value==""?"仅角色名":"ID  "+entry.Value,Foreground=UI.Ink(Themes.Current.Dim),Margin=new Thickness(10,0,0,0)};
                DockPanel.SetDock(id,Dock.Right);row.Children.Add(id);
                row.Children.Add(new TextBlock{Text=entry.Key,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=entry.Key});
                list.Items.Add(new ListBoxItem{Content=row,Tag=entry.Key});
            }
        }
        void Message(string text,bool error=false)
        {
            status.Text=text;status.Foreground=error?(Brush)Resources["InkDanger"]:UI.Ink(Themes.Current.Sub);
        }
        async void AddClicked(object sender,RoutedEventArgs e)
        {
            if(!add.IsEnabled)return;
            add.IsEnabled=input.IsEnabled=save.IsEnabled=list.IsEnabled=remove.IsEnabled=false;
            try{
                string name=await draft.Add(input.Text,id=>{Message("正在通过 ESI 查询角色名…");return EsiLocation.CharacterName(id);});
                if(closed)return;
                if(name==""){Message("该角色已在名单中，未修改原记录。");return;}
                input.Clear();RefreshList();Message("已添加 "+name+"，保存后生效。");
            }catch(ArgumentException ex){if(!closed)Message(ex.Message,true);}
            catch(Exception){if(!closed)Message("ESI 查询失败，请核对角色 ID 或稍后重试。",true);}
            finally{
                if(!closed){
                    add.IsEnabled=input.IsEnabled=save.IsEnabled=list.IsEnabled=true;
                    remove.IsEnabled=list.SelectedItem!=null;input.Focus();
                }
            }
        }
    }
}
