using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.IO;
class HeaderCheck{
 [STAThread] static void Main(string[] a){
   var assembly=Assembly.Load(File.ReadAllBytes(a[0]));
   Window w;
   using(var stream=assembly.GetManifestResourceStream("View.xaml")) w=(Window)XamlReader.Load(stream);
   Console.WriteLine(w.Title);
   if(!w.Title.Contains("费可")||!w.Title.Contains("Lolnely-lizhi"))throw new Exception("Title");
   ((TextBlock)w.FindName("Connection")).Text="微信未启动";
   var events=(StackPanel)w.FindName("Events");
   foreach(string note in new[]{"点“演示”可预览进度，不会操作微信。","还没打开微信，请先登录电脑版微信。"}){
     var item=new TextBlock {Text=note,FontSize=13,Margin=new Thickness(0,6,0,6),Foreground=Brushes.DimGray};
     events.Children.Add(item);
   }
   var grid=(Grid)w.FindName("Root"); w.Content=null;
   grid.Resources=w.Resources;
   grid.ForegroundFrom(w);
   grid.FontSet(w.FontFamily,w.FontSize);
   foreach(int width in new int[]{414,444}){
     var s=new Size(width,685);
     grid.Measure(s);grid.Arrange(new Rect(s));grid.UpdateLayout();
     var b=new RenderTargetBitmap(width,685,96,96,PixelFormats.Pbgra32);
     b.Render(grid);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
     using(var f=File.Create("Preview"+width+".png"))png.Save(f);
   }
 }
}
static class Ext{
  public static void FontSet(this Grid g,FontFamily f,double s){g.SetValue(TextBlock.FontFamilyProperty,f);g.SetValue(TextBlock.FontSizeProperty,s);}
  public static void ForegroundFrom(this Grid g,Window w){g.SetValue(TextBlock.ForegroundProperty,w.Foreground);}
}
