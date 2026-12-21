using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class PanelApp {
    static readonly HttpClient localHttp=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){
        BaseAddress=new Uri("http://127.0.0.1:11434/"),Timeout=TimeSpan.FromMinutes(35)};
    const string localModel="qwen2.5:1.5b";
    readonly JavaScriptSerializer codec=new JavaScriptSerializer{MaxJsonLength=2000000};
    ComboBox assistantMode;
    CancellationTokenSource aiOperation;
    Button stopAi;
    Label aiStatus;
    static string LocalProgram(string relative){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),relative);
    }
    static string OllamaExe(){
        string user=LocalProgram(@"Programs\Ollama\ollama.exe");
        string machine=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Ollama\ollama.exe");
        return File.Exists(user)?user:machine;
    }
    static Process LaunchRuntime(string exe,string args,bool server){
        var info=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)};
        if(server){
            info.EnvironmentVariables["OLLAMA_HOST"]="127.0.0.1:11434";
            info.EnvironmentVariables["OLLAMA_NO_CLOUD"]="1";
        }
        return Process.Start(info);
    }
    async Task<bool> ModelServer(CancellationToken token){
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(2000);
            try{
                using(var response=await localHttp.GetAsync("api/version",timeout.Token)){
                    if(response.IsSuccessStatusCode && codec.Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync()).ContainsKey("version"))return true;
                    throw new IOException("Port 11434 is busy. Check your Ollama service.");
                }
            }catch(HttpRequestException){return false;}
            catch(OperationCanceledException){token.ThrowIfCancellationRequested();return false;}
        }
    }
    static bool HasLocalQwen(System.Collections.IEnumerable models){
        foreach(var raw in models){
            var item=raw as Dictionary<string,object>;
            if(item==null||!item.ContainsKey("name")||!String.Equals(item["name"],localModel))continue;
            if(item.ContainsKey("remote_host")||item.ContainsKey("remote_model"))
                throw new IOException("This Ollama tag points to a remote model. No prompt was sent.");
            return true;
        }
        return false;
    }
    async Task<bool> Installed(CancellationToken token){
        using(var response=await localHttp.GetAsync("api/tags",token)){
            response.EnsureSuccessStatusCode();
            var catalog=codec.Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
            var models=catalog["models"] as System.Collections.IList;if(models==null)throw new IOException("Unexpected Ollama catalog.");return HasLocalQwen(models);
        }
    }
    void AiProgress(string message){
        if(!closing)aiResult.Text=message;
    }
    async Task EnsureLocal(CancellationToken token){
        AiProgress("Checking local AI...");
        if(!await ModelServer(token)){
            token.ThrowIfCancellationRequested();
            if(!File.Exists(OllamaExe())){
                string winget=LocalProgram(@"Microsoft\WindowsApps\winget.exe");
                if(!File.Exists(winget))throw new IOException("Windows App Installer is unavailable. Install Ollama from ollama.com/download/windows and ask again. Instant commands still work.");
                AiProgress("Installing Ollama through Windows Package Manager. This can take several minutes. Stopping the request may leave the installer running.");
                using(var install=LaunchRuntime(winget,"install --id Ollama.Ollama --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity",false)){
                    while(!install.HasExited)await Task.Delay(500,token);
                    if(!File.Exists(OllamaExe())&&!await ModelServer(token))
                        throw new IOException("Ollama installation failed ("+install.ExitCode+"). Check your connection or install from ollama.com/download/windows, then ask again.");
                }
            }
            token.ThrowIfCancellationRequested();
            AiProgress("Starting Ollama on this PC...");
            if(!await ModelServer(token)){
                token.ThrowIfCancellationRequested();
                using(LaunchRuntime(OllamaExe(),"serve",true)){}
                int retry=0;
                while(!await ModelServer(token)){
                    if(++retry>=24)throw new IOException("Ollama did not start. Check local port 11434 and retry.");
                    await Task.Delay(500,token);
                }
            }
        }
        if(await Installed(token))return;
        AiProgress("Preparing Qwen 2.5 1.5B (about 1 GB, first use only)...");
        using(var req=new HttpRequestMessage(HttpMethod.Post,"api/pull"){Content=JsonBody(new {model=localModel,stream=true})})
        using(var res=await localHttp.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token)){
            if(!res.IsSuccessStatusCode)throw new IOException("Could not download Qwen. Check your connection and free space, then ask again.");
            bool complete=false;
            using(var stream=await res.Content.ReadAsStreamAsync())
            using(token.Register(()=>stream.Dispose()))
            using(var reader=new StreamReader(stream)){
                string line;
                while((line=await reader.ReadLineAsync())!=null){
                    token.ThrowIfCancellationRequested();
                    var item=codec.Deserialize<Dictionary<string,object>>(line);
                    if(item.ContainsKey("error"))throw new IOException(Convert.ToString(item["error"]));
                    string state=Convert.ToString(item["status"]);
                    if(state=="success"){complete=true;break;}
                    if(item.ContainsKey("completed")&&item.ContainsKey("total")&&Convert.ToDouble(item["total"])>0)
                        state+="  "+(100*Convert.ToDouble(item["completed"])/Convert.ToDouble(item["total"])).ToString("0")+"%";
                    AiProgress("Qwen 2.5   /   "+state);
                }
            }
            if(!complete||!await Installed(token))throw new IOException("Model download interrupted. Ask again to retry.");
        }
    }
    StringContent JsonBody(object o){return new StringContent(codec.Serialize(o),Encoding.UTF8,"application/json");}
    string ConfirmModelChange(GeminiClient.Change change){
        if(MessageBox.Show(this,"Apply this Windows change?\n\n"+change.Setting.Replace('_',' ')+"   =   "+change.Value,"Review AI suggestion",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
            return "Skipped. No change made.";
        return ApplyRemember(change);
    }
    async Task<string> OfflineAsk(string prompt,CancellationToken token){
        await EnsureLocal(token);
        token.ThrowIfCancellationRequested();
        AiProgress("Qwen 2.5 is answering locally...");
        string guide="Return one JSON object. For a question answer with {\"action\":\"answer\",\"answer\":\"...\"}. For a current setting query use {\"action\":\"read\",\"setting\":\"...\"}. Only for explicit commands use {\"action\":\"set\",\"setting\":\"...\",\"value\":\"...\"}. Supported settings: apps_theme, windows_theme (dark/light), file_extensions, hidden_files (show/hide), pointer_speed (1-20), keyboard_repeat_speed (0-31), keyboard_repeat_delay (0-3), device_color (#RRGGBB). Ask for clarification if unclear. Never invent a system reading or claim you applied a change.";
        using(var body=JsonBody(new {model=localModel,stream=false,format="json",keep_alive="2m",messages=new[]{new {role="system",content=guide},new {role="user",content=prompt}},options=new {temperature=0,num_predict=400,num_ctx=4096}}))
        using(var res=await localHttp.PostAsync("api/chat",body,token)){
            if(!res.IsSuccessStatusCode)throw new IOException("Ollama could not load Qwen. Check free memory and retry.");
            var obj=codec.Deserialize<Dictionary<string,object>>(await res.Content.ReadAsStringAsync());
            var msg=(Dictionary<string,object>)obj["message"];
            token.ThrowIfCancellationRequested();
            var v=codec.Deserialize<Dictionary<string,string>>((string)msg["content"]);
            string act;
            if(v!=null && v.TryGetValue("action",out act)){
                if(act=="answer"&&v.ContainsKey("answer")&&!String.IsNullOrWhiteSpace(v["answer"]))return v["answer"];
                if(act=="read"&&v.ContainsKey("setting"))return LocalResult(CheckedName(v["setting"]),null);
                if(act=="set"&&v.ContainsKey("setting")&&v.ContainsKey("value"))return ConfirmModelChange(GeminiClient.Change.Parse(v["setting"],v["value"]));
            }
            throw new FormatException("Qwen could not interpret that request. Try rephrasing it.");
        }
    }
    static string CheckedName(string s){if(Array.IndexOf(GeminiClient.Settings,s)<0)throw new FormatException("Unsupported setting.");return s;}
}


