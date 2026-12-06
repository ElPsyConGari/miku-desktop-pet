using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

// Select the same immutable media set for the lifetime of a player session.
internal static class TrialMedia
{
    internal static bool MatchesAvatar(string name)
    {
        return name=="YYB Miku | Desktop Pet" || name=="YYB Miku | Free Desktop Pet";
    }
    static readonly string imported = FindImported();
    internal static readonly string Music = imported == null
        ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../profile/music"))
        : Path.Combine(imported, "music");
    internal static readonly NativeSongs.Song[] Songs = JsonConvert.DeserializeObject<NativeSongs.Song[]>(
        File.ReadAllText(Path.Combine(Music, "playlist.json")));
    internal static readonly string[] Tracks = Songs.Select(song => song.id).ToArray();
    internal static readonly string[] PadTracks = imported == null
        ? new[] {"trial-breeze", "trial-lights"} : new[] {"mikumiku", "senbonzakura"};
    internal static readonly string[] PadNames = PadTracks.Select(id => Songs.First(song => song.id == id).title).ToArray();
    internal static string PianoTitle { get { return imported == null ? "青空练习曲" : "拼凑的断音"; } }
    internal static string Folder(string name) { return Path.Combine(imported ?? Application.streamingAssetsPath, name); }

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
