using System;
using System.Collections.Generic;

namespace LocalWatch
{
    internal static class Notable
    {
        // Public character names only. These historical notes do not indicate current activity.
        static readonly Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // https://www.eveonline.com/news/view/community-spotlight-chribba
            { "Chribba", "以采矿无畏舰 Veldnaught 闻名" },
            // https://www.eveonline.com/news/view/gm-week-returns
            { "Mike Azariah", "新手赠船计划 Magic School Bus 发起人" },
            // https://www.eveonline.com/news/view/player-presenters-at-fanfest-2023
            { "Max Singularity", "社区昵称“太空教皇”" },
            // https://www.eveonline.com/news/view/community-beat-for-4-march
            { "Steve Ronuken", "Fuzzwork 工业工具开发者" },
            // https://www.eveonline.com/news/view/fanfest-2017-day-1-in-review
            { "Suitonia", "第 12 届 CSM 玩家代表" },
            { "Aryth", "第 12 届 CSM 玩家代表" },
            // https://www.eveonline.com/news/view/eve-online-partnership-program-updates
            // https://forums.eveonline.com/t/arc-large-and-heavily-damaged-drifter-fleet-encountered-in-hive-complex/57796/455
            { "Bjornson Thellere", "PvP 主播 BjornBee，公开舰队指挥" },
            { "Corvus Onzo", "EVE 合作计划 PvP 主播" }
        };

        internal static string Find(string name)
        {
            string note;
            return name != null && Notes.TryGetValue(name, out note) ? note : String.Empty;
        }
    }
}
