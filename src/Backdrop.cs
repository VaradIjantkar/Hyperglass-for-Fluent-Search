using System;
using System.Text.Json;

namespace Hyperglass;

// All coordinates here are physical screen pixels, not animation or layout units.
internal readonly record struct Region(int X,int Y,int Width,int Height,float Scale)
{
    internal bool Sane => Width>=32 && Height>=16 && (long)Width*Height<=6000000 && Scale>0 && Scale<=8;
    internal bool Contains(Region view)=>Sane && view.Sane && Scale==view.Scale &&
        view.X>=X && view.Y>=Y && (long)view.X+view.Width<=(long)X+Width &&
        (long)view.Y+view.Height<=(long)Y+Height;
}

internal enum Update { Draw, Still, Native, Blank }

internal sealed class Backdrop : IDisposable {
    readonly Region area;
    internal readonly Lens.Buffers Frames;
    ulong? previous;
    readonly int referenceHeight;
    internal Backdrop(Region area,int referenceHeight=0){
        this.referenceHeight=referenceHeight;
        this.area=area;
        Frames=new Lens.Buffers(area);
    }
    // Compare the color channels of the current area only. Nothing is persisted.
    internal Update Process(bool read){
        if(!read){Array.Clear(Frames.Raw);return Update.Native;}
        try {
            ulong signature=14695981039346656037UL;
            int used=0;
            foreach(int pixel in Frames.Raw){
                int color=pixel&0xffffff;
                used|=color;
                signature=unchecked((signature^(uint)color)*1099511628211UL);
            }
            if(used==0){previous=null;return Update.Blank;}
            if(signature==previous)return Update.Still;
            previous=signature;
            Lens.Soften(Frames.Raw,area,Frames);
        } finally {Array.Clear(Frames.Raw);}
        try {
            Lens.Render(Frames.Fine,area.Width,area.Height,area.Scale,true,true,Frames,referenceHeight);
            return Update.Draw;
        }finally{Array.Clear(Frames.Fine);}
    }
    internal void Native(){
        previous=null;
        Lens.Render(Frames.Fine,area.Width,area.Height,area.Scale,true,false,Frames,referenceHeight);
    }
    public void Dispose(){previous=null;Frames.Dispose();}
}