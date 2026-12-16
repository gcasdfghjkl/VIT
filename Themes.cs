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
        public readonly string Canvas,Rail,Card,Raised,Active,Well;
        public readonly string Line,SubtleLine,Divider;
        public readonly string Text,Dim,Sub;
        public readonly string Accent,AccentSoft,PrimaryBg,PrimaryFg;
        public readonly string ChartSky,StarDust,StarDim,GateLine;
        public ThemePalette(string id,string name,string desc,
            string canvas,string rail,string card,string raised,string active,string well,
            string line,string subtleLine,string divider,
            string text,string dim,string sub,
            string accent,string accentSoft,string primaryBg,string primaryFg,
            string chartSky,string starDust,string starDim,string gateLine)
        {
            Id=id;Name=name;Description=desc;
            Canvas=canvas;Rail=rail;Card=card;Raised=raised;Active=active;Well=well;
            Line=line;SubtleLine=subtleLine;Divider=divider;
            Text=text;Dim=dim;Sub=sub;
            Accent=accent;AccentSoft=accentSoft;PrimaryBg=primaryBg;PrimaryFg=primaryFg;
            ChartSky=chartSky;StarDust=starDust;StarDim=starDim;GateLine=gateLine;
        }
    }

    static class Themes
    {
        public static readonly ThemePalette[] All={
            new ThemePalette("carbon","碳黑极简","纯黑高对比现代极简风格（默认）",
                "#09090B","#0D0D10","#111114","#18181C","#27272F","#0D0D10",
                "#3F3F46","#27272A","#18181C",
                "#FAFAFA","#A1A1AA","#D4D4D8",
                "#38BDF8","#7DD3FC","#F4F4F5","#09090B",
                "#09090B","#52525B","#27272A","#34506B"),
            new ThemePalette("teal","深海蓝绿","经典蓝绿战术配色精调版",
                "#060D15","#08121D","#0C1826","#132436","#1B364F","#08111B",
                "#294763","#1A3046","#132638",
                "#F0F7FF","#8FAAC4","#C8DAEC",
                "#57E2BC","#7CF0D0","#57E2BC","#062019",
                "#060D15","#3B5B78","#1A2E42","#3B6182"),
            new ThemePalette("graphite","深灰石墨","中性深灰主色护眼工作站风格",
                "#16181D","#1C1F26","#21252D","#2A2F3A","#363D4B","#1A1D24",
                "#4B5563","#323846","#2A2F3B",
                "#F3F4F6","#9CA3AF","#D1D5DB",
                "#60A5FA","#93C5FD","#E5E7EB","#111827",
                "#14161B","#5B6472","#2E3440","#4B637E"),
            new ThemePalette("midnight","午夜紫晶","深空靛紫星图风格",
                "#0A0914","#0F0E1D","#141326","#1D1B35","#2B284D","#0E0D1B",
                "#433E6E","#2A274A","#1F1D3A",
                "#F5F3FF","#A5A1C6","#D8D4F0",
                "#A78BFA","#C4B5FD","#C4B5FD","#130D24",
                "#0A0914","#564F82","#252242","#4B4A7E"),
            new ThemePalette("amber","工业琥珀","EVE 经典暗金工业控制台风格",
                "#0D0B09","#13110E","#181512","#221E19","#312A22","#12100D",
                "#4D4337","#302A22","#241F19",
                "#FAF6F0","#B0A494","#DDD3C5",
                "#F59E0B","#FCD34D","#F59E0B","#181104",
                "#0C0A08","#635748","#2D2720","#665643")
        };

        public static ThemePalette Current=All[0];

        public static ThemePalette Find(string id)
        {
            return All.FirstOrDefault(t=>String.Equals(t.Id,id,StringComparison.OrdinalIgnoreCase))??All[0];
        }

        static SolidColorBrush BrushOf(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static void ApplyResources(ResourceDictionary res,ThemePalette p)
        {
            if(res==null)return;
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
