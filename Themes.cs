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
        public readonly string Info,Success,Warning,Danger,Covert,Gold,Focus;
        public readonly string MapNode,MapRing,OverlayDanger,OverlaySafe,InputBg,ButtonBg,ButtonHover,Scrollbar;
        public ThemePalette(string id,string name,string desc,bool light,bool cute,
            string canvas,string rail,string card,string raised,string active,string well,
            string line,string subtleLine,string divider,
            string text,string dim,string sub,
            string accent,string accentSoft,string primaryBg,string primaryFg,
            string chartSky,string starDust,string starDim,string gateLine,
            string info=null,string success=null,string warning=null,string danger=null,string covert=null,string gold=null,
            string mapNode=null,string mapRing=null,string overlayDanger=null,string overlaySafe=null)
        {
            Id=id;Name=name;Description=desc;Light=light;Cute=cute;
            Canvas=canvas;Rail=rail;Card=card;Raised=raised;Active=active;Well=well;
            Line=line;SubtleLine=subtleLine;Divider=divider;
            Text=text;Dim=dim;Sub=sub;
            Accent=accent;AccentSoft=accentSoft;PrimaryBg=primaryBg;PrimaryFg=primaryFg;
            ChartSky=chartSky;StarDust=starDust;StarDim=starDim;GateLine=gateLine;
            Info=info??(light?"#0369A1":"#7DD3FC");Success=success??(light?"#047857":"#6AE6C5");
            Warning=warning??(light?"#B45309":"#FFB460");Danger=danger??(light?"#B91C1C":"#FF8793");
            Covert=covert??(light?"#6D28D9":"#CAA8FF");Gold=gold??(light?"#92400E":"#FFDA67");
            Focus=accent;MapNode=mapNode??sub;MapRing=mapRing??line;
            OverlayDanger=overlayDanger??(light?"#FEE2E2":"#351C27");OverlaySafe=overlaySafe??(light?"#DCFCE7":"#14291F");
            InputBg=well;ButtonBg=raised;ButtonHover=active;Scrollbar=line;
        }
    }

    static class Themes
    {
        public const string DefaultId="midnight-cyan";
        public const string DefaultUiFont="Microsoft YaHei UI";
        public const string DefaultMapFont="Segoe UI Semibold";

        public static readonly FontOption[] Fonts={
            new FontOption("default","默认雅黑","雅黑界面 + 星图常规英数（Segoe UI Semibold）",null,DefaultUiFont,DefaultUiFont),
            new FontOption("cute","手绘可爱体","圆润英文 + 幼圆/楷体（Windows 原生微调，清晰不发虚）",null,"Comic Sans MS, YouYuan, KaiTi, Microsoft YaHei UI",DefaultUiFont),
            new FontOption("soft","轻柔等线体","常规英数（Segoe UI）+ 等线中文",null,"Segoe UI, DengXian, Microsoft YaHei UI",DefaultUiFont),
            new FontOption("comic","圆体英数","Comic Sans 圆体英文数字 + 锐利雅黑中文",null,"Comic Sans MS, Microsoft YaHei UI",DefaultUiFont)
        };

        public static string FontId="default";
        public static bool CuteFont {get{return FontId!="default";}}

        static readonly Dictionary<string,FontFamily> fontCache=new Dictionary<string,FontFamily>(StringComparer.OrdinalIgnoreCase);

        public static FontOption FindFont(string id)
        {
            if(String.Equals(id,"marker",StringComparison.OrdinalIgnoreCase) || String.Equals(id,"kuaile",StringComparison.OrdinalIgnoreCase))id="cute";
            return Fonts.FirstOrDefault(f=>String.Equals(f.Id,id,StringComparison.OrdinalIgnoreCase))??Fonts[0];
        }

        public static FontFamily ResolveFontFamily(string id)
        {
            var opt=FindFont(id);
            FontFamily cached;
            if(fontCache.TryGetValue(opt.Id,out cached))return cached;
            var family=new FontFamily(opt.FamilyName);
            fontCache[opt.Id]=family;
            return family;
        }

        public static FontFamily ActiveUiFontFamily {get{return ResolveFontFamily(FontId);}}
        static readonly Typeface defaultMapFace=new Typeface(DefaultMapFont);
        static readonly Dictionary<string,Typeface> faces=new Dictionary<string,Typeface>();
        public static Typeface ActiveMapTypeface
        {
            get{return FontId=="default"?defaultMapFace:ActiveUiTypeface;}
        }
        public static Typeface ActiveUiTypeface
        {
            get{
                Typeface face;
                if(!faces.TryGetValue(FontId,out face))faces[FontId]=face=new Typeface(ActiveUiFontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
                return face;
            }
        }

        public static readonly ThemePalette[] All={
            new ThemePalette("midnight-cyan","Midnight Cyan","深夜蓝面板与青绿色强调（默认）",false,false,
                "#080F1C","#0B1423","#101D2E","#16263B","#1C3D50","#0A1525",
                "#334A63","#22354B","#192B40",
                "#EDF5FF","#91A7C1","#BDCEE2",
                "#39D5CF","#83EAE4","#39D5CF","#052329",
                "#070F1D","#547590","#253B54","#3C647F",
                info:"#7DD3FC",success:"#6AE6C5",warning:"#FFC078",danger:"#FF937D",covert:"#C5A3FF",gold:"#FFDA78",
                mapNode:"#BDCEE2",mapRing:"#365977",overlayDanger:"#35202B",overlaySafe:"#102F2C"),
            new ThemePalette("carbon-amber","Carbon Amber","炭黑面板、琥珀强调与暖金重点",false,false,
                "#10100F","#151412","#1D1B18","#27231D","#443725","#15130F",
                "#5D503D","#393229","#2E2821",
                "#FFF6E8","#B8A994","#DED0B9",
                "#F2B85B","#FFD797","#F2B85B","#241807",
                "#100F0C","#877251","#393126","#79603D",
                info:"#9ACDE6",success:"#A3D7AE",warning:"#FFC978",danger:"#EF9A94",covert:"#D4B5E9",gold:"#FFE09A",
                mapNode:"#DED0B9",mapRing:"#6A5539",overlayDanger:"#382321",overlaySafe:"#233126"),
            new ThemePalette("arctic-blue","Arctic Blue","冷灰蓝面板与冰蓝强调",false,false,
                "#111C2A","#162232","#1C2D40","#263B50","#35546E","#142234",
                "#57738F","#354C65","#2B4057",
                "#F5FAFF","#A8BFD5","#D0DFED",
                "#8DD8FF","#B9E9FF","#8DD8FF","#10283A",
                "#101D2D","#7498B5","#354F69","#5B829E",
                info:"#A6E2FF",success:"#8FE3CD",warning:"#FFD18A",danger:"#FFABA8",covert:"#D3B6FF",gold:"#FFE59C",
                mapNode:"#D0DFED",mapRing:"#547A9A",overlayDanger:"#3D2C3D",overlaySafe:"#1D3A3E"),
            new ThemePalette("deep-space-violet","Deep Space Violet","深蓝紫面板、青紫强调与粉紫隐投",false,false,
                "#100D21","#17132B","#201A36","#2B2445","#433664","#151127",
                "#5C4E7D","#3B3157","#2D2543",
                "#F5F0FF","#B3A5CC","#D5C7E9",
                "#ADABFF","#D0CEFF","#ADABFF","#20183C",
                "#0E0B1E","#7A669D","#392D55","#69578D",
                info:"#9CDAFF",success:"#98E3CC",warning:"#FFD08A",danger:"#FFAF7F",covert:"#EDA9F5",gold:"#FFE099",
                mapNode:"#D5C7E9",mapRing:"#645084",overlayDanger:"#402339",overlaySafe:"#203339"),
            new ThemePalette("high-contrast","High Contrast","深黑背景、白色文字与明亮黄红警示",false,false,
                "#000000","#080808","#101010","#1C1C1C","#003E50","#000000",
                "#9FAFBB","#647580","#52636F",
                "#FFFFFF","#C4D0D8","#E4EDF3",
                "#52F0FF","#BAFAFF","#52F0FF","#00161C",
                "#000000","#8A9FAE","#52636F","#A6C7DC",
                info:"#52F0FF",success:"#83FFAD",warning:"#FFFF5C",danger:"#FF8C8C",covert:"#F0B0FF",gold:"#FFE76B",
                mapNode:"#FFFFFF",mapRing:"#8FAFC6",overlayDanger:"#430C0C",overlaySafe:"#00351A"),
            // Base dark themes (retained)
            new ThemePalette("carbon","碳黑极简","纯黑高对比现代极简风格",false,false,
                "#09090B","#0D0D10","#111114","#18181C","#27272F","#0D0D10",
                "#3F3F46","#27272A","#18181C",
                "#FAFAFA","#A1A1AA","#D4D4D8",
                "#38BDF8","#7DD3FC","#F4F4F5","#09090B",
                "#080F1D","#52525B","#27272A","#34506B"),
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
            return All.FirstOrDefault(t=>String.Equals(t.Id,id,StringComparison.OrdinalIgnoreCase) ||
                String.Equals(t.Name,id,StringComparison.OrdinalIgnoreCase))??All[0];
        }

        static SolidColorBrush BrushOf(string hex)
        {
            return (SolidColorBrush)UI.Ink(hex);
        }

        public static void ApplyResources(ResourceDictionary res,ThemePalette p,string fontStyle="default")
        {
            p=p??Find(DefaultId);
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
            // Existing palettes retain their light/dark semantic inks through constructor defaults.
            bool l=p.Light;
            res["InkInfo"]=BrushOf(p.Info);
            res["InkDanger"]=BrushOf(p.Danger);
            res["InkWarn"]=BrushOf(p.Warning);
            res["InkGold"]=BrushOf(p.Gold);
            res["InkSafe"]=BrushOf(p.Success);
            res["InkPurple"]=BrushOf(p.Covert);
            res["InkWatch"]=BrushOf(l?"#A21CAF":"#F098E8");
            bool contrast=String.Equals(p.Id,"high-contrast",StringComparison.OrdinalIgnoreCase);
            res["DangerBg"]=BrushOf(p.OverlayDanger);
            res["DangerLine"]=BrushOf(contrast?p.Danger:l?"#DC2626":"#5A2E3D");
            res["DangerFg"]=BrushOf(contrast?p.Danger:l?"#991B1B":p.Danger);
            res["WarnBg"]=BrushOf(l?"#FEF3C7":"#22190F");
            res["WarnLine"]=BrushOf(contrast?p.Warning:l?"#D97706":"#4A3620");
            res["WarnFg"]=BrushOf(contrast?p.Warning:l?"#92400E":p.Warning);
            res["SafeBg"]=BrushOf(p.OverlaySafe);
            res["SafeLine"]=BrushOf(contrast?p.Success:l?"#16A34A":"#244C38");
            res["SafeFg"]=BrushOf(l?"#166534":"#86EFAC");
            res["WatchBg"]=BrushOf(l?"#FAE8FF":"#2A1B2C");
            res["WatchLine"]=BrushOf(contrast?p.Covert:l?"#C026D3":"#4A2F4C");
            res["WatchFg"]=BrushOf(p.Covert);
            // Runtime semantic entries preserve the embedded XAML key contract.
            res["AppBg"]=res["CanvasBg"];
            res["Surface"]=res["CardBg"];
            res["SurfaceRaised"]=res["RaisedBg"];
            res["SurfaceInset"]=res["WellBg"];
            res["Border"]=res["SubtleLine"];
            res["BorderStrong"]=res["LineBrush"];
            res["Text"]=res["TextBrush"];
            res["TextMuted"]=res["SubText"];
            res["TextDim"]=res["Dim"];
            res["Info"]=res["InkInfo"];
            res["Success"]=res["InkSafe"];
            res["Warning"]=res["InkWarn"];
            res["Danger"]=res["InkDanger"];
            res["Covert"]=res["InkPurple"];
            res["Gold"]=res["InkGold"];
            res["Focus"]=BrushOf(p.Focus);
            res["MapNode"]=BrushOf(p.MapNode);
            res["MapGate"]=BrushOf(p.GateLine);
            res["MapRing"]=BrushOf(p.MapRing);
            res["OverlayDanger"]=res["DangerBg"];
            res["OverlaySafe"]=res["SafeBg"];
            res["InputBg"]=BrushOf(p.InputBg);
            res["ButtonBg"]=BrushOf(p.ButtonBg);
            res["ButtonHover"]=BrushOf(p.ButtonHover);
            res["Scrollbar"]=BrushOf(p.Scrollbar);
        }
    }
}
