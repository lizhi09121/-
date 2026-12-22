using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

// Use elapsed time, not loop counts. Re-check the same visible button before each attempt.
sealed class OpenTiming {
    public readonly int Delay;
    public int Attempts {get;private set;}
    public long Began {get;private set;}
    public long LastTry {get;private set;}
    public bool Pending {get;private set;}
    Rectangle prior;
    long stableSince, lastSeen;
    public OpenTiming(int ms){Delay=ms;}
    public void Begin(long now){
        Pending=true;Attempts=0;Began=now;LastTry=0;prior=Rectangle.Empty;lastSeen=-1;
    }
    public void Sent(long now){Attempts++;LastTry=now;}
    public void End(){Pending=false;prior=Rectangle.Empty;}
    public string Update(Rectangle b,long now){
        if(!Pending)return "idle";
        if(b.IsEmpty){
            prior=Rectangle.Empty;
            if(Attempts>0 && now-LastTry>=4500)return "unknown";
            if(Attempts==0 && now-Began>=5500)return "miss";
            return "wait";
        }
        if(Attempts>0 && now-LastTry>4500)return "unknown";
        if(Attempts==0 && now-Began>6000)return "miss";
        if(prior.IsEmpty||now-lastSeen>500||Math.Abs(b.X-prior.X)>4||Math.Abs(b.Y-prior.Y)>4||Math.Abs(b.Width-prior.Width)>5)
            stableSince=now;
        prior=b;lastSeen=now;
        if(now-stableSince<180 || now-Began<Delay)return "wait";
        if(Attempts==0)return "first";
        if(now-LastTry<Math.Max(1000,Delay))return "wait";
        return Attempts<3?"retry":"failed";
    }
}

