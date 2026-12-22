using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
class SimTiming {
 static int[] pixels=new int[882*641];
 static void Main(){
   var timing=new OpenTiming(800);
   var finder=new Visual(null);
   for(int y=112;y<496;y++) for(int x=474;x<705;x++){
      int v=0xE65240;
      if((x-589)*(x-589)+(y-418)*(y-418)<36*36){
        v=0xEFD19A;
        if(x>=578&&x<=599&&y>=406&&y<=429&&((x%6)<1||y%7==1))v=0x382715;
      }
      pixels[882*y+x]=v;
   }
   var sw=Stopwatch.StartNew();timing.Begin(0);
   var b=finder.Button(pixels,882,641);Console.WriteLine("simulated button "+b);
   if(Math.Abs(b.Left+b.Width/2-589)>6||Math.Abs(b.Top+b.Height/2-418)>6)throw new Exception("coordinates");
   while(sw.ElapsedMilliseconds<6500){
      Thread.Sleep(200);
      long ms=sw.ElapsedMilliseconds;
      var r=timing.Update(finder.Button(pixels,882,641),ms);
      if(r=="wait")continue;
      Console.WriteLine("simulated event "+r+" after "+ms+"ms");
      if(r=="first"||r=="retry"){timing.Sent(ms);continue;}
      if(r=="failed" && timing.Attempts==3){Console.WriteLine("PASS");return;}
      throw new Exception("unexpected");
   }
   throw new Exception("timeout");
 }
}
