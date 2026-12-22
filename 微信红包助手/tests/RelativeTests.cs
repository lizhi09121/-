using System;
using System.Drawing;
class RelativeTests{
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
 static int[] Frame(int w,int h,int kind,int bg,int fg,int dx,int dy){
    int[] p=new int[w*(h*26/100+1)];
    double s=w/320.0;
    int tx=w-(int)Math.Round(22*s)+dx,ty=(int)Math.Round(16*s)+dy;
    for(int i=0;i<p.Length;i++){
      int x=i%w-tx,y=i/w-ty;
      bool a=Math.Abs(x-y)<s, b=Math.Abs(x+y)<s;
      bool stroke=kind==1?(a||b):kind==2?a:kind==3?(Math.Abs(x)<s||Math.Abs(y)<s):false;
      p[i]=Math.Abs(x)<=5*s&&Math.Abs(y)<=5*s&&stroke?fg:bg;
    }
    return p;
 }
 static void Main(){
    foreach(uint dpi in new uint[]{96,120,144,168,192,240,288}){
      double s=dpi/96.0;int w=(int)Math.Round(320*s),h=(int)Math.Round(567*s);
      foreach(var bg in new[]{0xe55240,0x304059,0x126AAA,0xEDD0A5,0xf1f1f1}){
        int fg=bg==0x304059||bg==0x126AAA?0xffffff:0x201408;
        foreach(int dx in new[]{-2,0,2}){
          var found=Visual.RelativeClose(Frame(w,h,1,bg,fg,dx,1),w,h,dpi);
          Check(Math.Abs(w-found.X-22*s+dx)<=2&&Math.Abs(found.Y-16*s-1)<=2,"target "+dpi+" "+found);
        }
        foreach(int kind in new[]{0,2,3})
          Check(Visual.RelativeClose(Frame(w,h,kind,bg,fg,0,0),w,h,dpi).IsEmpty,"non-cross "+dpi+" "+kind);
        Check(Visual.RelativeClose(Frame(w,h,1,bg,fg,-w/3,0),w,h,dpi).IsEmpty,"outside");
      }
    }
    Check(!Visual.Eligible(true,true,true),"old window");
    Check(!Visual.Eligible(true,false,false),"missing snapshot");
    Check(Visual.Eligible(true,true,false),"new window");
    Check(Visual.Eligible(false,false,true),"read only");
    Console.WriteLine("PASS "+count+" relative X, DPI, color and window-filter checks");
 }
}
