using System.Threading.Tasks;
using LLMUnity;

// Keep the native chat window and recorded speech, without starting an inference engine.
public static class TrialChat
{
    public const string Hint="试试：你好、早上好、晚安";
    public static Task Warmup(EmptyCallback ready)
    {
        if(ready!=null)ready();
        return Task.CompletedTask;
    }
    static string Phrase(string input)
    {
        string q=input.Trim().TrimEnd('。','！','？','!','?','~','～','呀','啊','哦').ToLowerInvariant();
        switch(q){
            case "你好":case "您好":case "hi":case "hello":case "嗨":return "你好呀。";
            case "早":case "早安":case "早上好":return "早上好。";
            case "晚上好":return "晚上好。";
            case "晚安":case "我睡了":return "晚安。";
            case "谢谢":case "谢谢你":case "多谢":return "不客气。";
            case "我回来了":case "回来啦":return "欢迎回来。";
            case "再见":case "拜拜":return "明天见。";
            case "你叫什么":case "你叫什么名字":case "你是谁":return "我是初音未来，叫我 Miku 就好！";
            case "听歌":case "跳舞":return TrialMedia.HasPack ? "右键点我，打开播放菜单，选一首一起听吧。" : "要听歌，先用「导入曲包」装入五首曲包吧。";
            case "弹琴":case "吉他":return "一起来演奏吧。";
            default:return "我会几句日常问候。试试说「我回来了」或「晚安」吧。";
        }
    }
    public static Task<string> Reply(LLMCharacter character,string input,Callback<string> display,EmptyCallback done,bool remember)
    {
        string reply=Phrase(input);
        if(remember){character.AddPlayerMessage(input);character.AddAIMessage(reply);}
        if(display!=null)display(reply);
        if(done!=null)done();
        if(remember && !string.IsNullOrEmpty(character.save))_ = character.Save(character.save);
        return Task.FromResult(reply);
    }
}
