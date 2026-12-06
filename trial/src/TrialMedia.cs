using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;
using CustomDancePlayer;

// Select the same immutable media set for the lifetime of a player session.
internal static class TrialMedia
{
    internal static bool MatchesAvatar(string name)
    {
        return name=="YYB Miku | Desktop Pet" || name=="YYB Miku | Free Desktop Pet";
    }
    static readonly string builtInProfile = Path.GetFullPath(Path.Combine(Application.dataPath,"../../profile"));
    static readonly string imported = File.Exists(Path.Combine(builtInProfile,"builtin-five")) ? null : FindImported();
    internal static readonly string Music = imported == null
        ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../profile/music"))
        : Path.Combine(imported, "music");
    internal static readonly NativeSongs.Song[] Songs = JsonConvert.DeserializeObject<NativeSongs.Song[]>(
        File.ReadAllText(Path.Combine(Music, "playlist.json")));
    internal static readonly string[] Tracks = Songs.Select(song => song.id).ToArray();
    internal static readonly bool HasPack = Tracks.Length>0;
    internal static readonly string[] PadTracks = HasPack ? new[] {"mikumiku", "senbonzakura"} : new string[0];
    internal static readonly string[] PadNames = PadTracks.Select(id => Songs.First(song => song.id == id).title).ToArray();
    internal static string PianoTitle { get { return HasPack ? "拼凑的断音" : "自由弹奏"; } }
    internal static string Folder(string name) { return Path.Combine(imported ?? Application.streamingAssetsPath, name); }
    internal static void ShowLibraryHint(AvatarDanceHandler owner,int entries)
    {
        if(!owner.contentObject || !owner.contentObject.parent)return;
        var viewport=owner.contentObject.parent;
        var existing=viewport.Find("Miku empty playlist");
        bool empty=!HasPack && entries==0;
        if(existing){existing.gameObject.SetActive(empty);return;}
        if(!empty)return;
        var hint=new GameObject("Miku empty playlist",typeof(RectTransform),typeof(Text));
        var rect=(RectTransform)hint.transform;rect.SetParent(viewport,false);
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(10,0);rect.offsetMax=new Vector2(-10,0);
        var label=hint.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize=19;label.color=Color.white;label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;
        label.text="歌单还空着\n退出桌宠，用「导入曲包」添加五首曲包。";
    }

    static string FindImported()
    {
        string storage = Application.persistentDataPath;
        string pointer = Path.Combine(storage, "active-music.txt");
        if (!File.Exists(pointer)) return null;
        string id = File.ReadAllText(pointer).Trim();
        if (id.Length != 64 || id.Any(c => !"0123456789abcdef".Contains(c))) return null;
        string dir = Path.Combine(storage, "packs", id);
        return File.Exists(Path.Combine(dir, "music", "playlist.json")) ? dir : null;
    }
}
