using System;
using System.Numerics;
using System.Threading.Tasks;

namespace Hyperglass;

// Values are normalized from Rusty Files. This is an independent optical model.
internal static class Lens
{
    internal const float Frost=.52f, Refraction=.67f, Saturation=.62f, Surface=.50f, Tint=.50f, Opacity=.20f;
    static float Sat(float v)=>Math.Clamp(v,0,1);
    static int Byte(float v)=>Math.Clamp((int)(v+.5f),0,255);
    static float Square(float v)=>v*v;
    static float Band(float x,float width)=>1f/(1f+Square(x/width));
    static readonly ParallelOptions Workers = new(){MaxDegreeOfParallelism=Math.Min(6,Environment.ProcessorCount)};

    // Two pairs of separable box filters approximate a Gaussian without sampling outside the window.
    static void Blur(int[] src,int[] dst,int lines,int length,int step,int pitch,int r)
    {
        Parallel.For(0,lines,Workers,line=>{
            int baseIndex=line*pitch, red=0,green=0,blue=0, divisor=2*r+1;
            for(int i=-r;i<length+r;i++){
                int v=src[baseIndex+Math.Clamp(i,0,length-1)*step];
                red+=(v>>16)&255;green+=(v>>8)&255;blue+=v&255;
                if(i<r) continue;
                dst[baseIndex+(i-r)*step]=(red/divisor<<16)|(green/divisor<<8)|blue/divisor;
                int prev=src[baseIndex+Math.Max(0,i-2*r)*step];
                red-=(prev>>16)&255;green-=(prev>>8)&255;blue-=prev&255;
            }
        });
    }

    // One private workspace per visible surface. Clear each stage after use.
    internal sealed class Buffers : IDisposable {
        internal readonly int[] Raw,Temp,Fine,Soft,Output;
        internal Buffers(Region area){
            if(!area.Sane)throw new ArgumentException();
            int n=area.Width*area.Height;
            Raw=new int[n];Temp=new int[n];Fine=new int[n];Soft=new int[n];Output=new int[n];
        }
        public void Dispose(){
            Array.Clear(Raw);Array.Clear(Temp);Array.Clear(Fine);Array.Clear(Soft);Array.Clear(Output);
        }
    }
    internal static int[] Soften(int[] source,Region area,Buffers frames=null) {
        int w=area.Width,h=area.Height;
        int radius=Math.Max(1,(int)MathF.Round(1.35f*area.Scale));
        var temp=frames?.Temp??new int[w*h];
        var soft=frames?.Fine??new int[w*h];
        try{
            Blur(source,temp,h,w,1,w,radius);
            Blur(temp,soft,w,h,w,1,radius);
            return soft;
        }finally{Array.Clear(temp);}
    }
    // The bevel is a quarter-circle in cross section. The refracted ray exits at a
    // different sample coordinate according to Snell's law for glass in air.
    internal static float Offset(float depth,float bevel,float index)
    {
        var sin=Sat(1-depth/bevel);
        var incident=MathF.Asin(sin);
        var transmitted=MathF.Asin(sin/index);
        return MathF.Tan(incident-transmitted)*bevel*.88f;
    }

    // Input and result are BGRA. Caller owns the input and must clear it after use.
    internal static int[] Render(int[] input,int w,int h,float scale,bool overlay=false,bool captured=true,Buffers frames=null,int referenceHeight=0)
    {
        if(w<16||h<16||input.Length!=checked(w*h))throw new ArgumentException("Bad backdrop size");
        int[] soft=frames?.Soft??new int[w*h],scratch=frames?.Temp??new int[w*h];
        int radius=Math.Max(1,(int)MathF.Round((1.05f+Frost*3.7f)*scale));
        try {
            for(int i=0;i<2;i++){
                Blur(i==0?input:soft,scratch,h,w,1,w,radius);
                Blur(scratch,soft,w,h,w,1,radius);
            }
            int[] result=frames?.Output??new int[w*h];
            return Panel(input,soft,w,h,scale,overlay,captured,result,referenceHeight);
        } finally { Array.Clear(soft);Array.Clear(scratch); }
    }

    static Vector3 ColorAt(int p)=>new((p>>16)&255,(p>>8)&255,p&255);
    static Vector3 SampleAt(int[] src,int w,int h,float x,float y){
        x=Math.Clamp(x,0,w-1);y=Math.Clamp(y,0,h-1);
        int ix=(int)x,iy=(int)y,dx=ix<w-1?1:0;
        int i=iy*w+ix,j=iy<h-1?i+w:i;
        return Vector3.Lerp(Vector3.Lerp(ColorAt(src[i]),ColorAt(src[i+dx]),x-ix),
                            Vector3.Lerp(ColorAt(src[j]),ColorAt(src[j+dx]),x-ix),y-iy);
    }

