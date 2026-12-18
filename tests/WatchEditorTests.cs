using System;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    partial class Tests
    {
        static void WatchEditorChecks()
        {
            Check(Settings.Parse("{}").Favorites.Count==0 && Settings.Parse("{\"Favorites\":null}").Favorites.Count==0,
                "legacy and null favorite lists start empty");
            var settings=Settings.Parse(@"{""Favorites"":{"" Pilot One "":"" 000123 "",""PILOT ONE"":"""",""Pilot Two"":""12x"",""   "":""1"",""bad/name"":""3"",""其他角色"":null}}");
            Check(settings.Favorites.Count==3 && settings.Favorites["pilot one"]=="123" && settings.Favorites["Pilot Two"]=="" && settings.Favorites["其他角色"]=="",
                "favorite keys trimmed and folded; invalid IDs keep the pilot name");
            Check(Settings.FavoriteName(new string('a',38))=="" && Settings.FavoriteName("One\nTwo")=="" && Settings.FavoriteId("-1")=="",
                "favorite format rejects oversized names, multi-line input and signed IDs");

            const string response=@"[{""id"":123,""category"":""character"",""name"":""Pilot One""},{""id"":345,""category"":""corporation"",""name"":""Not A Pilot""},{""id"":456,""category"":""character"",""name"":""Pilot Four""}]";
            Check(EsiLocation.ParseCharacterName(response,456)=="Pilot Four" && EsiLocation.ParseCharacterName(response,345)=="" && EsiLocation.ParseCharacterName(response,567)=="",
                "favorite lookup requires both character category and exact numeric ID");
            int requests=0;
            Func<long,Task<string>> resolve=id=>{requests++;return Task.FromResult(EsiLocation.ParseCharacterName(response,id));};
            var draft=new FavoriteDraft(settings);
            Func<string,string> add=text=>draft.Add(text,resolve).GetAwaiter().GetResult();
            Check(add("  O'Neil-3  ")=="O'Neil-3" && draft.Entries["o'neil-3"]=="" && requests==0,"complete names are added offline");
            Check(add("Pilot ONE")=="" && add("000123")=="" && requests==0 && draft.Entries["Pilot One"]=="123",
                "duplicate name or ID does not overwrite an existing favorite");
            Check(add("\uFEFF00456")=="Pilot Four" && draft.Entries["pilot four"]=="456" && requests==1,"numeric favorite resolves and stores canonical ID");
            Check(draft.Add("789",id=>Task.FromResult("PILOT ONE")).GetAwaiter().GetResult()=="" && draft.Entries["Pilot One"]=="123",
                "duplicate resolved name leaves the previous ID unchanged");
            foreach(string input in new[]{"","0","999999999999999999999999999","!","345"}){
                bool rejected=false;
                try{add(input);}catch(ArgumentException){rejected=true;}
                Check(rejected && draft.Entries.Count==5,"invalid or non-character favorite leaves list unchanged: "+input);
            }
            Check(requests==2,"only valid nonduplicate numeric IDs require ESI");
            draft.Entries.Remove("pilot one");
            Check(settings.Favorites.Count==3 && settings.Favorites.ContainsKey("Pilot One") && !settings.Favorites.ContainsKey("Pilot Four"),
                "discarding a draft preserves additions and removals in the original settings");
            settings.Favorites=draft.Entries;
            var saved=Settings.Parse(new JavaScriptSerializer().Serialize(settings));
            Check(!saved.Favorites.ContainsKey("Pilot One") && saved.Favorites["PILOT FOUR"]=="456" && saved.Favorites["O'Neil-3"]=="",
                "saved favorites round trip with and without IDs");
        }
    }
}
