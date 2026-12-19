using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Rendering.Composition;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blast.Core.Interfaces;
using Blast.Core.Objects;
using Blast.Core.Results;

[assembly: AssemblyVersion("1.11.0.0")]
[assembly: AssemblyFileVersion("1.11.0.0")]
namespace Hyperglass;

public sealed class GlassPlugin : ISearchApplication
{
    readonly SearchApplicationInfo info=new("Hyperglass","Optical backdrop for the Hyperglass theme",Array.Empty<ISearchOperation>()) {
        AddMainSearchTag=false, SearchTagOnly=true, MinimumSearchLength=1, IsProcessSearchEnabled=false,
        DefaultSearchTags=new List<SearchTag>(), CacheResults=false, SupportsRecentSearch=false
    };
    // Register at the earliest UI dispatch. The loader runs on a worker, so
    // neither block it nor read a partially constructed window from this thread.
    public ValueTask LoadSearchApplicationAsync(){
        _=StartWhenReady();
        return ValueTask.CompletedTask;
    }
    static async Task StartWhenReady(){
        try{
            for(int i=0;Application.Current==null && i<80;i++)
                await Task.Delay(25).ConfigureAwait(false);
            if(Application.Current!=null)
                Dispatcher.UIThread.Post(GlassWindow.Install,DispatcherPriority.Send);
        }catch{Guard.Stop();}
    }
    public SearchApplicationInfo GetApplicationInfo()=>info;
    public async IAsyncEnumerable<ISearchResult> SearchAsync(SearchRequest request,
        [EnumeratorCancellation] CancellationToken token){await Task.CompletedTask;yield break;}
    public ValueTask<IHandleResult> HandleSearchResult(ISearchResult r)=> new(new HandleResult(false,false));
}

// A failed first render must never retrigger the renderer on the next launch.
internal static class Guard {
    internal static readonly bool Live = string.Equals(Path.GetFileName(Environment.ProcessPath),
        "FluentSearch.exe",StringComparison.OrdinalIgnoreCase);
    internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"FluentSearchProjects\Hyperglass\Release-1.11");
    internal static int FrameRate(){
        if(!Live)return 0;
        try {
            var value=File.ReadAllText(Path.Combine(Folder,"refresh-hz.txt"));
            if(int.TryParse(value,out var rate) && rate>0)return Math.Clamp(rate,8,30);
        } catch {}
        return 0; // Fail closed to Windows composition when disabled or unreadable.
    }
    internal static string StartMode="";
    internal static void SignalReady(){
        try{
            const string variable="HYPERGLASS_LAUNCH_ID";
            string token=Environment.GetEnvironmentVariable(variable);
            if(!Guid.TryParseExact(token,"N",out var id))return;
            Environment.SetEnvironmentVariable(variable,null);
            using var ready=EventWaitHandle.OpenExisting(@"Local\Hyperglass.Ready."+id.ToString("N"));
            ready.Set();
            StartMode=" / Start ready";
        }catch{ /* A direct launch or an expired helper needs no notification. */ }
    }
    internal static void NormalExit(){
        if(!Live || Blocked || (!checking && !confirming))return;
        try{File.Delete(Marker);}catch{}
    }
    static string Marker=>Path.Combine(Folder,"first-render.pending");
    static bool checking,confirming,passed;
    static string rendered;
    internal static bool Blocked;
    internal static void State(string state){
        if(!Live)return;
        try{File.WriteAllText(Path.Combine(Folder,"renderer.status"),state);}catch{}
    }
    static bool pickerConfirmed;
    internal static void PickerReady(){
        if(!Live || pickerConfirmed)return;
        pickerConfirmed=true;
        try{File.WriteAllText(Path.Combine(Folder,"picker.status"),"Hyperglass included in Personalization");}catch{}
    }
    internal static void Stop(){Blocked=true;State("Native fallback");}
    internal static bool Arm(){
        if(Blocked)return false;
        if(!Live||passed||checking||confirming)return true;
        try {
            using var marker=File.Open(Marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            checking=true;
            State("Starting");
            return true;
        }catch{Stop();return false;}
    }
    internal static void DismissedBeforeDisplay(){
        if(!checking || Blocked || !Live)return;
        try{
            File.Delete(Marker);
            checking=false;
        }catch{Stop();}
    }
    internal static void Displayed(string mode){
        if(Blocked)return;
        mode+=StartMode;
        if(passed) {
            if(rendered!=mode) {rendered=mode;State(mode);}
            return;
        }
        rendered=mode;
        if(!checking)return;
        checking=false;
        confirming=true;
        _=Confirm();
    }
    static async Task Confirm(){
        try{
            await Task.Delay(4000).ConfigureAwait(false);
            Dispatcher.UIThread.Post(()=>{
                try {
                    if(Blocked)return;
                    File.Delete(Marker);
                    confirming=false;
                    passed=true;
                    State(rendered);
                } catch {Stop();}
            },DispatcherPriority.Background);
        }catch{Stop();}
    }
}

