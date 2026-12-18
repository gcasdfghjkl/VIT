using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        static void VerifySso()
        {
            Func<byte[],string> encode=b=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
            Func<string,byte[]> bytes=System.Text.Encoding.UTF8.GetBytes;
            using(var rsa=new System.Security.Cryptography.RSACryptoServiceProvider(2048,new System.Security.Cryptography.CspParameters(24))){
                rsa.PersistKeyInCsp=false;
                var pub=rsa.ExportParameters(false);
                string keys="{\"keys\":[{\"kid\":\"test\",\"kty\":\"RSA\",\"alg\":\"RS256\",\"e\":\""+encode(pub.Exponent)+"\",\"n\":\""+encode(pub.Modulus)+"\"}]}";
                string claim="{\"iss\":\"https://login.eveonline.com\",\"aud\":[\"EVE Online\",\"app\"],\"exp\":4102444800,\"name\":\"Sample\",\"sub\":\"CHARACTER:EVE:123\",\"scp\":[\"search\",\"read\"]}";
                Func<string,string> sign=body=>{
                    var data=encode(bytes("{\"kid\":\"test\",\"alg\":\"RS256\"}"))+"."+encode(bytes(body));
                    return data+"."+encode(rsa.SignData(bytes(data),"SHA256"));
                };
                string jwt=sign(claim);
                Check((string)EsiLocation.VerifyIdentity(jwt,keys,"app","read search")["name"]=="Sample","SSO verified JWT and both scopes");
                foreach(var invalid in new[]{sign(claim.Replace("app","other")),sign(claim.Replace("read","location")),sign(claim.Replace("4102444800","1")),jwt.Substring(0,jwt.LastIndexOf('.')+1)+encode(new byte[256])}){
                    try{EsiLocation.VerifyIdentity(invalid,keys,"app","read search");Check(false,"accepted invalid token");}catch(FormatException){passed++;}
                }
            }
        }
        static Report ExampleReport()
        {
            return Report.Merge("Jita",new[]{
                new Contact{Area=1,Name="Chribba",Kind=Relation.Red},
                new Contact{Area=1,Name="PilotTwo",Kind=Relation.Orange},
                new Contact{Area=1,Name="White",Kind=Relation.Unknown},
                new Contact{Area=1,Name="Yellow",Kind=Relation.Yellow},
                new Contact{Area=1,Key="missing",Kind=Relation.Unknown},
                new Contact{Area=2,Name="CHRIBBA",Kind=Relation.Unknown}});
        }
        static void LocationChecks()
        {
            VerifySso();
            Check(EsiLocation.Code("GET /callback/?code=xyz&state=abc HTTP/1.1","abc")=="xyz","authorization callback");
            Check(EsiLocation.Code("GET /callback/?code=xyz&state=bad HTTP/1.1","abc")==null,"OAuth state mismatch");
            Check(EsiLocation.ParseName("[{\"category\":\"solar_system\",\"id\":30000142,\"name\":\"Jita\"}]",30000142)=="Jita","system name");
            Check(Place.Clean("  1DQ1-A ")=="1DQ1-A" && Place.Clean("Jita 0.9")=="","location validation");
            var report=ExampleReport();
            Check(report.Message=="Jita 5人 Chribba PilotTwo nv" && report.Enemies==2,"exact requested format");
            report.Incomplete=true;Check(report.Message=="","partial data");
            var solo=Report.Merge("Amarr",new[]{new Contact{Area=2,Name="Test Pilot",Kind=Relation.Yellow}});
            Check(solo.Message=="Amarr 1人 Test Pilot nv","only one name");
            solo.SystemName="";Check(solo.Message=="","no location");
            Check(Report.Merge("Jita",new Contact[0]).Message=="","no alert for zero");
            var loc=new Locator();
            var pref=new Place{Character=1,ProtectedRefresh="mock",Box=new Zone(),Manual="Jita"};
            loc.ScreenName="Amarr";loc.Esi.Name="Tama";
            Check(loc.Value(pref)=="Tama","ESI priority");loc.Esi.Name="";
            Check(loc.Value(pref)=="Amarr","OCR fallback");pref.Box=null;
            Check(loc.Value(pref)=="","no stale fallback");pref.Forget();Check(loc.Value(pref)=="Jita","manual location");
            using(var star=new Bitmap(90,26))
            using(var g=Graphics.FromImage(star))
            using(var font=new Font("Segoe UI",17, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(17,25,39));
                g.DrawString("Jita",font,Brushes.White,3,1);g.Flush();
                string starName=System.Threading.Tasks.Task.Run(()=>NameOcr.Recognize(new[]{star})[0]).GetAwaiter().GetResult();
                Console.WriteLine("System OCR: "+starName);
                Check(starName=="Jita","system OCR");
            }
        }
    }
}
