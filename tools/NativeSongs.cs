using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CustomDancePlayer;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

public static class NativeSongs
{
    public sealed class Song
    {
        public string id { get; set; }
        public string title { get; set; }
        public string artist { get; set; }
    }

    static readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>(StringComparer.Ordinal);
    static Song[] catalog;
    static AvatarDanceHandler player;
    static bool loading;
    static string DirectoryPath { get { return Path.GetFullPath(Path.Combine(Application.dataPath,"../../profile/music")); } }
    static string Key(string stable)
    {
        return !string.IsNullOrEmpty(stable) && stable.StartsWith("yyb:",StringComparison.Ordinal) ? stable.Substring(4) : null;
    }
    public static bool IsSongButton(Xamin.Button button)
    {
        return button && button.id=="dances" && clips.Count>0;
    }
    public static bool IsLocal(string stable) { return Key(stable)!=null; }
    public static bool PlayerBusy {get{return player && player.IsPlaying;}}
    public static void StopForAction()
    {
        if(player && player.IsPlaying && player.stopButton)player.stopButton.onClick.Invoke();
    }
    public static AudioClip AudioFor(string stable)
    {
        string id=Key(stable);
        AudioClip clip;
        if(id==null || !clips.TryGetValue(id,out clip)) return null;
        if(clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
        return clip;
    }

    public static bool ReleaseAudio(AudioClip clip)
    {
        // Runtime-decoded music has no import asset to reload after Unity frees its backing data.
        if(clip && clip.name.StartsWith("YYB song/",StringComparison.Ordinal)) return true;
        return clip && clip.UnloadAudioData();
    }

    public static void Prepare(MonoBehaviour host)
    {
        if(loading || catalog!=null) return;
        string path=Path.Combine(DirectoryPath,"playlist.json");
        if(!File.Exists(path))return;
        try {catalog=JsonConvert.DeserializeObject<Song[]>(File.ReadAllText(path));}
        catch(Exception ex) {Debug.LogWarning("[YYB songs] "+ex.Message);return;}
        if(catalog!=null){loading=true;host.StartCoroutine(Load());}
    }

    static IEnumerator Load()
    {
        foreach(var song in catalog)
        {
            if(song==null || string.IsNullOrEmpty(song.id) || Path.GetFileName(song.id)!=song.id) continue;
            string path=Path.Combine(DirectoryPath,"native",song.id+".ogg");
            if(!File.Exists(path))continue;
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS))
            {
                yield return request.SendWebRequest();
                if(request.result!=UnityWebRequest.Result.Success){Debug.LogWarning("[YYB songs] "+song.id+" "+request.error);continue;}
                var clip=DownloadHandlerAudioClip.GetContent(request);
                if(clip && clip.length>0){
                    clip.name="YYB song/"+song.id; clips[song.id]=clip;
                }
            }
        }
        loading=false;
        Debug.Log("[YYB songs] native audio ready "+clips.Count);
        if(player && !player.IsPlaying) player.RescanMods();
    }

    // The native list owns selection, search, transport and mods. Entries share its existing private record type.
    public static void AddToMenu(AvatarDanceHandler host,IList entries,IDictionary byTitle)
    {
        player=host;
        if(catalog==null)Prepare(host);
        if(catalog==null || loading) return;
        var type=typeof(AvatarDanceHandler).GetNestedType("DanceEntry",BindingFlags.NonPublic);
        int insert=0;
        foreach(var song in catalog)
        {
            if(song==null || string.IsNullOrEmpty(song.title) || !clips.ContainsKey(song.id)) continue;
            string title=byTitle.Contains(song.title) ? song.title+" · "+song.artist : song.title;
            if(byTitle.Contains(title))continue;
            var item=Activator.CreateInstance(type,true);
            type.GetField("id").SetValue(item,title);
            type.GetField("path").SetValue(item,Path.Combine(DirectoryPath,"native",song.id+".ogg"));
            type.GetField("stableId").SetValue(item,"yyb:"+song.id);
            type.GetField("author").SetValue(item,song.artist);
            entries.Insert(insert++,item);
            byTitle.Add(title,item);
        }
        Debug.Log("[YYB songs] native rows added "+insert);
    }

    public static bool TryTime(out string track,out float time)
    {
        track=null;time=0;
        if(!player || !player.IsPlaying || !player.audioSource || !player.audioSource.isPlaying)return false;
        track=Key(player.GetCurrentStableId());
        if(track==null)return false;
        time=player.audioSource.time;
        return true;
    }
}
