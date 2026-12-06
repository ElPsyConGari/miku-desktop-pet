using System;
using System.IO;
using Microsoft.Win32;
using UnityEngine;

public static class MikuTrialPaths
{
    static readonly string profile=FindProfile();
    static readonly bool personal=Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-personal")>=0;
    static readonly bool test=Array.Exists(Environment.GetCommandLineArgs(),arg=>
        arg.StartsWith("--yyb-",StringComparison.Ordinal) && arg.EndsWith("-test",StringComparison.Ordinal));
    static readonly string prefix=test?"YYB.Miku.Trial-QA.":personal?"YYB.Miku.Personal.":"YYB.Miku.Trial.";

    static string FindProfile()
    {
        string[] args=Environment.GetCommandLineArgs();
        for(int i=1;i+1<args.Length;i++){
            if(args[i].Equals("--datadir",StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(args[i+1]);
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YYB-Miku-Desktop-Trial");
    }

    public static string DataDirectory(){return profile;}
    public static string CacheDirectory(){return Directory.CreateDirectory(Path.Combine(profile,"Cache")).FullName;}
    public static string ModelConfigDirectory()
    {
        if(File.Exists(Path.Combine(profile,"local-model.json")))return profile;
        return Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","profile"));
    }
    public static string EquipmentPath(){return Path.Combine(profile,"held-item.txt");}
    public static bool HasKey(string key){return PlayerPrefs.HasKey(prefix+key);}
    public static string GetString(string key){return PlayerPrefs.GetString(prefix+key);}
    public static int GetInt(string key,int fallback){return PlayerPrefs.GetInt(prefix+key,fallback);}
    public static void SetInt(string key,int value){PlayerPrefs.SetInt(prefix+key,value);}
    public static void DeleteKey(string key){PlayerPrefs.DeleteKey(prefix+key);}

    public static void Autostart(bool enabled)
    {
        if(test)return;
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
                if(key==null)return;
                string name=personal?"YYB-Miku-Desktop-Personal":"YYB-Miku-Desktop-Trial";
                if(enabled){
                    var launcher=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"启动初音桌宠.exe");
                    key.SetValue(name,"\""+launcher+"\""+(personal?" --personal":""));
                }else key.DeleteValue(name,false);
            }
        }catch(Exception ex){Debug.LogWarning("[Miku Trial] autostart: "+ex.Message);}
    }
}
