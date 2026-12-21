using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    partial class Tactical
    {
        TextBlock channelMetric,hostileMetric,watchMetric,tackleMetric,queueMetric;

        TextBlock AddMetric(string label,string ink,string hint,Action action=null)
        {
            var strip=Get<StackPanel>("SituationStrip");
            var group=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            var caption=new TextBlock{Text=label,FontSize=13,VerticalAlignment=VerticalAlignment.Center};
            caption.SetResourceReference(TextBlock.ForegroundProperty,"SubText");
            var value=new TextBlock{FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            value.SetResourceReference(TextBlock.ForegroundProperty,ink);
            group.Children.Add(caption);group.Children.Add(value);
            if(action==null){group.ToolTip=hint;strip.Children.Add(group);}
            else{
                var button=new Button{Content=group,ToolTip=hint,Height=28,Padding=new Thickness(7,0,7,0)};
                button.Click+=delegate{action();};strip.Children.Add(button);
            }
            var line=new Border{Width=1,Height=17,Margin=new Thickness(11,0,11,0)};
            line.SetResourceReference(Border.BackgroundProperty,"LineBrush");strip.Children.Add(line);
            return value;
        }

        void SetupSituation()
        {
            channelMetric=AddMetric("频道","AccentSoft","日志匹配到的情报频道数，并非实时在线状态。点击选择频道。",ChooseChannel);
            SetChannelHealth(0,"读取中…");
            hostileMetric=AddMetric("敌对","InkDanger","仍有预警的星系数，同一星系只计一次，不代表人数。");
            watchMetric=AddMetric("隐投关注","InkPurple","当前隐投关注条目，含星系线索。点击查看角色及证据。",OpenWatches);
            tackleMetric=AddMetric("轻拦","InkWarn","当前报点或联判中出现轻型拦截舰的星系数。");
            queueMetric=AddMetric("核验队列","InkInfo","正在核验 / 全部待处理（含正在核验）。点击查看队列与自动核验设置。",ShowReviewPanel);
        }

        void SetChannelHealth(int count,string status)
        {
            string text=status.Contains("失败")?"异常":status.Contains("未找到")?"无日志":status.Contains("读取中")?"…":count.ToString();
            if(channelMetric.Text==text && (string)channelMetric.ToolTip==status)return;
            channelMetric.Text=text;channelMetric.ToolTip=status;
            channelMetric.SetResourceReference(TextBlock.ForegroundProperty,count>0 && !status.Contains("失败")?"AccentSoft":"InkWarn");
        }

        // Only the active frame counts. List filters, zoom and hidden bubbles do not change it.
        void RefreshSituation()
        {
            var frame=Chart.Intel;
            hostileMetric.Text=frame.Risk.Count+" 系";
            watchMetric.Text=frame.Watches.Count.ToString();
            var tackles=frame.ActiveReports.Values.Where(ReportedTackle).Select(r=>r.At.Id);
            tackleMetric.Text=tackles.Concat(frame.Watches.Where(w=>w.IsTackle).Select(w=>w.Latest.At.Id)).Distinct().Count()+" 系";
            int pending=ReviewPendingCount();
            queueMetric.Text=pending==0 && !config.AutoCovertReview?"未启动":ReviewRunningCount()+"/"+pending;
        }
    }
}
