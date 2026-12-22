using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Linq;

[assembly: AssemblyTitle("微信红包助手")]
[assembly: AssemblyDescription("微信红包助手 · 本地桌面版")]
[assembly: AssemblyVersion("1.5.0.0")]
class PanelApp {
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int s);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    Window win;
    IntPtr handle;
    DispatcherTimer timer = new DispatcherTimer();
    Stopwatch elapsed=new Stopwatch();
    Process child;
    Visual visual;
    int failures;
    int mode, found, opened, details, step, ticks;
    bool hot, closing, ready;
    long heartbeat;
    string state="", wx="";
    string root=AppDomain.CurrentDomain.BaseDirectory;
    string Digest {get {return BuildInfo.Hash;}}
    T C<T>(string name) where T:class {return (T)win.FindName(name);}
    TextBlock T(string n) {return C<TextBlock>(n);}
    Button B(string n) {return C<Button>(n);}
    Brush ColorOf(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    [STAThread] static void Main() {
        bool first;
        using (Mutex m=new Mutex(true,@"Local\WXPacketPanel_d22f7a4_v1",out first)){
            if(!first) {
                foreach (var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)) using(p) {
                    if(p.Id!=Process.GetCurrentProcess().Id && p.MainWindowHandle!=IntPtr.Zero){
                        if(IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle,9);
                        SetForegroundWindow(p.MainWindowHandle); break;
                    }
                }
                return;
            }
            try {
                var app=new Application();
                var ui=new PanelApp();
                ui.Prepare();
                app.Run(ui.win);
            } catch(Exception e) {
                #if TEST
                File.WriteAllText("exception.txt",e.ToString()); Environment.ExitCode=1;
                #else
                MessageBox.Show("界面遇到问题，请重新打开。\n"+e.GetBaseException().Message,"微信红包助手");
                #endif
            }
        }
    }
    void Prepare(){
        using (var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("View.xaml")) win=(Window)XamlReader.Load(s);
        Rect wa=SystemParameters.WorkArea;
        win.MinHeight=Math.Min(572,wa.Height);
        win.Height=Math.Min(wa.Height-12,win.Height);
        win.Left=wa.Right-win.Width-22;win.Top=Math.Max(wa.Top,wa.Top+(wa.Height-win.Height)/2);
        win.SourceInitialized+=(o,e)=>{
          handle=new WindowInteropHelper(win).Handle;
          HwndSource.FromHwnd(handle).AddHook(OnMessage);
        };
        win.Closing+=(o,e)=>{closing=true;Stop("");timer.Stop();};
        C<CheckBox>("Pin").Checked+=(o,e)=>win.Topmost=true;
        C<CheckBox>("Pin").Unchecked+=(o,e)=>win.Topmost=false;
        B("Go").Click+=(o,e)=>{
            if(mode!=0)return;
            if(!CheckWx()){T("State").Text="请先打开微信";Note("请先在电脑上登录微信，打开聊天窗口。",2);return;}
            ConfirmView(true);
            Note("请点右侧红色按钮确认，当前尚未启动。",2);
        };
        B("Cancel").Click+=(o,e)=>CancelStart();
        win.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Escape && C<Grid>("ConfirmBar").IsVisible){CancelStart();e.Handled=true;}};
        B("Confirm").Click+=(o,e)=>{
            if(mode!=0||!C<Grid>("ConfirmBar").IsVisible)return;
            ConfirmView(false);
            if(!CheckWx()){T("State").Text="请先打开微信";Note("微信未启动。",2);return;}
            Start(1);
        };
        B("FocusWx").Click+=(o,e)=>{
            if(mode==1){if(visual==null || !visual.FocusDetail(handle))BringToFront();return;}
            if(mode==2 && visual!=null){
                try {
                    if(visual.RequestClose(handle)){
                        B("FocusWx").Visibility=Visibility.Collapsed;
                        T("Mode").Text="仅关闭当前详情";
                        T("State").Text="正在关闭详情";
                        Note("只关闭已识别的详情窗口，不拆其他红包。",0);
                    }else Note("详情窗口已移动或被遮挡，未点击。",2);
                }catch{Note("无法核实详情位置，未点击。",2);}
            }
        };
        #if PREVIEW
        win.Title="微信红包助手（无点击验证）";
        B("Confirm").Content="验证启动（禁止点击）";
        #endif
        B("Watch").Click+=(o,e)=>Start(2);
        B("Demo").Click+=(o,e)=>Start(3);
        B("Stop").Click+=(o,e)=>Stop("已停止");
        B("Clear").Click+=(o,e)=>{C<StackPanel>("Events").Children.Clear();};
        B("Help").Click+=(o,e)=>MessageBox.Show(win,
            "1. 登录 Windows 中文版微信并打开聊天。将微信与助手并排，避免覆盖红包或弹窗。\n\n2. 仅检测不会主动点击。识别到红包详情时可按“只关此详情”，仅尝试关闭这一个结果窗口。若一直无法识别，请确认微信已登录、没有最小化，且桌面端能手动打开红包。\n\n3. 点“开始抢红包”，再点右侧“确认启动并切到微信”。自动模式会根据会话预览切换聊天、点红包和拆开。若无法读取控件，会切换到画面识别。若显示“请切到微信”，请点“切到微信”。画面模式只识别当前聊天。自动关闭仅处理点红包后新出现的详情窗口。按窗口右上角相对位置和显示缩放定位叉号，再校验两条斜线。无法确认时请手动关闭。遮挡或移动窗口可能漏检或误点。按 F8、点停止或关闭助手均可结束。\n\n4. 在实时记录右侧选择画面模式的拆开延时，默认 0.8 秒。检测到按钮位置稳定后才尝试拆开。按钮仍在时最多重试两次，连续三次无效会停止。尝试次数不代表成功。演示只回放模拟事件。每次启动新一轮会重新计数。重复检测可能计入多次，结果页也可能是已领完。金额及到账请看微信。\n\n5. 界面保留最近 150 条记录，关闭即清空。桌面版不保存聊天内容。原版脚本请勿同时运行。\n\n本地桌面版 1.5  ·  基于 Frostfox12/wx-grab (MIT)\n原作者测试微信 4.2.0.53，其他版本可能不兼容。","使用说明",MessageBoxButton.OK,MessageBoxImage.Information);
        if(CheckWx())Note("请先用“仅检测”检查当前聊天能否识别。",1);
        else Note("还没打开微信，请先登录电脑版微信。",2);
        Note("点“演示”可预览进度，不会操作微信。",0);
        timer.Interval=TimeSpan.FromMilliseconds(200);timer.Tick+=Tick;
        win.Loaded+=(o,e)=>timer.Start();
        #if TEST
        win.ShowInTaskbar=false;win.ShowActivated=false;win.Left=-4000;win.Top=-4000;
        win.Loaded+=(o,e)=>TestRun();
        #endif
    }
    IntPtr OnMessage(IntPtr hw,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x312 && w.ToInt32()==0x4501){handled=true;Stop("已停止");}
        return IntPtr.Zero;
    }
    bool CheckWx(){
        string label="微信未启动";bool running=false;
        foreach(var p in Process.GetProcessesByName("Weixin"))using(p){
            running=true;label="微信已启动";
            try {label="微信 "+p.MainModule.FileVersionInfo.FileVersion;}catch{}
            break;
        }
        if(wx!=label){
            wx=label;T("Connection").Text=label;
            C<System.Windows.Shapes.Ellipse>("Dot").Fill=ColorOf(running?"#23A373":"#A9A4A0");
        }
        return running;
    }
    void Note(string text,int type){
        if(closing)return;
        var stack=C<StackPanel>("Events");
        var r=new DockPanel{Margin=new Thickness(0,7,6,7)};
        r.Children.Add(new TextBlock{Text=DateTime.Now.ToString("HH:mm:ss"),Foreground=ColorOf("#807974"),FontFamily=new FontFamily("Consolas"),FontSize=13,Width=67,Margin=new Thickness(0,3,0,0),VerticalAlignment=VerticalAlignment.Top});
        r.Children.Add(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=ColorOf(new[]{"#ADA6A0","#1F9B76","#E28828","#DB4232"}[type]),Margin=new Thickness(1,6,10,0),VerticalAlignment=VerticalAlignment.Top});
        r.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=ColorOf(type==2?"#935016":"#403A3A")});
        stack.Children.Insert(0,r);
        if(stack.Children.Count>150)stack.Children.RemoveAt(stack.Children.Count-1);
        var sc=C<ScrollViewer>("Scroll");if(sc.VerticalOffset<4)sc.ScrollToTop();
    }
    void Stats(){
        T("Found").Text=found.ToString();T("Opened").Text=opened.ToString();T("Details").Text=details.ToString();
        TimeSpan t=elapsed.Elapsed;T("Time").Text=String.Format("{0:00}:{1:00}:{2:00}",(int)t.TotalHours,t.Minutes,t.Seconds);
    }
    void ConfirmView(bool ask){
        C<Grid>("Idle").Visibility=ask?Visibility.Collapsed:Visibility.Visible;
        C<Grid>("ConfirmBar").Visibility=C<Border>("ConfirmNote").Visibility=ask?Visibility.Visible:Visibility.Collapsed;
        if(ask){
            T("Mode").Text="自动抢红包  /  未启动";
            T("State").Text="请确认启动";
            B("Cancel").Focus();
        }
    }
    void CancelStart(){
        ConfirmView(false);
        T("State").Text="已取消启动";Note("已取消，未操作微信。",0);
    }
    void BringToFront(){
        try{
            if(Visual.ShowChat(handle)){Note("已切到微信，请保持聊天窗口在前台。",1);return;}
        }catch{}
        Note("未能切换，请点微信顶部空白处。",2);
    }
    void Start(int m){
        if(mode!=0)return;
        hot=RegisterHotKey(handle,0x4501,0x4000,0x77);
        if(!hot && m==1){T("State").Text="F8 被占用"; Note("F8 被其他程序占用，未启动自动模式。",2);return; }
        mode=m;step=0;heartbeat=0;ready=false;C<ComboBox>("Delay").IsEnabled=false;
        state="";found=opened=details=failures=0;
        C<StackPanel>("Events").Children.Clear();elapsed.Restart();Stats();
        T("Mode").Text=m==1?"自动抢红包":m==2?"仅检测  /  不点击":"模拟演示  /  不连接微信";
        T("Foot").Text=m==3?"演示数据，仅用于预览界面":"以上为操作次数，实际到账以微信为准";
        C<Grid>("Idle").Visibility=Visibility.Collapsed; C<Grid>("Running").Visibility=Visibility.Visible;
        B("FocusWx").Content="切到微信";
        B("FocusWx").Visibility=m==1?Visibility.Visible:Visibility.Collapsed;
        B("Stop").Content=(m==3?"结束演示":"停止运行")+(hot?"     F8":"");
        T("State").Text=m==3?"模拟监听":"正在启动";
        if(m==3){Note("演示开始，以下均为模拟记录。",0);return;}
        Note(m==2?"仅检测当前聊天，不切换会话、不点击。":"自动模式已启动，按 F8 停止。",1);
        if(m==1)BringToFront();
        #if PREVIEW
        SwitchToVisual();
        return;
        #else
        try {
            string f=Path.Combine(root,@"程序\monitor.ps1");
            using(var sha=SHA256.Create())using(var input=File.OpenRead(f))
            if(BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=Digest)throw new InvalidDataException();
            string shell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var proc=new Process();
            proc.StartInfo=new ProcessStartInfo(shell,"-NoLogo -NoProfile -NonInteractive -File \""+f+"\" -OwnerId "+Process.GetCurrentProcess().Id+(m==2?" -ObserveOnly":"")){
                WorkingDirectory=root,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
            proc.OutputDataReceived+=(o,e)=>{
                var code=e.Data;
                if(String.IsNullOrEmpty(code)||closing)return;
                win.Dispatcher.BeginInvoke(new Action(()=>{if(proc==child && mode!=0)Receive(code);}));
            };
            proc.ErrorDataReceived+=(o,e)=>{
                #if TEST
                if(e.Data!=null)File.AppendAllText("worker-test.txt",e.Data+"\r\n");
                #endif
            };
            child=proc;
            if(!proc.Start())throw new InvalidOperationException();
            proc.BeginErrorReadLine();proc.BeginOutputReadLine();
        } catch(Exception) {Stop("启动失败");Note("请检查程序目录中的 monitor.ps1 是否完整。",2);}
        #endif
    }
    void Stop(string why) {
        if(mode==0)return;
        int previous=mode;
        var p=child;
        if(p!=null) {
            try {if(!p.HasExited){p.Kill();p.WaitForExit(1500);}} catch {}
            bool still=false;try{still=!p.HasExited;}catch{}
            if(still && !closing){Note("后台尚未退出，请关闭助手。",2);return;}
            child=null;p.Dispose();
        }
        if(hot){UnregisterHotKey(handle,0x4501);hot=false;}
        visual=null;C<ComboBox>("Delay").IsEnabled=true;
        elapsed.Stop();mode=0;
        if(closing)return;
        Stats();C<Grid>("Idle").Visibility=Visibility.Visible; C<Grid>("Running").Visibility=Visibility.Collapsed;
        T("State").Text=previous==3?"演示已结束":why;
        if(previous==3)Note("演示已结束，下一轮将重新计数。",0);
        else Note(why+"，本轮记录保留在窗口内。",why=="已停止"?0:2);
    }
    void Change(string code,string label,string note,int color){
        if(state!=code){state=code;T("State").Text=label;Note(note,color);}
    }
    void SwitchToVisual(){
        if(visual!=null || mode==0 || mode==3)return;
        if(child!=null){
            try {if(!child.HasExited){child.Kill();child.WaitForExit(1200);}}
            catch {}
            if(!child.HasExited){Stop("切换失败");return;}
            var old=child;child=null;old.Dispose();
        }
        var delay=(ComboBoxItem)C<ComboBox>("Delay").SelectedItem;
        visual=new Visual(Receive,Int32.Parse(delay.Tag.ToString()));
        T("Mode").Text=mode==1?"自动抢红包  /  当前聊天":"仅检测  /  当前聊天";
        Note("已切换到画面识别，只看当前聊天。",0);
        if(mode==1)Note("拆开延时 "+delay.Content+"，按钮仍在时最多重试两次。",0);
        T("Foot").Text="画面识别仅处理当前聊天，到账情况请查看微信";
        T("State").Text="正在识别画面";
    }
    void Receive(string c) {
        heartbeat=elapsed.ElapsedMilliseconds;
        switch(c){
            case "BOOT":break;
            case "READY":ready=true;T("State").Text="正在连接微信";break;
            case "NOWX": if(mode==1){Stop("微信未启动");return;}Change(c,"等待微信启动","请先登录微信，打开一个聊天窗口。",2);break;
            case "MULTI":Change(c,"存在多个窗口","请只保留一个微信主窗口。",2);break;
            case "NOMAIN":SwitchToVisual();break;
            case "VNOMAIN":Change(c,"等待聊天窗口","请登录微信，并打开完整的聊天主窗口。",2);break;
            case "VFOCUS":Change(c,"请切到微信","点右侧“切到微信”继续，或点击微信标题栏。",2);break;
            case "PRESSFAIL":Change(c,"点击未完成","鼠标移动、窗口遮挡或权限差异可能阻止点击。",2);break;
            #if PREVIEW
            case "PROBE":Stop("验证通过");Note("已确认前台和点击目标，未移动鼠标。",1);break;
            #endif
            case "VCOVER":Change(c,"聊天窗口被遮挡","请将微信和助手并排，让聊天内容可见。",2);break;
            case "VSCAN":Change(c,"正在检测画面","已找到微信窗口，仅检测可见的红包卡片。",1);break;
            case "VAUTO":Change(c,"正在监听画面","正在识别当前微信聊天中的红包。",1);break;
            case "VCHANGED":Stop("微信窗口已更换");Note("请核对微信窗口后重新开始。",2);break;
            case "VCARD":Change(c,"等待拆开按钮","已点击红包卡片，等待拆开按钮。",3);break;
            case "VBUTTON":Change(c,"识别到開按钮","看到红包弹窗中的“開”按钮。仅检测，不点击。",1);break;
            case "VEXISTING":Change(c,"等待按钮稳定","已打开的红包弹窗可见，等待按钮稳定。",1);break;
            case "VSTUCK":Stop("拆开未生效");Note("尝试 3 次后按钮仍在，已停止。请手动检查。",2);break;
            case "VCHECK":Note("未识别到可靠的关闭位置，请手动查看。",2);break;
            case "XREL":Note("已按右上角相对位置核对叉号。",1);break;
            case "XREAD":
                Change(c,"已定位关闭按钮","仅检测不会自动关闭。可点右侧按钮只关此详情。",1);
                B("FocusWx").Content="只关此详情";
                B("FocusWx").Visibility=Visibility.Visible;
                break;
            case "XFOCUS":Change(c,"等待详情前台","请让红包详情显示在前台，避免被遮挡。",2);break;
            case "XCOVER":Change(c,"核对关闭位置","未能确认叉号位置，已暂停点击。",2);break;
            case "XPRESS":Change(c,"正在关闭详情","已尝试点右上角的叉号，正在核对窗口。",0);break;
            case "CLOSED":Change(c,"详情已关闭","已确认红包详情关闭，继续监听。",1);break;
            case "GONE":if(mode==2)B("FocusWx").Visibility=Visibility.Collapsed;
                Change(c,"详情已消失","详情窗口已不再显示。",0);break;
            case "MANUALCLOSED":Stop("详情已关闭");Note("已确认详情窗口消失，未点击其他红包。",1);break;
            case "MANUALDONE":Stop("详情已消失");break;
            case "XFAILED":Stop("请手动关闭");Note("详情窗口仍在，两次尝试后已停止。",2);break;
            case "HIDDEN":Change(c,"微信窗口不可见","请还原微信窗口，保持聊天可见。",2);break;
            case "NOLIST":case "UIERR":if(++failures>=2)SwitchToVisual();else Change(c,"正在识别窗口","正在检查微信界面。",0);break;
            case "WATCH":Change(c,"正在检测","已识别当前消息列表，只检测可见红包。",1);break;
            case "ACTIVE":Change(c,"正在监听","已识别微信列表，正在等待红包。",1);break;
            case "SWITCH":Note("发现红包提示，正在切换会话。",0);break;
            case "DETECT":found++;Note(visual!=null?"检测到一张红包卡片。":"发现疑似未领取的红包。",3);break;
            case "OPEN":opened++;state=c;T("State").Text="等待微信响应";Note("已尝试拆开，正在检查微信是否响应。",3);break;
            case "REOPEN":opened++;T("State").Text="正在重试";Note("“開”按钮仍在，已重新定位并再次尝试。",2);break;
            case "DETAIL":details++;state=c;T("State").Text="看到结果页";Note("已看到红包结果页，请以微信到账为准。",1);break;
            case "BLOCKED":Note("目标位置被遮挡或不在微信内，已跳过点击。",2);break;
            case "NOCARD":Note("未识别到红包底色，已跳过。请检查遮挡。",2);break;
            case "MISS":Note("未找到拆开按钮，已跳过。",2);break;
            case "SKIP":Note("当前红包无法拆开，已跳过。",2);break;
            case "TIMEOUT":Note("未能确认结果页，请在微信中查看。",2);break;
        }
        Stats();
    }
    void Tick(object sender,EventArgs e) {
        if(++ticks%15==0)CheckWx();
        if(mode==0)return;
        Stats();
        long ms=elapsed.ElapsedMilliseconds;
        if(mode==3) {
            var codes=new[]{"SWITCH","DETECT","OPEN","DETAIL"};
            if(step<4 && ms>=(step+1)*1200){Receive(codes[step++]);}
            if(ms>=7000)Stop("已停止");
        } else if(visual!=null) {
            try {visual.Scan(mode==1,ms);}
            catch {Change("VERR","画面读取失败","请保持微信聊天界面可见，正在重试。",2);}
        } else {
            if(child==null || child.HasExited) {
                Stop("后台已退出");
                Note(ready?"请重新打开微信，再试一次。":"未能加载脚本，请检查 PowerShell 环境。",2);
            } else if(ms-heartbeat>20000){Stop("连接超时");Note("超过 20 秒未收到响应，后台已停止。",2);}
        }
    }
    #if TEST
    void Shot(string f){
        win.UpdateLayout();
        var rootGrid=C<Grid>("Root");
        var img=new RenderTargetBitmap((int)rootGrid.ActualWidth,(int)rootGrid.ActualHeight,96,96,PixelFormats.Pbgra32);
        img.Render(rootGrid);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var fs=File.Create(f+".png"))png.Save(fs);
    }
    async void TestRun(){
        try{
            await System.Threading.Tasks.Task.Delay(300); Shot("idle");
            Start(3);await System.Threading.Tasks.Task.Delay(5400);Shot("demo");
            if(found!=1||opened!=1||details!=1)throw new Exception("demo");
            await System.Threading.Tasks.Task.Delay(2000);
            if(mode!=0)throw new Exception("demo did not stop");
            Start(2);
            for(int i=0;i<50 && state=="" && mode==2;i++)await System.Threading.Tasks.Task.Delay(200);
            var check="READY="+ready+" STATE="+state+" HOTKEY="+hot+" CHILD="+(child==null?"none":child.Id.ToString());
            File.WriteAllText("checks.txt",check);Shot("watch");
            if(!ready || mode!=2 || state=="")throw new Exception(check);
            bool handled=false;OnMessage(handle,0x312,new IntPtr(0x4501),IntPtr.Zero,ref handled);
            if(child!=null || mode!=0 || !handled || hot)throw new Exception("F8");
            File.AppendAllText("checks.txt"," demo=OK stop=OK");
            Start(2);await System.Threading.Tasks.Task.Delay(1500);
            File.AppendAllText("checks.txt"," close-child="+child.Id);
        }catch(Exception ex){ File.WriteAllText("exception.txt",ex.ToString());Environment.ExitCode=2;}
        finally{win.Close();}
    }
    #endif
}
