using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace LocalWatch
{
    partial class Dashboard
    {
        static int Clamp(double n,int low,int high){return (int)Math.Round(Math.Max(low,Math.Min(high,n)));}
        void ApplySizes()
        {
            var grid=Main.Get<Grid>("Modules");
            grid.ColumnDefinitions[0].Width=new GridLength(config.Sidebar=Clamp(config.Sidebar,356,476));
            grid.RowDefinitions[2].MinHeight=134;grid.RowDefinitions[4].MinHeight=190;
            config.FeedShare=Clamp(config.FeedShare,30,70);
            grid.RowDefinitions[2].Height=new GridLength(config.FeedShare,GridUnitType.Star);
            grid.RowDefinitions[4].Height=new GridLength(100-config.FeedShare,GridUnitType.Star);
            Main.Get<Border>("Drawer").Width=config.LookupWidth=Clamp(config.LookupWidth,374,458);
            config.RosterHeight=Clamp(config.RosterHeight,192,425);
            SizeRoster();
        }
        void SetRosterSplitter(bool visible)
        {
            Main.Get<FrameworkElement>("RosterSize").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            Main.Get<Grid>("Modules").RowDefinitions[1].Height=new GridLength(visible?9:0);
        }
        void SizeRoster()
        {
            var monitor=Main.Get<Grid>("MonitorControls");
            bool empty=Zoning && !AnyZone();
            monitor.RowDefinitions[1].Height=new GridLength(empty?0:61);
            monitor.Height=(Zoning?Math.Min(config.RosterHeight,222):config.RosterHeight)-(empty?61:0);
        }
        void SetUpWorkspace()
        {
            var grid=Main.Get<Grid>("Modules");
            foreach(string name in new[]{"SideSize","RosterSize","FeedSize","LookupSize"}){
                var thumb=Main.Get<Thumb>(name);
                Point at=new Point();int initial=0;
                thumb.DragStarted+=delegate{
                    at=Mouse.GetPosition(grid);
                    initial=name=="SideSize"?config.Sidebar:name=="LookupSize"?config.LookupWidth:
                        name=="RosterSize"?(int)Main.Get<Grid>("MonitorControls").Height+(Zoning&&!AnyZone()?61:0):
                        (int)grid.RowDefinitions[2].ActualHeight;
                };
                thumb.DragDelta+=delegate{
                    var delta=Mouse.GetPosition(grid)-at;
                    if(name=="SideSize")config.Sidebar=Clamp(initial+delta.X,356,476);
                    else if(name=="LookupSize")config.LookupWidth=Clamp(initial-delta.X,374,458);
                    else if(name=="RosterSize")config.RosterHeight=Clamp(initial+delta.Y,192,Zoning?222:425);
                    else config.FeedShare=Clamp((initial+delta.Y)*100/Math.Max(1,grid.RowDefinitions[2].ActualHeight+grid.RowDefinitions[4].ActualHeight),30,70);
                    ApplySizes();
                };
                thumb.DragCompleted+=delegate{Save();};
            }
            Main.Get<Button>("ResetLayout").Click+=delegate{
                config.Sidebar=Settings.DefaultSidebar;config.RosterHeight=253;config.LookupWidth=400;config.FeedShare=50;
                ApplySizes();Save();
            };
            ApplySizes();
        }
    }
}
