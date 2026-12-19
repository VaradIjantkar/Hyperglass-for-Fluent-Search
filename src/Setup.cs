using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("Hyperglass for Fluent Search")]
[assembly: AssemblyVersion("1.11.0.0")]
[assembly: AssemblyFileVersion("1.11.0.0")]
namespace HyperglassDistribution
{
    static class Setup
    {
        static bool Running(){
            using(var self = Process.GetCurrentProcess()){
                foreach(var process in Process.GetProcessesByName("FluentSearch"))
                    using(process) if(process.SessionId==self.SessionId && !process.HasExited)return true;
            }
            return false;
        }
        static Label Text(string text,int y,int height,float size,Color color,FontStyle style=FontStyle.Regular){
            return new Label{Text=text,Left=26,Top=y,Width=506,Height=height,ForeColor=color,
                Font=new Font("Segoe UI",size,style),UseMnemonic=false};
        }
        static Button Choice(string label,int x,int width,bool primary){
            var button=new Button{Text=label,Left=x,Top=265,Width=width,Height=47,
                ForeColor=primary?Color.FromArgb(9,31,43):Color.White,
                BackColor=primary?Color.FromArgb(141,220,255):Color.FromArgb(42,55,70),
                FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=0;
            return button;
        }
        [STAThread] static int Main(){
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try{Run();return 0;}
            catch(Exception e){MessageBox.Show(e.Message,"Hyperglass",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        }
        static void Run(){
            string app=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"Fluent Search\FluentSearch.exe");
            var package=new Package(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            bool installed=package.Installed;
            var win=new Form{Text="Hyperglass for Fluent Search",AutoScaleDimensions=new SizeF(96,96),
                AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(560,382),BackColor=Color.FromArgb(16,24,35),
                StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            var muted=Color.FromArgb(192,209,223);
            var live=Choice(installed?"Use live glass":"Install with live glass",27,242,true);
            var plain=Choice(installed?"Use Windows blur":"Install with Windows blur",281,250,false);
            var status=Text(installed?"Choose an effect. Quit Fluent Search before removal.":
                (Running()?"Fluent Search is open. Your changes take effect on its next restart.":
                "Installs and applies the theme and plugin to your Windows account, then opens Fluent Search."),100,64,11,Color.White);
            var remove=new LinkLabel{Text="Uninstall",Left=423,Top=337,Width=108,Height=29,Visible=installed,
                LinkColor=Color.FromArgb(255,186,182),Font=new Font("Segoe UI",10)};
            win.Controls.AddRange(new Control[]{
                Text("FLUENT SEARCH     /     1.11",24,25,10,Color.FromArgb(141,220,255),FontStyle.Bold),
                Text(installed?"Manage Hyperglass":"Hyperglass",48,48,23,Color.White,FontStyle.Bold),
                status,
                Text("Live glass reads the screen behind the visible launcher up to 30 times a second. Frames stay in memory and are never saved or uploaded. The launcher may be hidden in screenshots and screen sharing.",163,96,10.5f,muted),
                plain,live,Text("Windows blur uses no screen sampling.",335,40,10,muted),remove});
            win.Shown+=delegate{plain.Focus();};
            EventHandler apply=delegate(object sender,EventArgs e){
                try{
                    bool running=Running();
                    if(sender==remove){
                        if(running)throw new IOException("Quit Fluent Search from the system tray before removal.");
                        if(MessageBox.Show(win,"Remove Hyperglass for this Windows account?","Hyperglass",
                            MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                        MessageBox.Show(win,package.Remove(),"Hyperglass");
                    }else{
                        if(!File.Exists(app))throw new IOException("This build requires the desktop version of Fluent Search in Program Files.");
                        if(installed)package.SetLive(sender==live);
                        else package.Install(sender==live);
                        if(!running){
                            try{using(Process.Start(new ProcessStartInfo(package.Target(Package.Helper)){UseShellExecute=true})){}}
                            catch{MessageBox.Show(win,"Installed. Please open Fluent Search from Start.","Hyperglass");}
                        }else{
                            live.Visible=plain.Visible=remove.Visible=false;
                            status.Text=installed?"Saved. Reopen the launcher to use the new effect.":
                                "Installed. Quit Fluent Search from its tray icon and reopen it to load Hyperglass.";
                            return;
                        }
                    }
                    win.Close();
                }catch(Exception ex){MessageBox.Show(win,ex.Message,"Hyperglass",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            live.Click+=apply;plain.Click+=apply;remove.Click+=apply;
            Application.Run(win);
        }
    }
}