using System;
using System.Drawing;
class Tests {
  static int[] px=new int[880*640];
  static void Fill(int x,int y,int width,int h,int color){
    for(int j=y;j<y+h;j++)for(int i=x;i<x+width;i++)px[j*880+i]=color;
  }
  static void Card(int x,int y){
    Fill(x,y,248,87,0xFA9D3B); Fill(x+14,y+10,35,44,0xE84235);Fill(x+26,y+25,10,10,0xFFD45A);
    Fill(x+54,y+30,100,5,0xFFFFFF);
  }
  static void Main(){
    var v=new Visual(Console.WriteLine);
    Card(340,130);Card(558,266);Fill(340,380,248,87,0xFA9D3B);Fill(340,490,248,87,0xF6D8B0);
    if(v.Cards(px,880,640).Count!=2)throw new Exception("cards");
    if(!v.Button(px,880,640).IsEmpty)throw new Exception("bad button");
    Fill(0,0,880,640,0x333333);
    Fill(308,77,280,400,0xDC4639);
    for(int y=300;y<420;y++)for(int x=390;x<510;x++)
      if((x-450)*(x-450)+(y-360)*(y-360)<40*40)px[y*880+x]=0xF5CF91;
    Fill(435,347,30,4,0x52411C);Fill(435,357,30,4,0x52411C);Fill(445,347,4,28,0x52411C);Fill(455,347,4,28,0x52411C);
    var b=v.Button(px,880,640);Console.WriteLine(b);
    if(!b.Contains(450,360)||Math.Abs(b.Top+b.Height/2-360)>8)throw new Exception("button");
    Console.WriteLine("PASS 2 cards, 2 negatives, mock button, negative button. No inputs.");
  }
}
