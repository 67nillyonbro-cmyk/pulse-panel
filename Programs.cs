using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;

partial class PanelApp {
    ListView procs; ContextMenuStrip menu=new ContextMenuStrip(); bool scanning;
    const int Usable=0, Dangerous=1, Nonessential=2, Essential=3;
    readonly string[] groups={"Usable apps","Suspicious or dangerous programs","Nonessential Windows programs","Essential Windows processes"};
    static readonly HashSet<string> core=new HashSet<string>("idle system registry secure system smss csrss wininit winlogon services lsass svchost fontdrvhost dwm memory compression".Split(' '),StringComparer.OrdinalIgnoreCase);
    HashSet<string> threats=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    class Entry {public string Name,Path,Reason,Cpu; public long Start,Ram,Private; public int Id,Session,Threads,Group;}
    class Sample {public long Start; public double Cpu,Time;}
    Dictionary<int,Sample> previous=new Dictionary<int,Sample>();
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool IsProcessCritical(IntPtr handle,out bool critical);
    void Programs(){
        var page=pages[0];procs=Table("Program|205","PID|72","CPU|80","Memory|110","Classification detail|470");page.Controls.Add(procs);
        foreach(var g in groups)procs.Groups.Add(new ListViewGroup(g));
        var bar=Bar(page,97);Btn(bar,"Scan open programs",()=>Scan("Running"));Btn(bar,"Quick scan",()=>Scan("QuickScan"));Btn(bar,"Full computer scan",()=>Scan("FullScan"));
        InitWipe(bar); AddSearch(bar);
        menu.Items.Add("Resource details",null,(s,e)=>Act(0));menu.Items.Add("Close window",null,(s,e)=>Act(1));menu.Items.Add("End process…",null,(s,e)=>Act(2));
        var wipeItem=menu.Items.Add("Add to wipe list",null,(s,e)=>ToggleWipe());
        AddPathActions();procs.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right){var r=procs.GetItemAt(e.X,e.Y); if(r==null||r.Tag==null)return;r.Selected=true;var entry=(Entry)r.Tag;wipeItem.Enabled=Eligible(entry);wipeItem.Text=wipePaths.Contains(entry.Path)?"Remove from wipe list":"Add to wipe list";menu.Items[1].Enabled=menu.Items[2].Enabled=CanClose((Entry)r.Tag); locationAction.Enabled=copyAction.Enabled=!String.IsNullOrEmpty(entry.Path);menu.Show(procs,e.Location);}};
        procs.DoubleClick+=(s,e)=>Act(0);
    }
    bool CanClose(Entry r){return r.Group!=Essential && r.Session>0 && r.Start!=0 && r.Id!=Process.GetCurrentProcess().Id;}
    void Act(int kind){
        if(procs.SelectedItems.Count==0)return;var r=procs.SelectedItems[0].Tag as Entry;if(r==null)return;
        if(kind==0){MessageBox.Show(r.Name+"   /   PID "+r.Id+"\n\nCPU (share of whole PC)   "+r.Cpu+"\nWorking memory   "+SizeOf(r.Ram)+"\nPrivate memory   "+SizeOf(r.Private)+"\nThreads   "+r.Threads+"\n\n"+r.Path+"\n"+r.Reason,"Resource details");return;}
        try{if(!CanClose(r))return;using(var p=Process.GetProcessById(r.Id)){bool critical;
            if(!IsProcessCritical(p.Handle,out critical)||critical||p.StartTime.ToUniversalTime().Ticks!=r.Start)throw new Exception("Windows could not verify that this process can be closed.");
            if(kind==1){Note(p.CloseMainWindow()?"Close request sent.":"This process has no responsive main window.");return;}
            if(MessageBox.Show("End "+r.Name+" (PID "+r.Id+")? Unsaved work may be lost.","End process",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)p.Kill();
        }}catch(Exception ex){Note(ex.Message);}
    }
    void RefreshProcesses(){
        var rows=new List<Entry>();var next=new Dictionary<int,Sample>();double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\";string temp=Path.GetTempPath().TrimEnd('\\')+@"\";
        foreach(var p in Process.GetProcesses())using(p){try{
            var r=new Entry{Id=p.Id,Name=p.ProcessName,Path="",Cpu="—",Session=-1};
            try{r.Path=p.MainModule.FileName;}catch{} try{r.Session=p.SessionId;r.Ram=p.WorkingSet64;r.Private=p.PrivateMemorySize64;r.Threads=p.Threads.Count;}catch{}
            try{r.Start=p.StartTime.ToUniversalTime().Ticks;double cpu=p.TotalProcessorTime.TotalSeconds;Sample last;
                if(previous.TryGetValue(r.Id,out last)&&last.Start==r.Start&&now>last.Time)r.Cpu=Math.Min(100,Math.Max(0,(cpu-last.Cpu)*100/((now-last.Time)*Environment.ProcessorCount))).ToString("0.0")+"%";
                next[r.Id]=new Sample{Start=r.Start,Cpu=cpu,Time=now};}catch{}
            bool windows=r.Path.StartsWith(win,StringComparison.OrdinalIgnoreCase), essential=core.Contains(r.Name)||r.Id<=4||r.Name=="Memory Compression"||r.Name=="Secure System";
            if(threats.Contains(r.Path)){r.Group=Dangerous;r.Reason="Active Defender detection";}
            else if(r.Path.StartsWith(temp,StringComparison.OrdinalIgnoreCase)){r.Group=Dangerous;r.Reason="Review: running from Temp (can be legitimate)";}
            else if(essential&&(windows||r.Path=="")){r.Group=Essential;r.Reason="Core Windows process";}
            else if(windows){r.Group=Nonessential;r.Reason="Windows directory · check dependencies before closing";}
            else {r.Group=Usable;r.Reason=r.Path==""?"Path unavailable · classification uncertain":"Application or background process";}
            rows.Add(r);
        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
        previous=next;
        var live=new HashSet<int>(rows.Select(r=>r.Id));
        foreach(var pid in processItems.Keys.Where(id=>!live.Contains(id)).ToArray()){
            processItems[pid].Remove();processItems.Remove(pid);
        }
        foreach(var r in rows){
            ListViewItem item;
            if(!processItems.TryGetValue(r.Id,out item)||((Entry)item.Tag).Start!=r.Start)
                processItems[r.Id]=item=new ListViewItem();
            item.Tag=r;
        }
        snapshotTime=DateTime.Now;
        RenderPrograms();
    }    readonly Dictionary<int,ListViewItem> processItems=new Dictionary<int,ListViewItem>();

    async void LoadThreats(){
        try{var result=await Task.Run(()=>{var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Query(@"root\Microsoft\Windows\Defender","SELECT * FROM MSFT_MpThreat",o=>{if(Convert.ToBoolean(o["IsActive"]))foreach(string res in (o["Resources"] as string[]??new string[0])){if(res.StartsWith("file:_",StringComparison.OrdinalIgnoreCase))files.Add(res.Substring(6));}});
            return files;}); threats=result;if(active==0&&!scanning)Note("Defender reports "+result.Count+" active file path(s).");}
        catch{if(active==0&&!scanning)Note("Defender detection status unavailable. Location-based review is still active.");}
    }
    async void Scan(string mode){
        if(scanning){Note("A Defender scan is already in progress.");return;}scanning=true;
        string label=mode=="Running"?"Open-program scan":mode=="FullScan"?"Full computer scan":"Quick scan";Note(label+" in progress…");
        string command=mode=="Running"
            ? "$ErrorActionPreference='Stop'; $paths=@(Get-Process | ForEach-Object {try {$_.MainModule.FileName} catch {}} | Where-Object {$_ -and [IO.File]::Exists($_)} | Sort-Object -Unique); if (!$paths.Count){exit 1}; $failed=0; foreach ($f in $paths){try {Start-MpScan -ScanType CustomScan -ScanPath $f -ErrorAction Stop} catch {$failed++}}; if ($failed){exit 1}; exit 0"
            : "try {Start-MpScan -ScanType "+mode+" -ErrorAction Stop; exit 0} catch {exit 1}";
        try{var si=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command))){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
            using(var p=Process.Start(si)){await Task.Run(()=>p.WaitForExit());if(p.ExitCode!=0)throw new Exception("Microsoft Defender could not complete the scan. Check Windows Security for its status.");}
            MessageBox.Show(label+" completed."+(mode=="Running"?" Defender scanned the accessible executable files from the starting snapshot.":"")+" Review Protection history in Windows Security for detections and actions.", "Microsoft Defender");LoadThreats();
        }catch(Exception ex){MessageBox.Show(ex.Message,label);}finally{scanning=false;Note("Scan finished or stopped.");}
    }
}


