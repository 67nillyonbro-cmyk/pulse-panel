using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class PanelApp : Form {
    static Color Ink=Color.FromArgb(9,11,20), Surface=Color.FromArgb(22,25,43), Mint=Color.FromArgb(17,237,239), Blue=Color.FromArgb(188,180,255);
    Panel body=new Panel(); FlowLayoutPanel nav=new FlowLayoutPanel(); Label status=new Label();
    List<Panel> pages=new List<Panel>(); int active=-1;
    System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
    [STAThread] static void Main(string[] args){
        if(args.Length>0 && args[0]=="--boost"){Environment.ExitCode=GpuFans.Worker(args);return;}
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException+=(s,e)=>MessageBox.Show(e.Exception.Message,"Pulse Panel");
        System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        using(var app=new PanelApp()){
            if(args.Contains("--self-test")){
                app.ShowInTaskbar=false;app.Opacity=0;
                app.Shown+=(s,e)=>app.BeginInvoke(new Action(()=>{
                    try{app.RunTest();}catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
                    finally{app.Close();}
                }));
            }
            Application.Run(app);
        }
    }
    public PanelApp(){
        SuspendLayout();AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;DoubleBuffered=true; Text="Pulse Panel 2.0"; BackColor=Ink; ForeColor=Color.WhiteSmoke; Font=new Font("Segoe UI",10);
        MinimumSize=new Size(1000,640); Size=new Size(1220,770); StartPosition=FormStartPosition.CenterScreen;
        body.Dock=DockStyle.Fill; body.Padding=new Padding(20,10,20,10); Controls.Add(body);
        status.Dock=DockStyle.Bottom; status.Height=34; status.Padding=new Padding(21,5,0,0); status.ForeColor=Blue; Controls.Add(status);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        nav.Dock=DockStyle.Left;nav.Width=185;nav.BackColor=Color.FromArgb(15,16,32);nav.Padding=new Padding(12,20,8,0);
        nav.FlowDirection=FlowDirection.TopDown;nav.WrapContents=false;nav.AutoScroll=true;Controls.Add(nav);
        var brand=new Panel{Width=151,Height=88};
        using(var stream=typeof(PanelApp).Assembly.GetManifestResourceStream("brand")){
            var pic=new SmoothLogo{Size=new Size(52,52),SizeMode=PictureBoxSizeMode.Zoom,Image=new Bitmap(stream)};brand.Controls.Add(pic);
        }
        var wordmark=LabelText("Pulse Panel",Color.White);wordmark.Location=new Point(0,55);wordmark.Font=new Font("Segoe UI",16,FontStyle.Bold);brand.Controls.Add(wordmark);nav.Controls.Add(brand);
        var mast=new Panel{Dock=DockStyle.Top,Height=87,Padding=new Padding(22,13,8,6)};Controls.Add(mast);mast.SendToBack();nav.SendToBack();
        pageTitle.Dock=DockStyle.Fill;pageTitle.Font=new Font("Segoe UI",24,FontStyle.Bold);pageTitle.TextAlign=ContentAlignment.MiddleLeft;mast.Controls.Add(pageTitle);
        var stripe=new Panel{Dock=DockStyle.Bottom,Height=3};stripe.Paint+=(s,e)=>{if(stripe.Width>0)using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(stripe.ClientRectangle,Mint,Color.FromArgb(149,66,255),0f))e.Graphics.FillRectangle(brush,stripe.ClientRectangle);};mast.Controls.Add(stripe);
        foreach(string title in new[]{"Programs","Hardware","Monitoring","Files","Macros & Clicker","Key Binds","AI Assistant","Account & Sync","Membership","Storage"}){
            int i=pages.Count; var p=new Panel{Dock=DockStyle.Fill}; body.Controls.Add(p); pages.Add(p);
            var link=Btn(nav,title,()=>ShowPage(i));link.AutoSize=false;link.Size=new Size(139,39);link.TextAlign=ContentAlignment.MiddleLeft;link.Font=new Font("Segoe UI",11,FontStyle.Bold);link.Margin=new Padding(0,3,0,3);
        }
        Programs(); Hardware(); MonitorPage(); FilesPage(); InputPages(); AssistantPage(); AccountsPage(); MembershipPage(); StoragePage(); ShowPage(0);
        clock.Interval=3000; clock.Tick+=(s,e)=>Tick(); Shown+=(s,e)=>{RefreshProcesses();clock.Start();LoadThreats();DiscoverControls();};
        FormClosing+=(s,e)=>{closing=true;StopStorage();if(releaseBoost!=null)releaseBoost.Set();}; FormClosed+=(s,e)=>clock.Dispose();ResumeLayout(true);
    }
    readonly Label pageTitle=new Label{UseMnemonic=false};
    void Tick(){if(active==2||recordSession)RefreshMonitor();}
    void ShowPage(int i){if(active==i)return;int prior=active;body.SuspendLayout();active=i; for(int j=0;j<pages.Count;j++){pages[j].Visible=i==j;nav.Controls[j+1].ForeColor=i==j?Ink:Blue;nav.Controls[j+1].BackColor=i==j?Mint:Surface;} body.ResumeLayout(true);pageTitle.Text=new[]{"Open applications","Hardware control","System monitoring","File explorer","Macros & clicker","Key binds","Windows AI assistant","Account & sync","Membership","Storage analyzer"}[i];Note("");if(i==1){DetectHardware();DiscoverControls();}if(i==0 && prior>=0){RefreshProcesses();LoadThreats();}if(IsHandleCreated)Tick();}
    static object ReadOptionalRegistry(string path,string name,object fallback){
        try{return Registry.GetValue(path,name,fallback);}
        catch(System.Security.SecurityException){return fallback;}
        catch(UnauthorizedAccessException){return fallback;}
    }
    void Note(string s){status.Text=s;}
    static Label LabelText(string s,Color color){return new Label{AutoSize=true,Text=s,ForeColor=color,Margin=new Padding(4,9,10,0)};}
    static Button Btn(Control parent,string s,Action action){
        var b=new RoundedButton{Text=s,AutoSize=true,Height=32,FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Color.WhiteSmoke,Cursor=Cursors.Hand,Padding=new Padding(7,1,7,1)};
        b.FlatAppearance.BorderColor=Color.FromArgb(74,75,112);b.FlatAppearance.MouseOverBackColor=Color.FromArgb(95,81,158); b.Click+=(x,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Pulse Panel");}}; parent.Controls.Add(b);return b;
    }
    static FlowLayoutPanel Bar(Control p,int height){var f=new FlowLayoutPanel{Dock=DockStyle.Top,Height=height,Padding=new Padding(0,5,0,0)};p.Controls.Add(f);f.SendToBack();return f;}
    static GraphicsPath Rounded(RectangleF bounds,float radius){
        var path=new GraphicsPath();
        float d=Math.Min(2*radius,Math.Min(bounds.Width,bounds.Height));
        path.AddArc(bounds.Left,bounds.Top,d,d,180,90);
        path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
        path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
        path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    sealed class SmoothLogo : PictureBox{
        protected override void OnPaint(PaintEventArgs e){
            if(Image==null)return;
            e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
            e.Graphics.DrawImage(Image,ClientRectangle);
        }
    }
    sealed class RoundedButton : Button{
        bool over,down;
        public RoundedButton(){DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=e.Button==MouseButtons.Left;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            if(Width<3||Height<3)return;
            var g=e.Graphics;float scale=g.DpiX/96f;
            var fill=Enabled&&over?(down?ControlPaint.Dark(BackColor):ControlPaint.Light(BackColor,.16f)):BackColor;
            var background=Parent==null?Ink:Parent.BackColor;
            // Supersample the silhouette only. Text is drawn at the monitor's native resolution.
            using(var bitmap=new Bitmap(Width*3,Height*3))
            using(var edge=Graphics.FromImage(bitmap)){
                edge.Clear(background);edge.ScaleTransform(3,3);edge.SmoothingMode=SmoothingMode.AntiAlias;
                using(var path=Rounded(new RectangleF(.75f,.75f,Width-1.5f,Height-1.5f),11*scale))
                using(var brush=new SolidBrush(fill))
                using(var pen=new Pen(Focused&&ShowFocusCues?Mint:FlatAppearance.BorderColor,scale)){
                    edge.FillPath(brush,path);edge.DrawPath(pen,path);
                }
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(bitmap,ClientRectangle,0,0,bitmap.Width,bitmap.Height,GraphicsUnit.Pixel);
            }
            var rect=Rectangle.Inflate(ClientRectangle,-(int)(9*scale),0);
            var align=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,Text,Font,rect,Enabled?ForeColor:Color.FromArgb(150,150,172),align|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    sealed class StableList : ListView {
        public StableList(){DoubleBuffered=true;}
        protected override void OnSizeChanged(EventArgs e){
            base.OnSizeChanged(e);if(Width<2||Height<2)return;
            using(var p=Rounded(new RectangleF(-1,-1,Width+2,Height+2),10)){
                var old=Region;Region=new Region(p);if(old!=null)old.Dispose();
            }
        }
        protected override void WndProc(ref Message m){
            base.WndProc(ref m);
            if(m.Msg!=15||!IsHandleCreated||Width<24||Height<24)return;
            using(var g=Graphics.FromHwnd(Handle))
            using(var mask=new GraphicsPath(FillMode.Alternate))
            using(var line=Rounded(new RectangleF(0,0,Width,Height),11*g.DpiX/96f))
            using(var brush=new SolidBrush(Parent==null?Ink:Parent.BackColor)){
                mask.AddRectangle(ClientRectangle);mask.AddPath(line,false);
                g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(brush,mask);
            }
        }
    }
    static ListView Table(params string[] cols){var v=new StableList{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BackColor=Surface,ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.None};foreach(var c in cols){var a=c.Split('|');v.Columns.Add(a[0],int.Parse(a[1]));} return v;}
    static ListViewItem Row(ListView v,params string[] cells){var r=new ListViewItem(cells);v.Items.Add(r);return r;}
    static string SizeOf(long bytes){return bytes>=1073741824?(bytes/1073741824.0).ToString("0.0")+" GB":bytes>=1048576?(bytes/1048576.0).ToString("0.0")+" MB":bytes>=1024?(bytes/1024.0).ToString("0.0")+" KB":bytes+" B";}
    static void Query(string scope,string query,Action<ManagementObject> read){
        using(var search=new ManagementObjectSearcher(scope,query))using(var result=search.Get()){foreach(ManagementObject o in result)using(o){read(o);}}
    }
    static string Quote(string p){return "\""+p+"\"";}
    void RunTest(){
        clock.Stop();Application.DoEvents();
        if(procs.Items.Count==0||procs.Groups.Count!=4)throw new Exception("Program groups failed");
        for(int i=0;i<groups.Length;i++)if(!procs.Groups[i].Header.StartsWith(groups[i]))throw new Exception("Group order failed");
        if(CanClose(new Entry{Group=Essential,Session=1,Start=1}))throw new Exception("Essential-process protection failed");
        var self=processItems[Process.GetCurrentProcess().Id];self.Selected=true;
        var frozen=self.Tag;Tick();Tick();ShowPage(0);if(!Object.ReferenceEquals(self.Tag,frozen))throw new Exception("Programs refreshed while open");ShowPage(3);ShowPage(0);if(Object.ReferenceEquals(self.Tag,frozen))throw new Exception("Snapshot did not refresh on return");
        if(!Object.ReferenceEquals(self,processItems[Process.GetCurrentProcess().Id])||!self.Selected)throw new Exception("Process refresh replaced selected row");
        ShowPage(1);var watch=Stopwatch.StartNew();
        while(detecting&&watch.ElapsedMilliseconds<15000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
        if(inventory.Items.Count<3||inventory.Height<70||!inventory.Visible)throw new Exception("Hardware inventory failed");
        foreach(int index in new[]{0,1,2,3,4,5,6,7,8,9}){ShowPage(index);Application.DoEvents();if(!pages[index].Visible)throw new Exception("Navigation failed");}
        string dest=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        Navigate(left,dest);
        var timeout=Stopwatch.StartNew();
        while(left.Folder!=dest&&timeout.ElapsedMilliseconds<8000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
        if(left.Folder!=dest)throw new Exception("File navigation failed");
        left.Filter.Text="PulsePanel.exe";
        if(left.List.Items.Count!=1||left.List.Items[0].Group.Header!="Applications")throw new Exception("File sections or filter failed: "+left.List.Items.Count+" matches, "+left.Summary.Text+" in "+left.Folder);
        var row=left.List.Items[0];row.Selected=true;Tick();Tick();
        if(!Object.ReferenceEquals(left.List.Items[0],row)||!row.Selected)throw new Exception("File refresh lost selection");
        left.Filter.Text="no-match-pulse-panel-test";
        if(left.List.Items.Count!=0||left.Summary.Text!="No matching files")throw new Exception("Empty filter failed");
        left.Filter.Text="";
        foreach(int index in new[]{0,2,3}){
            ShowPage(index);var bar=pages[index].Controls.OfType<FlowLayoutPanel>().Single();
            var content=pages[index].Controls.Cast<Control>().Single(c=>c!=bar);
            if(content.Top<bar.Bottom)throw new Exception("Toolbar overlaps content");
        }
                ShowPage(4);if(!record.Enabled||play.Enabled||!startClicks.Enabled)throw new Exception("Macro controls failed");
        CaptureStep(1,65,0,0,0);CaptureStep(1,65,0,0,2);RenderInput("Test");if(!play.Enabled)throw new Exception("Playback state failed");steps.Clear();
        ShowPage(5);if(sourceKey.Items.Count<50||sourceKey.Items.Contains(Keys.F8))throw new Exception("Key choices failed");
        if(Marshal.SizeOf(typeof(Input))!=40)throw new Exception("Input layout failed");
        TestInsights();var metrics=Metrics();if(!metrics.Any(r=>r[0]=="CPU usage")||!metrics.Any(r=>r[0]=="Physical memory"))throw new Exception("Monitoring failed");

    }
}


