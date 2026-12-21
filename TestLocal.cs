using System;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Reflection;
using System.Windows.Forms;
using System.IO;
class FakeServer:HttpMessageHandler{
 public bool loaded,remote,interrupted;
 public int pulls,chats;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){
 string text;
 switch(req.RequestUri.AbsolutePath){
 case "/api/version":text="{\"version\":\"test\"}";break;
 case "/api/tags":text=remote?"{\"models\":[{\"name\":\"qwen2.5:1.5b\",\"remote_host\":\"cloud\"}]}":loaded?"{\"models\":[{\"name\":\"qwen2.5:1.5b\"}]}":"{\"models\":[]}";break;
 case "/api/pull":pulls++;text="{\"status\":\"pulling\",\"completed\":1,\"total\":2}\n";if(!interrupted){loaded=true;text+="{\"status\":\"success\"}\n";}break;
 case "/api/chat":chats++;text="{\"message\":{\"content\":\"{\\\"action\\\":\\\"answer\\\",\\\"answer\\\":\\\"ok\\\"}\"}}";break;
 default:throw new Exception("Unexpected request");
 }
 return Task.FromResult(new HttpResponseMessage(){Content=new StringContent(text)});
 }
}
class Test{
 [STAThread]static void Main(){
 Application.EnableVisualStyles();
 var t=Assembly.LoadFrom("PulsePanel.exe").GetType("PanelApp");
 var f=(Form)Activator.CreateInstance(t);f.ShowInTaskbar=false;f.Opacity=0;
 var fake=new FakeServer();
 t.GetField("localHttp",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,new HttpClient(fake){BaseAddress=new Uri("http://test.invalid/")});
 Func<Task<string>> ask=()=>(Task<string>)t.GetMethod("OfflineAsk",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(f,new object[]{"Explain RAM",CancellationToken.None});
 f.Shown+=async(s,e)=>{
 try{
 fake.interrupted=true;
 try{await ask();throw new Exception("Accepted interrupted pull");}catch(IOException){}
 if(fake.chats!=0||fake.pulls!=1)throw new Exception("Pull handling");
 fake.interrupted=false;
 if(await ask()!="ok"||await ask()!="ok"||fake.pulls!=2||fake.chats!=2)throw new Exception("Retry/cache");
 fake.remote=true;
 try{await ask();throw new Exception("Accepted remote tag");}catch(IOException){}
 if(fake.chats!=2)throw new Exception("Sent remote chat");
 Console.WriteLine("PASS interrupted transfer, retry, first answer, cache, cloud rejection");
 }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}finally{f.Close();}
 };Application.Run(f);
 }
}
