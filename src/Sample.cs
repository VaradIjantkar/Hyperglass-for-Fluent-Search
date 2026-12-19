using System;
using System.Runtime.InteropServices;

namespace Hyperglass;

internal static class Sample
{
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public int size, width, height;
        public ushort planes, bits;
        public int compression, bytes, x, y, used, important;
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header header,uint usage,out IntPtr data,IntPtr section,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int dx,int dy,int w,int h,IntPtr src,int x,int y,uint operation);

    [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Origin {public int X,Y;}
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Origin pt);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out NativeRect box);
    internal static Region? Client(IntPtr hwnd,float scale) {
        Origin pt=default;
        if(hwnd==IntPtr.Zero||!GetClientRect(hwnd,out var b)||!ClientToScreen(hwnd,ref pt))return null;
        var area=new Region(pt.X,pt.Y,b.Right-b.Left,b.Bottom-b.Top,scale);
        return area.Sane ? area : null;
    }

    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out int value,int size);
    internal static bool Visible(IntPtr hwnd) {
        if(hwnd==IntPtr.Zero)return true;
        if(!IsWindowVisible(hwnd))return false;
        try{return DwmGetWindowAttribute(hwnd,14,out int cloak,4)!=0 || cloak==0;}
        catch{return true;}
    }

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint value);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint value);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    const uint Exclude=0x11;
    // Only the launcher's own top-level HWND is ever changed. Leave existing
    // capture preferences alone. Never hide/show the actual window to get a frame.
    internal static bool Start(IntPtr hwnd){
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,19041) || hwnd==IntPtr.Zero ||
           !GetWindowDisplayAffinity(hwnd,out var old) || old!=0)return false;
        if(!SetWindowDisplayAffinity(hwnd,Exclude))return false;
        if(Excluded(hwnd))return true;
        SetWindowDisplayAffinity(hwnd,0);
        return false;
    }
    internal static bool Excluded(IntPtr hwnd)=>GetWindowDisplayAffinity(hwnd,out uint value)&&value==Exclude;
    internal static void End(IntPtr hwnd){
        if(hwnd!=IntPtr.Zero && Excluded(hwnd))SetWindowDisplayAffinity(hwnd,0);
    }
    internal static bool OnScreen(IntPtr hwnd)=>Visible(hwnd) && !IsIconic(hwnd);
    internal static bool Read(IntPtr hwnd,Region client,Region area,int[] destination,bool first){
        if(!area.Sane || !client.Contains(area) || destination.Length!=area.Width*area.Height)return false;
        if(first && DwmFlush()!=0)return false;
        if(!OnScreen(hwnd)||!Excluded(hwnd)||Client(hwnd,client.Scale)!=client)return false;
        var dc=GetDC(IntPtr.Zero);
        if(dc==IntPtr.Zero)return false;
        try {
            return CopyRect(dc,area.X,area.Y,area.Width,area.Height,true,destination)!=null;
        } finally { ReleaseDC(IntPtr.Zero,dc); }
    }
    internal static int[] CopyRect(IntPtr source,int x,int y,int w,int h,bool withLayeredWindows=false,int[] buffer=null) {
        var dc=CreateCompatibleDC(source);
        if(dc==IntPtr.Zero)return null;
        IntPtr picture=IntPtr.Zero,previous=IntPtr.Zero,bits=IntPtr.Zero;
        int[] pixels=buffer??new int[checked(w*h)];
        if(pixels.Length!=checked(w*h))throw new ArgumentException();
        try {
            var header=new Header{size=40,width=w,height=-h,planes=1,bits=32};
            picture=CreateDIBSection(dc,ref header,0,out bits,IntPtr.Zero,0);
            if(picture==IntPtr.Zero||bits==IntPtr.Zero)return null;
            previous=SelectObject(dc,picture);
            if(previous==IntPtr.Zero||previous==new IntPtr(-1))return null;
            if(!BitBlt(dc,0,0,w,h,source,x,y,withLayeredWindows ? 0x40CC0020u : 0x00CC0020u))return null;
            GdiFlush();
            Marshal.Copy(bits,pixels,0,pixels.Length);
            return pixels;
        } finally {
            if(bits!=IntPtr.Zero) {
                int[] zeros=new int[w];
                for(int row=0;row<h;row++)Marshal.Copy(zeros,0,bits+row*w*4,w);
            }
            if(previous!=IntPtr.Zero)SelectObject(dc,previous);
            if(picture!=IntPtr.Zero)DeleteObject(picture);
            DeleteDC(dc);
        }
    }
}