internal sealed class GlassWindow
{
    internal const string ThemeId="d292521b-0669-4891-8b73-a4398d67ee27";
    static readonly ConditionalWeakTable<Window,GlassWindow> Sessions = new();
    // Personalization builds a separate 12-item snapshot rather than binding
    // the full theme collection. Add the already-loaded object to that view
    // before the host binds SelectedItem. Leave the catalog and selection alone.
    static void IncludeHyperglass(ListBox box){
        try{
            var vm=box.DataContext;
            if(vm==null || vm.GetType().FullName!="Blast.Logics.ViewModels.AppearanceViewModel"
                || box.ItemsSource==null)return;
            var all=vm.GetType().GetProperty("FluentSearchThemes")?.GetValue(vm) as System.Collections.IList;
            if(all==null || all.Count<=12 || ReferenceEquals(all,box.ItemsSource))return;
            var tiles=box.ItemsSource.Cast<object>().Take(13).ToList();
            if(tiles.Count!=12 || !tiles.All(all.Contains))return;
            var glass=all.Cast<object>().FirstOrDefault(t=>t!=null &&
                string.Equals(t.GetType().GetProperty("Id")?.GetValue(t) as string,ThemeId,StringComparison.OrdinalIgnoreCase));
            if(glass==null)return;
            if(!tiles.Contains(glass))tiles.Insert(2,glass);
            else{
                // When Hyperglass is the selected item, the host moves it
                // to the front and leaves the last built-in tile out.
                var omitted=all.Cast<object>().Take(12).FirstOrDefault(t=>!tiles.Contains(t));
                if(omitted==null)return;
                tiles.Add(omitted);
            }
            box.SetCurrentValue(ItemsControl.ItemsSourceProperty,tiles);
            if(box.Items.Contains(glass))Guard.PickerReady();
        }catch{ /* Keep the native picker if a future template changes. */ }
    }
    static bool registered;
    static bool Launcher(Window w)=>w.GetType().FullName=="Blast.Views.NewSearchWindow";
    static string Appearance(){
        if(!Guard.Live)return ThemeId;
        string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Blast\Settings\Appearance.json");
        try{return File.ReadAllText(file);}catch{return "";}
    }
    static bool Enabled()=>!Guard.Live || (Preset.Active() ?? Appearance().Contains(ThemeId,StringComparison.OrdinalIgnoreCase));
    static void Attach(Window w) {
        if (!Launcher(w)) return;
        try {
            var session=Sessions.GetValue(w,key=>new GlassWindow(key));
            if (!w.IsVisible) session.Reset(true);
            else if(!session.Native || Sample.Visible(session.Handle))session.Begin();
        } catch(Exception) { /* Keep the launcher's native fallback. */ }
    }
    internal static void Install() {
        if(registered) return;
        registered=true;
        try {
        try{Preset.Initialize();}catch{ /* preserve normal launcher startup */ }
        Window.WindowOpenedEvent.AddClassHandler<Window>((w,_)=>Attach(w));
        Visual.IsVisibleProperty.Changed.AddClassHandler<Window>((w,_)=>Attach(w));
        if(Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime){
            lifetime.Exit+=(_,_)=>Guard.NormalExit();
            foreach(var w in lifetime.Windows.ToArray()) Attach(w);
        }
        ItemsControl.ItemsSourceProperty.Changed.AddClassHandler<ListBox>((box,_)=>IncludeHyperglass(box));
        Guard.State("Waiting for launcher - Hyperglass 1.11");
        }catch{Guard.Stop();}
        finally{Guard.SignalReady();}
    }

