using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using SkiaSharp;
using Hyperglass;
using static System.Math;

class Demo{
    const int W=864,H=424,X=134,Y=76,P=596,F=272,N=100;
    static SKColor C(string s)=>SKColor.Parse(s);
    static SKBitmap Img(int w,int h,int[] p){
        var b=new SKBitmap(new SKImageInfo(w,h,SKColorType.Bgra8888,SKAlphaType.Premul));
        Marshal.Copy(p,0,b.GetPixels(),w*h);return b;
    }
    static int Byte(double x)=>(int)Math.Clamp(x,0,255);
    static double S(double x)=>x*x;
    static double Ease(double t){
        double v=Clamp(t,0,1),u=1-v;return 1-u*u*u*(1+2.8*v);
    }
    static void Render(int frame,Stream dst){
        double t=2*PI*frame/N;
        double amount=Ease((frame-14)/8d)-Ease((frame-75)/7d);
        int h=64+(int)Round(amount*(F-64));
        var bg=new int[W*H];var field=new int[P*h];
        Parallel.For(0,W,x=>{
            double u=(double)x/W;
            double y0=.57+.255*Cos(4.6*u+.65*Sin(t)+.15)+.085*Sin(9*u+t);
            double y1=.35+.265*Sin(4.8*u+1.55+.4*Cos(t))+.10*Cos(7*u+t);
            double y2=.39+.27*Cos(4.1*u+2.6+.6*Sin(t))+.07*Sin(9*u-t);
            for(int y=0;y<H;y++){
                double v=(double)y/H,d=v-y0,e=v-y1,f=v-y2;
                double a=Exp(-S(d/(d<0?.055:.24)))*(.5+.48*Cos(3*u-1));
                double b=Exp(-S(e/(e<0?.24:.028)))*(.55+.45*Sin(5*u+t));
                double g=Exp(-S(f/(f<0?.16:.024)))*(.66-.32*Cos(6*u+t));
                double line=Exp(-S(d/.004))*.6+Exp(-S(e/.005))*.33+Exp(-S(f/.004))*.3;
                double shade=1-.43*(S(2*u-1)+S(2*v-1));
                double noise=((x*71^y*127^x*y*13)&7)*.45;
                int color=unchecked((int)0xff000000)|
                    (Byte(5+shade*(6+9*a+40*b+171*g+131*line)+noise)<<16)|
                    (Byte(10+shade*(16+182*a+78*b+75*g+180*line)+noise)<<8)|
                    Byte(21+shade*(22+188*a+218*b+159*g+202*line)+noise);
                bg[y*W+x]=color;
                if(x>=X&&x<X+P&&y>=Y&&y<Y+h)field[(y-Y)*P+x-X]=color;
            }
        });
        using var output=Img(W,H,bg);
        using var canvas=new SKCanvas(output);
        using var paint=new SKPaint{IsAntialias=true};
        var region=new Region(0,0,P,h,1);
        var pixels=Lens.Render(Lens.Soften(field,region),P,h,1,true,true,null,F);
        using var glass=Img(P,h,pixels);
        canvas.Translate(X,Y);
        using(var filter=SKMaskFilter.CreateBlur(SKBlurStyle.Normal,18)){
            paint.MaskFilter=filter;paint.Color=C("#59010612");canvas.DrawRoundRect(new SKRect(1,8,P-1,h+9),22,22,paint);paint.MaskFilter=null;
        }
        canvas.DrawBitmap(glass,0,0);
        using var outline=new SKRoundRect(new SKRect(0,0,P,h),22);
        canvas.ClipRoundRect(outline,SKClipOperation.Intersect,true);
        using var normal=SKTypeface.FromFamilyName("Segoe UI");
        using var semi=SKTypeface.FromFamilyName("Segoe UI",SKFontStyle.Bold);
        void Text(string value,int x,int y,int size,string color,bool bold=false){
            using var font=new SKFont(bold?semi:normal,size);paint.Color=C(color);
            canvas.DrawText(value,x,y,SKTextAlign.Left,font,paint);
        }
        int k=frame<14||frame>=75?0:Clamp(1+(frame-14)/3,1,6);
        if(k==0)Text("Monday, April 12, 2027   9:41 AM",21,39,19,"#CFDEE8F2");
        else{
            var query="design".Substring(0,k);
            Text(query,21,40,22,"#FFFFFF");
            if(frame<40||frame%22<12){
                using var font=new SKFont(normal,22);
                paint.Color=C("#9EE9FF");canvas.DrawRect(23+font.MeasureText(query),18,2,28,paint);
            }
        }
        if(h>64){
            paint.Color=C("#23C4DEFF");canvas.DrawRect(18,64,P-36,1,paint);
            string[] titles={"Design notes","Design system","Design review"};
            string[] detail={"Documents","Projects","Calendar"};
            string[] inks={"#88DEFF","#FCC46E","#DBB9FA"};
            for(int i=0;i<3;i++){
                int yy=76+i*62;
                if(i==0){paint.Color=C("#265DA5DA");canvas.DrawRoundRect(new SKRect(12,yy,P-12,yy+58),14,14,paint);}
                int x=27,y=yy+12;
                paint.Color=C(inks[i]);canvas.DrawRoundRect(new SKRect(x,y,x+34,y+34),9,9,paint);
                paint.Color=C("#193045");paint.Style=SKPaintStyle.Stroke;paint.StrokeWidth=1.7f;
                canvas.DrawRoundRect(new SKRect(x+8,y+8,x+26,y+26),3,3,paint);
                if(i==0)for(int j=13;j<24;j+=4)canvas.DrawLine(x+12,y+j,x+(j==21?19:22),y+j,paint);
                if(i==1){canvas.DrawLine(x+8,y+15,x+26,y+15,paint);canvas.DrawLine(x+15,y+15,x+15,y+26,paint);}
                if(i==2){canvas.DrawLine(x+8,y+14,x+26,y+14,paint);canvas.DrawLine(x+13,y+6,x+13,y+11,paint);canvas.DrawLine(x+21,y+6,x+21,y+11,paint);canvas.DrawCircle(x+17,y+20,1,paint);}
                paint.Style=SKPaintStyle.Fill;
                Text(titles[i],76,yy+26,16,"#FCFDFF",true);
                Text(detail[i],76,yy+44,13,"#C7DCED");
            }
        }
        canvas.Flush();
        if(frame==0 || frame==41){
            using var img=SKImage.FromBitmap(output);using var data=img.Encode(SKEncodedImageFormat.Png,100);
            File.WriteAllBytes("sample"+frame+".png",data.ToArray());
        }
        byte[] bytes=new byte[W*H*4];Marshal.Copy(output.GetPixels(),bytes,0,bytes.Length);dst.Write(bytes);
    }
    static void Main(){
        using var stream=File.Create("frames.bgra");for(int i=0;i<N;i++)Render(i,stream);
    }
}