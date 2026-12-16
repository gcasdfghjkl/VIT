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
        const RegexOptions Flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
        static readonly HashSet<string> valuable=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
        static readonly Regex denied=new Regex(@"(?:不是|没有|无|非|并非|未见|不[是带])\s*(?:个|有)?\s*(?:隐投|投子|隐诱|掘金(?:者级)?|作战探针|战斗探针|dropper|prospect)|\b(?:not|no|without)\s+(?:a\s+|any\s+)?(?:dropper|hotdrop|blops|prospect|combat(?: scanner)? probes?)\b",Flags);
        static Ships()
        {
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Ships.tsv"))){
                string line;
                while((line=reader.ReadLine())!=null){
                    var f=line.Split('\t');table[long.Parse(f[0])]=f;
                    if(groups.Contains(f[3])){valuable.Add(f[1]);if(f[2]!="")valuable.Add(f[2]);}
                    aliases[f[1]]=f[1];if(f[2]!="")aliases[f[2]]=f[2];
                    if(f[3]=="Covert Ops"||f[3]=="Stealth Bomber"){
                        string role=f[3]=="Covert Ops"?"隐形特勤舰":"隐轰";
                        Scout(f[1],f[1],role);
                        if(f[2]!=""){
                            Scout(f[2],f[2],role);
                            if(f[2].EndsWith("级"))Scout(f[2].Substring(0,f[2].Length-1),f[2],role);
                        }
                    }
                }
            }
            foreach(string item in new[]{"掘金者=Prospect","掘金=Prospect","剑齿虎=Sabre","埃拉兹=Arazu","咒逐=Anathema","异端=Heretic",
                "戴莫斯=Deimos","戴莫斯级=Deimos","穿梭机=Shuttle","穿梭=Shuttle","太空舱=Capsule","Pod=Capsule","Interceptor=Interceptor",
                "Shuttle=Shuttle","VNI=Vexor Navy Issue","SFI=Stabber Fleet Issue","ONI=Omen Navy Issue","ENI=Exequror Navy Issue",
                "HFI=Hurricane Fleet Issue","CNI=Caracal Navy Issue","Falcons=Falcon","Sabres=Sabre","伊什塔=Ishtar"}){
                var pair=item.Split('=');aliases[pair[0]]=pair[1];
            }
            foreach(string term in new[]{"隐形特勤舰","隐形特勤","隐秘特勤舰","隐秘特勤","隐特","covops","cov ops","cov-ops","covert ops","covert ops frigate"})
                Scout(term,"隐形特勤舰","隐形特勤舰");
            foreach(string term in new[]{"隐轰","隐形轰炸舰","隐形轰炸机","隐形轰炸","stealth bomber","stealth bombers","bomber","bombers"})
                Scout(term,"隐轰","隐轰");
            var sorted=aliases.Keys.OrderByDescending(k=>k.Length).ToList();
            string clues=String.Join("|",sorted.Where(k=>scoutHulls.ContainsKey(aliases[k])).Select(Regex.Escape));
            negatedHull=new Regex(@"(?:不是|没有|并非|未见|无|非|(?<![a-z])(?:not|no|without)\s+(?:(?:a|an|any)\s+)?)\s*(?:"+clues+@")(?![a-z0-9])",Flags);
            var options=sorted.Select(k=>
                k[0]<128?@"(?<![a-z0-9'.-])"+Regex.Escape(k)+@"(?![a-z0-9'.-])":Regex.Escape(k));
            pattern=new Regex("(?:"+String.Join("|",options)+")",Flags);
        }
        public static string Name(long id)
        {
            string[] row;return table.TryGetValue(id,out row)?row[1]:null;
        }
        public static string Description(long id)
        {
            string[] row;return table.TryGetValue(id,out row)?row[2]+" · "+row[3]:"";
        }
        public static string Read(string text,Signal e)
        {
            text=negatedHull.Replace(denied.Replace(text,"|"),"|");
            bool flagged=drop.IsMatch(text),probe=probes.IsMatch(text);
            text=probes.Replace(drop.Replace(text,"|"),"|");
            var found=new List<string>();
            text=pattern.Replace(text,m=>{
                string s=aliases[m.Value];
                if(!found.Contains(s))found.Add(s);
                return "|";
            });
            e.HighValue=!e.Local && found.Any(valuable.Contains);
            e.Hull=String.Join(" / ",found.Take(3));
            bool prospect=found.Contains("Prospect")||found.Contains("掘金者级");
            var clues=found.Where(scoutHulls.ContainsKey).Select(h=>scoutHulls[h]).Distinct();
            e.WatchReason=String.Join(" · ",new[]{flagged?"隐投报点":"",prospect?"掘金者":"",probe?"作战探针":""}.Where(a=>a!="").Concat(clues));
            return text;
        }
    }
}