// Local fallback for Weixin builds whose main window exposes no message controls.
// No images are written to disk. Only returns predefined status codes.
sealed class Visual {
    delegate bool EnumProc(IntPtr window, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint f);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern uint SendInput(uint n,Input[] inputs,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int x,y,w,h; }
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int x,y; public uint data,flags,time;public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct Input {public uint type; public Mouse mouse;}
    IntPtr hwnd;
    uint pid;
    Rectangle area,fullArea;
    int[] pixels;
    int W,H;
    long refresh=-1, cooldown, frame;
    readonly OpenTiming timing;
    bool allowExisting=true;
    IntPtr bound;
    Dictionary<int,long> seen=new Dictionary<int,long>();
    Dictionary<int,long> tried=new Dictionary<int,long>();
    readonly Action<string> emit;
    public Visual(Action<string> send,int delay=800){emit=send;timing=new OpenTiming(delay);}
    static Rectangle Bounds(IntPtr h){
        RECT r;Point p=new Point();
        if(!GetClientRect(h,out r)||!ClientToScreen(h,ref p))return Rectangle.Empty;
        return new Rectangle(p.X,p.Y,r.w,r.h);
    }
    int SelectMain() {
        var ids=new HashSet<uint>();
        foreach(var p in Process.GetProcessesByName("Weixin"))using(p){ids.Add((uint)p.Id);}
        int count=0;
        EnumWindows(delegate(IntPtr h,IntPtr l){
            uint id;GetWindowThreadProcessId(h,out id);
            if(!ids.Contains(id)||!IsWindowVisible(h)||IsIconic(h))return true;
            var r=Bounds(h);if(r.Width<555||r.Height<385||ResultShape(r.Width,r.Height))return true;
            var title=new StringBuilder(100);var cls=new StringBuilder(140);
            GetWindowText(h,title,100);GetClassName(h,cls,140);
            if(cls.ToString()!="mmui::MainWindow" && title.ToString()!="微信" && title.ToString()!="Weixin" && title.ToString()!="WeChat")return true;
            if(cls.ToString().IndexOf("Login",StringComparison.OrdinalIgnoreCase)>=0)return true;
            count++;hwnd=h;pid=id;
            return true;
        },IntPtr.Zero);
        return count;
    }
    bool OnTarget(Point p){
        IntPtr hit=WindowFromPoint(p);uint id;GetWindowThreadProcessId(hit,out id);
        return id==pid && GetAncestor(hit,2)==hwnd;
    }
    public static bool ShowChat(IntPtr caller){
        var probe=new Visual(null);
        if(probe.SelectMain()!=1)return false;
        var front=GetForegroundWindow();
        return front==probe.hwnd || (front==caller && SetForegroundWindow(probe.hwnd));
    }
    bool CanAct(){return GetForegroundWindow()==hwnd && Bounds(hwnd)==fullArea && GetAsyncKeyState(1)>=0 && GetAsyncKeyState(0x77)>=0;}
    // Weixin's result window is a separate portrait window. Never use the chat X.
    public static bool ResultShape(int w,int h){
        return w>=235&&w<=1100&&h>=390&&h<=2000&&h>1.50*w&&h<2.04*w;
    }
    static bool Scarlet(int c){
        int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
        return r>=181&&r>g+89&&g>=31&&g<137&&b<132&&r>b+91;
    }
    static bool Paper(int c){
        return ((c>>16)&255)>228&&((c>>8)&255)>228&&(c&255)>228;
    }
    static bool Ink(int c,int refR){
        int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
        return r<refR-38&&g<96&&b<96;
    }
    // Client rect is 320x567 at 96 DPI. Excluding the outer border puts the X at 298,16.
    static int Lightness(int c){return (77*((c>>16)&255)+150*((c>>8)&255)+29*(c&255))>>8;}
    public static Point RelativeClose(int[] px,int w,int h,uint dpi){
        if(!ResultShape(w,h)||px==null||px.Length<w*(h*26/100+1))return Point.Empty;
        double scale=dpi/96.0;
        if(scale<.75||scale>3.5||Math.Abs(w-320*scale)>14*scale)scale=w/320.0;
        int tx=w-(int)Math.Round(22*scale),ty=(int)Math.Round(16*scale);
        int radius=Math.Max(3,(int)Math.Round(4.5*scale));
        int margin=Math.Max(3,(int)Math.Round(4*scale));
        int tol=Math.Max(1,(int)Math.Round(.65*scale));
        int best=int.MinValue;
        Point center=Point.Empty;
        // Compare the four diagonals with the gaps between them, for light or dark X glyphs.
        for(int y=ty-margin;y<=ty+margin;y++)for(int x=tx-margin;x<=tx+margin;x++){
            int i=y*w+x;
            int u=radius;
            int bg=(Lightness(px[i-u])+Lightness(px[i+u])+Lightness(px[i-u*w])+Lightness(px[i+u*w]))/4;
            int contrast=Lightness(px[i])-bg;
            if(Math.Abs(contrast)<26)continue;
            int sign=Math.Sign(contrast);
            int arms=0, quality=0, gaps=0;
            foreach(int step in new[]{w+1,w-1,-w-1,-w+1}){
                int hits=0;
                for(int d=1;d<=radius;d++){
                    int v=0;
                    for(int off=-tol;off<=tol;off++)
                        v=Math.Max(v,sign*(Lightness(px[i+d*step+off])-bg));
                    if(v>=24)hits++;
                }
                if(hits*4>=radius*3)arms++;
                quality+=hits;
            }
            if(arms!=4)continue;
            int n=0;
            for(int d=radius/2+1;d<=radius+1;d++)foreach(int s in new[]{-d,d,-d*w,d*w}){
                if(Math.Abs(Lightness(px[i+s])-bg)<22)gaps++;
                n++;
            }
            if(gaps*4<n*3)continue;
            int score=quality*6+gaps*4-3*(Math.Abs(x-tx)+Math.Abs(y-ty));
            if(score>best){center=new Point(x,y);best=score;}
        }
        return center;
    }
    // Stricter fallback for uncalibrated windows and pre-existing details.
    public static Point LocateClose(int[] px,int w,int h){
        if(!ResultShape(w,h)||px==null||px.Length<w*(h*26/100+1))return Point.Empty;
        int red=0,white=0,curve=0;
        for(int i=1;i<=9;i++){
            int x=w*i/10;
            foreach(int y in new[]{5,10,14})if(Scarlet(px[(h*y/100)*w+x]))red++;
            int light=0;
            for(int y=22;y<=25;y++){
                for(int dx=-1;dx<=1;dx++)
                    if(Paper(px[(h*y/100)*w+x+dx*w/60]))light++;
            }
            if(light>=5)white++;
        }
        if(red<24||white<8)return Point.Empty;
        for(int k=16;k<=21;k++){
            int row=w*(h*k/100);
            if(Scarlet(px[row+w/2])&&Paper(px[row+w/18])&&Paper(px[row+w-w/18]))curve++;
        }
        if(curve<1)return Point.Empty;
        int refR=(px[(h*8/100)*w+w/2]>>16)&255;
        int arm=Math.Max(3,(int)Math.Round(w/80.0));
        int tol=Math.Max(1,arm/5);
        int best=0;Point pos=Point.Empty;
        for(int y=w*28/1000;y<=w*79/1000;y++)
        for(int x=w-w*100/1000;x<=w-w*34/1000;x++){
            if(!Ink(px[y*w+x],refR))continue;
            int diag=0,axes=0,minArm=arm;
            for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                int hits=0;
                for(int d=1;d<=arm;d++){
                    int p=(y+b*d)*w+x+a*d;
                    for(int off=-tol;off<=tol;off++)if(Ink(px[p+off],refR)){hits++;break;}
                }
                diag+=hits;minArm=Math.Min(minArm,hits);
            }
            if(minArm<arm*0.6)continue;
            for(int d=arm/2+1;d<=arm+1;d++){
                if(Scarlet(px[y*w+x-d]))axes++;
                if(Scarlet(px[y*w+x+d]))axes++;
                if(Scarlet(px[(y-d)*w+x]))axes++;
                if(Scarlet(px[(y+d)*w+x]))axes++;
            }
            if(axes<arm*1.55)continue;
            int score=diag*4+axes*2+minArm*4-Math.Abs(w-x-(int)Math.Round(w*.069))-Math.Abs(y-(int)Math.Round(w*.050));
            if(score>best){pos=new Point(x,y);best=score;}
        }
        return pos;
    }
    IntPtr detail;
    Rectangle detailBounds;
    Point lastX;
    long detailSince, nextClose;
    int closeTries;
    bool counted,closingOnly;
    readonly HashSet<IntPtr> beforeCard=new HashSet<IntPtr>();
    bool haveBaseline,relativeMatch;
    void SnapshotWindows(){
        beforeCard.Clear();
        haveBaseline=EnumWindows(delegate(IntPtr h,IntPtr l){
            uint id;GetWindowThreadProcessId(h,out id);
            if(id==pid && IsWindowVisible(h))beforeCard.Add(h);
            return true;
        },IntPtr.Zero);
    }
    public static bool Eligible(bool auto,bool known,bool existed){
        return !auto || (known && !existed);
    }
    bool Belongs(IntPtr h){
        uint owner;GetWindowThreadProcessId(h,out owner);
        return owner==pid&&h!=hwnd&&IsWindowVisible(h)&&!IsIconic(h);
    }
    bool AtDetail(IntPtr h,Point at){
        var child=WindowFromPoint(at);
        uint owner;GetWindowThreadProcessId(child,out owner);
        return owner==pid&&GetAncestor(child,2)==h;
    }
    bool InspectResult(IntPtr h,out Rectangle r,out Point cross){
        r=Rectangle.Empty;cross=Point.Empty;
        if(!Belongs(h))return false;
        r=Bounds(h);
        if(!ResultShape(r.Width,r.Height))return false;
        var strip=new Rectangle(r.X,r.Y,r.Width,r.Height*26/100+1);
        if(!new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79)).Contains(strip))return false;
        if(!AtDetail(h,new Point(r.Left+r.Width/2,r.Top+r.Height/10)))return false;
        using(var bmp=new Bitmap(strip.Width,strip.Height,PixelFormat.Format32bppRgb)){
            using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(strip.Location,Point.Empty,strip.Size,CopyPixelOperation.SourceCopy);
            var data=bmp.LockBits(new Rectangle(Point.Empty,strip.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            int[] px=new int[strip.Width*strip.Height];
            try{
                Marshal.Copy(data.Scan0,px,0,px.Length);
                uint dpi=96;
                try {dpi=GetDpiForWindow(h);}catch(EntryPointNotFoundException){}
                Point relative=RelativeClose(px,r.Width,r.Height,dpi);
                bool fresh=haveBaseline&&!beforeCard.Contains(h);
                double scale=dpi/96.0;
                bool normal=Math.Abs(r.Width-320*scale)<=12*scale && Math.Abs(r.Height-567*scale)<=22*scale;
                relativeMatch=!relative.IsEmpty;
                if(fresh&&normal&&relativeMatch)cross=relative;
                else{
                    Point standard=LocateClose(px,r.Width,r.Height);
                    if(!standard.IsEmpty && relativeMatch && Math.Abs(relative.X-standard.X)<=3 && Math.Abs(relative.Y-standard.Y)<=3)
                        cross=relative;
                    else {cross=standard;relativeMatch=false;}
                }
            }
            finally{Array.Clear(px,0,px.Length);bmp.UnlockBits(data);}
        }
        if(cross.IsEmpty)return false;
        cross.Offset(r.Location);
        return AtDetail(h,cross);
    }
    IntPtr FindDetail(bool auto){
        IntPtr candidate=IntPtr.Zero;int n=0;
        EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(!Belongs(h)||!Eligible(auto,haveBaseline,beforeCard.Contains(h)))return true;
            Rectangle r=Bounds(h);if(!ResultShape(r.Width,r.Height))return true;
            var title=new StringBuilder(120);GetWindowText(h,title,120);
            var cls=new StringBuilder(150);GetClassName(h,cls,150);
            string t=title.ToString(),name=cls.ToString();
            if(name=="mmui::MainWindow"||name.IndexOf("Login",StringComparison.OrdinalIgnoreCase)>=0)return true;
            if(t!="微信"&&t!="Weixin"&&t!="WeChat"&&t!="红包详情"&&!name.Contains("RedEnvelop"))return true;
            candidate=h;n++;return true;
        },IntPtr.Zero);
        return n==1?candidate:IntPtr.Zero;
    }
    bool PressClose(IntPtr h,Point p){
        #if PREVIEW
        return false;
        #else
        if(h==hwnd||h==IntPtr.Zero||!Belongs(h)||GetForegroundWindow()!=h||Bounds(h)!=detailBounds||
           !AtDetail(h,p)||GetAsyncKeyState(1)<0||GetAsyncKeyState(0x77)<0)return false;
        if(!SetCursorPos(p.X,p.Y))return false;
        Point cur;
        if(!GetCursorPos(out cur)||cur!=p||!Belongs(h)||GetForegroundWindow()!=h||!AtDetail(h,p)||Bounds(h)!=detailBounds)return false;
        var keys=new Input[2];keys[0].mouse.flags=2;keys[1].mouse.flags=4;
        uint sent=SendInput(2,keys,Marshal.SizeOf(typeof(Input)));
        if(sent==1)SendInput(1,new[]{keys[1]},Marshal.SizeOf(typeof(Input)));
        return sent==2;
        #endif
    }
    public bool RequestClose(IntPtr caller){
        if(!counted||detail==IntPtr.Zero||GetForegroundWindow()!=caller)return false;
        Rectangle r;Point pt;
        if(!InspectResult(detail,out r,out pt)||detailBounds!=r||lastX!=pt)return false;
        if(!SetForegroundWindow(detail))return false;
        closingOnly=true;return true;
    }
    public bool FocusDetail(IntPtr caller){
        return counted && detail!=IntPtr.Zero && Belongs(detail) && GetForegroundWindow()==caller && SetForegroundWindow(detail);
    }
    bool HandleResult(bool auto,long now){
        if(detail!=IntPtr.Zero&&!Belongs(detail)){
            bool clicked=closeTries>0,manual=closingOnly;
            detail=IntPtr.Zero;closeTries=0;counted=false;closingOnly=false;lastX=Point.Empty;
            timing.End();cooldown=now+350;nextClose=0;
            if(manual){emit(clicked?"MANUALCLOSED":"MANUALDONE");return true;}
            emit(clicked?"CLOSED":"GONE");
            return true;
        }
        if(detail==IntPtr.Zero && auto && !timing.Pending)return false;
        IntPtr h=detail!=IntPtr.Zero?detail:FindDetail(auto);
        if(h==IntPtr.Zero)return false;
        if(now<nextClose)return true;
        Rectangle r;Point cross;
        if(!InspectResult(h,out r,out cross)){
            if(detail==IntPtr.Zero)return false;
            detailSince=now;
            emit("XCOVER");return true;
        }
        if(detail!=h||detailBounds!=r||Math.Abs(cross.X-lastX.X)>2||Math.Abs(cross.Y-lastX.Y)>2){
            detail=h;detailBounds=r;lastX=cross;detailSince=now;
            return true;
        }
        if(!counted){
            counted=true;timing.End();emit("DETAIL");if(relativeMatch)emit("XREL");
        }
        if(!auto&&!closingOnly){emit("XREAD");return true;}
        if(now-detailSince<500)return true;
        if(closeTries>=2){emit("XFAILED");return true;}
        if(GetForegroundWindow()!=h){emit("XFOCUS");return true;}
        if(PressClose(h,cross)){
            closeTries++;nextClose=now+750;emit("XPRESS");
        }else{
            nextClose=now+500;emit("XCOVER");
        }
        return true;
    }
    bool Press(Rectangle r){
        var hit=new Point(area.Left+r.Left+r.Width/2,area.Top+r.Top+r.Height/2);
        #if PREVIEW
        if(CanAct() && OnTarget(hit))emit("PROBE");
        return false;
        #else
        if(!CanAct()||!OnTarget(hit)||!SetCursorPos(hit.X,hit.Y))return false;
        Point current;
        if(!GetCursorPos(out current)||current!=hit||!CanAct()||!OnTarget(hit))return false;
        var keys=new Input[1];keys[0].mouse.flags=2;
        int size=Marshal.SizeOf(typeof(Input));
        if(SendInput(1,keys,size)!=1)return false;
        bool released=false;
        try {System.Threading.Thread.Sleep(45);}
        finally {
            keys[0].mouse.flags=4;
            released=SendInput(1,keys,size)==1;
            if(!released)released=SendInput(1,keys,size)==1;
        }
        return released;
        #endif
    }
    static bool Orange(int c){
        int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
        return r>=221&&g>=119&&g<=185&&b<=103&&g-b>58&&r-g>54;
    }
    static bool Red(int c){
        int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
        return r>=163&&r-g>=84&&g<=135&&b<=124&&r-b>=85;
    }
    static bool Gold(int c){
        int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
        return r>203&&g>146&&g<240&&b>65&&b<201&&r-b>43&&g-b>22;
    }
    int P(int x,int y){return x<0||y<0||x>=W||y>=H?0:pixels[y*W+x];}
    int Fraction(Rectangle r,int x,int y){return P(r.Left+r.Width*x/100,r.Top+r.Height*y/100);}
    public List<Rectangle> Cards(int[] buffer,int w,int h){
        pixels=buffer;W=w;H=h;
        var list=new List<Rectangle>();
        for(int y=50;y<H-12;y+=5){
            int offset=y*W;
            for(int x=W/6;x<W-60;x+=5){
                if(!Orange(pixels[offset+x]))continue;
                int left=x,right=x;
                while(left>0&&Orange(pixels[offset+left-1]))left--;
                while(right+1<W&&Orange(pixels[offset+right+1]))right++;
                x=right;
                int width=right-left+1;
                if(width<135||width>760)continue;
                int cx=left+width*4/5;
                int top=y,bottom=y;
                while(top>0&&Orange(P(cx,top-1)))top--;
                while(bottom+1<H&&Orange(P(cx,bottom+1)))bottom++;
                int height=bottom-top+1;
                if(height<46||height>300||width<height*2.36||width>height*3.35)continue;
                var card=new Rectangle(left,top,width,height);
                if(list.Exists(v=>v.IntersectsWith(card)))continue;
                int fill=0,icon=0,coin=0;
                for(int a=5;a<100;a+=10)for(int b=5;b<100;b+=10)
                    if(Orange(Fraction(card,a,b)))fill++;
                for(int a=7;a<=17;a+=2)for(int b=17;b<=56;b+=4){
                    int color=Fraction(card,a,b);
                    if(Red(color))icon++;
                    if(Orange(color)||Gold(color))coin++;
                }
                if(fill>=66 && icon>=28 && coin>=1)list.Add(card);
            }
        }
        return list;
    }
    public Rectangle Button(int[] buffer,int w,int h){
        pixels=buffer;W=w;H=h;
        for(int y=H/6;y<H-50;y+=3)for(int x=W/6;x<W-48;x+=3){
            if(!Gold(P(x,y)))continue;
            int l=x,r=x;while(l>0&&Gold(P(l-1,y)))l--;while(r<W-1&&Gold(P(r+1,y)))r++;
            x=r;
            if(r-l<26||r-l>225)continue;
            int u=(l+r)/2;
            for(int radius=22;radius<=114;radius+=2){
                if(radius*2<r-l-4)continue;
                int v=y+(int)Math.Sqrt(Math.Max(0,radius*radius-(r-l)*(r-l)/4.0));
                if(v<radius*2||u<radius*2||u>W-radius*2||v>H-radius*2)continue;
                if(!Red(P(u,v-radius*2))||!Red(P(u-radius*2,v))||!Red(P(u+radius*2,v)))continue;
                int gold=0,red=0;
                for(int i=0;i<20;i++){
                    double dx=Math.Cos(i*Math.PI/10),dy=Math.Sin(i*Math.PI/10);
                    if(Gold(P(u+(int)(.78*radius*dx),v+(int)(.78*radius*dy))))gold++;
                    if(Red(P(u+(int)(1.24*radius*dx),v+(int)(1.24*radius*dy))))red++;
                }
                if(gold>=17&&red>=17){
                    int cover=0;
                    for(int yy=2;yy<=6;yy++)for(int xx=-2;xx<=2;xx++)
                        if(Red(P(u+radius*xx,v-radius*yy)))cover++;
                    if(cover>=18)return new Rectangle(u-radius,v-radius,radius*2,radius*2);
                }
            }
        }
        return Rectangle.Empty;
    }
    int available;
    public void Scan(bool auto,long now){
        if(refresh<0||now-refresh>=1400){refresh=now;available=SelectMain();}
        if(available!=1){emit(available>1?"MULTI":"VNOMAIN");return;}
        if(auto && bound!=IntPtr.Zero && bound!=hwnd){emit("VCHANGED");return;}
        bound=hwnd;
        if(HandleResult(auto,now))return;
        fullArea=area=Bounds(hwnd);
        if(area.Width<555||area.Height<385||area.Width>7680||area.Height>4320||IsIconic(hwnd)||!IsWindowVisible(hwnd)){emit("HIDDEN");return;}
        var screen=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
        area=Rectangle.Intersect(screen,area);
        if(area.Width<480||area.Height<335){emit("VCOVER");return;}
        int shown=0;
        for(int a=4;a<=9;a+=2)for(int b=2;b<=8;b+=2)
            if(OnTarget(new Point(area.Left+area.Width*a/10,area.Top+area.Height*b/10)))shown++;
        if(shown<4){emit("VCOVER");return;}
        if(auto && GetForegroundWindow()!=hwnd){emit("VFOCUS");return;}
        if(auto && !CanAct()){return;}
        if(now<cooldown)return;
        W=area.Width;H=area.Height;
        using(var bmp=new Bitmap(W,H,PixelFormat.Format32bppRgb)){
            using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
            var raw=bmp.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{
                if(pixels==null||pixels.Length!=W*H)pixels=new int[W*H];
                Marshal.Copy(raw.Scan0,pixels,0,pixels.Length);
            }finally{bmp.UnlockBits(raw);}
        }
        try{
            if(!auto || timing.Pending || allowExisting){
                Rectangle button=Button(pixels,W,H);
                if(!auto&&!button.IsEmpty){emit("VBUTTON");return;}
                if(auto&&allowExisting&&!timing.Pending&&!button.IsEmpty){
                    SnapshotWindows();timing.Begin(now);emit("VEXISTING");
                }
                allowExisting=false;
                if(auto&&timing.Pending){
                    string action=timing.Update(button,now);
                    if(action=="first"||action=="retry"){
                        if(Press(button)){
                            timing.Sent(now);
                            emit(action=="first"?"OPEN":"REOPEN");
                        }else{emit("PRESSFAIL");cooldown=now+800;}
                    } else if(action=="failed"){
                        timing.End();emit("VSTUCK");
                    } else if(action=="unknown"){
                        timing.End();emit("TIMEOUT");emit("VCHECK");
                    } else if(action=="miss"){
                        timing.End();emit("MISS");cooldown=now+700;
                    }
                    return;
                }
            }
            emit(auto?"VAUTO":"VSCAN");
            var matches=Cards(pixels,W,H);
            frame++;
            Rectangle candidate=Rectangle.Empty;int key=0;
            foreach(var r in matches){
                if(!OnTarget(new Point(area.Left+r.Left+r.Width/2,area.Top+r.Top+r.Height/2)))continue;
                int k=(r.Left/10)*10000+r.Top/10;
                long t;
                if(!seen.TryGetValue(k,out t)||frame-t>10){emit("DETECT");tried.Remove(k);}
                seen[k]=frame;
                if(!tried.ContainsKey(k)){candidate=r;key=k;}
            }
            if(auto&&!candidate.IsEmpty){
                SnapshotWindows();
                if(Press(candidate)){
                    tried[key]=now;timing.Begin(now);cooldown=now+160;emit("VCARD");
                } else {
                    #if !PREVIEW
                    emit("PRESSFAIL");
                    #endif
                    cooldown=now+1500;
                }
            }
        } finally {Array.Clear(pixels,0,pixels.Length);}
    }
}
