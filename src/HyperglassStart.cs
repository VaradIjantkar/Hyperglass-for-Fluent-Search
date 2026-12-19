using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

// Per-user Start menu entry. No resident process or startup registration.
internal static class HyperglassStart {
    static readonly string App=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        @"Fluent Search\FluentSearch.exe");
    static bool Running(){
        using(var self=Process.GetCurrentProcess()){
            int session=self.SessionId;
            foreach(var p in Process.GetProcessesByName("FluentSearch")){
                using(p)try{if(p.SessionId==session && !p.HasExited)return true;}catch{}
            }
        }
        return false;
    }
    static Process Launch(string args,string token){
        var settings=new ProcessStartInfo(App,args){
            WorkingDirectory=Path.GetDirectoryName(App), UseShellExecute=false
        };
        if(token!=null)settings.EnvironmentVariables["HYPERGLASS_LAUNCH_ID"]=token;
        return Process.Start(settings);
    }
    static void Prepare(){
        if(Running())return;
        string token=Guid.NewGuid().ToString("N");
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\Hyperglass.Ready."+token))
        using(var app=Launch("-startMinimized",token)){
            if(app==null)return;
            // Bound the wait even if the theme is disabled or a plugin fails.
            var clock=Stopwatch.StartNew();
            while(!app.HasExited && clock.ElapsedMilliseconds<5500){
                if(ready.WaitOne(50))break;
            }
        }
    }
    [STAThread] static int Main(){
        if(!File.Exists(App))return 2;
        try{
            bool first;
            using(var single=new Mutex(true,@"Local\Hyperglass.FluentSearch.Start",out first)){
                if(!first)return 0;
                try{Prepare();}catch{ /* fall through to Fluent Search's normal command */ }
                using(Launch("-forceShow",null)){}
            }
            return 0;
        }catch{return 1;}
    }
}