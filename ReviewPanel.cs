using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    partial class Tactical
    {
        Border reviewPanel;
        TextBlock reviewSummary,reviewQueue,reviewRecent;

        static TextBlock ReviewText(string text,string brush="Dim",double size=13)
        {
            var label=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Margin=new Thickness(0,4,0,6)};
            label.SetResourceReference(TextBlock.ForegroundProperty,brush);
            return label;
        }
        void ReviewOption(Panel host,string title,bool value,Action<bool> apply)
        {
            var option=new CheckBox{Content=title,IsChecked=value,FontSize=14,Margin=new Thickness(0,6,0,5)};
            option.Click+=delegate{apply(option.IsChecked==true);board.Save();UpdateOverlay();};
            host.Children.Add(option);
        }
        internal void SetupReviewPanel()
        {
            if(reviewPanel!=null)return;
            reviewPanel=Get<Border>("ReviewPanel");
            var body=Get<StackPanel>("ReviewBody");
            Get<Button>("ReviewSettings").Click+=delegate{ShowReviewPanel();};
            var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
            var close=new Button{Content="关闭",Height=28,Padding=new Thickness(14,0,14,0),ToolTip="关闭隐投预警面板 (Esc)"};
            close.Click+=delegate{reviewPanel.Visibility=Visibility.Collapsed;};
            DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
            var title=ReviewText("隐投预警","TextBrush",18);title.FontWeight=FontWeights.SemiBold;
            header.Children.Add(title);body.Children.Insert(0,header);
            body.Children.Add(ReviewText("默认关闭。开启后会向 ESI／zKillboard 提交角色名或 ID。关闭总开关会保留分项设置，不影响手动核验。","InkWarn"));
            ReviewOption(body,"霍尔吉森 · 优先核验明确角色",config.ReviewHorkkisen,v=>config.ReviewHorkkisen=v);
            var bare=new WrapPanel();body.Children.Add(bare);
            ReviewOption(bare,"连续无舰型报告",config.ReviewBare,v=>config.ReviewBare=v);
            var count=new ComboBox{ItemsSource=new[]{2,3,4,5},SelectedItem=config.ReviewBareCount,Width=58,Height=26,
                Margin=new Thickness(12,3,6,3),ToolTip="同一角色连续无舰型报告的触发次数，默认 3 次"};
            count.SelectionChanged+=delegate{
                if(!(count.SelectedItem is int))return;
                config.ReviewBareCount=(int)count.SelectedItem;board.Save();UpdateOverlay();
            };
            bare.Children.Add(count);bare.Children.Add(ReviewText("次","TextBrush",14));
            ReviewOption(body,"已知 ID · 隐投线索舰型",config.ReviewKnownHull,v=>config.ReviewKnownHull=v);
            ReviewOption(body,"未知 ID · 首次明确高危舰型",config.ReviewUnknownHull,v=>config.ReviewUnknownHull=v);
            body.Children.Add(ReviewText("此项默认关闭。开启会额外把角色名发给 ESI 解析，匹配后按 ID 查询 zKillboard 统计和损失首页。仅限本次明确报告的高危舰型，不采用记忆或推测。","InkWarn"));
            reviewSummary=ReviewText("","AccentSoft",15);reviewSummary.FontWeight=FontWeights.SemiBold;
            reviewSummary.Margin=new Thickness(0,12,0,5);body.Children.Add(reviewSummary);
            body.Children.Add(ReviewText("手动优先，其次为霍尔吉森。重试时间为本机时间，仅仍满足自动条件的角色会再次排队。无结果不代表安全。"));
            reviewQueue=ReviewText("","TextBrush");body.Children.Add(reviewQueue);
            reviewRecent=ReviewText("");body.Children.Add(reviewRecent);
        }
        internal void ShowReviewPanel()
        {
            Get<Grid>("OptionsBar").Visibility=Visibility.Collapsed;
            reviewPanel.Visibility=Visibility.Visible;
            var scroll=reviewPanel.Child as ScrollViewer;
            if(scroll!=null)scroll.ScrollToTop();
            RefreshReviewPanel();
        }
        IEnumerable<KeyValuePair<string,CovertRecord>> ActiveReviews(DateTime now)
        {
            foreach(var pair in config.Covert)if(pair.Value.ActiveAt(now))yield return pair;
            foreach(var pair in Chart.ReviewOnly){
                CovertRecord live;
                if(pair.Value.ActiveAt(now) && (!config.Covert.TryGetValue(pair.Key,out live) || !live.ActiveAt(now)))yield return pair;
            }
        }
        static bool ReviewWaiting(CovertRecord r,DateTime now)
        {
            return !r.Reviewing && r.CheckUntil<=now && (r.ManualReview || r.AutoReviewEligible);
        }
        internal int ReviewPendingCount()
        {
            var now=DateTime.UtcNow;
            return ActiveReviews(now).Count(p=>p.Value.Reviewing || ReviewWaiting(p.Value,now));
        }
        internal int ReviewRunningCount()
        {
            return ActiveReviews(DateTime.UtcNow).Count(p=>p.Value.Reviewing);
        }
        internal void RefreshReviewPanel()
        {
            if(reviewPanel==null || reviewPanel.Visibility!=Visibility.Visible)return;
            var now=DateTime.UtcNow;
            var active=ActiveReviews(now).ToArray();
            int waiting=0,running=0,delayed=0;
            var queue=new List<string>();var recent=new List<string>();
            foreach(var pair in active.OrderByDescending(p=>p.Value.Reviewing).ThenByDescending(p=>ReviewWaiting(p.Value,now))
                .ThenByDescending(p=>p.Value.ManualReview).ThenByDescending(p=>config.ReviewHorkkisen && p.Value.HorkReviewAt(now))
                .ThenByDescending(p=>p.Value.Priority).ThenBy(p=>p.Value.CheckUntil).ThenByDescending(p=>p.Value.SeenTicks)){
                var r=pair.Value;
                string retry=r.RetryHint;
                bool pending=true;
                if(r.Reviewing)running++;
                else if(ReviewWaiting(r,now))waiting++;
                else if(retry!="")delayed++;
                else pending=false;
                if(!pending && recent.Count>=8)continue;
                string status=r.ReviewStatus;
                if(status=="")status=config.AutoCovertReview?"未触发":"未启动";
                string row=pair.Key+"　"+status+(r.ReviewReason==""?"":" · "+r.ReviewReason)+(retry==""?"":"\n"+retry);
                (pending?queue:recent).Add(row);
            }
            reviewSummary.Text="核验队列　等待 "+waiting+"　核验中 "+running+"　暂缓 "+delayed;
            reviewQueue.Text=queue.Count==0?"暂无排队或核验中的角色。":String.Join("\n\n",queue);
            reviewRecent.Text=recent.Count==0?"":"其他活跃角色（最多 8 人）\n"+String.Join("\n",recent);
        }
    }
}
