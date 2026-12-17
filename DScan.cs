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
using System.Web.Script.Serialization;
using JsonMap = System.Collections.Generic.Dictionary<string, object>;

namespace LocalWatch
{
    internal sealed class DScan
    {
        internal int Total;
        internal string Summary, Detail;

        const int MaxBytes = 512 * 1024;
        const string Origin = "https://dscan.info/v/";
        const string IcuOrigin = "https://dscan.icu/api/v/";
        const string IcuKey = "icu:";
        const string ShortId = "[A-Z0-9]{10}";
        const string Hex = "[0-9a-fA-F]{12}";
        static readonly Regex Id = new Regex(@"\A" + Hex + @"\z");
        static readonly Regex IcuId = new Regex(@"\A" + ShortId + @"\z");
        static readonly Regex Link = new Regex(
            @"(?:\A|[\s(<\[【（：])(?<url>(?i:https://dscan\.)(?:(?i:info)/v/(?<info>" + Hex +
            @")|(?i:icu)/v/(?<icu>" + ShortId + @")))(?=\z|[\s)>\]】），。！？]|[.,!;](?:\s|\z))",
            RegexOptions.CultureInvariant);

        internal static string IdFrom(string text)
        {
            int index, length;
            return IdFrom(text, out index, out length);
        }

        internal static string IdFrom(string text, out int index, out int length)
        {
            index = length = 0;
            if (String.IsNullOrEmpty(text)) return null;
            Match match = Link.Match(text);
            if (!match.Success) return null;
            index = match.Groups["url"].Index;
            length = match.Groups["url"].Length;
            // Keep legacy cache keys; never send a key or a chat URL directly to an HTTP client.
            return match.Groups["icu"].Success ? IcuKey + match.Groups["icu"].Value : match.Groups["info"].Value.ToLowerInvariant();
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
                var tally = new Tally();
                // Require a complete, flat list. Never continue matching into #shipclasses.
                for (;;) {
                    Match row = Row.Match(html, start);
                    if (!row.Success) return null;
                    if (!row.Groups[1].Success) break;
                    start += row.Length;
                    int count = Int32.Parse(row.Groups[1].Value, CultureInfo.InvariantCulture);
                    if (!tally.Add(WebUtility.HtmlDecode(row.Groups[2].Value).Trim(), count)) return null;
                }
                return tally.Result();
            } catch (RegexMatchTimeoutException) { return null; }
        }

        sealed class Tally
        {
            readonly Dictionary<string, int> counts = new Dictionary<string, int>();
            readonly List<string> order = new List<string>();
            int total;

            internal bool Add(string raw, int count)
            {
                string name;
                if (!Ships.TryEnglishName(raw, out name)) return true;
                if (count < 1 || count > 9999 - total) return false;
                total += count;
                if (!counts.ContainsKey(name)) { order.Add(name); counts[name] = 0; }
                counts[name] += count;
                return true;
            }

            internal DScan Result()
            {
                if (total == 0) return null;
                var ranked = order.OrderByDescending(n => counts[n]).ToList();
                return new DScan {
                    Total = total,
                    Summary = total + " 艘 · " + String.Join(" / ", ranked.Take(3).Select(n => Ships.Translate(n) + "×" + counts[n])),
                    Detail = String.Join(" / ", ranked.Take(12).Select(n => n + "×" + counts[n])) + (ranked.Count > 12 ? " …" : "")
                };
            }
        }

        static object Field(object obj, string key)
        {
            var map = obj as JsonMap;
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        internal static DScan ParseIcu(string json, string shortId)
        {
            if (String.IsNullOrEmpty(json) || json.Length > MaxBytes || shortId == null || !IcuId.IsMatch(shortId)) return null;
            object root;
            try {
                root = new JavaScriptSerializer { RecursionLimit = 12, MaxJsonLength = MaxBytes }.DeserializeObject(json);
            } catch (ArgumentException) { return null; }
              catch (InvalidOperationException) { return null; }
              catch (FormatException) { return null; }
              catch (OverflowException) { return null; }
            var data = Field(root, "data");
            if (!Object.Equals(Field(root, "code"), 200) || !Object.Equals(Field(data, "short_id"), shortId)) return null;
            var processed = Field(data, "processed_data");
            var groups = Field(processed, "ship_types") as JsonMap;
            int remaining = (Field(Field(processed, "stats"), "ship_count") as int?) ?? 0;
            if (groups == null || remaining < 1 || remaining > 9999) return null;
            // capital_types is a subset of ship_types. Validate the full count, but display only known hulls.
            var tally = new Tally();
            foreach (var group in groups.Values) {
                var rows = group as object[];
                if (rows == null) return null;
                foreach (var row in rows) {
                    var name = Field(row, "name") as string;
                    int count = (Field(row, "count") as int?) ?? 0;
                    if (String.IsNullOrWhiteSpace(name) || name.Length > 100 || count < 1 || count > remaining) return null;
                    remaining -= count;
                    if (!tally.Add(name.Trim(), count)) return null;
                }
            }
            return remaining == 0 ? tally.Result() : null;
        }

        static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false, Credentials = null,
            UseProxy = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });

        internal static async Task<DScan> FetchAsync(string id, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (id == null) return null;
            string url, shortId = null;
            if (Id.IsMatch(id)) url = Origin + id.ToLowerInvariant();
            else {
                if (!id.StartsWith(IcuKey, StringComparison.Ordinal)) return null;
                shortId = id.Substring(IcuKey.Length);
                if (!IcuId.IsMatch(shortId)) return null;
                url = IcuOrigin + shortId + "?game_lang=en";
            }
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                limit.CancelAfter(TimeSpan.FromSeconds(6));
                try {
                    using (var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false)) {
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
                            string text = Encoding.UTF8.GetString(body.GetBuffer(), 0, (int)body.Length);
                            var result = shortId == null ? Parse(text) : ParseIcu(text, shortId);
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
