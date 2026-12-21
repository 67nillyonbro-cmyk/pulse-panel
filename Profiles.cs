using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

partial class PanelApp {
    public sealed class ProfileData{
        public int Version{get;set;} public string[] Keys{get;set;} public string Accent{get;set;} public bool? Charts{get;set;}
        public int? Interval{get;set;} public int? Count{get;set;} public int? Button{get;set;}
        public string Macro{get;set;} public string[] Wipe{get;set;}
    }
    sealed class DriveAccount{public string Folder,User;public override string ToString(){return User;}}
    ComboBox driveAccounts,accentChoice;
    CheckBox shareKeys,shareLook,shareMacro,shareWipe;
    Label profileStatus;Button backup,restore;
    static readonly string[] AccentNames={"Cyan","Mint","Violet"};
    static readonly Color[] AccentColors={Color.FromArgb(17,237,239),Color.FromArgb(93,249,164),Color.FromArgb(189,147,255)};
    void SetAccent(int i){
        if(i<0||i>=AccentColors.Length)return;Color old=Mint;Mint=AccentColors[i];var controls=new Stack<Control>();controls.Push(this);
        while(controls.Count>0){var c=controls.Pop();if(c.ForeColor==old)c.ForeColor=Mint;if(c.BackColor==old)c.BackColor=Mint;foreach(Control child in c.Controls)controls.Push(child);}
        Registry.SetValue(wipeKey,"Accent",AccentNames[i]);Invalidate(true);
    }
    CheckBox Include(Control parent,string label,bool on){var c=new CheckBox{Text=label,AutoSize=true,Checked=on,ForeColor=Blue};parent.Controls.Add(c);return c;}
    void AccountsPage(){
        var p=ToolPage(7);SectionTitle(p,"Local profile");p.Controls.Add(LabelText("Windows user: "+Environment.UserName+"   /   Available offline",Blue));
        var look=Line(p);look.Controls.Add(LabelText("Accent",Blue));accentChoice=Options(look,AccentNames,120);
        int a=Array.IndexOf(AccentNames,ReadOptionalRegistry(wipeKey,"Accent","Cyan") as string);accentChoice.SelectedIndex=Math.Max(0,a);
        if(a>0)SetAccent(a);accentChoice.SelectedIndexChanged+=(s,e)=>SetAccent(accentChoice.SelectedIndex);
        var opts=Line(p);shareKeys=Include(opts,"Key binds",true);shareLook=Include(opts,"Appearance & clicker",true);shareMacro=Include(opts,"Current macro",false);shareWipe=Include(opts,"Wipe list",false);
        p.Controls.Add(LabelText("Included items replace their local copies on restore. A macro may contain typed text.",Blue));
        var files=Line(p);Btn(files,"Export profile",()=>ProfileFile(true));Btn(files,"Import profile",()=>ProfileFile(false));
        SectionTitle(p,"Microsoft account & sync");p.Controls.Add(LabelText("Back up or restore through your OneDrive folder. OneDrive handles sign-in and transfer.",Blue));
        var accounts=Line(p);driveAccounts=new ComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList};accounts.Controls.Add(driveAccounts);
        Btn(accounts,"Open OneDrive / sign in",LaunchDrive);Btn(accounts,"Refresh accounts",FindDrives);
        var cloud=Line(p);backup=Btn(cloud,"Back up to OneDrive",()=>CloudFile(true));restore=Btn(cloud,"Restore on this PC",()=>CloudFile(false));
        profileStatus=LabelText("",Blue);p.Controls.Add(profileStatus);FindDrives();
        interval.Value=ReadPref("ClickInterval",200,20,60000);count.Value=ReadPref("ClickCount",10,0,100000);clickButton.SelectedIndex=ReadPref("ClickButton",0,0,2);
        interval.ValueChanged+=(s,e)=>Registry.SetValue(wipeKey,"ClickInterval",(int)interval.Value);count.ValueChanged+=(s,e)=>Registry.SetValue(wipeKey,"ClickCount",(int)count.Value);clickButton.SelectedIndexChanged+=(s,e)=>Registry.SetValue(wipeKey,"ClickButton",clickButton.SelectedIndex);
    }
    static int ReadPref(string name,int initial,int min,int max){var v=ReadOptionalRegistry(wipeKey,name,initial);return v is int&&(int)v>=min&&(int)v<=max?(int)v:initial;}
    void LaunchDrive(){
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)})
        {var exe=Path.Combine(root,@"Microsoft OneDrive\OneDrive.exe");if(!File.Exists(exe))exe=Path.Combine(root,@"Microsoft\OneDrive\OneDrive.exe");if(File.Exists(exe)){Process.Start(new ProcessStartInfo(exe){UseShellExecute=true});profileStatus.Text="Finish OneDrive setup, then click Refresh accounts.";return;}}
        Process.Start(new ProcessStartInfo("https://www.microsoft.com/microsoft-365/onedrive/download"){UseShellExecute=true});
    }
    void FindDrives(){
        driveAccounts.Items.Clear();
        try{using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts"))if(k!=null)foreach(var sub in k.GetSubKeyNames()){
            using(var item=k.OpenSubKey(sub)){if(item==null)continue;var dir=item.GetValue("UserFolder") as string;if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir))
                driveAccounts.Items.Add(new DriveAccount{Folder=dir,User=item.GetValue("UserEmail") as string??sub});}}
        }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        if(driveAccounts.Items.Count==0){var personal=Environment.GetEnvironmentVariable("OneDriveConsumer")??Environment.GetEnvironmentVariable("OneDrive");if(!String.IsNullOrWhiteSpace(personal)&&Directory.Exists(personal))driveAccounts.Items.Add(new DriveAccount{Folder=personal,User=Path.GetFileName(personal)});}
        backup.Enabled=restore.Enabled=driveAccounts.Items.Count>0;
        if(backup.Enabled){driveAccounts.SelectedIndex=0;profileStatus.Text="OneDrive folder detected. Transfer status is available in OneDrive.";}
        else profileStatus.Text="Using your local profile. Sign in to OneDrive to enable backup.";
    }
    void ProfileFile(bool save){
        using(FileDialog d=save?(FileDialog)new SaveFileDialog{FileName="PulsePanel-profile.json"}:new OpenFileDialog()){
            d.Filter="Pulse Panel profile (*.json)|*.json";if(d.ShowDialog(this)==DialogResult.OK)TransferProfile(d.FileName,save);}
    }
    void CloudFile(bool save){
        var account=driveAccounts.SelectedItem as DriveAccount;if(account==null||!Directory.Exists(account.Folder))throw new IOException("Refresh your OneDrive accounts.");
        var dir=Path.Combine(account.Folder,@"Apps\Pulse Panel");var path=Path.Combine(dir,"profile.json");
        if(save){if(File.Exists(path)&&MessageBox.Show(this,"Replace the existing OneDrive backup?","Back up profile",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Directory.CreateDirectory(dir);}
        TransferProfile(path,save);
    }
    ProfileData ExportData(){
        var p=new ProfileData{Version=1};
        if(shareKeys.Checked)p.Keys=binds.Select(k=>k.Key+"="+k.Value).ToArray();
        if(shareLook.Checked){p.Accent=(string)accentChoice.SelectedItem;p.Charts=chartMode;p.Interval=(int)interval.Value;p.Count=(int)count.Value;p.Button=clickButton.SelectedIndex;}
        if(shareWipe.Checked)p.Wipe=wipePaths.ToArray();
        if(shareMacro.Checked&&steps.Count>0)using(var ms=new MemoryStream()){using(var w=new BinaryWriter(ms,System.Text.Encoding.UTF8,true))WriteMacro(w);p.Macro=Convert.ToBase64String(ms.ToArray());}
        return p;
    }
    void TransferProfile(string path,bool save){
        if(!shareKeys.Checked&&!shareLook.Checked&&!shareMacro.Checked&&!shareWipe.Checked)throw new Exception("Select at least one profile section.");
        if(inputMode!=Mode.Idle||mapping||wiping)throw new Exception("Stop active input tools or the wipe before transferring a profile.");
        if(save){
            var tmp=Path.Combine(Path.GetDirectoryName(path),".pulse-"+Guid.NewGuid().ToString("N")+".tmp");
            try{File.WriteAllText(tmp,codec.Serialize(ExportData()));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}
            profileStatus.Text="Saved "+Path.GetFileName(path)+".";return;
        }
        if(!File.Exists(path)||new FileInfo(path).Length>1600000)throw new IOException("Profile is missing or too large.");
        var data=codec.Deserialize<ProfileData>(File.ReadAllText(path));if(data==null||data.Version!=1)throw new InvalidDataException("Unsupported profile version.");
        var keys=new Dictionary<int,int>();if(shareKeys.Checked&&data.Keys!=null)foreach(var line in data.Keys){
            var split=(line??"").Split('=');int a,b;if(split.Length!=2||!int.TryParse(split[0],out a)||!int.TryParse(split[1],out b)||a==b||!sourceKey.Items.Contains((Keys)a)||!sourceKey.Items.Contains((Keys)b)||keys.ContainsKey(a)||keys.ContainsValue(b))throw new InvalidDataException("Invalid key binding.");keys.Add(a,b);}
        List<Step> imported=null;if(shareMacro.Checked&&data.Macro!=null)using(var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(data.Macro))))imported=ReadMacro(r);
        if(shareLook.Checked&&(data.Accent!=null&&!AccentNames.Contains(data.Accent)||data.Interval<20||data.Interval>60000||data.Count<0||data.Count>100000||data.Button<0||data.Button>2))throw new InvalidDataException("Invalid profile preferences.");
        string[] reviewed=null;if(shareWipe.Checked&&data.Wipe!=null)reviewed=ReviewPaths(data.Wipe);
        if(shareKeys.Checked&&data.Keys!=null){binds.Clear();foreach(var k in keys)binds.Add(k.Key,k.Value);SaveBinds();}
        if(shareLook.Checked){if(data.Accent!=null)accentChoice.SelectedItem=data.Accent;if(data.Charts.HasValue)SelectCharts(data.Charts.Value);if(data.Interval.HasValue)interval.Value=data.Interval.Value;if(data.Count.HasValue)count.Value=data.Count.Value;if(data.Button.HasValue)clickButton.SelectedIndex=data.Button.Value;}
        if(imported!=null){steps.Clear();steps.AddRange(imported);RenderInput("Restored macro. Ready to play.");}
        if(reviewed!=null){Registry.SetValue(wipeKey,"WipeApps",reviewed,RegistryValueKind.MultiString);wipePaths.Clear();wipePaths.UnionWith(reviewed);UpdateWipeButtons();}
        profileStatus.Text="Restore complete. Only selected sections present in the profile were applied.";
    }
    string[] ReviewPaths(string[] paths){
        using(var f=new Form{Text="Choose wipe paths to restore on this PC",Size=new Size(680,370),StartPosition=FormStartPosition.CenterParent}){
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};f.Controls.Add(list);
            foreach(var path in paths.Distinct(pathComparer))if(!String.IsNullOrEmpty(path)&&Path.IsPathRooted(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path))list.Items.Add(path,false);
            var row=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50};f.Controls.Add(row);Btn(row,"Replace list with checked paths",()=>f.DialogResult=DialogResult.OK);Btn(row,"Skip wipe list",()=>f.DialogResult=DialogResult.Cancel);
            return f.ShowDialog(this)==DialogResult.OK?list.CheckedItems.Cast<string>().ToArray():null;
        }
    }
}
