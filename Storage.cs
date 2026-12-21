using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

partial class PanelApp {
    class LargeFile {
        public string Path; public long Bytes;
    }
    class DiskResult {
        public long Total,Count,Skipped;
        public List<LargeFile> Largest=new List<LargeFile>();
        public void Trim(){Largest=Largest.OrderByDescending(f=>f.Bytes).ThenBy(f=>f.Path).Take(100).ToList();}
    }
    static DiskResult InspectDisk(string root,CancellationToken token,IProgress<string> progress){
        var result=new DiskResult();
        var folders=new Stack<string>();folders.Push(root);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while(folders.Count>0){
            token.ThrowIfCancellationRequested();
            var folder=new DirectoryInfo(folders.Pop());
            try{
                if((folder.Attributes&FileAttributes.ReparsePoint)!=0){result.Skipped++;continue;}
                foreach(var entry in folder.EnumerateFileSystemInfos()){
                    token.ThrowIfCancellationRequested();
                    try{
                        if((entry.Attributes&FileAttributes.ReparsePoint)!=0){result.Skipped++;continue;}
                        if(entry is DirectoryInfo){folders.Push(entry.FullName);continue;}
                        long length=((FileInfo)entry).Length;
                        result.Count++;result.Total+=length;
                        if(result.Largest.Count<100 || length>=result.Largest[99].Bytes){
                            result.Largest.Add(new LargeFile{Path=entry.FullName,Bytes=length});
                            if(result.Largest.Count==100||result.Largest.Count>=200)result.Trim();
                        }
                    }catch(UnauthorizedAccessException){result.Skipped++;}catch(IOException){result.Skipped++;}
                    if(timer.ElapsedMilliseconds>350 && progress!=null){
                        progress.Report(result.Count.ToString("N0")+" files checked   /   "+SizeOf(result.Total));timer.Restart();
                    }
                }
            }catch(UnauthorizedAccessException){result.Skipped++;}catch(IOException){result.Skipped++;}
        }
        result.Trim();return result;
    }
    CancellationTokenSource storageJob;
    ListView largeFiles;
    Label diskSummary,diskFolder;
    Button diskChoose,diskStop,diskRepeat;
    string lastRoot;
    void StopStorage(){if(storageJob!=null)storageJob.Cancel();}
    void StoragePage(){
        var page=pages[9];
        largeFiles=Table("Largest files|269","Size|120","Folder|590");page.Controls.Add(largeFiles);
        diskSummary=new Label{Dock=DockStyle.Top,Height=35,ForeColor=Mint,Text="Top 100 by file size. Double-click to show a file in Explorer. Nothing is deleted."};
        page.Controls.Add(diskSummary);diskSummary.SendToBack();
        diskFolder=new Label{Dock=DockStyle.Top,Height=32,AutoEllipsis=true,UseMnemonic=false,ForeColor=Blue,Text="Choose a folder to scan. Links and inaccessible items are skipped."};
        page.Controls.Add(diskFolder);diskFolder.SendToBack();
        var bar=Bar(page,53);
        diskChoose=Btn(bar,"Choose folder",()=>{
            using(var picker=new FolderBrowserDialog{ShowNewFolderButton=false,Description="Find the largest files in this folder and its subfolders"}){
                if(picker.ShowDialog(this)==DialogResult.OK)ScanStorage(picker.SelectedPath);
            }
        });
        diskChoose.BackColor=Mint;diskChoose.ForeColor=Ink;
        diskRepeat=Btn(bar,"Rescan",()=>ScanStorage(lastRoot));diskRepeat.Enabled=false;
        diskStop=Btn(bar,"Cancel",StopStorage);diskStop.Enabled=false;
        Btn(bar,"Show in Explorer",()=>DiskAction(true));Btn(bar,"Copy path",()=>DiskAction(false));
        largeFiles.DoubleClick+=(s,e)=>DiskAction(true);
    }
    void DiskAction(bool reveal){
        if(largeFiles.SelectedItems.Count==0){Note("Select a file first.");return;}
        string path=(string)largeFiles.SelectedItems[0].Tag;
        try{if(reveal)RevealFile(path);else Clipboard.SetText(path);}catch(Exception ex){Note(ex.Message);}
    }
    async void ScanStorage(string root){
        if(storageJob!=null)return;
        var job=storageJob=new CancellationTokenSource();
        lastRoot=root;diskFolder.Text=root;diskSummary.Text="Checking file sizes...";
        diskChoose.Enabled=diskRepeat.Enabled=false;diskStop.Enabled=true;largeFiles.Items.Clear();
        var progress=new Progress<string>(s=>{if(!closing&&storageJob==job)diskSummary.Text=s;});
        try{
            var result=await Task.Run(()=>InspectDisk(root,job.Token,progress));
            if(closing)return;
            job.Token.ThrowIfCancellationRequested();
            largeFiles.BeginUpdate();
            try{foreach(var f in result.Largest)Row(largeFiles,Path.GetFileName(f.Path),SizeOf(f.Bytes),Path.GetDirectoryName(f.Path)).Tag=f.Path;}
            finally{largeFiles.EndUpdate();}
            diskSummary.Text=result.Count.ToString("N0")+" files   /   "+SizeOf(result.Total)+" logical size   /   "+result.Skipped+" skipped   /   Showing "+result.Largest.Count+" largest";
        }catch(OperationCanceledException){if(!closing)diskSummary.Text="Scan canceled.";}
        catch(Exception ex){if(!closing)diskSummary.Text=ex.Message;}
        finally{storageJob=null;job.Dispose();if(!closing){diskChoose.Enabled=diskRepeat.Enabled=true;diskStop.Enabled=false;}}
    }
    void TestInsights(){
        ShowPage(0);
        int count=processItems.Count;
        findApp.Text="no-such-app-pulse-qa";if(procs.Items.Count!=0)throw new Exception("No-match filter");
        findApp.Text="PulsePanel";orderApps.SelectedIndex=1;
        if(procs.Items.Count<1||processItems.Count!=count)throw new Exception("Process search failed");
        findApp.Clear();orderApps.SelectedIndex=0;
        recordSession=true;
        SampleCharts(new List<string[]>{new[]{"QA CPU","20%","Test"},new[]{"QA Missing","Unavailable","Test"}});
        SampleCharts(new List<string[]>{new[]{"QA CPU","80%","Test"}});
        if(sessionData.Count!=1||sessionData["QA CPU"].Cells()[3]!="50"||!reportButton.Enabled)throw new Exception("Session data failed");
        ToggleSession();sessionData.Clear();
        var test=new Stats{Name="test",Unit="%"};
        test.Add(90);test.Add(10);test.Add(20);
        if(test.Cells()[3]!="40"||test.High!=90||test.Low!=10)throw new Exception("Report math failed");
        if(CsvCell("=1")!="\"'=1\"")throw new Exception("CSV escaping failed");
        var root=Path.Combine(Path.GetTempPath(),"Pulse-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            for(int i=0;i<215;i++)File.WriteAllBytes(Path.Combine(root,i+".bin"),new byte[i]);
            var result=InspectDisk(root,CancellationToken.None,null);
            if(result.Count!=215||result.Largest.Count!=100||result.Largest[99].Bytes!=115||result.Total!=23005)throw new Exception("Storage ranking failed");
            try{InspectDisk(root,new CancellationToken(true),null);throw new Exception("Cancellation failed");}catch(OperationCanceledException){}
        }finally{
            for(int i=0;i<215;i++)File.Delete(Path.Combine(root,i+".bin"));
            Directory.Delete(root);
        }
    }
}

