using System;
using System.Drawing;
class TimingTests {
 static Rectangle open=new Rectangle(552,381,72,72);
 static Rectangle empty=Rectangle.Empty;
 static int assertions;
 static void Check(string a,string b){assertions++;if(a!=b)throw new Exception("Expected "+b+" got "+a);}
 static void Main(){
   foreach(int delay in new[]{500,800,1000,1200,1500,2000}){
     var t=new OpenTiming(delay);
     t.Begin(0);
     Check(t.Update(open,delay-250),"wait");Check(t.Update(open,delay-1),"wait");
     Check(t.Update(open,delay),"first");t.Sent(delay);
     int gap=Math.Max(1000,delay);
     int time=delay;
     for(int attempt=1;attempt<=3;attempt++){
        for(int elapsed=200;elapsed<gap;elapsed+=200)Check(t.Update(open,time+elapsed),"wait");
        time+=gap;
        Check(t.Update(open,time),attempt<3?"retry":"failed");
        if(attempt<3)t.Sent(time);
     }
     Check(t.Attempts.ToString(),"3");t.End();Check(t.Update(open,time+gap),"idle");
     Console.WriteLine("delay "+delay+" retry gap "+gap+" max tries 3 OK");
   }
   var x=new OpenTiming(800);
   x.Begin(0);Check(x.Update(open,600),"wait");
   Check(x.Update(new Rectangle(540,370,74,74),800),"wait");
   Check(x.Update(open,1000),"wait");Check(x.Update(open,1200),"first");x.Sent(1200);
   for(int ms=1300;ms<5700;ms+=100)Check(x.Update(empty,ms),"wait");
   Check(x.Update(empty,5700),"unknown");x.End();
   x.Begin(0);Check(x.Update(empty,5500),"miss");x.End();
   x.Begin(0);Check(x.Update(open,2100),"wait");Check(x.Update(open,2500),"first");x.Sent(2500);
   Check(x.Update(open,3700),"wait");Check(x.Update(empty,3800),"wait");Check(x.Update(open,4000),"wait");Check(x.Update(open,4200),"retry");x.Sent(4200);x.End();
   Check(x.Update(open,6200),"idle");
   Console.WriteLine("PASS "+assertions+" assertions including motion, vanished, timeout, late, stable and cancelled");
 }
}
