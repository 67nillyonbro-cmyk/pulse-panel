using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class PanelApp {
    readonly GeminiClient gemini=new GeminiClient();
    readonly CancellationTokenSource aiLifetime=new CancellationTokenSource();
    string sessionKey;
    TextBox keyBox,requestBox,aiResult;
    ComboBox modelBox;
    Button connectAi,applyAi;
    Label connection;
    bool aiBusy;
    readonly List<string> conversation=new List<string>();
    string lastSetting;
    void FinishTurn(string prompt,string response){
        if(closing)return;
        conversation.Add("You: "+prompt+Environment.NewLine+"Assistant: "+response);
        while(conversation.Count>4)conversation.RemoveAt(0);
        aiResult.Text=String.Join(Environment.NewLine+Environment.NewLine,conversation);
        aiResult.SelectionStart=aiResult.TextLength;aiResult.ScrollToCaret();
    }
    string WithHistory(string prompt){
        var history=String.Join("\n",conversation);if(history.Length>5000)history=history.Substring(history.Length-5000);
        return history.Length==0?prompt:"Previous turns for reference only. Do not repeat completed actions.\n"+history+"\nCurrent user request: "+prompt;
    }
    void AssistantPage(){
        var page=ToolPage(6);
        var engines=Line(page);
        assistantMode=Options(engines,new object[]{"Instant commands","Auto  /  Local AI","Gemini  /  Cloud"},190);
        assistantMode.SelectedIndex=1;
        aiStatus=LabelText("Qwen 2.5   /   No key required",Mint);engines.Controls.Add(aiStatus);
        var disclosure=LabelText("First AI question automatically installs Ollama and downloads Qwen (about 1 GB plus runtime) if missing.\nUse Instant commands to avoid downloads. Local AI works offline after setup.",Blue);
        disclosure.MaximumSize=new Size(695,0);page.Controls.Add(disclosure);
        requestBox=new TextBox{Multiline=true,Height=63,Width=680,MaxLength=3500,BackColor=Surface,ForeColor=Color.White,AccessibleName="Ask a question or give a command",ScrollBars=ScrollBars.Vertical};page.Controls.Add(requestBox);
        var samples=Line(page);
        foreach(var prompt in new[]{"What does RAM do?","Show file extensions","Set pointer speed to 12"})Btn(samples,prompt,()=>requestBox.Text=prompt);
        var submit=Line(page);applyAi=Btn(submit,"Ask & apply",()=>AskAi());applyAi.AutoSize=false;applyAi.Width=134;applyAi.ForeColor=Ink;applyAi.BackColor=Mint;
        stopAi=Btn(submit,"Stop",()=>{if(aiOperation!=null)aiOperation.Cancel();});
        Btn(submit,"Undo last change",()=>{if(!aiBusy)aiResult.Text=UndoSetting();});
        Btn(submit,"New chat",()=>{if(!aiBusy){conversation.Clear();lastSetting=null;aiResult.Clear();requestBox.Clear();}});
        aiResult=new TextBox{Multiline=true,ReadOnly=true,Width=680,Height=174,ScrollBars=ScrollBars.Vertical,BackColor=Surface,ForeColor=Color.White,Text="Ask a question or give a Windows command. Press Ctrl+Enter to send.\r\n\r\nRecognized commands run instantly. Changes suggested by a model require review."};page.Controls.Add(aiResult);
        requestBox.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(applyAi.Enabled)AskAi();}};
        var cloud=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false};page.Controls.Add(cloud);
        var row=Line(cloud);
        keyBox=new TextBox{UseSystemPasswordChar=true,Width=255,MaxLength=512,BackColor=Surface,ForeColor=Color.White,AccessibleName="Gemini API key"};row.Controls.Add(keyBox);
        connectAi=Btn(row,"Connect",()=>ConnectAi());
        Btn(row,"Get API key",()=>Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey"){UseShellExecute=true}));
        Btn(row,"Source & license",ShowGeminiNotice);
        connection=LabelText("Enter a Gemini key. The key stays in memory until disconnect or exit.",Blue);cloud.Controls.Add(connection);
        var models=Line(cloud);models.Controls.Add(LabelText("Model",Blue));modelBox=new ComboBox{Width=340,DropDownStyle=ComboBoxStyle.DropDownList};models.Controls.Add(modelBox);
        assistantMode.SelectedIndexChanged+=(s,e)=>{
            int mode=assistantMode.SelectedIndex;
            cloud.Visible=mode==2;disclosure.Visible=mode==1;
            aiStatus.Text=mode==2?"AI requests and chat context go to Google":mode==1?"Qwen 2.5   /   No key required":"Built-in commands only   /   No downloads";
            conversation.Clear();lastSetting=null;aiResult.Clear();requestBox.Clear();AiButtons();
        };
        requestBox.TextChanged+=(s,e)=>AiButtons();AiButtons();
        FormClosing+=(s,e)=>{aiLifetime.Cancel();sessionKey=null;keyBox.Clear();};
    }
    void AiButtons(){
        bool connected=sessionKey!=null;stopAi.Enabled=aiOperation!=null;
        connectAi.Text=connected?"Disconnect":"Connect";connectAi.Enabled=!aiBusy;keyBox.Enabled=!connected&&!aiBusy;
        modelBox.Enabled=connected&&!aiBusy;requestBox.Enabled=!aiBusy;
        assistantMode.Enabled=!aiBusy;applyAi.Enabled=!aiBusy&&(assistantMode.SelectedIndex!=2||(connected&&modelBox.SelectedItem!=null))&&!String.IsNullOrWhiteSpace(requestBox.Text);
    }
    async void ConnectAi(){
        if(aiBusy)return;
        if(sessionKey!=null){assistantMode.SelectedIndex=1;sessionKey=null;keyBox.Clear();modelBox.Items.Clear();connection.Text="Disconnected. The key was removed from this session.";AiButtons();return;}
        string key=keyBox.Text.Trim();if(key.Length==0){connection.Text="Enter your Gemini API key first.";return;}
        aiBusy=true;AiButtons();connection.Text="Checking available Gemini models...";
        try{var models=await gemini.Models(key,aiLifetime.Token);if(closing)return;
            if(models.Length==0)throw new Exception("This key returned no Gemini text models.");
            modelBox.Items.Clear();modelBox.Items.AddRange(models);modelBox.SelectedIndex=0;sessionKey=key;assistantMode.SelectedIndex=2;keyBox.Clear();connection.Text="Connected to Gemini for this session.";
        }catch(Exception ex){if(!closing)connection.Text=ex is TaskCanceledException?"Connection timed out.":ex.Message;}
        finally{if(aiOperation!=null){aiOperation.Dispose();aiOperation=null;}aiBusy=false;if(!closing)AiButtons();}
    }
    async void AskAi(){
        if(aiBusy)return;
        string current=requestBox.Text.Trim();aiOperation=CancellationTokenSource.CreateLinkedTokenSource(aiLifetime.Token);aiOperation.CancelAfter(TimeSpan.FromMinutes(35));aiBusy=true;AiButtons();aiResult.Text="Processing...";
        try{string setting,value;string prompt=current;if(lastSetting!=null)prompt=System.Text.RegularExpressions.Regex.Replace(prompt,@"^(set|switch) it to ","set "+lastSetting.Replace('_',' ')+" to ",System.Text.RegularExpressions.RegexOptions.IgnoreCase);if(LocalIntent(prompt,out setting,out value)){var text=LocalResult(setting,value);if(GeminiClient.Settings.Contains(setting))lastSetting=setting;FinishTurn(current,text);return;}if(assistantMode.SelectedIndex==0){FinishTurn(current,"Try Show file extensions, What is my pointer speed?, or Switch apps to dark mode. Select Auto or Gemini for other wording and questions.");return;}if(assistantMode.SelectedIndex==1){FinishTurn(current,await OfflineAsk(WithHistory(prompt),aiOperation.Token));return;}if(sessionKey==null)return;var reply=await gemini.Ask(sessionKey,(string)modelBox.SelectedItem,WithHistory(prompt),aiOperation.Token);
            if(closing||aiOperation.IsCancellationRequested)return;
            if(reply.Changes.Count==0){FinishTurn(current,reply.Message);return;}
            var report=new List<string>();
            foreach(var c in reply.Changes){try{report.Add(c.Value==null?LocalResult(c.Setting,null):ConfirmModelChange(c));}
                catch(Exception ex){report.Add("Failed: "+c.Setting.Replace('_',' ')+" - "+ex.Message);break;}}
            FinishTurn(current,String.Join(Environment.NewLine,report));
        }catch(Exception ex){if(!closing)aiResult.Text=aiOperation.IsCancellationRequested?"Request stopped. Ask again to retry.":ex is TaskCanceledException?"Request timed out. Try again.":ex.Message;}
        finally{if(aiOperation!=null){aiOperation.Dispose();aiOperation=null;}aiBusy=false;if(!closing)AiButtons();}
    }
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool PutParameter(uint action,uint param,IntPtr data,uint flags);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool ReadParameter(uint action,uint param,out int data,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr wnd,uint msg,IntPtr wparam,string topic,uint flags,uint timeout,out IntPtr result);
    [DllImport("shell32.dll")]static extern void SHChangeNotify(int change,uint flags,IntPtr item1,IntPtr item2);
    string ApplySetting(GeminiClient.Change c){
        string name=c.Setting.Replace('_',' ');
        if(c.Setting=="device_color"){
            SetLighting(ColorTranslator.FromHtml(c.Value));return lightingState.Text;
        }
        if(c.Setting=="pointer_speed"||c.Setting.StartsWith("keyboard_",StringComparison.Ordinal)){
            int value=Int32.Parse(c.Value);bool mouse=c.Setting=="pointer_speed",speed=c.Setting=="keyboard_repeat_speed";
            uint setter=mouse?0x71u:speed?0x0bu:0x17u,getter=mouse?0x70u:speed?0x0au:0x16u;int actual;
            if(!PutParameter(setter,mouse?0u:(uint)value,mouse?new IntPtr(value):IntPtr.Zero,3))throw new Win32Exception();
            if(!ReadParameter(getter,0,out actual,0)||actual!=value)throw new Exception("Windows did not confirm the requested value.");
        }else{
            bool theme=c.Setting=="apps_theme"||c.Setting=="windows_theme";
            string path=theme?@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize":@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            string key;int value;
            switch(c.Setting){
                case "apps_theme":key="AppsUseLightTheme";value=c.Value=="light"?1:0;break;
                case "windows_theme":key="SystemUsesLightTheme";value=c.Value=="light"?1:0;break;
                case "file_extensions":key="HideFileExt";value=c.Value=="show"?0:1;break;
                case "hidden_files":key="Hidden";value=c.Value=="show"?1:2;break;
                default:throw new InvalidOperationException("Unsupported setting.");
            }
            using(var k=Registry.CurrentUser.CreateSubKey(path)){
                k.SetValue(key,value,RegistryValueKind.DWord);
                if(!Object.Equals(k.GetValue(key),value))throw new IOException("Windows did not save this setting.");
            }
            IntPtr result;SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,theme?"ImmersiveColorSet":"ShellState",2,150,out result);
            if(!theme)SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        }
        return "Applied "+name+" = "+c.Value+".";
    }
    void ShowGeminiNotice(){
        using(var f=new Form{Text="Gemini integration - source and license",Size=new Size(700,480),StartPosition=FormStartPosition.CenterParent})
        using(var reader=new StreamReader(typeof(PanelApp).Assembly.GetManifestResourceStream("GeminiNotice"))){
            f.Controls.Add(new TextBox{Text=reader.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n"),Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical});
            f.ShowDialog(this);
        }
    }
}