    // Rounded glass slab. A narrow, clear polished lip blends into a broader
    // shoulder. Refraction and the reflection of the opposite face share a normal.
    static int[] Panel(int[] fine,int[] soft,int w,int h,float scale,bool overlay,bool captured,int[] result,int referenceHeight){
        float hw=w*.5f,hh=h*.5f;
        float radius=MathF.Min(22*scale,MathF.Min(hw,hh));
        // A single pane, anchored at the upper edge. The compact surface is the
        // top slice of the expanded lens with its own rounded lower lip.
        float plane=Math.Max(h,referenceHeight>0?referenceHeight:(h<=110*scale?(int)MathF.Round(528*scale):h));
        float fullBevel=(19+34*Refraction)*scale;
        float bevel=MathF.Min(fullBevel,.64f*MathF.Min(hw,plane*.5f));
        float relative=bevel/fullBevel;
        float bottomSpan=MathF.Min(bevel,MathF.Max(5*scale,h-52*scale));
        float eta=1+.74f*Refraction;
        Parallel.For(0,h,Workers,y=>{
            float v=(y+.5f-plane*.5f)/(plane*.5f);
            float ay=radius-(y+.5f),bottom=h-(y+.5f);
            bool lower=bottom<bottomSpan && bottom<y+.5f;
            if(lower)ay=radius-bottom;
            for(int x=0;x<w;x++){
                float px=x+.5f-hw,ax=MathF.Abs(px)-hw+radius,u=px/hw;
                float qx=MathF.Max(0,ax),qy=MathF.Max(0,ay);
                float len=MathF.Sqrt(qx*qx+qy*qy);
                float depth=radius-len-MathF.Min(MathF.Max(ax,ay),0);
                // Round the silhouette independently from the optical normal.
                float outlineY=radius-MathF.Min(y+.5f,bottom);
                float outline=radius-MathF.Sqrt(qx*qx+Square(MathF.Max(0,outlineY)))-MathF.Min(MathF.Max(ax,outlineY),0);
                if(outline<=-.5f)continue;
                int i=y*w+x;
                Vector3 scene=ColorAt(soft[i]);
                float span=lower && ay>ax?bottomSpan:bevel;
                float lift=0,band=0,edge=Sat(1-depth/span);
                float d=MathF.Max(0,depth/scale);
                if(edge>0){
                    float nx=(len>0?qx/len:(ax>=ay?1:0))*MathF.Sign(px);
                    float ny=(len>0?qy/len:(ax<ay?1:0))*(lower?1f:-1f);
                    float bow=Square(edge);
                    if(captured){
                        // Fade the derivative near the flat face. The three wavelengths
                        // separate by less than a pixel except at grazing incidence.
                        float bend=Offset(MathF.Max(.4f*scale,depth),span,eta)*(.82f+.48f*edge);
                        float sx=x-nx*bend,sy=y-ny*bend;
                        Vector3 color=SampleAt(fine,w,h,sx,sy);
                        if(d<10){
                            float sep=1.15f*scale*bow;
                            color.X=SampleAt(fine,w,h,sx+nx*sep,sy+ny*sep).X;
                            color.Z=SampleAt(fine,w,h,sx-nx*sep,sy-ny*sep).Z;
                            // A second, inverted image of the interior rides the lip.
                            float mirror=(63f-5.5f*d)*scale*relative*(span/bevel);
                            var reflection=SampleAt(fine,w,h,x-nx*mirror,y-ny*mirror);
                            color=Vector3.Lerp(color,reflection,.73f*Band(d-3.2f,1.85f));
                        }
                        scene=Vector3.Lerp(SampleAt(soft,w,h,sx,sy),color,Sat(1.38f*bow+.24f*edge));
                    }
                    float key=Sat(-.60f*nx-.80f*ny);
                    float bounce=Sat(.79f*nx+.61f*ny);
                    float hotspot=Band(.78f*u+.57f*v+.87f,.29f);
                    float cold=Band(.67f*u+.72f*v-1.02f,.26f);
                    float grazing=Sat(.12f+.52f*Square(key)+.33f*Square(bounce)+.46f*hotspot+.44f*cold);
                    float corner=2*MathF.Abs(nx*ny);
                    band=grazing*Band(d-5.7f,2.2f);
                    lift=bow*(-10*Band(d-3.3f,1.55f))
                        +band*(9+14*corner)-6*Band(d-12,4)*edge;
                }
                // A neutral gray toe keeps black backgrounds translucent. Roll off
                // bright source regions so labels remain readable over white pages.
                float luma=Vector3.Dot(scene,new Vector3(.2126f,.7152f,.0722f));
                float gain=(1-Opacity)*(1.12f-.28f*Tint+.24f*Square(edge))/(1+luma*.0079f);
                float sat=1+(Saturation-.50f)*1.9f;
                var transmitted=(scene*sat+new Vector3(luma*(1-sat)))*gain;
                // Soft reflections from a wide light source with a shallow curved edge.
                float sweep=u+.54f*v-.065f*Square(v)+.76f;
                float face=Band(sweep,.29f)*Sat(1.25f-3.6f*sweep);
                float surface=Surface*(2.2f-1.8f*v+.8f*u+18*face+6*Band(sweep-1.91f,.19f));
                var rgb=transmitted+new Vector3(5.0f,8.5f,14.5f)+new Vector3(surface+lift);
                rgb+=band*new Vector3(0,6,13)+face*new Vector3(0,1,3);
                float alpha=overlay ? (captured?.966f+.034f*edge:.64f+.23f*Square(edge)) : 1;
                alpha*=Sat(outline+.5f);
                rgb=Vector3.Clamp(rgb,Vector3.Zero,new Vector3(255))*alpha;
                result[i]=(Byte(255*alpha)<<24)|(Byte(rgb.X)<<16)|(Byte(rgb.Y)<<8)|Byte(rgb.Z);
            }
        });
        return result;
    }
}
