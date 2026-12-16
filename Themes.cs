using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    sealed class FontOption
    {
        public readonly string Id,Name,Description,Resource,FamilyName,Fallback;
        public FontOption(string id,string name,string desc,string resource,string familyName,string fallback)
        {
            Id=id;Name=name;Description=desc;Resource=resource;FamilyName=familyName;Fallback=fallback;
        }
    }

    sealed class ThemePalette
    {
        public readonly string Id,Name,Description;
        public readonly bool Light,Cute;
        public readonly string Canvas,Rail,Card,Raised,Active,Well;
        public readonly string Line,SubtleLine,Divider;
        public readonly string Text,Dim,Sub;
        public readonly string Accent,AccentSoft,PrimaryBg,PrimaryFg;
        public readonly string ChartSky,StarDust,StarDim,GateLine;
        public ThemePalette(string id,string name,string desc,bool light,bool cute,
            string canvas,string rail,string card,string raised,string active,string well,
            string line,string subtleLine,string divider,
            string text,string dim,string sub,
            string accent,string accentSoft,string primaryBg,string primaryFg,
            string chartSky,string starDust,string starDim,string gateLine)
        {
            Id=id;Name=name;Description=desc;Light=light;Cute=cute;
            Canvas=canvas;Rail=rail;Card=card;Raised=raised;Active=active;Well=well;
            Line=line;SubtleLine=subtleLine;Divider=divider;
            Text=text;Dim=dim;Sub=sub;
            Accent=accent;AccentSoft=accentSoft;PrimaryBg=primaryBg;PrimaryFg=primaryFg;
            ChartSky=chartSky;StarDust=starDust;StarDim=starDim;GateLine=gateLine;
        }
    }

    static class Themes
    {
        public const string DefaultUiFont="Microsoft YaHei UI";
        public const string DefaultMapFont="Segoe UI Semibold";

        public static readonly FontOption[] Fonts={
            new FontOption("default","默认雅黑","清晰高对比默认字体",null,DefaultUiFont,DefaultUiFont),
            new FontOption("marker","霞鹜漫黑","日系漫画圆润可爱体（内置中文字库，小字清晰）","LXGWMarkerGothic.ttf","LXGW Marker Gothic","Microsoft YaHei UI"),
            new FontOption("kuaile","站酷快乐体","Q 弹泡泡卡通萌体（内置中文字库）","ZCOOLKuaiLe.ttf","ZCOOL KuaiLe","Microsoft YaHei UI"),
            new FontOption("comic","圆润手绘英数","Comic Sans 圆体英文数字 + 清晰雅黑中文",null,"Comic Sans MS, Microsoft YaHei UI",DefaultUiFont)
        };

        public static string FontId="default";
        public static bool CuteFont {get{return FontId!="default";}}

        static readonly Dictionary<string,FontFamily> fontCache=new Dictionary<string,FontFamily>(StringComparer.OrdinalIgnoreCase);

        static string EnsureEmbeddedFont(string id,string resourceName)
        {
            // Dedicated subfolder per font prevents WPF's per-directory FontCollection cache from hiding fonts extracted later.
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalWatch","fonts",id);
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,resourceName);
            if(!File.Exists(file) || new FileInfo(file).Length<1024){
                using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                if(src!=null){
                    string tmp=file+".tmp";
                    using(var dst=File.Create(tmp))src.CopyTo(dst);
                    try{if(File.Exists(file))File.Delete(file);File.Move(tmp,file);}catch{try{File.Delete(tmp);}catch{}}
                }
            }
            return dir;
        }

        public static FontOption FindFont(string id)
        {
            return Fonts.FirstOrDefault(f=>String.Equals(f.Id,id,StringComparison.OrdinalIgnoreCase))??Fonts[0];
        }

        public static FontFamily ResolveFontFamily(string id)
        {
            var opt=FindFont(id);
            FontFamily cached;
            if(fontCache.TryGetValue(opt.Id,out cached))return cached;
            FontFamily family=null;
            if(!String.IsNullOrEmpty(opt.Resource)){
                try{
                    string dir=EnsureEmbeddedFont(opt.Id,opt.Resource);
                    string uriDir=dir.EndsWith("\\")?dir:dir+"\\";
                    family=new FontFamily(new Uri(uriDir,UriKind.Absolute),"./#"+opt.FamilyName+", "+opt.Fallback);
                }catch{family=null;}
            }
            if(family==null)family=new FontFamily(opt.FamilyName);
            fontCache[opt.Id]=family;
            return family;
        }

        public static FontFamily ActiveUiFontFamily {get{return ResolveFontFamily(FontId);}}
        public static Typeface ActiveMapTypeface
        {
            get{
                if(FontId=="default")return new Typeface(DefaultMapFont);
                return new Typeface(ActiveUiFontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            }
        }
        public static Typeface ActiveUiTypeface
        {
            get{return new Typeface(ActiveUiFontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);}
        }

        public static readonly ThemePalette[] All={
            // Base dark themes (retained)
            new ThemePalette("carbon","碳黑极简","纯黑高对比现代极简风格（默认）",false,false,
                "#09090B","#0D0D10","#111114","#18181C","#27272F","#0D0D10",
                "#3F3F46","#27272A","#18181C",
                "#FAFAFA","#A1A1AA","#D4D4D8",
                "#38BDF8","#7DD3FC","#F4F4F5","#09090B",
                "#09090B","#52525B","#27272A","#34506B"),
            new ThemePalette("graphite","深灰石墨","中性深灰主色护眼工作站风格",false,false,
                "#16181D","#1C1F26","#21252D","#2A2F3A","#363D4B","#1A1D24",
                "#4B5563","#323846","#2A2F3B",
                "#F3F4F6","#9CA3AF","#D1D5DB",
                "#60A5FA","#93C5FD","#E5E7EB","#111827",
                "#14161B","#5B6472","#2E3440","#4B637E"),
            // Distinct dark themes (redesigned with wide hue separation)
            new ThemePalette("teal","深海青碧","深邃墨青海域 + 翡翠青高对比暗色",false,false,
                "#041216","#061A20","#092128","#0F2F38","#164450","#06171C",
                "#225968","#143B46","#0D2B34",
                "#ECFEFF","#87BFC9","#CFFAFE",
                "#2DD4BF","#5EEAD4","#2DD4BF","#042320",
                "#041115","#2D6A75","#12353E","#2A6878"),
            new ThemePalette("berry","草莓可可","温润巧克力可可棕 + 奶油草莓粉暗调可爱",false,true,
                "#1B1216","#22161C","#291A21","#37232C","#4D303D","#1E1419",
                "#704659","#472C39","#34202A",
                "#FFF1F5","#D1A8B8","#F8D5E1",
                "#FF6FA5","#FDA4AF","#FF6FA5","#240B14",
                "#180F13","#7A4B60","#3D2430","#78495E"),
            new ThemePalette("ribbon","星纱丝带","深邃午夜海蓝 + 天蓝粉樱双色霓光特别暗色",false,true,
                "#0A1324","#0E192E","#122038","#1A2C4A","#2B3A63","#0C1628",
                "#3E5B8C","#24385C","#192945",
                "#F8FAFC","#9AB4D6","#DBEAFE",
                "#38BDF8","#F9A8D4","#F472B6","#170B1A",
                "#08101F","#E88BB8","#27446E","#4D7CB8"),
            // High-contrast light themes (all WCAG AA/AAA calibrated)
            new ThemePalette("mist","雾灰雅白","低饱和柔和冷灰白，克制护眼高可读亮色",true,false,
                "#E8ECEF","#DFE4E9","#F8FAFB","#E5EAEF","#CFD8E2","#DCE2E8",
                "#94A3B8","#CBD5E1","#D8E0E8",
                "#111827","#475569","#1F2937",
                "#1D4ED8","#1E40AF","#1E3A5F","#FFFFFF",
                "#E6EBF0","#64748B","#B0BCC8","#64748B"),
            new ThemePalette("azure","蔚蓝晴空","稍高饱和明快晴空蓝，清晰高对比亮色",true,false,
                "#DCEBFB","#CEE2F8","#FFFFFF","#D8ECFE","#B4D9FC","#D3E7FA",
                "#60A5FA","#93C5FD","#BFDBFE",
                "#091A33","#334E6F","#163254",
                "#0284C7","#0369A1","#0284C7","#FFFFFF",
                "#DDECFB","#3B82F6","#93C5FD","#3B82F6"),
            new ThemePalette("hdrlight","柔光暖灰 (HDR)","中明度零纯白峰值，HDR 显示器高对比护眼亮色",true,false,
                "#CFCBC4","#C3BFB7","#DDDAD3","#CFCBC3","#BCB7AE","#C7C3BB",
                "#857F75","#A6A198","#B5B0A7",
                "#111111","#37342F","#1F1D1A",
                "#0F5D73","#0B4B5E","#184B5C","#F2EFEA",
                "#CCC8C0","#5E5951","#9A948A","#5A6872"),
            new ThemePalette("sakura","蜜桃奶芙","暖粉奶芙甜美高可读亮调可爱配色",true,true,
                "#F9E6EE","#F4D8E4","#FFF9FB","#F8DFEA","#F3C2D8","#F3DCE6",
                "#D888AC","#EAB8CE","#F2D0DF",
                "#2B101E","#6B3550","#421B30",
                "#BE185D","#9D174D","#BE185D","#FFFFFF",
                "#F8E6EE","#C96A96","#E2B0C7","#B5658C"),
            new ThemePalette("cotton","棉花糖云","轻盈云白 + 天蓝粉霞双色特别高可读亮色",true,true,
                "#E6F2FC","#F9E5F0","#FFFFFF","#DCF0FD","#F7CCE2","#EDEAF8",
                "#74B9EA","#E6B0CA","#D4E6F5",
                "#141C33","#464F6B","#263252",
                "#0284C7","#BE185D","#0284C7","#FFFFFF",
                "#E6F2FC","#D974A6","#8EC4EB","#4D8FC2")
        };

        public static ThemePalette Current=All[0];

        public static ThemePalette Find(string id)
        {
            if(String.Equals(id,"paper",StringComparison.OrdinalIgnoreCase))id="azure";
            else if(String.Equals(id,"sand",StringComparison.OrdinalIgnoreCase))id="hdrlight";
            else if(String.Equals(id,"midnight",StringComparison.OrdinalIgnoreCase))id="ribbon";
            else if(String.Equals(id,"amber",StringComparison.OrdinalIgnoreCase))id="carbon";
            return All.FirstOrDefault(t=>String.Equals(t.Id,id,StringComparison.OrdinalIgnoreCase))??All[0];
        }

        static SolidColorBrush BrushOf(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static void ApplyResources(ResourceDictionary res,ThemePalette p,string fontStyle="default")
        {
            FontId=FindFont(fontStyle).Id;
            if(res==null)return;
            res["UiFont"]=ActiveUiFontFamily;
            res["CanvasBg"]=BrushOf(p.Canvas);
            res["RailBg"]=BrushOf(p.Rail);
            res["CardBg"]=BrushOf(p.Card);
            res["RaisedBg"]=BrushOf(p.Raised);
            res["ActiveBg"]=BrushOf(p.Active);
            res["WellBg"]=BrushOf(p.Well);
            res["LineBrush"]=BrushOf(p.Line);
            res["SubtleLine"]=BrushOf(p.SubtleLine);
            res["DividerBrush"]=BrushOf(p.Divider);
            res["TextBrush"]=BrushOf(p.Text);
            res["Dim"]=BrushOf(p.Dim);
            res["SubText"]=BrushOf(p.Sub);
            res["Accent"]=BrushOf(p.Accent);
            res["AccentSoft"]=BrushOf(p.AccentSoft);
            res["PrimaryBg"]=BrushOf(p.PrimaryBg);
            res["PrimaryFg"]=BrushOf(p.PrimaryFg);
            // Semantic inks calibrated for WCAG AA/AAA contrast on both dark and light themes
            bool l=p.Light;
            res["InkInfo"]=BrushOf(l?"#0369A1":"#7DD3FC");
            res["InkDanger"]=BrushOf(l?"#B91C1C":"#FF8793");
            res["InkWarn"]=BrushOf(l?"#B45309":"#FFB460");
            res["InkGold"]=BrushOf(l?"#92400E":"#FFDA67");
            res["InkSafe"]=BrushOf(l?"#047857":"#6AE6C5");
            res["InkPurple"]=BrushOf(l?"#6D28D9":"#CAA8FF");
            res["InkWatch"]=BrushOf(l?"#A21CAF":"#F098E8");
            res["DangerBg"]=BrushOf(l?"#FEE2E2":"#351C27");
            res["DangerLine"]=BrushOf(l?"#DC2626":"#5A2E3D");
            res["DangerFg"]=BrushOf(l?"#991B1B":"#FFA9B1");
            res["WarnBg"]=BrushOf(l?"#FEF3C7":"#22190F");
            res["WarnLine"]=BrushOf(l?"#D97706":"#4A3620");
            res["WarnFg"]=BrushOf(l?"#92400E":"#FFC386");
            res["SafeBg"]=BrushOf(l?"#DCFCE7":"#14291F");
            res["SafeLine"]=BrushOf(l?"#16A34A":"#244C38");
            res["SafeFg"]=BrushOf(l?"#166534":"#86EFAC");
            res["WatchBg"]=BrushOf(l?"#FAE8FF":"#2A1B2C");
            res["WatchLine"]=BrushOf(l?"#C026D3":"#4A2F4C");
            res["WatchFg"]=BrushOf(l?"#86198F":"#F9B6ED");
        }
    }
}
