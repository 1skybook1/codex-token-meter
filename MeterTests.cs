using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
partial class Meter {
 void Check(bool ok){ if(!ok)throw new Exception("Layout failed: "+Text+" "+Bounds); }
 void Press(Point p){
   OnMouseClick(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
   Check(PointToScreen(button.Location)==anchor.Location);
 }
 void Snap(string file){
  surface.image.Save(Path.Combine(Path.GetTempPath(),file+".png"),System.Drawing.Imaging.ImageFormat.Png);
 }
 void Settle(){Frame(FadeMs);}
 int[] Pixels(){return (int[])surface.current.Clone();}
 void Same(int[] a){Check(System.Linq.Enumerable.SequenceEqual(a,surface.current));}
 public static void Test(){
   ConfigureDpi();
   var colors=new uint[14];
   for(int i=0;i<14;i++)colors[i]=0x302e2d;
   colors[1]=0xffffff;colors[3]=0xffffffff;colors[5]=0xdddddd;colors[7]=0xeeeeee;
   var filter=new ThemeFilter();
   if(filter.Observe(Classify(colors))!=true)throw new Exception("Dark toolbar");
   for(int i=0;i<14;i++)colors[i]=0xffffffff;
   if(Classify(colors)!=null)throw new Exception("Invalid sample");
   for(int i=0;i<14;i++)colors[i]=i<7?0xffffffu:0u;
   if(Classify(colors)!=null)throw new Exception("Split vote");
   for(int i=0;i<14;i++)colors[i]=0xf7f7f7;
   for(int i=0;i<40;i++){
    if(filter.Observe(Classify(colors))!=true || filter.Observe(false)!=true || filter.Observe(null)!=true)
     throw new Exception("Transient light samples");
   }
   if(filter.Observe(false)!=true||filter.Observe(false)!=true||filter.Observe(false)!=false)
    throw new Exception("Sustained theme change");
   if(filter.Observe(true)!=false||filter.Observe(true)!=false||filter.Observe(true)!=true)
    throw new Exception("Sustained dark change");
   Console.WriteLine("Theme samples, invalid pixels, transient overlays and stable changes passed.");
   if(Environment.GetEnvironmentVariable("METER_CHECK_TOOLBAR")=="1"){
    var fg=GetForegroundWindow();
    if(IsCodex(fg)){
     string title;bool? value;
     string hint;var pos=FindAnchor(fg,out title,out value,true,out hint);
     Console.WriteLine("Toolbar: {0}, dark={1}",pos,value);
    }
   }
   using(var m=new Meter(true)){
    var handle=m.Handle;
    m.data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Data>(new StreamReader(Console.OpenStandardInput(),System.Text.Encoding.UTF8).ReadToEnd());
    m.anchor=new Rectangle(700,625,31,31);
    m.LayoutMeter();
    m.Check(m.Inside(new Point(715,640)));var extent=m.Bounds;var btn=m.button;
    m.Check(!m.Inside(new Point(720,570)));
    var closed=m.Pixels();
    m.Snap("session-round");
    m.Press(new Point(btn.Left+15,btn.Top+15));
    m.Check(m.opened && m.active==-1);
    m.Same(closed);m.Frame(FadeMs/2.0);
    var center=m.SummaryRow(0);int pixel=(center.Top+3)*m.Width+center.Left+10;
    m.Check(((uint)m.surface.current[pixel]>>24)==128);
    m.Settle();m.Check(((uint)m.surface.current[pixel]>>24)==255);
    m.Snap("session-rows");
    int baseline=m.Top+m.SummaryRow(0).Top;
    Rectangle size=Rectangle.Empty;
    for(int i=0;i<3;i++){
     var row=m.SummaryRow(i);
     m.Press(new Point(row.Left+34,row.Top+10));
     m.Check(m.active==i && m.Top+m.SummaryRow(0).Top==baseline);
     if(i==0)size=m.panel;
     m.Check(m.Bounds==extent && m.panel==size && m.button==btn);
     m.Frame(65);
     if(i==1)m.Snap("session-fade");
     m.Settle();
     m.Snap("session-card"+i);
    }
    m.Check(!m.Inside(new Point(m.Left+3,m.Bottom-2)));
    for(int i=0;i<60;i++){
     var row=m.SummaryRow(i%3);
     var before=m.Pixels();
     m.Press(new Point(row.Left+24,row.Top+15));
     m.Same(before);m.Frame(10+i%55);
     m.Check(m.active==i%3&&m.panel==size&&m.Bounds==extent&&m.button==btn);
    }
    m.Settle();m.dark=true;m.Render(false);m.Snap("session-night");
    m.Dismiss();m.Settle();m.Check(!m.Inside(new Point(720,570)));m.Check(!m.opened && m.Bounds==extent);
    m.Press(new Point(btn.Left+15,btn.Top+15));var buttonBounds=m.button;m.Press(new Point(buttonBounds.X+15,buttonBounds.Y+15));
    m.Check(!m.opened && m.Bounds==extent);
    foreach(int diameter in new[]{25,31,37,50}){
     m.anchor=new Rectangle(700,825,diameter,diameter);
     m.LayoutMeter();var scaled=m.button;m.Press(new Point(scaled.Left+10,scaled.Top+10));m.Settle();
     var label=m.SummaryRow(1);m.Press(new Point(label.Left+10,label.Top+10));m.Settle();
     var area=m.panel;m.Check(m.active==1&&m.Inside(m.PointToScreen(new Point(area.Left+22,area.Top+22))));
     m.Snap("session-scale-"+diameter);
     m.Dismiss();m.Settle();
    }
    Console.WriteLine("Button fixed, 3 details aligned, 60 interrupted transitions, midpoint alpha and dismissal passed.");
   }
 }
}
class TestRunner {
 [STAThread] public static void Main(){try{Meter.Test();}catch(Exception e){Console.WriteLine(e.GetType().Name);Console.WriteLine(e.Message);Console.WriteLine(e.StackTrace);Environment.ExitCode=1;}}
}
