using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    static partial class Updater
    {
        const int MaxMetadata=2*1024*1024,MaxChecksum=1024,MaxArchive=16*1024*1024,MaxExecutable=32*1024*1024;
        static readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
            Timeout=Timeout.InfiniteTimeSpan};

        static string ArchiveName(string version,string tag)
        {
            if(version==null || !Regex.IsMatch(version,@"\A[0-9]{1,5}(?:\.[0-9]{1,5}){2,3}\z") || tag!="v"+version)
                throw new InvalidDataException("更新版本或标签不正确。");
            return "VIT-"+version+"-win-x64.zip";
        }

        static string AssetDigest(object[] assets,string name)
        {
            Dictionary<string,object> found=null;
            foreach(var item in assets){
                var asset=item as Dictionary<string,object>;
                object value;
                if(asset==null || !asset.TryGetValue("name",out value) || !name.Equals(value))continue;
                if(found!=null)throw new InvalidDataException("更新文件重复："+name);
                found=asset;
            }
            if(found==null)throw new InvalidDataException("未找到更新文件："+name);
            object digest;
            if(!found.TryGetValue("digest",out digest) || digest==null)return null;
            string text=digest as string;
            if(text==null || !Regex.IsMatch(text,@"\Asha256:[a-fA-F0-9]{64}\z"))
                throw new InvalidDataException("GitHub 文件摘要格式不正确。");
            return text.Substring(7);
        }

        internal static ReleaseInfo ParseStable(string json,string currentVersion)
        {
            var parser=new JavaScriptSerializer{RecursionLimit=20,MaxJsonLength=MaxMetadata};
            var row=parser.DeserializeObject(json) as Dictionary<string,object>;
            object tagValue,draft,preview,files;
            if(row==null || !row.TryGetValue("draft",out draft) || !false.Equals(draft) ||
               !row.TryGetValue("prerelease",out preview) || !false.Equals(preview) ||
               !row.TryGetValue("tag_name",out tagValue) || !(tagValue is string))
                throw new InvalidDataException("GitHub 未返回有效的正式版信息。");
            string tag=(string)tagValue,version=tag.Length>0?tag.Substring(1):"";
            string name=ArchiveName(version,tag);
            if(CompareVersions(version,currentVersion)<=0)return null;
            if(!row.TryGetValue("assets",out files) || !(files is object[]))
                throw new InvalidDataException("GitHub 未返回更新文件列表。");
            return new ReleaseInfo{Version=version,Tag=tag,Url=ReleasesPage+"/tag/"+tag,IsNewer=true,
                ArchiveDigest=AssetDigest((object[])files,name),ChecksumDigest=AssetDigest((object[])files,name+".sha256")};
        }

        public static async Task<ReleaseInfo> CheckAsync(string currentVersion=null)
        {
            var bytes=await FetchAsync(RepoApi,MaxMetadata,TimeSpan.FromSeconds(12),CancellationToken.None).ConfigureAwait(false);
            return ParseStable(Encoding.UTF8.GetString(bytes),currentVersion??CurrentVersion);
        }

        internal static bool IsAssetRedirect(Uri uri)
        {
            return uri!=null && uri.IsAbsoluteUri && uri.Scheme==Uri.UriSchemeHttps && uri.IsDefaultPort &&
                uri.UserInfo.Length==0 && uri.Fragment.Length==0 &&
                (uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com");
        }

        // Only GitHub's fixed repository URLs enter here. The API may not redirect;
        // an asset may redirect once to a signed GitHub content URL.
        static async Task<byte[]> FetchAsync(string url,int maxBytes,TimeSpan timeout,CancellationToken token)
        {
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
                deadline.CancelAfter(timeout);
                var ct=deadline.Token;
                bool metadata=url==RepoApi;
                var uri=new Uri(url);
                try{
                    for(int hop=0;;hop++){
                        using(var request=new HttpRequestMessage(HttpMethod.Get,uri)){
                            request.Headers.UserAgent.ParseAdd(Brand.Agent);
                            if(metadata)request.Headers.Add("Accept","application/vnd.github+json");
                            using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)){
                                int status=(int)response.StatusCode;
                                if(status==301 || status==302 || status==303 || status==307 || status==308){
                                    uri=response.Headers.Location;
                                    if(metadata || hop!=0 || !IsAssetRedirect(uri))throw new InvalidDataException("更新地址重定向无效。");
                                    continue;
                                }
                                if(response.StatusCode!=HttpStatusCode.OK)throw new HttpRequestException("GitHub 返回 HTTP "+status);
                                long? length=response.Content.Headers.ContentLength;
                                if(length>maxBytes)throw new InvalidDataException("更新数据超过大小限制。");
                                using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                // Framework stream reads need to be closed explicitly on cancellation.
                                using(ct.Register(input.Dispose))
                                using(var body=new MemoryStream()){
                                    byte[] buffer=new byte[32768];int read;
                                    while((read=await input.ReadAsync(buffer,0,buffer.Length,ct).ConfigureAwait(false))!=0){
                                        if(body.Length+read>maxBytes)throw new InvalidDataException("更新数据超过大小限制。");
                                        body.Write(buffer,0,read);
                                    }
                                    ct.ThrowIfCancellationRequested();
                                    if(body.Length==0 || (length.HasValue && body.Length!=length.Value))throw new InvalidDataException("更新文件下载不完整。");
                                    return body.ToArray();
                                }
                            }
                        }
                    }
                }catch(Exception){
                    token.ThrowIfCancellationRequested();
                    if(ct.IsCancellationRequested)throw new TimeoutException("连接 GitHub 超时。");
                    throw;
                }
            }
        }

        static string Hash(Stream data)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }

        internal static void VerifyPackage(byte[] archive,byte[] checksum,string name,string archiveDigest,string checksumDigest)
        {
            if(checksumDigest!=null && !String.Equals(checksumDigest,Hash(new MemoryStream(checksum)),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("校验文件与 GitHub 摘要不符。");
            // PackBeta.ps1 emits one ASCII line: SHA256, two spaces, exact ZIP filename.
            var match=Regex.Match(Encoding.ASCII.GetString(checksum),@"\A([a-fA-F0-9]{64})  "+Regex.Escape(name)+@"(?:\r?\n)?\z");
            if(!match.Success)throw new InvalidDataException("更新包校验文件无效。");
            var actual=Hash(new MemoryStream(archive));
            if(!String.Equals(actual,match.Groups[1].Value,StringComparison.OrdinalIgnoreCase) ||
               (archiveDigest!=null && !String.Equals(actual,archiveDigest,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("更新包 SHA-256 校验失败。");
        }

        internal static string ExtractExecutable(byte[] archive,string version,string destination,CancellationToken token)
        {
            bool created=false;
            try{
                token.ThrowIfCancellationRequested();
                string digest;
                using(var zip=new ZipArchive(new MemoryStream(archive),ZipArchiveMode.Read)){
                    ZipArchiveEntry exe=null;
                    foreach(var entry in zip.Entries){
                        if(!String.Equals(entry.FullName,"VIT.exe",StringComparison.OrdinalIgnoreCase))continue;
                        if(exe!=null || entry.FullName!="VIT.exe")throw new InvalidDataException("更新包中的 VIT.exe 不唯一或名称错误。");
                        exe=entry;
                    }
                    if(exe==null || exe.Length<=0 || exe.Length>MaxExecutable)throw new InvalidDataException("更新包缺少有效的 VIT.exe。");
                    // No archive path is ever used as a filesystem path. Do not touch other entries.
                    using(var source=exe.Open())
                    using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                        created=true;
                        byte[] buffer=new byte[32768];int read;
                        while((read=source.Read(buffer,0,buffer.Length))!=0){
                            token.ThrowIfCancellationRequested();
                            if(output.Length+read>exe.Length)throw new InvalidDataException("解压文件超过声明大小。");
                            output.Write(buffer,0,read);
                        }
                        if(output.Length!=exe.Length)throw new InvalidDataException("解压文件不完整。");
                        output.Position=0;
                        digest=Hash(output);
                    }
                }
                if(FileVersionInfo.GetVersionInfo(destination).ProductVersion!=version)throw new InvalidDataException("更新程序版本与发布版本不一致。");
                token.ThrowIfCancellationRequested();
                return digest;
            }catch{
                if(created)File.Delete(destination);
                throw;
            }
        }

        public static async Task<string> DownloadAsync(ReleaseInfo info,string destination,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(info==null)throw new ArgumentNullException("info");
            string version=info.Version,tag=info.Tag,name=ArchiveName(version,tag);
            string archiveDigest=info.ArchiveDigest,checksumDigest=info.ChecksumDigest;
            if(CompareVersions(version,CurrentVersion)<=0)throw new InvalidDataException("只能下载更新的正式版本。");
            string url=ReleasesPage+"/download/"+tag+"/"+name;
            var checksum=await FetchAsync(url+".sha256",MaxChecksum,TimeSpan.FromSeconds(20),token).ConfigureAwait(false);
            var archive=await FetchAsync(url,MaxArchive,TimeSpan.FromSeconds(90),token).ConfigureAwait(false);
            VerifyPackage(archive,checksum,name,archiveDigest,checksumDigest);
            return ExtractExecutable(archive,version,destination,token);
        }
    }
}