    readonly Window win;
    readonly List<IDisposable> overrides=new();
    readonly HashSet<Control> styled=new();
    ImageBrush brush;
    WriteableBitmap bitmap,spare;
    int epoch,revision,rate;
    bool opening,queued,hasFrame;
    IntPtr excluded;
    bool synchronized;
    readonly SemaphoreSlim worker=new(1,1);
    bool Native=>Guard.Live && win.GetType().Assembly.GetName().Name=="FluentSearch";
    IntPtr Handle=>win.TryGetPlatformHandle()?.Handle??IntPtr.Zero;
    Region? shown;
    Control root;
    internal GlassWindow(Window w) {
        win=w;
        w.Closed+=(_,_)=>{
            closed=true;Reset();
            if(Native)try{Win32Properties.RemoveWndProcHookCallback(win,WindowMessage);}catch{}
        };
        if(Native) Win32Properties.AddWndProcHookCallback(w,WindowMessage);
        w.Activated+=(_,_)=>{
            try{
                if(!Native || Guard.Blocked || !w.IsVisible)return;
                if(!opening)Begin();
                else if(!hasFrame)Queue();
            } catch { /* Keep native appearance. */ }
        };
        w.PropertyChanged+=(_,e)=>{
            if(e.Property==Window.SizeToContentProperty){
                try{ModeChanged();}catch{ReleaseMask();}
                return;
            }
            if(e.Property!=Window.WindowStateProperty || !Native)return;
            try {
                if(win.WindowState==WindowState.Minimized)NativeHide();
                else if(win.IsVisible && Sample.OnScreen(Handle))Begin();
            }catch{}
        };
        w.PositionChanged+=(_,_)=>Queue();
        w.SizeChanged+=(_,_)=>Queue();
    }
    // Observe only our own launcher HWND. Fluent's fast hide uses native ShowWindow
    // while Avalonia IsVisible stays true. Never consume or modify a window message.
    IntPtr WindowMessage(IntPtr hwnd,uint message,IntPtr wp,IntPtr lp,ref bool handled){
        try {
            if(message==0x18){ // WM_SHOWWINDOW
                if(wp==IntPtr.Zero)NativeHide();
                else Begin();
            }else if(message==0x46 && lp!=IntPtr.Zero){ // WM_WINDOWPOSCHANGING
                int flags=Marshal.ReadInt32(lp,2*IntPtr.Size+16);
                if((flags&0x80)!=0)NativeHide();
                else if((flags&0x40)!=0)Begin();
            }
        } catch { /* Keep the native launcher usable. */ }
        return IntPtr.Zero;
    }
    void NativeHide(){
        if(!opening)return;
        // Invalidate any outstanding render immediately. Defer style changes until
        // Windows has returned from ShowWindow to avoid re-entering the layout pass.
        int token=++epoch;
        opening=queued=false;
        Guard.DismissedBeforeDisplay();
        ReleaseCapture();
        Dispatcher.UIThread.Post(()=>{if(token==epoch && !opening)Reset(true);},DispatcherPriority.Send);
    }
    void Begin(){
        if(closed)return;
        if(Guard.Blocked || !Enabled()){
            if(firstPaint!=null || opening)Reset();
            return;
        }
        if(!opening){
            if(root!=null || brush!=null)Reset(true);
            opening=true;
            rate=Guard.FrameRate();
            paintMode="";
            StartPaintDeadline();
        }
        Queue();
    }
    void ReleaseCapture(){
        var handle=excluded;
        excluded=IntPtr.Zero;
        synchronized=false;
        if(handle!=IntPtr.Zero)try{Sample.End(handle);}catch{}
    }
    // The OS can present the previous composition before the first dispatcher
    // callback on a recycled HWND. Park only its empty visual layer on hide.
    // A new opening must supply its own pixels before that layer is exposed.
    IDisposable firstPaint;
    Visual heldLayer;
    bool closed,waiting;
    string paintMode="";
    void HoldLayer(){
        if(closed || win.Content is not Visual layer || layer==win)return;
        while(layer.GetVisualParent() is Visual parent && parent!=win)layer=parent;
        if(heldLayer==layer && firstPaint!=null)return;
        var lease=layer.SetValue(Visual.OpacityProperty,0d,BindingPriority.Animation);
        var previous=firstPaint;
        firstPaint=lease;
        heldLayer=layer;
        previous?.Dispose();
    }
    void PrepareFirstPaint(){
        if(!opening || hasFrame || !waiting || closed)return;
        try{HoldLayer();SyncUnderlay();}catch{ShowFirstPaint();}
    }
    void StartPaintDeadline(){
        waiting=true;
        int token=epoch;
        // Ignore deadlines that belong to an earlier shortcut press.
        DispatcherTimer.RunOnce(()=>{
            if(epoch!=token || !opening || !waiting)return;
            paintMode=" / first frame timeout";
            ShowFirstPaint();
        },TimeSpan.FromMilliseconds(240));
    }
    void ShowFirstPaint(){
        waiting=false;
        var paint=firstPaint;firstPaint=null;heldLayer=null;
        try{paint?.Dispose();}catch{}
        SyncUnderlay();
    }
    void Queue(){
        if(!opening || Guard.Blocked)return;
        ++revision;
        if(queued)return;
        queued=true;
        int token=epoch;
        try {
            Dispatcher.UIThread.Post(()=>{
                if(token!=epoch)return;
                queued=false;
                _=Refresh(token,revision);
            },waiting?DispatcherPriority.Send:DispatcherPriority.Loaded);
        }catch{Fallback();}
    }
    // The host switches the "expanded" class on these elements. Hold only
    // its visual metrics at their expanded values; keep the original text box,
    // bindings, commands, focus, selection and input handlers intact.
    Control header;
    double preferredHeight=570,lastFullHeight,barHeight=64;
    bool motion=true;
    int duration=300;
    void HeaderStyle(){
        if(header!=null || root is not DockPanel)return;
        var nodes=root.GetVisualDescendants().OfType<Control>().Where(n=>n.Name!=null).ToArray();
        var host=nodes.FirstOrDefault(n=>n.Name=="SearchHeaderHost");
        if(host==null || !nodes.Any(n=>n.Name=="SearchSurface" && n is Border)
            || !nodes.Any(n=>n.Name=="SearchTextBox"))return;
        header=host;
        try{
            using var config=System.Text.Json.JsonDocument.Parse(Appearance());
            foreach(var item in config.RootElement.EnumerateArray()){
                if(!item.TryGetProperty("SettingName",out var n)||!item.TryGetProperty("Value",out var v))continue;
                switch(n.GetString()){
                    case "SavedWindowHeight":preferredHeight=Math.Clamp(v.GetDouble(),180,2160);break;
                    case "SearchBarSize":barHeight=Math.Clamp(v.GetDouble(),32,90)+12;break;
                    case "EnableAnimations":motion=v.GetBoolean();break;
                    case "AnimationDuration":duration=Math.Clamp(v.GetInt32()+150,220,400);break;
                }
            }
        }catch{}
        var inset=new Thickness(8,8,8,4);
        var corner=new CornerRadius(18);
        if(host.TryFindResource("SearchIslandCornerRadius",out var val) && val is CornerRadius resource)corner=resource;
        foreach(var c in nodes){
            if(c.Name is not ("SearchSurface" or "SearchTextBox" or "SearchIslandChrome" or "SearchHeaderBackdrop"
                or "SearchAmbientLayer" or "EmptySearchHint"))continue;
            Override(c,Avalonia.Animation.Animatable.TransitionsProperty,(Avalonia.Animation.Transitions)null);
            switch(c.Name){
                case "SearchSurface" when c is Border surface:
                    Override(surface,Layoutable.MarginProperty,inset);
                    Override(surface,Decorator.PaddingProperty,new Thickness(8,0,10,0));
                    Override(surface,Border.CornerRadiusProperty,corner);
                    break;
                case "SearchIslandChrome" when c is Border chrome:
                    Override(chrome,Layoutable.MarginProperty,inset);
                    Override(chrome,Visual.OpacityProperty,1d);
                    Override(chrome,Border.CornerRadiusProperty,corner);
                    break;
                case "SearchTextBox" when c is TemplatedControl text:
                    Override(text,TemplatedControl.PaddingProperty,new Thickness(0,3,6,3));
                    break;
                case "SearchHeaderBackdrop":Override(c,Visual.OpacityProperty,0d);break;
                case "SearchAmbientLayer":Override(c,Visual.OpacityProperty,.10d);break;
                case "EmptySearchHint":Override(c,Visual.IsVisibleProperty,false);break;
            }
        }
    }
    int LensHeight(Region area){
        double height=area.Height/area.Scale;
        if(height>110){lastFullHeight=height;return area.Height;}
        double chrome=Math.Max(0,win.ClientSize.Height-root.Bounds.Height);
        double reference=lastFullHeight>110 ? lastFullHeight : preferredHeight-chrome;
        return (int)Math.Round(Math.Max(height,reference)*area.Scale);
    }

