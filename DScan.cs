using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LocalWatch
{
    internal sealed class DScan
    {
        internal int Total;
        internal string Summary, Detail;

        const int MaxBytes = 512 * 1024;
        const string Origin = "https://dscan.info/v/";
        const string Hex = "[0-9a-fA-F]{12}";
        static readonly Regex Id = new Regex(@"\A" + Hex + @"\z");
        static readonly Regex Link = new Regex(
            @"(?:\A|[\s(<\[【（：])(?i:https://dscan\.info)/v/(" + Hex + @")(?=\z|[\s)>\]】），。！？]|[.,!;](?:\s|\z))",
            RegexOptions.CultureInvariant);

        internal static string IdFrom(string text)
        {
            if (String.IsNullOrEmpty(text)) return null;
            Match match = Link.Match(text);
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }

        static Regex HtmlPattern(string pattern)
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline,
                TimeSpan.FromMilliseconds(200));
        }

        // Consume whole tags (including quoted attributes) so a fake list in an attribute,
        // comment or raw-text element cannot be mistaken for the server-rendered list.
        const string Attrs = @"(?>[^<>""']+|""[^""]*""|'[^']*')*";
        static readonly Regex Tag = HtmlPattern(@"<!--.*?(?:-->|\z)|<(?<raw>script|style|textarea|title|template)\b" + Attrs +
            @">.*?(?:</\k<raw>\s*>|\z)|<(?<ul>ul)(?=\s|>)(?<attrs>" + Attrs + @")>|<" + Attrs + @">|<");
        static readonly Regex Attribute = HtmlPattern(@"\G\s+([\w:-]+)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s'""=<>`]+))");
        static readonly Regex Row = HtmlPattern(@"\G\s*(?:</ul\s*>|<li(?:\s[^<>]*)?>\s*<span(?:\s[^<>]*)?>\s*([1-9][0-9]{0,3})\s*</span>\s*<b>\s*([^<>]{1,100})</b>\s*</li>)");

        static bool IsShipList(string attributes)
        {
            bool found = false;
            string source = attributes.TrimEnd();
            for (int i = 0; i < source.Length; ) {
                Match attr = Attribute.Match(source, i);
                if (!attr.Success) return false;
                if (String.Equals(attr.Groups[1].Value, "id", StringComparison.OrdinalIgnoreCase)) {
                    if (found || attr.Groups[2].Value + attr.Groups[3].Value + attr.Groups[4].Value != "ships") return false;
                    found = true;
                }
                i += attr.Length;
            }
            return found;
        }

        internal static DScan Parse(string html)
        {
            if (String.IsNullOrEmpty(html) || html.Length > MaxBytes) return null;
            try {
                int start = -1;
                foreach (Match tag in Tag.Matches(html)) {
                    if (tag.Length == 1) return null;
                    if (!tag.Groups["ul"].Success || !IsShipList(tag.Groups["attrs"].Value)) continue;
                    if (start >= 0) return null;
                    start = tag.Index + tag.Length;
                }
                if (start < 0) return null;
                var counts = new Dictionary<string, int>();
                var order = new List<string>();
                int total = 0;
                // Require a complete, flat list. Never continue matching into #shipclasses.
                for (;;) {
                    Match row = Row.Match(html, start);
                    if (!row.Success) return null;
                    if (!row.Groups[1].Success) break;
                    start += row.Length;
                    string name;
                    if (!Ships.TryEnglishName(WebUtility.HtmlDecode(row.Groups[2].Value).Trim(), out name)) continue;
                    int count = Int32.Parse(row.Groups[1].Value, CultureInfo.InvariantCulture);
                    total += count;
                    if (total > 9999) return null;
                    if (!counts.ContainsKey(name)) { order.Add(name); counts[name] = 0; }
                    counts[name] += count;
                }
                if (total == 0) return null;
                var ranked = order.OrderByDescending(n => counts[n]).ToList();
                return new DScan {
                    Total = total,
                    Summary = total + " 艘 · " + String.Join(" / ", ranked.Take(3).Select(n => Ships.Translate(n) + "×" + counts[n])),
                    Detail = String.Join(" / ", ranked.Take(12).Select(n => n + "×" + counts[n])) + (ranked.Count > 12 ? " …" : "")
                };
            } catch (RegexMatchTimeoutException) { return null; }
        }

        static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false, Credentials = null,
            UseProxy = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });

        internal static async Task<DScan> FetchAsync(string id, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (id == null || !Id.IsMatch(id)) return null;
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                limit.CancelAfter(TimeSpan.FromSeconds(6));
                try {
                    using (var response = await Client.GetAsync(Origin + id.ToLowerInvariant(), HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false)) {
                        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxBytes) return null;
                        // Framework network streams may ignore ReadAsync cancellation; close the stream on timeout too.
                        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (limit.Token.Register(stream.Dispose))
                        using (var body = new MemoryStream()) {
                            byte[] buffer = new byte[8192];
                            int read;
                            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, limit.Token).ConfigureAwait(false)) > 0) {
                                if (body.Length + read > MaxBytes) return null;
                                body.Write(buffer, 0, read);
                            }
                            limit.Token.ThrowIfCancellationRequested();
                            var result = Parse(Encoding.UTF8.GetString(body.GetBuffer(), 0, (int)body.Length));
                            limit.Token.ThrowIfCancellationRequested();
                            return result;
                        }
                    }
                } catch (OperationCanceledException) { }
                  catch (HttpRequestException) { }
                  catch (IOException) { }
                  catch (WebException) { }
                  catch (ObjectDisposedException) { }
                token.ThrowIfCancellationRequested();
                return null;
            }
        }
    }
}
