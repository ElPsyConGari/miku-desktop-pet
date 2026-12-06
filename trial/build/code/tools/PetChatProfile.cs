using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using LLMUnity;
using UnityEngine;

public static class PetChatProfile
{
    const string DefaultPersona="你是桌面上的虚拟歌手初音未来，昵称 Miku。用简短自然的中文回应。只有对方明确告诉你名字时，你才知道该怎么称呼对方。";
    static string ProfileDirectory(){
        string[] args=Environment.GetCommandLineArgs();
        for(int i=1;i+1<args.Length;i++)if(args[i]=="--datadir")return Path.GetFullPath(args[i+1]);
        return Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","profile"));
    }
    public static string PromptPath(){
        string path=Path.Combine(ProfileDirectory(),"初音人设.txt");
        if(!File.Exists(path)){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,DefaultPersona);
        }
        return path;
    }
    public static void ConfigureModel(LLM llm){
        if(llm.remote)return;
        try{
            string directory=ProfileDirectory(), config=Path.Combine(directory,"local-model.json");
            if(!File.Exists(config))return;
            var options=JObject.Parse(File.ReadAllText(config));
            string file=(string)options["file"], template=(string)options["template"];
            if(string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(template))return;
            file=Path.GetFullPath(Path.Combine(directory,file));
            if(!File.Exists(file)){
                Debug.LogWarning("[YYB chat] configured GGUF is missing; using bundled model");return;
            }
            llm.model=file;llm.chatTemplate=template;
            Debug.Log("[YYB chat] local GGUF="+Path.GetFileName(file));
        }catch(Exception e){Debug.LogWarning("[YYB chat] local model settings: "+e.Message);}
    }
    public static void Apply(LLMCharacter c,string text){
        if(!c)return;
        string persona=string.IsNullOrWhiteSpace(text)?DefaultPersona:text.Trim();
        if(c.chat==null){c.prompt=persona;return;}
        if(c.chat.Count==0 || c.chat[0].role!="system")
            c.chat.Insert(0,new ChatMessage{role="system",content=persona});
        for(int i=c.chat.Count-1;i>0;i--)if(c.chat[i].role=="system")c.chat.RemoveAt(i);
        if(c.prompt!=persona || c.chat[0].content!=persona)c.SetPrompt(persona,false);
    }
    public static void ConfigureCharacter(LLMCharacter c){
        if(c.remote)return;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-persona-test")>=0)
            Debug.Log("[YYB persona roles] scene user='"+c.playerName+"' assistant='"+c.AIName+"'");
        // Both the Llama and ChatML templates emit these field values verbatim as protocol roles.
        c.playerName="user";c.AIName="assistant";c.saveCache=false;
    }
    public static void BeforeSend(LLMCharacter c){
        if(!c)return;
        try{Apply(c,File.ReadAllText(PromptPath()));}
        catch(IOException){Apply(c,c.prompt);}
        catch(UnauthorizedAccessException){Apply(c,c.prompt);}
    }
    public static List<ChatMessage> ConversationForModel(List<ChatMessage> chat){
        chat=RepairHistory(chat);
        if(chat==null || chat.Count==0 || chat[0].role!="system")return chat;
        var result=new List<ChatMessage>(chat);var system=result[0];
        system.content+="\n桌宠有中文字幕和日语配音。每次先直接给出一句或两句简体中文台词，然后输出标记【JP】，接着把刚才的台词完整翻成自然的日语口语。两种语言意思相同，保留名字和数字。不要写说明或语言名称。格式示例：一起练琴吧！【JP】一緒にピアノを練習しよう！";
        system.content+="\n简单问候优先用已录台词。对方仅打招呼时可说「你好呀。【JP】こんにちは！」，说谢谢时可说「不客气。【JP】どういたしまして！」，道晚安时可说「晚安。【JP】おやすみ。」。其他问题照常自然回答。";
        result[0]=system;return result;
    }
    static List<ChatMessage> RepairHistory(List<ChatMessage> chat){
        if(chat==null || chat.Count<3 || chat[0].role!="system" || string.IsNullOrEmpty(chat[0].content) || !chat[0].content.Contains("初音未来"))return chat;
        List<ChatMessage> corrected=null;
        for(int i=1;i<chat.Count;i++){
            var reply=chat[i];
            if(reply.role!="assistant" && reply.role!="user"){
                // Older scene saves used display labels or empty strings. The desktop chat stores alternating turns.
                if(corrected==null)corrected=new List<ChatMessage>(chat);
                reply.role=i%2==1?"user":"assistant";
                corrected[i]=reply;
            }
            if(i==1)continue;
            var user=(corrected??chat)[i-1];
            if(user.role!="user" || reply.role!="assistant")continue;
            var q=user.content??"";
            if(!q.Contains("你叫什么") && !q.Contains("你的名字") && !q.Contains("你是谁") && !q.Contains("你叫啥") && !q.Contains("你名字"))continue;
            string answer=(reply.content??"").TrimStart(' ','\t','\n','？','?','！','!','…');
            if(!answer.StartsWith("我叫",StringComparison.Ordinal) && !answer.StartsWith("我的名字叫",StringComparison.Ordinal) &&
               !answer.StartsWith("我的名字是",StringComparison.Ordinal) && !answer.StartsWith("我名叫",StringComparison.Ordinal) &&
               !answer.StartsWith("我是Zome",StringComparison.OrdinalIgnoreCase) && !answer.StartsWith("我是AIassistant",StringComparison.OrdinalIgnoreCase))continue;
            if(answer.Contains("初音") || answer.IndexOf("Miku",StringComparison.OrdinalIgnoreCase)>=0)continue;
            if(corrected==null)corrected=new List<ChatMessage>(chat);
            // Replace only the obsolete self-introduction in the model input. The displayed and saved turn stays intact.
            reply.content="我是初音未来。";corrected[i]=reply;
        }
        return corrected??chat;
    }
}
