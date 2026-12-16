using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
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
        public const string CuteUiFont="Comic Sans MS, YouYuan, LXGW WenKai, KaiTi, Microsoft YaHei UI";
        public const string DefaultMapFont="Segoe UI Semibold";
        public const string CuteMapFont="Comic Sans MS, YouYuan, LXGW WenKai, KaiTi, Microsoft YaHei UI";
        public static bool CuteFont;
        public static FontFamily ActiveUiFontFamily {get{return new FontFamily(CuteFont?CuteUiFont:DefaultUiFont);}}
        public static Typeface ActiveMapTypeface {get{return new Typeface(new FontFamily(CuteFont?CuteMapFont:DefaultMapFont),FontStyles.Normal,CuteFont?FontWeights.Normal:FontWeights.SemiBold,FontStretches.Normal);}}
        public static Typeface ActiveUiTypeface {get{return new Typeface(ActiveUiFontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);}}

        public static readonly ThemePalette[] All={
            new ThemePalette("carbon","碳黑极简","纯黑高对比现代极简风格（默认）",false,false,
                "#09090B","#0D0D10","#111114","#18181C","#27272F","#0D0D10",
                "#3F3F46","#27272A","#18181C",
                "#FAFAFA","#A1A1AA","#D4D4D8",
                "#38BDF8","#7DD3FC","#F4F4F5","#09090B",
                "#09090B","#52525B","#27272A","#34506B"),
            new ThemePalette("teal","深海蓝绿","经典蓝绿战术配色精调版",false,false,
                "#060D15","#08121D","#0C1826","#132436","#1B364F","#08111B",
                "#294763","#1A3046","#132638",
                "#F0F7FF","#8FAAC4","#C8DAEC",
                "#57E2BC","#7CF0D0","#57E2BC","#062019",
                "#060D15","#3B5B78","#1A2E42","#3B6182"),
            new ThemePalette("graphite","深灰石墨","中性深灰主色护眼工作站风格",false,false,
                "#16181D","#1C1F26","#21252D","#2A2F3A","#363D4B","#1A1D24",
                "#4B5563","#323846","#2A2F3B",
                "#F3F4F6","#9CA3AF","#D1D5DB",
                "#60A5FA","#93C5FD","#E5E7EB","#111827",
                "#14161B","#5B6472","#2E3440","#4B637E"),
            new ThemePalette("midnight","午夜紫晶","深空靛紫星图风格",false,false,
                "#0A0914","#0F0E1D","#141326","#1D1B35","#2B284D","#0E0D1B",
                "#433E6E","#2A274A","#1F1D3A",
                "#F5F3FF","#A5A1C6","#D8D4F0",
                "#A78BFA","#C4B5FD","#C4B5FD","#130D24",
                "#0A0914","#564F82","#252242","#4B4A7E"),
            new ThemePalette("amber","工业琥珀","EVE 经典暗金工业控制台风格",false,false,
                "#0D0B09","#13110E","#181512","#221E19","#312A22","#12100D",
                "#4D4337","#302A22","#241F19",
                "#FAF6F0","#B0A494","#DDD3C5",
                "#F59E0B","#FCD34D","#F59E0B","#181104",
                "#0C0A08","#635748","#2D2720","#665643"),
            new ThemePalette("berry","莓果星夜","暗调莓果紫粉软萌可爱夜空配色",false,true,
                "#140F1C","#1A1324","#20172D","#2B203D","#3E2D57","#171122",
                "#5B407A","#38284F","#2A1D3D",
                "#FDF2F8","#B99BC9","#EBD4F5",
                "#FF7EB6","#FBB6CE","#FF7EB6","#220C19",
                "#120D1A","#6E4D8A","#322245","#6B4982"),
            new ThemePalette("ribbon","星纱丝带","暗夜粉蓝霓光丝带特别配色",false,true,
                "#111322","#171628","#191B2E","#23253D","#35284A","#141526",
                "#524B7A","#342B4D","#242640",
                "#FAF7FC","#A8A2C6","#DCE8FA",
                "#5BCEFA","#F5A9B8","#F5A9B8","#141224",
                "#0F111F","#6E5678","#2D3C5C","#5A7EA6"),
            new ThemePalette("mist","晨雾灰蓝","低饱和柔和莫兰迪灰蓝亮色",true,false,
                "#ECF0F4","#E2E8EF","#F6F8FA","#E8EEF4","#D7E2EC","#F1F4F8",
                "#BFCAD6","#D6DFE8","#DDE4EC",
                "#1E293B","#64748B","#475569",
                "#4B7BA3","#3B6991","#365878","#F8FAFC",
                "#E8EDF3","#8FA3B8","#C5D2DF","#5A7894"),
            new ThemePalette("azure","晴空蔚蓝","稍高饱和明快清爽亮色方案",true,false,
                "#EEF6FF","#DCEEFF","#FFFFFF","#E3F1FF","#C2E2FF","#F5FAFF",
                "#93C5FD","#BFDBFE","#DBEAFE",
                "#0C1E3A","#47648A","#1E3A5F",
                "#0284C7","#0369A1","#0284C7","#FFFFFF",
                "#E6F2FF","#60A5FA","#B8D8FA","#0284C7"),
            new ThemePalette("hdrlight","柔光宣纸 (HDR)","低峰值零纯白，HDR 显示器护眼亮色",true,false,
                "#D2D6DC","#C6CCD4","#DCE0E5","#CFD5DC","#BCC6D2","#D6DBE1",
                "#A5B0BC","#B8C1CC","#C0C8D2",
                "#161B22","#4B5563","#2D3748",
                "#1D6F96","#155E75","#1E4E68","#E8EDF2",
                "#CDD3DA","#7E8E9E","#B4BFC9","#3E5F78"),
            new ThemePalette("sakura","樱桃奶昔","软萌樱花粉奶霜可爱配色方案",true,true,
                "#FCEFF5","#F8E1EC","#FFF8FB","#FCE8F1","#F9CEE2","#FDF2F7",
                "#F2B4D1","#F7CFE2","#F9DCE9",
                "#3B1D2E","#8C5773","#5E334B",
                "#EC4899","#DB2777","#E11D74","#FFF5F9",
                "#FAF0F5","#E09EC0","#F2D4E4","#C95B95"),
            new ThemePalette("cotton","棉花糖云","轻盈粉蓝云朵糖果特别亮色",true,true,
                "#F3F8FD","#FBEFF6","#FFFFFF","#EAF5FE","#FCDCEB","#F5F2FB",
                "#A8D8F8","#F6C8DC","#E3EEF9",
                "#26233A","#736F8C","#4B4666",
                "#45B8EE","#E86CA0","#5BCEFA","#182034",
                "#F0F6FC","#E8B3CA","#B6DCF5","#82BBE3")
        };

        public static ThemePalette Current=All[0];

        public static ThemePalette Find(string id)
        {
            if(String.Equals(id,"paper",StringComparison.OrdinalIgnoreCase))id="azure";
            else if(String.Equals(id,"sand",StringComparison.OrdinalIgnoreCase))id="hdrlight";
            return All.FirstOrDefault(t=>String.Equals(t.Id,id,StringComparison.OrdinalIgnoreCase))??All[0];
        }

        static SolidColorBrush BrushOf(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static void ApplyResources(ResourceDictionary res,ThemePalette p,bool cuteFont=false)
        {
            CuteFont=cuteFont;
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
        }
    }
}
