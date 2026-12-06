using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using LLMUnitySamples;
using LLMUnity;
using UnityEngine;
using UnityEngine.UI;

public static class PersonaProbe
{
    public static IEnumerator Open()
    {
        yield return new WaitForSecondsRealtime(3);
        yield return ActionProbe.Chat();
        Debug.Log("[YYB persona suite] finished");
    }
    public static IEnumerator Run(ChatBot bot,InputField input)
    {
        var character=bot.llmCharacter;
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var bubbles=(IList)typeof(ChatBot).GetField("chatBubbles",flags).GetValue(bot);
        var busy=typeof(ChatBot).GetField("blockInput",flags);
        bool hasSystem=character.chat.Count>0 && character.chat[0].role=="system" && character.chat[0].content.Contains("初音未来");
        Debug.Log("[YYB persona prompt] named="+hasSystem+" local="+(!character.remote && !character.llm.remote)+" model="+System.IO.Path.GetFileName(character.llm.model));
        character.numPredict=112;
        string[] turns={"问问你的名字是什么","我还没自我介绍，你知道我的名字吗？","我叫小禾。你叫什么，我又叫什么？","今天练歌练累了，陪我歇一会儿吧。","所以你自己的名字是？"};
        for(int i=0;i<turns.Length;i++){
            if(i==4){character.AddPlayerMessage("你的名字是什么？");character.AddAIMessage("？我叫小明。");}
            int before=bubbles.Count;
            input.text=turns[i];input.onSubmit.Invoke(input.text);
            float until=Time.realtimeSinceStartup+60;
            while((bubbles.Count<before+2 || (bool)busy.GetValue(bot)) && Time.realtimeSinceStartup<until)yield return null;
            if(bubbles.Count!=before+2 || (bool)busy.GetValue(bot)){Debug.LogError("[YYB persona] no reply at "+i);yield break;}
            var response=bubbles[bubbles.Count-1];
            string result=((string)response.GetType().GetMethod("GetText").Invoke(response,null)).Trim();
            bool miku=result.Contains("初音") || result.IndexOf("Miku",StringComparison.OrdinalIgnoreCase)>=0;
            bool chinese=result.Any(ch=>ch>='\u3400' && ch<='\u9fff');
            bool ok=chinese && result.Length>1 && !result.Contains("小明") && !result.Contains("Zome");
            if(i==0 || i==4)ok&=miku;
            if(i==1)ok&=(result.Contains("不知道") || result.Contains("还没") || result.Contains("告诉我") || result.Contains("没说") || result.Contains("怎么称呼") || result.Contains("不清楚")) && !result.Contains("助手");
            if(i==2)ok&=miku && result.Contains("小禾") && !result.Contains("我叫小禾") && !result.Contains("我是小禾");
            Debug.Log("[YYB persona turn] "+(i+1)+" pass="+ok+" reply="+result);
        }
        Debug.Log("[YYB persona history] original kept="+character.chat.Any(m=>m.role=="assistant" && m.content=="？我叫小明。"));
    }
}
