using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
class Logo {
 static readonly int[] sizes={16,20,24,28,30,32,36,40,44,48,56,60,64,72,80,96,128,192,256};
 static bool Arrow(double x,double y,int n,double thickness) {
    double left=Math.Round(.21875*n)+((int)thickness%2)*.5;
    double right=n-left;
    double axis=Math.Round(.375*n-thickness*.5)+thickness*.5;
    double head=Math.Round(.15625*n);
    double dx=right-x,dy=axis-y;
    double along=Math.Min(head,Math.Max(0,(dx+dy)*.5));
    double end=thickness*thickness*.25;
    double dist=x-Math.Max(left,Math.Min(right,x));
    return dist*dist+dy*dy<=end||(dx-along)*(dx-along)+(dy-along)*(dy-along)<=end;
 }
 static Bitmap Draw(int n) {
    var bmp=new Bitmap(n,n,PixelFormat.Format32bppArgb);
    double radius=n*.285,thick=Math.Max(2,Math.Round(n*.09));
    const int k=8;
    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
      int alpha=0,white=0;
      for(int j=0;j<k;j++)for(int i=0;i<k;i++){
        double u=x+(i+.5)/k,v=y+(j+.5)/k;
        double a=Math.Max(0,radius-Math.Min(u,n-u)),b=Math.Max(0,radius-Math.Min(v,n-v));
        if(a*a+b*b>radius*radius)continue;
        alpha++;
        if(Arrow(u,v,n,thick)||Arrow(n-u,n-v,n,thick))white++;
      }
      if(alpha>0)bmp.SetPixel(x,y,Color.FromArgb((int)Math.Round(255.0*alpha/(k*k)),105-97*white/alpha,249-212*white/alpha,187-160*white/alpha));
    }
    return bmp;
 }
 static byte[] Frame(Bitmap b) {
   using(var stream=new MemoryStream()){
    int n=b.Width;
    if(n==256)b.Save(stream,ImageFormat.Png);
    else {
     var w=new BinaryWriter(stream);
     w.Write(40);w.Write(n);w.Write(n*2);w.Write((ushort)1);w.Write((ushort)32);
     w.Write(0);w.Write(4*n*n);w.Write(new byte[16]);
     for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++)w.Write(b.GetPixel(x,y).ToArgb());
     for(int y=n-1;y>=0;y--){
       var mask=new byte[((n+31)/32)*4];
       for(int x=0;x<n;x++)if(b.GetPixel(x,y).A==0)mask[x/8]|=(byte)(128>>(x%8));
       w.Write(mask);
     }
    }
    return stream.ToArray();
   }
 }
 static void Main() {
   using(var writer=new BinaryWriter(File.Create("sidewire.ico"))){
    writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
    var frames=new List<byte[]>();int pos=6+16*sizes.Length;
    foreach(int n in sizes)using(var bmp=Draw(n)){
      if(n<=96)bmp.Save("icon-"+n+".png",ImageFormat.Png);
      var bytes=Frame(bmp);frames.Add(bytes);
      writer.Write((byte)n);writer.Write((byte)n);writer.Write((ushort)0);
      writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(bytes.Length);writer.Write(pos);pos+=bytes.Length;
    }
    foreach(var frame in frames)writer.Write(frame);
   }
 }
}

