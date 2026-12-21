using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class PanelApp {
    const string wipeKey=@"HKEY_CURRENT_USER\Software\PulsePanel";
    static readonly StringComparer pathComparer=StringComparer.OrdinalIgnoreCase;
    readonly HashSet<string> wipePaths=new HashSet<string>(pathComparer);
    bool forceWipe,wiping;
    Button runWipeButton,listButton;
    void InitWipe(Control bar){
        var saved=ReadOptionalRegistry(wipeKey,"WipeApps",null) as string[];
        if(saved!=null)foreach(var path in saved)if(!String.IsNullOrWhiteSpace(path))wipePaths.Add(path);
        forceWipe=Object.Equals(ReadOptionalRegistry(wipeKey,"WipeForce",0),1);
        listButton=Btn(bar,"Wipe list",ManageWipe);
        runWipeButton=Btn(bar,"Run wipe",RunWipe);
        runWipeButton.BackColor=Mint;runWipeButton.ForeColor=Ink;
        UpdateWipeButtons();
    }
    void UpdateWipeButtons(){listButton.Text="Wipe list ("+wipePaths.Count+")";runWipeButton.Enabled=!wiping&&wipePaths.Count>0;}
    void SetWipeMember(string path,bool add){
        var updated=new HashSet<string>(wipePaths,pathComparer);
        if(add)updated.Add(path);else updated.Remove(path);
        Registry.SetValue(wipeKey,"WipeApps",updated.ToArray(),RegistryValueKind.MultiString);
        if(add)wipePaths.Add(path);else wipePaths.Remove(path);
        UpdateWipeButtons();
    }
    void ManageWipe(){
        using(var f=new Form{Text="Wipe list",BackColor=Ink,ForeColor=Color.WhiteSmoke,Font=Font,Size=new Size(720,420),MinimumSize=new Size(600,340),StartPosition=FormStartPosition.CenterParent}){
            var list=Table("Application|165","Executable path|480");f.Controls.Add(list);
            Action fill=()=>{list.Items.Clear();foreach(string path in wipePaths.OrderBy(s=>s,pathComparer))Row(list,Path.GetFileName(path),path).Tag=path;};fill();
            var intro=Bar(f,40);intro.Controls.Add(LabelText("Right-click a program in Programs to add it. Run wipe closes matching instances.",Blue));
            var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=86,FlowDirection=FlowDirection.TopDown};f.Controls.Add(footer);footer.SendToBack();
            var force=new CheckBox{Text="Force-close remaining processes after 4 seconds (may discard unsaved work)",AutoSize=true,Checked=forceWipe};footer.Controls.Add(force);
            force.CheckedChanged+=(s,e)=>{Registry.SetValue(wipeKey,"WipeForce",force.Checked?1:0,RegistryValueKind.DWord);forceWipe=force.Checked;};
            var actions=new FlowLayoutPanel{AutoSize=true};footer.Controls.Add(actions);
            var remove=Btn(actions,"Remove selected",()=>{if(list.SelectedItems.Count==1){SetWipeMember((string)list.SelectedItems[0].Tag,false);fill();}});remove.Enabled=false;
            list.SelectedIndexChanged+=(s,e)=>remove.Enabled=list.SelectedItems.Count==1;
            Btn(actions,"Done",()=>f.Close());f.ShowDialog(this);
        }
    }
    bool Eligible(Entry r){return CanClose(r)&&r.Session==Process.GetCurrentProcess().SessionId&&!String.IsNullOrEmpty(r.Path)&&!core.Contains(r.Name);}
    void ToggleWipe(){if(procs.SelectedItems.Count!=1)return;var r=procs.SelectedItems[0].Tag as Entry;if(r==null||!Eligible(r))return;
        bool add=!wipePaths.Contains(r.Path);SetWipeMember(r.Path,add);Note(r.Name+(add?" added to":" removed from")+" the wipe list.");}
    async void RunWipe(){
        if(wiping||wipePaths.Count==0)return;wiping=true;UpdateWipeButtons();
        var paths=new HashSet<string>(wipePaths,pathComparer);bool force=forceWipe;Note("Closing listed programs...");
        try{var result=await Task.Run(()=>CloseListed(paths,force));if(!closing)MessageBox.Show(this,result,"Wipe results",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        catch(Exception ex){if(!closing)Note(ex.Message);}
        finally{wiping=false;if(!closing)UpdateWipeButtons();}
    }
    static string CloseListed(HashSet<string> paths,bool force){
        var pending=new List<Process>();var matched=new HashSet<string>(pathComparer);
        int closed=0,blocked=0,open=0;int session,id;
        using(var own=Process.GetCurrentProcess()){session=own.SessionId;id=own.Id;}
        var names=new HashSet<string>(paths.Select(Path.GetFileNameWithoutExtension),pathComparer);
        try{
            foreach(var p in Process.GetProcesses()){
                bool keep=false,selected=false;
                try{
                    if(p.Id==id||p.SessionId!=session||!names.Contains(p.ProcessName)||core.Contains(p.ProcessName))continue;
                    IntPtr handle=p.Handle; // Keep this process identity pinned through close and wait.
                    string path=p.MainModule.FileName;if(!paths.Contains(path))continue;
                    selected=true;matched.Add(path);bool critical;
                    if(!IsProcessCritical(handle,out critical)||critical){blocked++;continue;}
                    p.CloseMainWindow();pending.Add(p);keep=true;
                }catch(InvalidOperationException){if(selected)closed++;}
                catch(System.ComponentModel.Win32Exception){if(selected)blocked++;}
                finally{if(!keep)p.Dispose();}
            }
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<4000&&pending.Any(p=>!p.HasExited))Thread.Sleep(100);
            foreach(var p in pending){
                try{
                    if(!p.HasExited&&force){bool critical;if(!IsProcessCritical(p.Handle,out critical)||critical){blocked++;continue;}p.Kill();p.WaitForExit(1000);}
                    if(p.HasExited)closed++;else open++;
                }catch(InvalidOperationException){closed++;}catch(System.ComponentModel.Win32Exception){blocked++;}
            }
        }finally{foreach(var p in pending)p.Dispose();}
        return "Closed processes: "+closed+"\nStill open: "+open+"\nProtected or blocked matches: "+blocked+"\nListed apps with no accessible match: "+(paths.Count-matched.Count)
            +(open>0&&!force?"\n\nCheck for save prompts. For background programs, enable force-close in Wipe list.":"");
    }
}
