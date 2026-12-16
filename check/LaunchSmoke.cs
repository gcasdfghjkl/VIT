using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
namespace LocalWatch
{
    static class LaunchSmoke
    {
        [STAThread] public static int Main(){
            var watch=Stopwatch.StartNew();
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            bool tray=false,hidden=false,restored=false,disposed=false,rendered=false,seen=false,started=false;
            int captures=0;Dashboard instance=null;
            EventManager.RegisterClassHandler(typeof(Window),Window.LoadedEvent,new RoutedEventHandler((s,e)=>{
                var w=s as Window;
                if(w!=null && w.Content is SplashArt)seen=true;
            }));
            var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
            timeout.Tick+=delegate{app.Shutdown(2);};
            timeout.Start();
            app.Startup+=async delegate{
                await Launch.ShowAsync(app,()=>{
                    var cfg=new Settings();
                    cfg.Zones.Add(new Zone{Device="mock",Width=160,Height=180});
                    return cfg;
                },(settings,atlas)=>{
                    var board=new Dashboard(settings,false,atlas);
                    board.Main.ShowActivated=false;
                    board.Main.ShowInTaskbar=false;
                    board.Main.Opacity=0;
                    board.Main.SourceInitialized+=delegate{board.SetupTray();};
                    instance=board;
                    board.Main.ContentRendered+=delegate{
                        if(rendered)return;
                        rendered=true;
                        board.StartOnce(z=>{captures++;return new System.Drawing.Bitmap(160,180);});
                        started=app.MainWindow==board.Main && app.Windows.Count==1 && (string)board.Main.Get<Button>("Toggle").Content=="停止监控";
                        tray=board.HasTray;
                        board.Main.Dispatcher.BeginInvoke(new Action(delegate{
                            board.Main.WindowState=WindowState.Minimized;
                            hidden=!board.Main.IsVisible && board.HasTray;
                            board.RestoreMain();
                            restored=board.Main.IsVisible && board.Main.WindowState==WindowState.Normal;
                            board.Main.Close();
                        }));
                    };
                    return board;
                });
            };
            int exit=app.Run();disposed=instance!=null && !instance.HasTray;
            Console.WriteLine("Splash {0}, dashboard {1}, started {2}, mock captures {3}, exit {4}, total {5} ms",seen,rendered,started,captures,exit,watch.ElapsedMilliseconds);
            Console.WriteLine("tray "+tray+" hidden "+hidden+" restored "+restored+" disposed "+disposed);
            return tray && hidden && restored && disposed && seen && rendered && started && captures==1 && exit==0?0:1;
        }
    }
}
