using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    static class Ships
    {
        static readonly Dictionary<long,string[]> table=new Dictionary<long,string[]>();
        static readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,string> toChinese=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,string> englishNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> plurals=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Generate from complete SDE names only, never by stemming pilot text or short aliases.
        static IEnumerable<string> PluralForms(string name)
        {
            yield return name+"s"; // Common chat spellings include Feroxs and Harpys.
            string lower=name.ToLowerInvariant();
            if(lower.EndsWith("s") || lower.EndsWith("x") || lower.EndsWith("z") || lower.EndsWith("ch") || lower.EndsWith("sh") ||
                lower=="tornado" || lower=="echo" || lower=="stiletto")yield return name+"es";
            if(lower.Length>1 && lower.EndsWith("y") && "aeiou".IndexOf(lower[lower.Length-2])<0)
                yield return name.Substring(0,name.Length-1)+"ies";
            if(lower=="wolf")yield return "Wolves";
            if(lower=="nemesis")yield return "Nemeses";
        }
        const RegexOptions Flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
        static readonly HashSet<string> valuable=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> shuttles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> interdictors=new HashSet<string>();
        static readonly Dictionary<string,string> hullGroups=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> groups=new HashSet<string>{"Black Ops","Marauder","Carrier","Command Carrier","Supercarrier",
            "Dreadnought","Lancer Dreadnought","Titan","Jump Freighter","Capital Industrial Ship","Force Auxiliary"};
        static readonly Regex pattern,negatedHull;
        static readonly Dictionary<string,string> scoutHulls=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static void Scout(string key,string canonical,string role)
        {
            aliases[key]=canonical;scoutHulls[canonical]=role;
        }
        static readonly Regex probes=new Regex(@"(?<![a-z0-9])combat(?:\s+scanner)?\s*probes?(?![a-z0-9])|(?:战斗|作战)(?:扫描)?探针",Flags);
        static readonly Regex drop=new Regex(@"(?<![a-z0-9])(?:hot[\s-]?drop(?:pers?|ping)?|droppers?|blops?|black\s*ops|cov(?:ert)?\s*cyno)(?![a-z0-9])|隐投|投子|隐诱|隐秘诱导",Flags);
        static readonly Regex denied=new Regex(@"(?:不是|没有|无|非|并非|未见|不[是带])\s*(?:个|有)?\s*(?:隐投|投子|隐诱|掘金(?:者级)?|作战探针|战斗探针|dropper|prospects?(?![a-z0-9'._-]))|\b(?:not|no|without)\s+(?:a\s+|any\s+)?(?:dropper|hotdrop|blops|prospects?|combat(?: scanner)? probes?)\b",Flags);
        static Ships()
        {
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Ships.tsv"))){
                string line;
                while((line=reader.ReadLine())!=null){
                    var f=line.Split('\t');table[long.Parse(f[0])]=f;
                    string canonical=String.IsNullOrEmpty(f[2])?f[1]:f[2];
                    hullGroups[canonical]=f[3];
                    if(f[3]=="Interdictor")interdictors.Add(canonical);
                    toChinese[f[1]]=canonical;
                    englishNames[f[1]]=f[1];
                    if(f[2]!="")toChinese[f[2]]=canonical;
                    if(groups.Contains(f[3])){valuable.Add(f[1]);if(f[2]!="")valuable.Add(f[2]);valuable.Add(canonical);}
                    if(f[3]=="Shuttle"){shuttles.Add(f[1]);if(f[2]!="")shuttles.Add(f[2]);shuttles.Add(canonical);}
                    aliases[f[1]]=canonical;
                    if(f[2]!=""){
                        aliases[f[2]]=canonical;
                        // Strip trailing "级" for Chinese hull names with >=3 stem chars to avoid colliding with short prose.
                        if(f[2].EndsWith("级") && f[2].Length>=4 && !aliases.ContainsKey(f[2].Substring(0,f[2].Length-1)))
                            aliases[f[2].Substring(0,f[2].Length-1)]=canonical;
                    }
                    if(f[3]=="Covert Ops"||f[3]=="Stealth Bomber"){
                        string role=f[3]=="Covert Ops"?"隐形特勤舰":"隐轰";
                        Scout(f[1],canonical,role);
                        if(f[2]!=""){
                            Scout(f[2],canonical,role);
                            if(f[2].EndsWith("级"))Scout(f[2].Substring(0,f[2].Length-1),canonical,role);
                        }
                    }
                }
            }
            shuttles.Add("Shuttle");shuttles.Add("穿梭机");
            foreach(string item in new[]{"掘金者=Prospect","掘金=Prospect","剑齿虎=Sabre","埃拉兹=Arazu","咒逐=Anathema","异端=Heretic",
                "戴莫斯=Deimos","戴莫斯级=Deimos","穿梭机=穿梭机","穿梭=穿梭机","太空舱=Capsule","Pod=Capsule","Interceptor=截击舰",
                "Shuttle=穿梭机","VNI=Vexor Navy Issue","SFI=Stabber Fleet Issue","ONI=Omen Navy Issue","ENI=Exequror Navy Issue",
                "HFI=Hurricane Fleet Issue","CNI=Caracal Navy Issue","伊什塔=Ishtar",
                "Manti=Manticore","蝎尾=Manticore","猎犬=Hound","净化=Purifier","死神=Nemesis","斯特修斯=Stratios","阿斯特罗=Astero",
                "毒蜥=Gila","奥苏斯=Orthrus","巴盖斯特=Barghest","响尾蛇=Rattlesnake","勒沙克=Leshak","基基摩拉=Kikimora",
                "德雷卡瓦=Drekavac","救世主=Redeemer","黑豹=Panther","寡妇=Widow","元帅=Marshal","帕拉丁=Paladin","魔像=Golem",
                "洛基=Loki","飞龙=Tengu","海神=Proteus","赫卡忒=Hecate","寒鸦=Jackdaw","截击=截击舰","重拦=重型拦截舰",
                "轻拦=拦截舰","轻型拦截舰=拦截舰","拦截舰=拦截舰","Dictor=拦截舰","Interdictor=拦截舰","Interdictors=拦截舰","Dictors=拦截舰",
                "Heavy Interdictor=重型拦截舰","Heavy Interdiction Cruiser=重型拦截舰","Heavy Dictor=重型拦截舰","重型拦截舰=重型拦截舰",
                "冲锋=Venture","力场侦察舰=力场侦察舰","力场侦察=力场侦察舰","Force Recon=力场侦察舰","Force Recon Ship=力场侦察舰",
                "偷运舰=偷运舰","Blockade Runner=偷运舰","T3C=T3C","战略巡洋舰=T3C","Hictor=重型拦截舰","Ceptor=截击舰","掠夺=掠夺舰","无畏=无畏舰",
                "航母=航母","大航=超级航母","超级航母=超级航母","泰坦=泰坦","战辅=战力辅助舰","战力辅助舰=战力辅助舰"}){
                var pair=item.Split('=');
                string mapped;
                aliases[pair[0]]=toChinese.TryGetValue(pair[1],out mapped)?mapped:pair[1];
                if(scoutHulls.ContainsKey(aliases[pair[0]]))scoutHulls[pair[0]]=scoutHulls[aliases[pair[0]]];
            }
            foreach(string term in new[]{"隐形特勤舰","隐形特勤","隐秘特勤舰","隐秘特勤","隐特","covops","cov ops","cov-ops","covert ops","covert ops frigate"})
                Scout(term,"隐形特勤舰","隐形特勤舰");
            foreach(string term in new[]{"隐轰","隐形轰炸舰","隐形轰炸机","隐形轰炸","stealth bomber","stealth bombers","bomber","bombers"})
                Scout(term,"隐轰","隐轰");
            hullGroups["隐轰"]="Stealth Bomber";hullGroups["隐形特勤舰"]="Covert Ops";
            hullGroups["力场侦察舰"]="Force Recon Ship";hullGroups["偷运舰"]="Blockade Runner";
            hullGroups["拦截舰"]="Interdictor";hullGroups["T3C"]="Strategic Cruiser";
            foreach(string name in englishNames.Keys){
                foreach(string plural in PluralForms(name)){
                    if(aliases.ContainsKey(plural))continue; // Exact names and explicit aliases win.
                    aliases[plural]=aliases[name];
                    plurals.Add(plural);
                }
            }
            var sorted=aliases.Keys.OrderByDescending(k=>k.Length).ToList();
            string clues=String.Join("|",sorted.Where(k=>scoutHulls.ContainsKey(aliases[k])).Select(Regex.Escape));
            negatedHull=new Regex(@"(?:不是|没有|并非|未见|无|非|(?<![a-z])(?:not|no|without)\s+(?:(?:a|an|any)\s+)?)\s*(?:"+clues+@")(?![a-z0-9])",Flags);
            // Share boundary checks across the entire English vocabulary, longest phrase first.
            string english=String.Join("|",sorted.Where(k=>k[0]<128).Select(Regex.Escape));
            string chinese=String.Join("|",sorted.Where(k=>k[0]>=128).Select(Regex.Escape));
            pattern=new Regex(@"(?<![a-z0-9'._-])(?:"+english+@")\*?(?![a-z0-9'._-])|(?:"+chinese+@")\*?",Flags);
        }
        internal static bool IsHull(string phrase){return aliases.ContainsKey(phrase);}
        internal static string Group(string hull){string group;return hull!=null && hullGroups.TryGetValue(Translate(hull),out group)?group:"";}
        internal static bool HasInterdictor(string hull){return !String.IsNullOrEmpty(hull) && interdictors.Any(hull.Contains);}
        internal static bool TryEnglishName(string phrase,out string name){return englishNames.TryGetValue(phrase,out name);}
        internal static bool IsShuttleHull(string phrase){return shuttles.Contains(phrase);}
        internal static string Translate(string name)
        {
            if(String.IsNullOrEmpty(name))return name;
            string mapped;
            if(toChinese.TryGetValue(name,out mapped))return mapped;
            if(aliases.TryGetValue(name,out mapped))return mapped;
            return name;
        }
        public static string Name(long id)
        {
            string[] row;
            if(!table.TryGetValue(id,out row))return null;
            return String.IsNullOrEmpty(row[2])?row[1]:row[2];
        }
        public static string Description(long id)
        {
            string[] row;return table.TryGetValue(id,out row)?row[2]+" "+row[3]:"";
        }
        public static string Read(string text,Signal e,HashSet<string> knownPilots=null)
        {
            text=negatedHull.Replace(denied.Replace(text,"|"),"|");
            bool flagged=false,probe=false;
            text=drop.Replace(text,m=>{flagged=true;return "|";});
            text=probes.Replace(text,m=>{probe=true;return "|";});
            var found=new List<string>();
            text=pattern.Replace(text,m=>{
                string raw=m.Value.TrimEnd('*');
                // A known spaced pilot can contain a plural surname. Do not trust a standalone
                // plural in the learned roster: earlier parses may have mistaken it for a pilot.
                if(knownPilots!=null && plurals.Contains(raw) && !raw.Contains(" ") && !m.Value.EndsWith("*") &&
                    ChannelIntel.InsideKnownPilot(text,m.Index,m.Length,knownPilots))return m.Value;
                // Title-case "The <Word>" (e.g. "The Reaper", "The Raven", "The Crow") is a classic pilot name, not a ship callout.
                if(raw[0]<128 && !m.Value.EndsWith("*") && !raw.Contains(" ") && Char.IsUpper(raw[0]) &&
                    m.Index>=4 && text.Substring(m.Index-4,4)=="The " &&
                    (m.Index==4 || !Char.IsLetterOrDigit(text[m.Index-5])))return m.Value;
                string s=aliases[raw];
                if(!found.Contains(s))found.Add(s);
                return "|";
            });
            e.HighValue=!e.Local && found.Any(valuable.Contains);
            e.Hull=String.Join(" / ",found.Take(3));
            bool prospect=found.Contains("Prospect")||found.Contains("掘金者级");
            var clues=found.Where(scoutHulls.ContainsKey).Select(h=>scoutHulls[h]).Distinct();
            e.WatchReason=String.Join(" ",new[]{flagged?"隐投报点":"",prospect?"掘金者":"",probe?"作战探针":""}.Where(a=>a!="").Concat(clues));
            e.IsShuttle=!e.Local && found.Count>0 && found.All(shuttles.Contains) && e.WatchReason=="" && !e.HighValue;
            return text;
        }
    }
}