    // Windows acrylic is sized by the HWND, outside both compositor clips.
    // Use a clear window under our own blurred pixels. Keep the host's binding
    // intact so fallback, dismissal and theme changes restore its own effect.
    static readonly IReadOnlyList<WindowTransparencyLevel> ClearWindow =
        Array.AsReadOnly(new[]{WindowTransparencyLevel.Transparent});
    IDisposable clearLease;
    bool optical;
    void SyncUnderlay(){
        bool clear=firstPaint!=null || (opening && (optical || clip!=null));
        if(clear==(clearLease!=null))return;
        try{
            if(clear){
                clearLease=win.SetValue(TopLevel.TransparencyLevelHintProperty,ClearWindow,BindingPriority.Animation);
            }else{
                var lease=clearLease;clearLease=null;
                lease?.Dispose();
            }
        }catch{ /* Keep the host usable when transparency is unavailable. */ }
    }
    string UnderlayStatus()=>win.ActualTransparencyLevel==WindowTransparencyLevel.Transparent
        ?" / clear underlay":" / system underlay";

    // Move a rounded mask on the compositor. Its child gets the exact opposite
    // translation in the same commit, so the desktop, glyphs and caret never slide.
    sealed class RevealEase : Avalonia.Animation.Easings.Easing {
        public override double Ease(double t){
            double u=1-t;
            // Ease into the first frames, then slow to a quiet stop.
            return 1-u*u*u*(1+2.8*t);
        }
    }
    static readonly RevealEase Curve=new();
    int animation;
    IDisposable hold,clipLease,shellLease;
    Visual shellHost;
    RectangleGeometry clip;
    CompositionVisual shell,content;
    double shownHeight,shellX,shellY,from,to,ms;
    long started;
    bool closing,composed,preparing;
    string motionMode="";
    double Progress()=>started==0?0:Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds/ms,0,1);
    static void Restore(CompositionVisual v){
        if(v==null || v.IsDisposed)return;
        try{
            v.StopAnimation(nameof(v.Translation));
            // Also synchronize the base value after an animation finished away from zero.
            v.Translation=new Vector3D(0,.001,0);
            v.Translation=default;
        }catch{}
    }
    void ReleaseMask(){
        ++animation;
        if(composed){Restore(shell);Restore(content);}
        composed=closing=preparing=false;
        started=0;
        shell=content=null;
        clipLease?.Dispose();clipLease=null;clip=null;
        shellLease?.Dispose();shellLease=null;shellHost=null;
        var saved=hold;hold=null;saved?.Dispose();
        SyncUnderlay();
    }
    void Mask(double height){
        shownHeight=height;
        if(clip==null){
            Visual outer=root,inner=null;
            for(int i=0;i<24 && outer.GetVisualParent() is Visual parent && parent!=win;i++){
                inner=outer;outer=parent;
            }
            if(inner!=null && outer.Clip==null && root.TranslatePoint(default,outer) is Point p){
                shellX=p.X;shellY=p.Y;
                shellHost=outer;
                shell=ElementComposition.GetElementVisual(outer);
                content=ElementComposition.GetElementVisual(inner);
            }
        }
        // This host caches clip geometry on the render side. Publish a new
        // instance when changing the shape instead of mutating Rect in place.
        clipLease?.Dispose();
        clip=new RectangleGeometry{Rect=new Rect(0,0,root.Bounds.Width,height),RadiusX=22,RadiusY=22};
        clipLease=root.SetValue(Visual.ClipProperty,clip,BindingPriority.Animation);
        SyncUnderlay();
        if(shellHost!=null){
            shellLease?.Dispose();
            var shape=new RectangleGeometry{Rect=new Rect(shellX,shellY,root.Bounds.Width,height),RadiusX=22,RadiusY=22};
            shellLease=shellHost.SetValue(Visual.ClipProperty,shape,BindingPriority.Animation);
        }
    }
    void Slide(CompositionVisual v,int sign,bool reverse){
        var a=v.Compositor.CreateVector3DKeyFrameAnimation();
        a.Duration=TimeSpan.FromMilliseconds(ms);
        double full=root.Bounds.Height;
        // During reversal the compositor uses the actual in-flight value.
        if(!reverse)a.InsertKeyFrame(0,new Vector3D(0,sign*(from-full),0));
        a.InsertKeyFrame(1,new Vector3D(0,sign*(to-full),0),Curve);
        v.StartAnimation(nameof(v.Translation),a);
    }
    void Finish(int id){
        if(id!=animation)return;
        if(closing && hold!=null){
            // Keep the last clipped frame until the host has actually shrunk.
            var saved=hold;hold=null;saved.Dispose();
            DispatcherTimer.RunOnce(()=>{if(id==animation)ReleaseMask();},TimeSpan.FromMilliseconds(100));
        }else ReleaseMask();
    }
    async Task EndAfterCommit(int id){
        try{
            await shell.Compositor.RequestCommitAsync();
            if(id!=animation)return;
            started=System.Diagnostics.Stopwatch.GetTimestamp();
            await Task.Delay((int)Math.Ceiling(ms)+17);
            Finish(id);
        }catch{if(id==animation)ReleaseMask();}
    }
    void Animate(bool down){
        if(root==null || !opening){ReleaseMask();return;}
        int id=++animation;
        preparing=false;
        closing=!down;
        bool reverse=composed;
        if(reverse)shownHeight=from+(to-from)*Curve.Ease(Progress());
        from=shownHeight;to=down?root.Bounds.Height:barHeight;
        double span=Math.Max(1,root.Bounds.Height-barHeight);
        ms=Math.Max(100,(down?duration:duration-35)*Math.Sqrt(Math.Min(1,Math.Abs(to-from)/span)));
        started=0;
        DispatcherTimer.RunOnce(()=>{if(id==animation)ReleaseMask();},TimeSpan.FromMilliseconds(duration+350));
        if(shell!=null && content!=null && !shell.IsDisposed && !content.IsDisposed &&
            (reverse || (shell.Translation==default && content.Translation==default))){
            composed=true;
            motionMode=down?" / compositor open":" / compositor close";
            Mask(root.Bounds.Height);
            Slide(shell,1,reverse);
            Slide(content,-1,reverse);
            _=EndAfterCommit(id);
            return;
        }
        motionMode=down?" / fallback open":" / fallback close";
        // A third-party window template may not have an independent shell.
        void Frame(TimeSpan _){
            if(id!=animation)return;
            try{
                if(!opening || root==null || !win.IsVisible){ReleaseMask();return;}
                if(started==0)started=System.Diagnostics.Stopwatch.GetTimestamp();
                double t=Progress();
                Mask(from+(to-from)*Curve.Ease(t));
                if(t>=1)Finish(id);
                else win.RequestAnimationFrame(Frame);
            }catch{ReleaseMask();}
        }
        win.RequestAnimationFrame(Frame);
    }
    void ModeChanged(){
        if(header==null || !opening || !hasFrame || !motion || root==null)return;
        bool toBar=win.SizeToContent==SizeToContent.Height;
        if(toBar && root.Bounds.Height>barHeight+4 && !closing){
            if(preparing){ReleaseMask();return;}
            hold??=root.SetValue(Layoutable.MinHeightProperty,root.Bounds.Height,BindingPriority.Animation);
            if(clip==null)Mask(root.Bounds.Height);
            Animate(false);
        }else if(!toBar && closing){
            var saved=hold;hold=null;saved?.Dispose();
            Animate(true);
        }
    }
    void RootSize(object sender,SizeChangedEventArgs e){
        try{
            if(header!=null && motion && opening && hasFrame && root!=null){
                double before=e.PreviousSize.Height,after=e.NewSize.Height;
                if(before>0 && before<=110 && after>110 && !closing){
                    barHeight=before;
                    // The compact brush cannot cover the panel. Publish the new
                    // pixels and both animations together in one compositor batch.
                    Mask(before);
                    preparing=true;
                    int id=++animation;
                    DispatcherTimer.RunOnce(()=>{if(id==animation)ReleaseMask();},TimeSpan.FromMilliseconds(400));
                }else if(after<=110 && before>110)ReleaseMask();
            }
        }catch{ReleaseMask();}
        Queue();
    }
    void Fallback(){
        Guard.Stop();
        Reset();
    }
    internal void Reset(bool hiding=false) {
        ++epoch;
        if(opening)Guard.DismissedBeforeDisplay();
        bool park=hiding && Native && !closed && !Guard.Blocked &&
            (opening || root!=null || firstPaint!=null);
        opening=queued=hasFrame=optical=waiting=false;
        if(park){
            try{HoldLayer();}catch{ShowFirstPaint();}
        }else ShowFirstPaint();
        if(root!=null)root.SizeChanged-=RootSize;
        ReleaseMask();
        header=null;
        root=null;
        shown=null;
        ReleaseCapture();
        foreach(var change in overrides.AsEnumerable().Reverse().ToArray()){
            try{change?.Dispose();}catch{}
        }
        overrides.Clear();
        styled.Clear();
        try{if(brush!=null)brush.Source=null; bitmap?.Dispose();spare?.Dispose();}catch{}
        brush=null;
        bitmap=spare=null;
    }
    Region? Bounds(out Region? client) {
        var handle=win.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        float scale=(float)win.RenderScaling;
        client=Sample.Client(handle,scale);
        if(!client.HasValue||root==null)return null;
        var origin=client.Value;
        double x=0,y=0;
        int depth=0;
        for(Visual node=root;node!=null&&node!=win;node=node.GetVisualParent()){
            if(++depth>32)return null;
            x+=node.Bounds.X;y+=node.Bounds.Y;
        }
        var view=new Region(origin.X+(int)Math.Round(x*scale),origin.Y+(int)Math.Round(y*scale),
            (int)Math.Round(root.Bounds.Width*scale),(int)Math.Round(root.Bounds.Height*scale),scale);
        return view.Sane?view:null;
    }
    bool Valid(int token,int version)=>token==epoch && revision==version && opening && win.IsVisible && (!Native || Sample.OnScreen(Handle)) && !Guard.Blocked;
    // One worker per window. Any move, resize or hide supersedes the old loop.
    async Task Refresh(int token,int version){
        try {
            if(!Valid(token,version)){
                // Fast show may have arrived a few milliseconds before uncloak.
                if(token==epoch && version==revision && opening && waiting && !Guard.Blocked)
                    DispatcherTimer.RunOnce(()=>{
                        if(token==epoch && version==revision && opening && waiting)Queue();
                    },TimeSpan.FromMilliseconds(12));
                return;
            }
            if(root==null){
                root=win.Content as Control??win;
                if(root!=win)root.SizeChanged+=RootSize;
            }
            PrepareFirstPaint();
            HeaderStyle();
            if(hasFrame && clip==null)await Task.Delay(8);
            if(!Valid(token,version))return;
            if(!Enabled()){Reset();return;}
            var next=Bounds(out var native);
            if(next==null || native==null || !Guard.Arm()){
                if(Guard.Blocked){Reset();return;}
                ReleaseCapture();
                optical=false;SyncUnderlay();
                if(brush!=null)brush.Source=null;
                return;
            }
            var area=next.Value;
            var client=native.Value;
            var hwnd=Handle;
            if(brush!=null && shown is Region previous &&
                (area.X!=previous.X || area.Y!=previous.Y || area.Scale!=previous.Scale))brush.Source=null;
            bool live=Native && rate>0 && client.Contains(area) && (long)area.Width*area.Height<=2500000;
            if(live && excluded==IntPtr.Zero){
                try{if(Sample.Start(hwnd))excluded=hwnd;}catch{}
            }
            live=live && excluded==hwnd && hwnd!=IntPtr.Zero;
            if(!live)ReleaseCapture();
            // Suppress the full-window effect before the very first live frame.
            if(live && !hasFrame){optical=true;SyncUnderlay();}
            string mode=area.Height/area.Scale>110?"expanded":"compact";
            using var feed=new Backdrop(area,LensHeight(area));
            bool first=true;
            int still=0,rendered=0,blank=0;
            long check=Environment.TickCount64+1200;
            while(Valid(token,version)){
                long start=Environment.TickCount64;
                if(start>=check){
                    if(!Enabled()){Reset();return;}
                    int preferred=Guard.FrameRate();
                    if(preferred!=rate){
                        rate=preferred;
                        if(rate==0)ReleaseCapture();
                        Queue();return;
                    }
                    check=start+1200;
                }
                if(Bounds(out var current)!=area || current!=client){Queue();return;}
                await worker.WaitAsync();
                Update action;
                try {
                    if(!Valid(token,version))return;
                    action=await Task.Run(()=>{
                        bool ok=false;
                        if(live && Volatile.Read(ref epoch)==token && Volatile.Read(ref revision)==version){
                            try{
                                ok=Sample.Read(hwnd,client,area,feed.Frames.Raw,!synchronized);
                            } catch { /* show the live system backdrop */ }
                        }
                        var result=feed.Process(ok);
                        if(result==Update.Native || (result==Update.Blank && blank==0))feed.Native();
                        return result;
                    });
                } finally{worker.Release();}
                if(!Valid(token,version))return;
                if(Bounds(out var actual)!=area || actual!=client){Queue();return;}
                if(action==Update.Native){live=false;ReleaseCapture();}
                blank=action==Update.Blank ? blank+1 : 0;
                if(action!=Update.Still && blank<=1){
                    optical=action==Update.Draw;
                    SyncUnderlay();
                    bool layout=first || shown!=area;
                    Display(feed.Frames.Output,area.Width,area.Height,area.Scale,layout);
                    if(!hasFrame){
                        if(firstPaint!=null)paintMode=" / glass first";
                        ShowFirstPaint();
                    }
                    Array.Clear(feed.Frames.Output);
                    shown=area;hasFrame=true;still=0;
                    if(preparing && area.Height/area.Scale>110){
                        try{Animate(true);}catch{ReleaseMask();}
                    }
                    if(action==Update.Draw){synchronized=true;++rendered;}
                    Guard.Displayed((!live || blank>0 ? "Windows live backdrop" : rendered==1 ? "Live glass ready" : "Live glass updated")+" / "+mode+motionMode+UnderlayStatus()+paintMode);
                }else still++;
                first=false;
                if(!live)return;
                int period=blank>0?250:still>=6?Math.Max(110,1000/rate):1000/rate;
                int delay=Math.Max(1,period-(int)(Environment.TickCount64-start));
                await Task.Delay(delay);
            }
        }catch(Exception){if(token==epoch && version==revision)Fallback();}
        finally{
            if(token==epoch && version==revision && excluded!=IntPtr.Zero)
                ReleaseCapture();
        }
    }
    void Override<T>(AvaloniaObject host,StyledProperty<T> key,T value){
        overrides.Add(host.SetValue(key,value,BindingPriority.Animation));
    }
    static LinearGradientBrush Reflection(bool edge){
        var gradient=new LinearGradientBrush{
            StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),
            EndPoint=new RelativePoint(1,1,RelativeUnit.Relative)
        };
        if(edge){
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(82,222,246,255),0));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(24,176,214,246),.18));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(10,127,168,208),.55));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(46,206,230,249),1));
        }else{
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(17,203,229,248),0));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(4,126,167,205),.32));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(20,4,9,16),.70));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(8,174,207,238),1));
        }
        return gradient;
    }
    internal void Display(int[] pixels,int width,int height,float scale,bool layout){
        if(spare!=null && (spare.PixelSize.Width!=width || spare.PixelSize.Height!=height ||
                Math.Abs(spare.Dpi.X-96*scale)>.001)){spare.Dispose();spare=null;}
        var next=spare??new WriteableBitmap(new PixelSize(width,height),new Vector(96*scale,96*scale),PixelFormat.Bgra8888,AlphaFormat.Premul);
        spare=null;
        using(var buffer=next.Lock()){
            for(int y=0;y<height;y++)Marshal.Copy(pixels,y*width,buffer.Address+buffer.RowBytes*y,width);
        }
        if(brush==null) {
            brush=new ImageBrush{Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top};
            var root=win.Content as Control;

            // Apply to the top content surface, below all glyphs and hit targets.
            Override<IBrush>(win,TemplatedControl.BorderBrushProperty,Brushes.Transparent);
            if(root is Border border) {
                Override<IBrush>(border,Border.BorderBrushProperty,Brushes.Transparent);
                Override<IBrush>(border,Border.BackgroundProperty,brush);
            }
            else if(root is Panel panel) Override<IBrush>(panel,Panel.BackgroundProperty,brush);
            else if(root is TemplatedControl control) Override<IBrush>(control,TemplatedControl.BackgroundProperty,brush);
            else Override<IBrush>(win,TemplatedControl.BackgroundProperty,brush);
        }
        // Results and home content may not exist when a compact launcher opens.
        // Style each new surface once as it appears, without re-running on every layout.
        if(layout){
            var nodes=win.GetVisualDescendants().OfType<Control>().Where(c=>c.Name!=null).ToArray();
            var veil=Reflection(false);
            var line=Reflection(true);
            foreach(var c in nodes) {
                if(c==root || styled.Contains(c))continue;
                if(c.Name=="SearchIconBorder"||c.Name=="SearchIdentityIcon"){
                    styled.Add(c);
                    Override(c,Visual.IsVisibleProperty,false);
                }
                if(c.Name is "SearchSurface" or "HomePinnedSection" or "HomeResultsCard"
                    or "DisplayedSearchResultPane" or "ResultIdentityCard" or "ResultCommandCard" or "SearchIslandChrome" or "SearchHeaderBackdrop") {
                    styled.Add(c);
                    bool outer=c.Name is "SearchIslandChrome" or "SearchSurface" or "SearchHeaderBackdrop";
                    IBrush fill=outer?Brushes.Transparent:veil;
                    if(c is Border card) {
                        Override<IBrush>(card,Border.BackgroundProperty,fill);
                        Override<IBrush>(card,Border.BorderBrushProperty,outer?Brushes.Transparent:line);
                    } else if(c is Panel bg) Override<IBrush>(bg,Panel.BackgroundProperty,fill);
                    else if(c is TemplatedControl host){
                        Override<IBrush>(host,TemplatedControl.BackgroundProperty,fill);
                        if(outer)Override<IBrush>(host,TemplatedControl.BorderBrushProperty,Brushes.Transparent);
                    }
                }
            }
        }
        brush.Source=next;
        spare=bitmap;
        bitmap=next;
    }
}