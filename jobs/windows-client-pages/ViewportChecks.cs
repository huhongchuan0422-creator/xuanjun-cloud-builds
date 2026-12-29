using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 13;
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        foreach(bool enterprise in new[]{true,false}){
            var win=new Workspace {ShowActivated=false,ShowInTaskbar=false,
                                   WindowStyle=WindowStyle.SingleBorderWindow,ResizeMode=ResizeMode.CanResize,
                                   UseLayoutRounding=!enterprise,Content=new DockPanel()};
            win.UsePlainCaption();
            if(enterprise)win.FitDesktopFrame(1156,884,820,550);
            else win.FitDesktopFrame(Math.Min(1300,SystemParameters.WorkArea.Width*.94),
               Math.Min(880,SystemParameters.WorkArea.Height*.94),850,600);
            win.Show();
            try{
                var sizes=enterprise
                    ?new[]{new[]{1140,761},new[]{1140,767},new[]{1140,806},new[]{806,525},new[]{1140,806}}
                    :new[]{new[]{1260,760},new[]{852,602},new[]{1260,835},new[]{1260,910},new[]{1260,836},new[]{1260,835}};
                foreach(var pair in sizes){
                    ReviewViewport.Set(win,pair[0],pair[1]);
                    win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    ReviewViewport.Check(win,(enterprise?"enterprise-":"general-")+pair[0]+"-"+pair[1]);
                }
            }finally{win.Close();}
        }
        app.Shutdown();return 0;
    }
}
