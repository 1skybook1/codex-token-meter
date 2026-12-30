using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Text.RegularExpressions;
using System.Globalization;
using UI=System.Windows.Automation.AutomationElement;

partial class Meter : Form {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT rect);
 struct RECT {public int l,t,r,b;}
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {
  get {var c=base.CreateParams;c.ExStyle|=0x08080080;return c;}
 }
 readonly NotifyIcon tray=new NotifyIcon();
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 IntPtr owner;
 RECT last;
 DateTime locate,refresh;
 bool busy;

 static string node;
 static readonly string script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"session.mjs");
 static bool IsCodex(IntPtr h){
  int pid;GetWindowThreadProcessId(h,out pid);
  using(var p=Process.GetProcessById(pid)){
   return (p.ProcessName=="ChatGPT" || p.ProcessName=="Codex") &&
    p.MainModule.FileName.IndexOf("Codex",StringComparison.OrdinalIgnoreCase)>=0;
  }
 }

 public class Data {public string id{get;set;} public string[] labels{get;set;} public string[][] cards{get;set;}}
 Data data;
 Rectangle anchor,button,panel;
 bool opened;
 int unit,detailHeight;
 const int ButtonHit=3;
 static readonly string[] titles={"会话统计","Token 用量","上下文占用"};
 string title="";
 int active=-1,hover=-1;
 bool dark;
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
 [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
 static Rectangle FindAnchor(IntPtr h,out string name,out bool night){
  name="";night=false;
  var root=UI.FromHandle(h);
  var bounds=root.Current.BoundingRectangle;
  var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(UI.ControlTypeProperty,ControlType.Document));
  if(doc==null)return Rectangle.Empty;
  name=doc.Current.Name;
  var buttons=root.FindAll(TreeScope.Descendants,new PropertyCondition(UI.ControlTypeProperty,ControlType.Button));

  // Work back from dictation/send, so model names may change without moving the button.
  var row=System.Windows.Rect.Empty;
  var model=System.Windows.Rect.Empty;
  double left=bounds.Left;
  for(int i=buttons.Count-1;i>=0;i--){
   var b=buttons[i].Current;
   var r=b.BoundingRectangle;
   if(b.IsOffscreen||r.IsEmpty||!bounds.Contains(r))continue;
   var label=b.Name??"";
   if(Regex.IsMatch(label,@"^(听写|语音输入|Dictate|Start dictation|Voice input|停止|发送|Send|Stop)$",RegexOptions.IgnoreCase)){
    if(model.IsEmpty)row=r;
    continue;
   }
   if(row.IsEmpty||Math.Abs(r.Top+r.Height/2-row.Top-row.Height/2)>row.Height*.38||r.Right>row.Left)continue;
   if(model.IsEmpty && row.Left-r.Right<row.Height*2.5 &&
      (Regex.IsMatch(label,@"GPT|Codex|模型|model|auto|推理|Astra|High|Medium|Low",RegexOptions.IgnoreCase)
       || (r.Width>row.Height*2.6 && row.Left-r.Right<row.Height*.7))){
     model=r;continue;
   }
   if(!model.IsEmpty && r.Left<model.Left)left=Math.Max(left,r.Right);
   if(Regex.IsMatch(label,"^(添加文件|Add files|Attach)"))break;
  }
  if(model.IsEmpty||model.Height<18)return Rectangle.Empty;
  int d=Math.Max(22,Math.Min(50,(int)Math.Round(model.Height*.88)));
  int gap=Math.Max(4,d/5);
  int x=(int)model.Left-gap-d,y=(int)Math.Round(model.Top+(model.Height-d)/2);
  if(x<left+gap)return Rectangle.Empty;
  var dc=GetDC(IntPtr.Zero);
  uint pixel=GetPixel(dc,x+d+2,y+d/2);ReleaseDC(IntPtr.Zero,dc);
  night=(pixel&255)<135;
  return new Rectangle(x,y,d,d);
 }
 static Data Read(string name){
  var info=new ProcessStartInfo(node,"\""+script+"\""){
   CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,
   StandardOutputEncoding=System.Text.Encoding.UTF8
  };
  using(var p=Process.Start(info)){
   var bytes=System.Text.Encoding.UTF8.GetBytes(name);
   p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);p.StandardInput.Close();
   string output=p.StandardOutput.ReadToEnd();p.WaitForExit();
   return String.IsNullOrWhiteSpace(output)?null:new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Data>(output);
  }
 }
 Meter(bool testing=false){
  FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
  Cursor=Cursors.Hand; StartPosition=FormStartPosition.Manual;
  SetStyle(ControlStyles.Opaque,true);
  AutoScaleMode=AutoScaleMode.None;
  if(testing)return;
  tray.Icon=SystemIcons.Information;tray.Text="Codex Token 用量";tray.Visible=true;
  tray.ContextMenuStrip=new ContextMenuStrip();
  tray.ContextMenuStrip.Items.Add("刷新用量",null,delegate{refresh=DateTime.MinValue;});
  SetupUpdates();
  tray.ContextMenuStrip.Items.Add("退出用量浮层",null,delegate{Application.Exit();});
  timer.Interval=120;timer.Tick+=Tick;timer.Start();
  var handle=Handle;
 }


 void ResetPanel(){
  opened=false;active=hover=-1;timer.Interval=120;
 }
 void CloseBar(){fade.Reset();if(Visible)Hide();if(opened)ResetPanel();hover=-1;}
 void Dismiss(){
  ResetPanel();LayoutMeter(true);
 }
 bool Inside(Point screen){
  Point p=PointToClient(screen);
  return ClientRectangle.Contains(p)&&surface!=null&&
   (surface.target[p.Y*surface.size.Width+p.X] & 0xff000000)!=0;
 }
 void Tick(object sender,EventArgs args){
  var h=GetForegroundWindow(); RECT rect;
  if(h==IntPtr.Zero || !GetWindowRect(h,out rect)){CloseBar();return;}
  if(h!=owner || !last.Equals(rect)){CloseBar();locate=DateTime.MinValue;last=rect;owner=h;}
  if(opened){
   bool click=GetAsyncKeyState(1)!=0 || GetAsyncKeyState(2)!=0 || GetAsyncKeyState(4)!=0;
   if(GetAsyncKeyState(27)!=0 || (click&&!Inside(Cursor.Position)))Dismiss();
  }
  if(fade.IsRunning)Frame(fade.Elapsed.TotalMilliseconds);
  if(busy || DateTime.UtcNow<locate)return;
  locate=DateTime.UtcNow.AddMilliseconds(1450);busy=true;
  var previous=title;var previousData=data;
  bool update=DateTime.UtcNow>=refresh;
  ThreadPool.QueueUserWorkItem(delegate(object unused){
   Rectangle pos=Rectangle.Empty;Data value=null;string name="";bool night=false;
   try{
    if(IsCodex(h)){
     pos=FindAnchor(h,out name,out night);
     if(!pos.IsEmpty)value=update||previous!=name?Read(name):previousData;
    }
   }catch{pos=Rectangle.Empty;}
   if(IsDisposed)return;
   BeginInvoke((Action)delegate{
    busy=false;
    if(h!=GetForegroundWindow()||!last.Equals(rect)||pos.IsEmpty||value==null){CloseBar();return;}
    if(previous==name && pos.Size==anchor.Size && Math.Abs(pos.X-anchor.X)<=1 && Math.Abs(pos.Y-anchor.Y)<=1)pos=anchor;
    if(previous!=name||pos!=anchor){ResetPanel();fade.Reset();}
    else if(Visible && !update && dark==night)return;
    if(previous!=name||update)refresh=DateTime.UtcNow.AddSeconds(2);
    title=name;anchor=pos;data=value;dark=night;
    LayoutMeter();if(!Visible)Show();
   });
  });
 }
 static GraphicsPath Round(Rectangle r,int d){
  var path=new GraphicsPath();
  path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
  path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
  path.CloseFigure();return path;
 }

 Rectangle SummaryRow(int i){
  return new Rectangle(panel.X+unit/4,panel.Bottom-unit/4-(3-i)*Row,panel.Width-unit/2,Row);
 }
 int Row{get{return unit*3/2;}}
 int Hit(Point p){
  if(button.Contains(p))return ButtonHit;
  if(opened)for(int i=0;i<3;i++)if(SummaryRow(i).Contains(p))return i;
  return -1;
 }
 void LayoutMeter(bool animate=false,bool switching=false){
  var screen=Screen.FromRectangle(anchor).WorkingArea;
  unit=Math.Min(42,Math.Max(26,anchor.Height));
  int available=anchor.Top-screen.Top-14;
  // Use the same row spacing for all three cards, keeping click targets stationary.
  unit=Math.Min(unit,Math.Max(18,available/15));
  int width=Math.Min(screen.Width-16,Math.Max(330,unit*13));
  int maxRows=0;
  foreach(var card in data.cards)maxRows=Math.Max(maxRows,card.Length/2);
  int capacity=unit*(maxRows+2);
  detailHeight=active<0?0:capacity;
  int summaryHeight=3*Row+unit/2;
  int x=Math.Max(screen.Left+8,Math.Min(anchor.Left-width*3/4,screen.Right-width-8));
  Rectangle full=new Rectangle(x,anchor.Top-8-summaryHeight-capacity,width,summaryHeight+capacity);
  Rectangle extent=Rectangle.Union(full,anchor);
  if(Bounds!=extent)Bounds=extent;
  origin=extent.Location;
  button=anchor;button.Offset(-origin.X,-origin.Y);
  panel=new Rectangle(x-origin.X,full.Top-origin.Y+capacity-detailHeight,width,summaryHeight+detailHeight);
  if(surface==null||surface.size!=extent.Size){
   if(surface!=null)surface.Dispose();
   surface=new Surface(extent.Size);fade.Reset();animate=false;
  }
  Text="Codex Token Meter · "+(opened?String.Join(" | ",data.labels):"会话统计")+(active>=0?" / "+titles[active]:"");
  var cursor=Cursor.Position;cursor.Offset(-origin.X,-origin.Y);hover=Hit(cursor);Render(animate,switching);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int i=Hit(e.Location);Cursor=i<0?Cursors.Default:Cursors.Hand;
  if(i!=hover){hover=i;if(!fade.IsRunning)Render(false);}
 }
 protected override void OnMouseLeave(EventArgs e){if(hover!=-1){hover=-1;if(!fade.IsRunning)Render(false);}}
 protected override void OnMouseClick(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  int i=Hit(e.Location);
  bool switching=active>=0 && i>=0 && i<3 && i!=active;
  if(i==ButtonHit){
   if(opened){Dismiss();return;}
   opened=true;timer.Interval=15;refresh=DateTime.MinValue;
   GetAsyncKeyState(1);GetAsyncKeyState(2);GetAsyncKeyState(4);GetAsyncKeyState(27);
  }else if(i>=0)active=active==i?-1:i;
  else return;
  LayoutMeter(true,switching);
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);
 }

 // The layered surface stays fixed. Fully transparent pixels pass clicks to Codex.
 [StructLayout(LayoutKind.Sequential)]
 struct DibHeader {
  public int size,width,height;
  public short planes,bits;
  public int compression,imageSize,xppm,yppm,used,important;
 }
 [StructLayout(LayoutKind.Sequential,Pack=1)]
 struct Blend {public byte op,flags,alpha,format;}
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref DibHeader header,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point position,ref Size size,IntPtr src,ref Point origin,uint key,ref Blend blend,uint flags);

 sealed class Surface:IDisposable {
  readonly IntPtr dc,dib,old,bits;
  public readonly Size size;
  public readonly Bitmap image;
  public readonly int[] current,source,target;
  int[] blank;
  int detailPixels;
  public void EmptyCard(int rows){
   detailPixels=rows*size.Width;
   if(rows==0)return;
   if(blank==null)blank=new int[current.Length];
   Marshal.Copy(bits,blank,0,detailPixels);
  }
  public Surface(Size s){
   size=s;
   var info=new DibHeader{size=40,width=s.Width,height=-s.Height,planes=1,bits=32};
   dc=CreateCompatibleDC(IntPtr.Zero);
   dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
   if(dc==IntPtr.Zero||dib==IntPtr.Zero){Dispose();throw new InvalidOperationException("Cannot allocate overlay surface");}
   old=SelectObject(dc,dib);
   image=new Bitmap(s.Width,s.Height,s.Width*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,bits);
   int count=s.Width*s.Height;
   current=new int[count];source=new int[count];target=new int[count];
  }
  public void Capture(){Marshal.Copy(bits,target,0,target.Length);}
  public void Start(){Array.Copy(current,source,current.Length);}
  void Mix(int[] from,int[] to,int start,int end,int t){
   if(t==256)Array.Copy(to,start,current,start,end-start);
   else if(t==0)Array.Copy(from,start,current,start,end-start);
   else {
    uint b=(uint)t,a=256-b;
    const uint mask=0x00ff00ff;
    for(int i=start;i<end;i++){
     uint x=(uint)from[i],y=(uint)to[i];
     if(x==y){current[i]=(int)x;continue;}
     uint rb=(((x&mask)*a+(y&mask)*b+0x00800080)>>8)&mask;
     uint ag=(((x>>8)&mask)*a+((y>>8)&mask)*b+0x00800080)&0xff00ff00;
     current[i]=(int)(rb|ag);
    }
   }
  }
  public void Interpolate(int t){
   // Clear outgoing detail text before incoming glyphs begin to appear.
   if(detailPixels>0){
    if(t<128)Mix(source,blank,0,detailPixels,t*2);
    else Mix(blank,target,0,detailPixels,(t-128)*2);
   }
   Mix(source,target,detailPixels,current.Length,t);
   Marshal.Copy(current,0,bits,current.Length);
  }
  public void Present(IntPtr window,Point location){
   Size s=size;Point zero=Point.Empty;
   var blend=new Blend{alpha=255,format=1};
   if(!UpdateLayeredWindow(window,IntPtr.Zero,ref location,ref s,dc,ref zero,0,ref blend,2))
    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  }
  public void Dispose(){
   if(image!=null)image.Dispose();
   if(old!=IntPtr.Zero)SelectObject(dc,old);
   if(dib!=IntPtr.Zero)DeleteObject(dib);
   if(dc!=IntPtr.Zero)DeleteDC(dc);
  }
 }
 Surface surface;
 const int FadeMs=135;
 readonly Stopwatch fade=new Stopwatch();
 Point origin;
 int renderedHover;
 void Render(bool animate,bool switching=false){
  if(data==null||surface==null)return;
  using(var g=Graphics.FromImage(surface.image)){
   if(animate){
    if(switching){g.Clear(Color.Transparent);PaintMeter(g,true);}
    surface.EmptyCard(switching ? panel.Top+detailHeight : 0);
   }
   g.Clear(Color.Transparent);
   PaintMeter(g,false);renderedHover=hover;
  }
  surface.Capture();
  if(animate && SystemInformation.UIEffectsEnabled){
   // A rapid second click starts from the last presented frame, not the old target.
   surface.Start();fade.Restart();timer.Interval=15;
  }
  Frame(fade.IsRunning ? (animate ? 0 : fade.Elapsed.TotalMilliseconds) : FadeMs);
 }
 void Frame(double ms){
  double t=Math.Min(1,ms/FadeMs);
  surface.Interpolate((int)Math.Round(256*t*t*(3-2*t)));
  surface.Present(Handle,origin);
  if(t>=1){
   fade.Reset();
   if(!opened)timer.Interval=120;
   if(renderedHover!=hover)Render(false);
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){
   updateTimer.Dispose();
   timer.Dispose();
   if(surface!=null){surface.Dispose();surface=null;}
  }
  base.Dispose(disposing);
 }

 static void Draw(Graphics g,string s,Rectangle r,Color c,float size,TextFormatFlags align,bool bold){
  // GDI+ preserves alpha when drawing glyphs into a transparent DIB.
  using(var fmt=new StringFormat(StringFormat.GenericTypographic))
  using(var brush=new SolidBrush(c)){
   fmt.Alignment=align==TextFormatFlags.Right?StringAlignment.Far:StringAlignment.Near;
   fmt.LineAlignment=StringAlignment.Center;fmt.FormatFlags|=StringFormatFlags.NoWrap;
   fmt.Trimming=StringTrimming.EllipsisCharacter;
   for(;size>=8;size-=.5f)using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){
    if(size>8.5 && g.MeasureString(s,f,4096,fmt).Width>r.Width)continue;
    g.DrawString(s,f,brush,r,fmt);break;
   }
  }
 }
 double Percent(){
  var match=Regex.Match(data.labels[2],@"[\d.]+");double v;
  return Double.TryParse(match.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out v)?Math.Min(v,100):0;
 }
 static void DrawIcon(Graphics g,int index,Rectangle r,Color c,double pct){
  var state=g.Save();
  g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/20f,r.Width/20f);
  using(var p=new Pen(c,1.55f)){
   p.StartCap=p.EndCap=LineCap.Round;
   if(index==0){
    g.DrawArc(p,2,3,16,16,145,250);g.DrawLine(p,10,11,14,7);
    g.DrawLine(p,10,3,10,4);g.DrawLine(p,3,10,4,10);
   }else if(index==1){
    g.DrawEllipse(p,3,2,14,5);g.DrawLine(p,3,5,3,15);g.DrawLine(p,17,5,17,15);
    g.DrawArc(p,3,7,14,5,0,180);g.DrawArc(p,3,12,14,6,0,180);
   }else{
    using(var track=new Pen(Color.FromArgb(70,c),2.3f))g.DrawEllipse(track,3,3,14,14);
    p.Width=2.3f;if(pct>0)g.DrawArc(p,3,3,14,14,-90,(float)pct*3.6f);
   }
  }
  g.Restore(state);
 }
 void DrawButton(Graphics g,Color ink,Color accent){
  bool on=opened||hover==ButtonHit;
  var state=g.Save();
  g.TranslateTransform(button.Left,button.Top);g.ScaleTransform(button.Width/32f,button.Height/32f);
  var fill=dark?(on?0x384455:0x36373B):(on?0xE1ECFD:0xEFF2F6);
  using(var b=new SolidBrush(Color.FromArgb(255,Color.FromArgb(fill))))g.FillEllipse(b,0,0,32,32);
  double pct=Percent();
  using(var rim=new Pen(Color.FromArgb(dark?60:36,ink),1.7f))g.DrawEllipse(rim,2,2,28,28);
  using(var pen=new Pen(pct>90?Color.DarkOrange:accent,2f)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   if(pct>0)g.DrawArc(pen,2,2,28,28,-90,(float)(pct*3.6));
   pen.Color=on?accent:ink;pen.Width=2.3f;
   g.DrawLine(pen,11,17,11,21);g.DrawLine(pen,16,10,16,21);g.DrawLine(pen,21,14,21,21);
  }
  g.Restore(state);
 }
 void PaintMeter(Graphics g,bool blank){
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
  g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  Color bg=dark?Color.FromArgb(40,41,45):Color.White;
  Color ink=dark?Color.FromArgb(242,243,246):Color.FromArgb(33,39,48);
  Color muted=dark?Color.FromArgb(183,187,197):Color.FromArgb(90,99,115);
  Color accent=dark?Color.FromArgb(130,181,255):Color.FromArgb(40,99,194);
  Color selected=dark?Color.FromArgb(47,62,83):Color.FromArgb(232,241,255);
  Color hi=dark?Color.FromArgb(56,57,62):Color.FromArgb(243,245,248);

  DrawButton(g,ink,accent);
  if(!opened)return;
  int u=unit,pad=u*2/3;
  using(var shape=Round(panel,u))
  using(var fill=new SolidBrush(bg))g.FillPath(fill,shape);
  using(var frame=Round(new Rectangle(panel.X+1,panel.Y+1,panel.Width-2,panel.Height-2),u-2))
  using(var border=new Pen(Color.FromArgb(48,ink),1.3f))g.DrawPath(border,frame);
  for(int i=0;i<3;i++){
   var r=SummaryRow(i);int mid=r.Top+r.Height/2;
   bool sel=active==i;
   if(sel||hover==i)using(var b=new SolidBrush(sel?selected:hi))
   using(var path=Round(new Rectangle(r.Left,r.Top+1,r.Width,r.Height-2),u*2/3))g.FillPath(b,path);
   int icon=u*2/3;
   DrawIcon(g,i,new Rectangle(r.Left+u/3,mid-icon/2,icon,icon),sel?accent:muted,Percent());
   var label=new Rectangle(r.Left+u*5/4,r.Top,u*3,Row);
   Draw(g,titles[i],label,sel?accent:ink,u*.48f,TextFormatFlags.Left,false);
   string value=i==2?data.cards[2][1]:data.labels[i];
   Draw(g,value,new Rectangle(label.Right,r.Top,r.Right-label.Right-u,Row),sel?accent:muted,u*.47f,TextFormatFlags.Right,false);
   int cx=r.Right-u/2,dy=sel?2:-2;
   using(var pen=new Pen(sel?accent:muted,1.55f)){
    pen.LineJoin=LineJoin.Round;
    g.DrawLines(pen,new Point[]{new Point(cx-4,mid-dy),new Point(cx,mid+dy),new Point(cx+4,mid-dy)});
   }
  }
  if(active<0)return;
  using(var pen=new Pen(Color.FromArgb(36,ink))){
   g.DrawLine(pen,panel.Left+pad,panel.Top+u*1.36f,panel.Right-pad,panel.Top+u*1.36f);
   g.DrawLine(pen,panel.Left+pad,panel.Top+detailHeight,panel.Right-pad,panel.Top+detailHeight);
  }
  if(blank)return;
  var lines=data.cards[active];
  for(int i=0;i<lines.Length-1;i+=2){
   int stride=(detailHeight-3*u)/Math.Max(1,lines.Length/2-1);
   int top=panel.Top+(i==0?u/4:3*u/2+(i/2-1)*stride);
   var r=new Rectangle(panel.Left+pad,top,panel.Width-2*pad,u);
   Draw(g,lines[i],new Rectangle(r.Left,r.Top,r.Width/2,r.Height),i==0?ink:muted,u*.47f,TextFormatFlags.Left,i==0);
   Draw(g,lines[i+1],new Rectangle(r.Left+r.Width/2,r.Top,r.Width/2,r.Height),ink,u*.47f,TextFormatFlags.Right,i==0);
  }
  Draw(g,lines[lines.Length-1],new Rectangle(panel.Left+pad,panel.Top+detailHeight-u*5/4,panel.Width-2*pad,u),muted,u*.41f,TextFormatFlags.Left,false);
 }
 [STAThread] static void Main(string[] args){
  SetProcessDPIAware();node=args.Length>0?args[0]:"node.exe";
  if(args.Length==3 && args[1]=="--updated"){
   int pid;
   if(int.TryParse(args[2],out pid)){
    try{using(var old=Process.GetProcessById(pid))old.WaitForExit(15000);}
    catch(ArgumentException){}
   }
  }
  bool first;
  using(var mutex=new Mutex(true,@"Local\CodexSessionMeter_v2",out first)){
   if(!first)return;
   Application.EnableVisualStyles();
   using(var app=new Meter()){
    if(args.Length==3 && args[1]=="--updated")app.NotifyInstalled();
    Application.Run();app.tray.Dispose();
   }
  }
 }
}
