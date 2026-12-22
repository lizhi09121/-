using System;
using System.Drawing;
class DetailTests {
    static int tests;
    static void Check(bool b,String what){tests++;if(!b)throw new Exception(what);}
    static int[] Header(int w,int h,int x,int y,bool arc,bool cross,bool body,bool top){
        int rows=h*26/100+1;
        var p=new int[w*rows];
        for(int v=0;v<rows;v++)for(int u=0;u<w;u++){
            double z=2.0*u/w-1.0;
            int edge=(int)(h*(arc?.208-.050*z*z:.182));
            int i=v*w+u;
            p[i]=v<edge?(top?0xE55240:0x3E80FF):(body?0xFEFEFE:0x272727);
            if(Math.Abs(u-x)<=w/64 && Math.Abs(v-y)<=w/64 && (Math.Abs(u-x-v+y)<=w/540||(cross&&Math.Abs(u-x+v-y)<=w/540)))p[i]=0x692718;
            if(v>h*.228 && u>=w*.24 && u<=w*.56 && (u%6==1||u<w*.31))p[i]=0x222222;
        }
        return p;
    }
    static void Main(){
        foreach(int w in new[]{260,320,400,480,640,800}){
            int h=(int)Math.Round(567*w/320.0);
            int x=w-(int)Math.Round(w*.069), y=w/20;
            foreach(int dx in new[]{-3,0,3}){
                Point r=Visual.LocateClose(Header(w,h,x+dx,y,true,true,true,true),w,h);
                Check(Math.Abs(r.X-x-dx)<=2 && Math.Abs(r.Y-y)<=2,"X "+w+" "+r);
            }
            Check(Visual.LocateClose(Header(w,h,x,y,false,true,true,true),w,h).IsEmpty,"flat");
            Check(Visual.LocateClose(Header(w,h,x,y,true,false,true,true),w,h).IsEmpty,"one diagonal");
            Check(Visual.LocateClose(Header(w,h,x,y,true,true,false,true),w,h).IsEmpty,"wrong body");
            Check(Visual.LocateClose(Header(w,h,x,y,true,true,true,false),w,h).IsEmpty,"wrong header");
            Check(Visual.LocateClose(Header(w,h,w/2,y,true,true,true,true),w,h).IsEmpty,"unrelated X");
        }
        Check(!Visual.ResultShape(880,640),"chat");Check(!Visual.ResultShape(320,380),"login");
        Console.WriteLine("PASS "+tests+" detection checks");
    }
}
