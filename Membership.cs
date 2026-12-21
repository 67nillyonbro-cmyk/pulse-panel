using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class PanelApp {
    TextBox membershipSite,memberCode;
    Label memberStatus;
    Button uploadMetrics,activateCode,copyPair;
    readonly HttpClient memberHttp=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(25)};
    static string Base64Url(byte[] data){return Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');}
    string BillingOrigin(){
        Uri uri;if(!Uri.TryCreate(membershipSite.Text.Trim(),UriKind.Absolute,out uri)||uri.UserInfo!=""||uri.AbsolutePath!="/"||uri.Query!=""||uri.Fragment!=""||
            !(uri.Scheme=="https"||uri.Scheme=="http"&&(uri.Host=="localhost"||uri.Host=="127.0.0.1")))throw new ArgumentException("Enter the website origin using HTTPS (HTTP is allowed on localhost).");
        return uri.GetLeftPart(UriPartial.Authority);
    }
    string DeviceSecret(string origin){
        byte[] entropy=Encoding.UTF8.GetBytes("PulsePanel/paid-device/"+origin);
        string slot;using(var sha=SHA256.Create())slot="Device_"+BitConverter.ToString(sha.ComputeHash(entropy)).Replace("-","");
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\PulsePanel\Membership")){
            var saved=key.GetValue(slot) as byte[];
            if(saved!=null)return Base64Url(ProtectedData.Unprotect(saved,entropy,DataProtectionScope.CurrentUser));
            var raw=new byte[32];using(var random=RandomNumberGenerator.Create())random.GetBytes(raw);
            key.SetValue(slot,ProtectedData.Protect(raw,entropy,DataProtectionScope.CurrentUser),RegistryValueKind.Binary);return Base64Url(raw);
        }
    }
    void MembershipPage(){
        var page=ToolPage(8);SectionTitle(page,"Website membership");
        page.Controls.Add(LabelText("Use the same website where you purchased Plus or Studio.",Blue));
        var server=Line(page);server.Controls.Add(LabelText("Website",Blue));membershipSite=new TextBox{Width=360,Text=ReadOptionalRegistry(wipeKey,"MembershipSite","") as string??"",AccessibleName="Membership website"};server.Controls.Add(membershipSite);
        copyPair=Btn(server,"Copy pairing ID",()=>{string origin=BillingOrigin();using(var sha=SHA256.Create()){
            string id=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(DeviceSecret(origin)))).Replace("-","").ToLowerInvariant();Clipboard.SetText(id);}
            Registry.SetValue(wipeKey,"MembershipSite",origin);memberStatus.Text="Pairing ID copied. Paste it into My account on the website.";});
        var code=Line(page);code.Controls.Add(LabelText("Monthly code",Blue));memberCode=new TextBox{Width=300,MaxLength=60,UseSystemPasswordChar=true};code.Controls.Add(memberCode);
        activateCode=Btn(code,"Check code",()=>MembershipRequest(false));
        SectionTitle(page,"Performance snapshots");page.Controls.Add(LabelText("Send CPU, RAM, and GPU percentages to your website history. Unavailable sensors are left blank.",Blue));
        var upload=Line(page);uploadMetrics=Btn(upload,"Send snapshot",()=>MembershipRequest(true));uploadMetrics.Enabled=false;
        memberStatus=LabelText("Copy the pairing ID to get started. Paste a current code each session.",Blue);page.Controls.Add(memberStatus);
        membershipSite.TextChanged+=(s,e)=>{memberCode.Clear();uploadMetrics.Enabled=false;};memberCode.TextChanged+=(s,e)=>uploadMetrics.Enabled=false;
        FormClosed+=(s,e)=>memberHttp.Dispose();
    }
    static double? Percent(List<string[]> rows,string name){
        var r=rows.FirstOrDefault(x=>x[0]==name);double value;
        return r!=null&&r[1].EndsWith("%")&&double.TryParse(r[1].TrimEnd('%'),out value)&&value>=0&&value<=100?(double?)value:null;
    }
    async void MembershipRequest(bool snapshot){
        uploadMetrics.Enabled=activateCode.Enabled=copyPair.Enabled=memberCode.Enabled=membershipSite.Enabled=false;
        try{
            string origin=BillingOrigin(),raw=memberCode.Text.Trim();if(!System.Text.RegularExpressions.Regex.IsMatch(raw,@"^PP-[a-zA-Z0-9_-]{43}\z"))throw new ArgumentException("Paste the full monthly code from your website account.");
            var data=new Dictionary<string,object>{{"secret",DeviceSecret(origin)}};
            if(snapshot){memberStatus.Text="Collecting snapshot...";var rows=await Task.Run(()=>{Metrics();Thread.Sleep(600);return Metrics();});
                data.Add("cpu",Percent(rows,"CPU usage"));data.Add("ram",Percent(rows,"Physical memory"));data.Add("gpu",Percent(rows,"GPU usage"));}
            using(var request=new HttpRequestMessage(HttpMethod.Post,origin+"/api/"+(snapshot?"snapshot":"validate"))){
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",raw);request.Content=JsonBody(data);
                using(var response=await memberHttp.SendAsync(request,aiLifetime.Token)){
                    var result=codec.Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
                    if(!response.IsSuccessStatusCode)throw new Exception(result!=null&&result.ContainsKey("error")?Convert.ToString(result["error"]):"Membership server rejected the request.");
                    memberStatus.Text=snapshot?"Snapshot saved. Open My account on the website to view it.":"Verified "+result["plan"]+" until "+new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToDouble(result["expires"])).ToString("u")+".";
                }}
            uploadMetrics.Enabled=true;
        }catch(Exception ex){if(!closing){memberStatus.Text=ex.Message;uploadMetrics.Enabled=snapshot;}}
        finally{if(!closing)activateCode.Enabled=copyPair.Enabled=membershipSite.Enabled=memberCode.Enabled=true;}
    }
}
