using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LocalWatch
{
    partial class Tests
    {
        static void RejectUpdate<T>(Action attempt,string label) where T:Exception
        {
            try{attempt();}
            catch(T){Check(true,label);return;}
            Check(false,label);
        }

        static string UpdateHash(byte[] body)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(body)).Replace("-","");
        }

        static byte[] UpdateZip(byte[] executable,params string[] names)
        {
            using(var data=new MemoryStream()){
                using(var zip=new ZipArchive(data,ZipArchiveMode.Create,true)){
                    foreach(var name in names){
                        using(var output=zip.CreateEntry(name,CompressionLevel.NoCompression).Open())
                            output.Write(executable,0,executable.Length);
                    }
                    zip.CreateEntry("JumpBridges.txt");
                }
                return data.ToArray();
            }
        }

        sealed class ReleaseReplay:HttpMessageHandler
        {
            internal int Calls;
            internal bool Valid=true;
            internal string Location=Updater.ReleasesPage+"/tag/v3.0.0.1",Manifest,Api;
            internal HttpStatusCode Redirect=HttpStatusCode.Found;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            {
                string[] expected={Updater.ReleasesPage+"/latest","https://raw.githubusercontent.com/gcasdfghjkl/VIT/main/latest.json",Updater.RepoApi};
                int index=Calls++;
                Valid&=index<expected.Length && request.RequestUri.AbsoluteUri==expected[index] && request.Headers.Authorization==null;
                var reply=new HttpResponseMessage(HttpStatusCode.OK);
                if(index==0){reply.StatusCode=Redirect;reply.Headers.Location=new Uri(Location,UriKind.RelativeOrAbsolute);}
                else if(index==1)reply.Content=new StringContent(Manifest??"{}");
                else if(Api!=null)reply.Content=new StringContent(Api);
                else{reply.StatusCode=HttpStatusCode.Forbidden;reply.Headers.Add("X-RateLimit-Remaining","0");}
                return Task.FromResult(reply);
            }
            internal Updater.ReleaseInfo Run(string version="3.0.0")
            {
                using(var client=new HttpClient(this))return Updater.CheckSourcesAsync(client,version,CancellationToken.None).GetAwaiter().GetResult();
            }
        }

        static void DownloadTests()
        {
            const string name="VIT-3.0.0.1-win-x64.zip";
            const string json="{\"tag_name\":\"v3.0.0.1\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://example.com/\",\"assets\":["+
                "{\"name\":\""+name+"\",\"digest\":null},{\"name\":\""+name+".sha256\"}]}";
            Check(Updater.RepoApi=="https://api.github.com/repos/gcasdfghjkl/VIT/releases/latest","stable update endpoint");
            string pin=new string('a',64);
            string manifest="{\"version\":\"3.0.0.1\",\"tag\":\"v3.0.0.1\",\"file\":\""+name+"\",\"sha256\":\""+pin+"\"}";
            var replay=new ReleaseReplay();
            Check(replay.Run().Tag=="v3.0.0.1" && replay.Valid && replay.Calls==1,"read latest 302 directly without API");
            replay=new ReleaseReplay();
            Check(replay.Run("3.0.0.1")==null && replay.Calls==1,"current tag stops fallback");
            foreach(string location in new[]{"https://github.com/other/VIT/releases/tag/v3.0.0.1","/tag/v3.0.0.1",Updater.ReleasesPage+"/tag/v3.0.0.1-beta.1",
                Updater.ReleasesPage+"/tag/v3.0.0.1?x",Updater.ReleasesPage+"/tag/v3.0.0.1#x",Updater.ReleasesPage+"/tag/x/../v3.0.0.1"}){
                replay=new ReleaseReplay{Location=location,Manifest=manifest};
                Check(replay.Run().ArchiveDigest==pin && replay.Valid && replay.Calls==2,"reject redirect and pin raw manifest "+location);
            }
            replay=new ReleaseReplay{Redirect=HttpStatusCode.MovedPermanently,Manifest=manifest};
            Check(replay.Run("4.0.0")==null && replay.Calls==2,"only 302 accepted; valid older manifest stops fallback");
            foreach(string invalid in new[]{manifest.Replace(pin,"bad"),manifest.Replace(name,"other.zip"),manifest.Replace("v3.0.0.1","v3.0.1"),"{}"})
                RejectUpdate<InvalidDataException>(()=>Updater.ParseManifest(invalid,"4.0.0"),"validate manifest before comparing versions");
            replay=new ReleaseReplay{Redirect=HttpStatusCode.NotFound,Manifest="{",Api=json};
            Check(replay.Run().Tag=="v3.0.0.1" && replay.Valid && replay.Calls==3,"API last after bad release page and malformed manifest");
            replay=new ReleaseReplay{Redirect=HttpStatusCode.NotFound};
            try{replay.Run();Check(false,"rate limit must not report current version");}
            catch(HttpRequestException ex){Check(ex.Message.Contains("404") && ex.Message.Contains("403") && ex.Message.Contains("匿名请求已限流") && replay.Valid,"preserve failure details and anonymous rate limit");}
            var info=Updater.ParseStable(json,"3.0.0");
            Check(info.IsNewer && info.Version=="3.0.0.1" && info.Tag=="v3.0.0.1" && info.Url==Updater.ReleasesPage+"/tag/v3.0.0.1","ignore untrusted release link");
            Check(Updater.ParseStable(json,"3.0.0.1")==null && Updater.ParseStable(json,"3.1.0")==null,"no upgrade for same or older version");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable("{}","3.0.0"),"malformed response is not up-to-date");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable(json.Replace("false","true"),"3.0.0"),"no draft or preview release");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable(json.Replace("v3.0.0.1","v3.0.0.1-beta.1"),"3.0.0"),"no beta tags");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable(json.Replace("v3.0.0.1","v3.0.0.1/../../"),"3.0.0"),"reject path in tag");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable(json.Replace(".sha256",".txt"),"3.0.0"),"require matching checksum asset");
            RejectUpdate<InvalidDataException>(()=>Updater.ParseStable(json.Replace("null","\"md5:bad\""),"3.0.0"),"reject unsupported asset digest");
            Check(Updater.IsAssetRedirect(new Uri("https://release-assets.githubusercontent.com/a?b=c")),"GitHub signed asset CDN");
            foreach(var invalid in new[]{"http://release-assets.githubusercontent.com/a","https://release-assets.githubusercontent.com.evil.test/a",
                                         "https://name@objects.githubusercontent.com/a","https://objects.githubusercontent.com:8443/a","https://github.com/other/repo"})
                Check(!Updater.IsAssetRedirect(new Uri(invalid)),"reject asset redirect "+invalid);

            var exe=File.ReadAllBytes(Assembly.GetExecutingAssembly().Location);
            var archive=UpdateZip(exe,"VIT.exe");
            var hash=UpdateHash(archive);
            var checksum=Encoding.ASCII.GetBytes(hash+"  "+name+"\r\n");
            var wrong=new string('0',64);
            var pinned=Updater.ParseStable(json.Replace("null","\"sha256:"+hash.ToLowerInvariant()+"\""),"3.0.0");
            Check(pinned.ArchiveDigest==hash.ToLowerInvariant(),"retain GitHub SHA-256 digest");
            Updater.VerifyPackage(archive,checksum,name,pinned.ArchiveDigest,UpdateHash(checksum));
            Updater.VerifyPackage(archive,checksum,name,null,null);
            RejectUpdate<InvalidDataException>(()=>Updater.VerifyPackage(archive,checksum,name,wrong,null),"reject API archive digest mismatch");
            RejectUpdate<InvalidDataException>(()=>Updater.VerifyPackage(archive,checksum,name,null,wrong),"reject API checksum digest mismatch");
            RejectUpdate<InvalidDataException>(()=>Updater.VerifyPackage(archive,checksum,"other.zip",null,null),"bind SHA-256 to archive filename");
            RejectUpdate<InvalidDataException>(()=>Updater.VerifyPackage(new byte[]{1},checksum,name,null,null),"mandatory package hash even without API digest");
            RejectUpdate<InvalidDataException>(()=>Updater.VerifyPackage(archive,new byte[0],name,hash,null),"API digest does not replace sidecar");

            string dir=Path.Combine(Path.GetTempPath(),"VIT-DownloadTests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"update.exe");
            try{
                var token=CancellationToken.None;
                var current=new Updater.ReleaseInfo{Version=Updater.CurrentVersion,Tag="v"+Updater.CurrentVersion};
                RejectUpdate<InvalidDataException>(()=>Updater.DownloadAsync(current,path,token).GetAwaiter().GetResult(),"reject same version before networking");
                current.Tag="v1.0.0";
                RejectUpdate<InvalidDataException>(()=>Updater.DownloadAsync(current,path,token).GetAwaiter().GetResult(),"reject mismatched tag");
                RejectUpdate<OperationCanceledException>(()=>Updater.DownloadAsync(info,path,new CancellationToken(true)).GetAwaiter().GetResult(),"cancel before networking");
                var small=new byte[]{1};
                RejectUpdate<InvalidDataException>(()=>Updater.ExtractExecutable(UpdateZip(small,"sub/VIT.exe"),ExpectedVersion,path,token),"ignore nested executable");
                RejectUpdate<InvalidDataException>(()=>Updater.ExtractExecutable(UpdateZip(small,"VIT.exe","VIT.exe"),ExpectedVersion,path,token),"reject duplicate executable");
                RejectUpdate<InvalidDataException>(()=>Updater.ExtractExecutable(archive,"0.0.0",path,token),"verify executable product version");
                Check(!File.Exists(path),"failed version validation cleans up only new output");
                string result=Updater.ExtractExecutable(archive,ExpectedVersion,path,token);
                Check(result==UpdateHash(exe) && UpdateHash(File.ReadAllBytes(path))==result && Directory.GetFiles(dir).Length==1,"stage only root executable and return its SHA-256");
                RejectUpdate<IOException>(()=>Updater.ExtractExecutable(archive,ExpectedVersion,path,token),"create-new only");
                Check(UpdateHash(File.ReadAllBytes(path))==result,"preserve preexisting destination");
            }finally{Directory.Delete(dir,true);}
        }
    }
}
