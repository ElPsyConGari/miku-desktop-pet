using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

class LinkGaze
{
    static IEnumerable<TypeDefinition> SelfAndChildren(TypeDefinition t)
    {
        yield return t;
        foreach(var child in t.NestedTypes)
            foreach(var sub in SelfAndChildren(child)) yield return sub;
    }

    static void Main(string[] args)
    {
        if(args.Length==3) {
            using(var chat=AssemblyDefinition.ReadAssembly(args[0]))
            using(var ui=AssemblyDefinition.ReadAssembly(args[2])) {
                var win=chat.MainModule.GetType("LLMUnity.LibraryLoader").NestedTypes.Single(t=>t.Name=="Win32");
                var load=win.Methods.Single(m=>m.Name=="LoadLibrary").PInvokeInfo;
                if(load.EntryPoint!="LoadLibrary" || !load.IsCharSetAnsi)throw new InvalidDataException("Unexpected Windows chat library loader");
                load.EntryPoint="LoadLibraryW";load.IsCharSetUnicode=true;load.IsNoMangle=true;
                var mod=chat.MainModule;var profile=ui.MainModule.GetType("PetChatProfile");
                var llm=mod.GetType("LLMUnity.LLM");var awake=llm.Methods.Single(m=>m.Name=="Awake");
                var startup=awake.Body.GetILProcessor();var first=awake.Body.Instructions[0];
                startup.InsertBefore(first,startup.Create(OpCodes.Ldarg_0));
                startup.InsertBefore(first,startup.Create(OpCodes.Call,mod.ImportReference(profile.Methods.Single(m=>m.Name=="ConfigureModel"))));
                var start=mod.GetType("LLMUnity.LLMCharacter").Methods.Single(m=>m.Name=="Start");
                var filename=start.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="ZomeAI_prompt.txt");
                var combine=filename.Next;
                if(!IsCall(filename.Previous,"get_persistentDataPath") || !IsCall(combine,"Combine"))throw new InvalidDataException("Character prompt path changed.");
                var body=start.Body.GetILProcessor();
                body.Remove(filename.Previous);body.Remove(filename);
                combine.Operand=mod.ImportReference(profile.Methods.Single(m=>m.Name=="PromptPath"));
                var character=mod.GetType("LLMUnity.LLMCharacter");
                var historyAdd=character.Methods.Single(m=>m.Name=="AddAIMessage");
                var ai=historyAdd.Body.GetILProcessor();var aiFirst=historyAdd.Body.Instructions[0];
                ai.InsertBefore(aiFirst,ai.Create(OpCodes.Ldarg_1));
                ai.InsertBefore(aiFirst,ai.Create(OpCodes.Call,mod.ImportReference(ui.MainModule.GetType("PetSpeech").Methods.Single(m=>m.Name=="Chinese"))));
                ai.InsertBefore(aiFirst,ai.Create(OpCodes.Starg,historyAdd.Parameters[0]));
                var wake=character.Methods.Single(m=>m.Name=="Awake");var ci=wake.Body.GetILProcessor();var begin=wake.Body.Instructions[0];
                ci.InsertBefore(begin,ci.Create(OpCodes.Ldarg_0));
                ci.InsertBefore(begin,ci.Create(OpCodes.Call,mod.ImportReference(profile.Methods.Single(m=>m.Name=="ConfigureCharacter"))));
                var request=character.NestedTypes.Single(t=>t.Name.Contains("<PromptWithQuery>")).Methods.Single(m=>m.Name=="MoveNext");
                var compute=request.Body.Instructions.Single(i=>IsCall(i,"ComputePrompt"));
                var history=request.Body.Instructions.Last(i=>i.Offset<compute.Offset && i.OpCode==OpCodes.Ldfld && ((FieldReference)i.Operand).Name=="chat");
                request.Body.GetILProcessor().InsertAfter(history,Instruction.Create(OpCodes.Call,mod.ImportReference(profile.Methods.Single(m=>m.Name=="ConversationForModel"))));
                chat.Write(args[1]);
            }
            return;
        }
        string managed=Path.GetFullPath(args[0]), original=Path.GetFullPath(args[1]);
        string helper=Path.GetFullPath(args[2]), output=Path.GetFullPath(args[3]);
        var resolver=new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed); resolver.AddSearchDirectory(Path.GetDirectoryName(helper));
        var options=new ReaderParameters { AssemblyResolver=resolver, InMemory=true };
        using(var extension=AssemblyDefinition.ReadAssembly(helper,options))
        using(var engine=AssemblyDefinition.ReadAssembly(original,options))
        {
            var mod=engine.MainModule;
            var tracking=mod.GetType("AvatarMouseTracking");
            var update=tracking.Methods.Single(m=>m.Name=="LateUpdate");
            var target=extension.MainModule.GetType("NearbyGaze").Methods.Single(m=>m.Name=="TryUpdate");
            var il=update.Body.GetILProcessor(); var begin=update.Body.Instructions[0];
            foreach(string field in new[] {"animator","mainCam","enableMouseTracking","headBlend","eyeBlend"}) {
                il.InsertBefore(begin,il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(begin,il.Create(OpCodes.Ldfld,tracking.Fields.Single(f=>f.Name==field)));
            }
            il.InsertBefore(begin,il.Create(OpCodes.Call,mod.ImportReference(target)));
            il.InsertBefore(begin,il.Create(OpCodes.Brfalse,begin)); il.InsertBefore(begin,il.Create(OpCodes.Ret));
            var audio=extension.MainModule.GetType("PetAudio");
            Func<string,MethodReference> fn=name=>mod.ImportReference(audio.Methods.Single(x=>x.Name==name));
            var setup=mod.GetType("SaveLoadHandler").Methods.Single(x=>x.Name=="Awake");
            var start=setup.Body.Instructions[0]; var entry=setup.Body.GetILProcessor();
            entry.InsertBefore(start,entry.Create(OpCodes.Ldarg_0)); entry.InsertBefore(start,entry.Create(OpCodes.Call,fn("Prepare")));
            var fixedGroups=new Dictionary<string,string> {
                {"AvatarClothesHandler","clothes"},{"AvatarFoodController","food"},{"AvatarRandomMessages","idle"},
                {"AvatarMinecraftMessages","message"},{"KeyBindHandler","toggle"},{"LLMUnitySamples.ChatBot","message"},
                {"UploadButtonHoldHandler","tap"},{"DeleteButtonHoldHandler","tap"},{"ModUploadHoldHandler","tap"}
            };
            int replaced=0, music=0;
            foreach(var type in mod.Types.SelectMany(SelfAndChildren)) foreach(var method in type.Methods.Where(x=>x.HasBody)) {
                foreach(var inst in method.Body.Instructions.ToArray()) {
                    var native=inst.Operand as MethodReference;
                    if(native==null || native.DeclaringType.FullName!="UnityEngine.AudioSource" ||
                       (native.Name!="Play" && native.Name!="PlayOneShot")) continue;
                    string owner=type.DeclaringType!=null ? type.DeclaringType.FullName : type.FullName;
                    if(owner=="CustomDancePlayer.AvatarDanceHandler") { music++; continue; }
                    // Keep the original instruction as the incoming branch target and append a static call.
                    var body=method.Body.GetILProcessor(); var code=new List<Instruction>();
                    string group;
                    bool chatCue=owner=="LLMUnitySamples.ChatBot" && method.Name=="onInputFieldSubmit" && native.Name=="Play";
                    if(chatCue)code.Add(body.Create(OpCodes.Ldstr,"message"));
                    else if(fixedGroups.TryGetValue(owner,out group)) code.Add(body.Create(OpCodes.Ldstr,group));
                    else switch(owner) {
                        case "MenuAudioHandler":
                            if(type.IsNested) code.Add(body.Create(OpCodes.Ldstr,"startup"));
                            else {
                                code.Add(body.Create(OpCodes.Ldarg_0));code.Add(body.Create(OpCodes.Ldarg_1));
                                code.Add(body.Create(OpCodes.Call,fn("MenuGroup")));
                            } break;
                        case "AvatarDragSoundHandler":
                            code.Add(body.Create(OpCodes.Ldarg_1));code.Add(body.Create(OpCodes.Ldarg_0));
                            code.Add(body.Create(OpCodes.Ldfld,type.Fields.Single(f=>f.Name=="dragStartSound")));
                            code.Add(body.Create(OpCodes.Ceq));code.Add(body.Create(OpCodes.Call,fn("DragGroup")));break;
                        case "PetVoiceReactionHandler":
                            if(native.Name=="PlayOneShot") code.Add(body.Create(OpCodes.Ldstr,"spark"));
                            else {
                                code.Add(body.Create(OpCodes.Ldarg_1));code.Add(body.Create(OpCodes.Ldfld,type.NestedTypes.Single(t=>t.Name=="VoiceRegion").Fields.Single(f=>f.Name=="name")));
                                code.Add(body.Create(OpCodes.Call,fn("RegionGroup")));
                            }break;
                        case "ChibiToggle":
                            code.Add(body.Create(OpCodes.Ldarg_1));code.Add(body.Create(OpCodes.Call,fn("ChibiGroup")));break;
                        case "AvatarBubbleHandler":code.Add(body.Create(OpCodes.Ldstr,"notice"));break;
                        case "AvatarBigScreenTimer":code.Add(body.Create(OpCodes.Ldstr,method.Name=="PlayRandomAlarm" ? "alarm" : "message"));break;
                        default:throw new InvalidOperationException("Unmapped event "+method.FullName);
                    }
                    string play=native.Name=="Play" ? "Play" : native.Parameters.Count==2 ? "GainShot" : "Shot";
                    code.Add(body.Create(OpCodes.Call,fn(play)));
                    inst.OpCode=code[0].OpCode;inst.Operand=code[0].Operand;
                    for(int n=1;n<code.Count;n++) body.InsertAfter(n==1 ? inst : code[n-1],code[n]);
                    replaced++;
                }
            }
            if(replaced!=22 || music!=1) throw new InvalidOperationException("Unexpected audio inventory: "+replaced+" / "+music);
            LinkSongMenu(mod,extension,setup);
            FixChatInput(mod,extension);
            WalkLink.Install(mod,extension);
            var exitBig=mod.GetType("AvatarBigScreenHandler").Methods.Single(m=>m.Name=="DeactivateBigScreen");
            var exitIL=exitBig.Body.GetILProcessor();var exitFirst=exitBig.Body.Instructions[0];
            exitIL.InsertBefore(exitFirst,exitIL.Create(OpCodes.Ldarg_0));
            exitIL.InsertBefore(exitFirst,exitIL.Create(OpCodes.Call,mod.ImportReference(extension.MainModule.GetType("CloseupTouchDriver").Methods.Single(m=>m.Name=="PreparingExit"))));
            LimbLink.Install(mod,extension);
            OutfitLink.Install(mod,extension);
            var controller=mod.GetType("AvatarAnimatorController");
            var dragUpdate=controller.Methods.Single(m=>m.Name=="Update");
            var pointer=dragUpdate.Body.Instructions.Single(i=>IsCall(i,"GetMouseButtonDown"));
            dragUpdate.Body.GetILProcessor().InsertBefore(pointer,Instruction.Create(OpCodes.Ldarg_0));
            pointer.OpCode=OpCodes.Call;
            pointer.Operand=mod.ImportReference(extension.MainModule.GetType("BodyTouch").Methods.Single(m=>m.Name=="BeginNativeDrag"));

            var touchApi=extension.MainModule.GetType("BodyTouch");
            var facial=mod.GetType("UniversalBlendshapes");
            var faceUpdate=facial.Methods.Single(m=>m.Name=="LateUpdate");
            var writeFace=faceUpdate.Body.Instructions.Single(i=>IsCall(i,"SetWeight"));
            var faceIl=faceUpdate.Body.GetILProcessor();
            faceIl.InsertBefore(writeFace,faceIl.Create(OpCodes.Ldarg_0));
            faceIl.InsertBefore(writeFace,faceIl.Create(OpCodes.Ldfld,facial.Fields.Single(f=>f.Name=="vrm1")));
            writeFace.OpCode=OpCodes.Call;
            writeFace.Operand=mod.ImportReference(touchApi.Methods.Single(m=>m.Name=="BlendNativeFace"));
            engine.Write(output);
            Console.WriteLine("Linked nearby gaze, "+replaced+" interaction playback sites and dedicated song playback.");
        }
    }

    static void FixChatInput(ModuleDefinition mod,AssemblyDefinition extension)
    {
        var chat=mod.GetType("LLMUnitySamples.ChatBot");
        var input=chat.Fields.Single(f=>f.Name=="inputBubble");
        var bubble=mod.GetType("LLMUnitySamples.InputBubble");
        var layout=extension.MainModule.GetType("PetChatLayout");
        var speech=extension.MainModule.GetType("PetSpeech");
        Func<string,MethodReference> say=name=>mod.ImportReference(speech.Methods.Single(m=>m.Name==name));
        var callbacks=chat.NestedTypes.Single(t=>t.Fields.Any(f=>f.Name=="aiBubble") && t.Methods.Any(m=>m.Name.Contains("onInputFieldSubmit")));
        var live=callbacks.Methods.Single(m=>m.Name.Contains("b__0"));
        var set=live.Body.Instructions.Single(i=>IsCall(i,"SetText"));
        var liveIL=live.Body.GetILProcessor();liveIL.InsertBefore(set.Previous,liveIL.Create(OpCodes.Dup));
        liveIL.InsertBefore(set,liveIL.Create(OpCodes.Call,say("Stream")));
        var complete=callbacks.Methods.Single(m=>m.Name.Contains("b__1"));
        var end=complete.Body.Instructions.Last();var spoken=complete.Body.GetILProcessor();
        spoken.InsertBefore(end,spoken.Create(OpCodes.Ldarg_0));
        spoken.InsertBefore(end,spoken.Create(OpCodes.Ldfld,callbacks.Fields.Single(f=>f.Name=="aiBubble")));
        spoken.InsertBefore(end,spoken.Create(OpCodes.Ldarg_0));
        spoken.InsertBefore(end,spoken.Create(OpCodes.Ldfld,callbacks.Fields.Single(f=>f.Name=="<>4__this")));
        spoken.InsertBefore(end,spoken.Create(OpCodes.Ldfld,chat.Fields.Single(f=>f.Name=="llmCharacter")));
        spoken.InsertBefore(end,spoken.Create(OpCodes.Call,say("Finish")));
        var cancel=chat.Methods.Single(m=>m.Name=="CancelRequests");
        cancel.Body.GetILProcessor().InsertBefore(cancel.Body.Instructions[0],Instruction.Create(OpCodes.Call,say("NewTurn")));
        var profile=extension.MainModule.GetType("PetChatProfile");
        var binder=mod.GetType("AISystemPromptBinder");
        var path=binder.Methods.Single(m=>m.Name=="GetFixedPromptPath");
        path.Body.Instructions.Clear();var pb=path.Body.GetILProcessor();
        pb.Append(pb.Create(OpCodes.Call,mod.ImportReference(profile.Methods.Single(m=>m.Name=="PromptPath"))));pb.Append(pb.Create(OpCodes.Ret));
        var save=binder.Methods.Single(m=>m.Name=="ApplyToLLM");
        var reset=save.Body.Instructions.Single(i=>IsCall(i,"SetPrompt"));
        if(reset.Previous.OpCode!=OpCodes.Ldc_I4_1)throw new InvalidDataException("Unexpected system prompt binder.");
        reset.Previous.OpCode=OpCodes.Nop;reset.OpCode=OpCodes.Call;reset.Operand=mod.ImportReference(profile.Methods.Single(m=>m.Name=="Apply"));
        var setReady=mod.ImportReference(layout.Methods.Single(m=>m.Name=="SetReady"));
        var allow=chat.Methods.Single(m=>m.Name=="AllowInput");var at=allow.Body.Instructions[0];var il=allow.Body.GetILProcessor();
        // Model completion can happen while the user is composing a draft or using another window.
        var refocus=allow.Body.Instructions.Single(i=>IsCall(i,"ReActivateInputField"));
        refocus.Previous.OpCode=OpCodes.Ldc_I4_1;refocus.Previous.Operand=null;
        refocus.OpCode=OpCodes.Call;refocus.Operand=setReady;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));il.InsertBefore(at,il.Create(OpCodes.Ldfld,input));
        il.InsertBefore(at,il.Create(OpCodes.Ldc_I4_1));il.InsertBefore(at,il.Create(OpCodes.Callvirt,bubble.Methods.Single(m=>m.Name=="setInteractable")));
        var submit=chat.Methods.Single(m=>m.Name=="onInputFieldSubmit");
        var mouth=submit.Body.Instructions.Single(i=>IsCall(i,"SetBool") && i.Previous.OpCode==OpCodes.Ldc_I4_1 && i.Previous.Previous.Operand is FieldReference && ((FieldReference)i.Previous.Previous.Operand).Name=="isTalkingHash");
        mouth.Previous.OpCode=OpCodes.Ldc_I4_0;
        var sendIL=submit.Body.GetILProcessor();var sendStart=submit.Body.Instructions[0];
        var assigned=submit.Body.Instructions.Single(i=>i.OpCode==OpCodes.Stfld && ((FieldReference)i.Operand).Name=="aiBubble");
        sendIL.InsertBefore(assigned,sendIL.Create(OpCodes.Dup));
        sendIL.InsertBefore(assigned,sendIL.Create(OpCodes.Call,say("Expect")));
        sendIL.InsertBefore(sendStart,sendIL.Create(OpCodes.Ldarg_0));sendIL.InsertBefore(sendStart,sendIL.Create(OpCodes.Ldarg_1));
        sendIL.InsertBefore(sendStart,sendIL.Create(OpCodes.Call,mod.ImportReference(layout.Methods.Single(m=>m.Name=="CanSubmit"))));
        sendIL.InsertBefore(sendStart,sendIL.Create(OpCodes.Brtrue,sendStart));sendIL.InsertBefore(sendStart,sendIL.Create(OpCodes.Ret));
        var accepted=submit.Body.Instructions.Single(i=>i.OpCode==OpCodes.Stfld && ((FieldReference)i.Operand).Name=="blockInput").Next;
        sendIL.InsertBefore(accepted,sendIL.Create(OpCodes.Call,say("NewTurn")));
        sendIL.InsertBefore(accepted,sendIL.Create(OpCodes.Ldarg_0));sendIL.InsertBefore(accepted,sendIL.Create(OpCodes.Ldc_I4_0));
        sendIL.InsertBefore(accepted,sendIL.Create(OpCodes.Call,setReady));
        // The generated caret already lives under the new field. The original Find-by-name could return null.
        var fix=bubble.Methods.Single(m=>m.Name=="FixCaretSorting");
        var caret=fix.Body.Instructions.Single(i=>IsCall(i,"Find")).Next.Next;var caretIL=fix.Body.GetILProcessor();
        var originalCaret=fix.Body.Instructions[0];
        caretIL.InsertBefore(originalCaret,caretIL.Create(OpCodes.Ldarg_0));
        caretIL.InsertBefore(originalCaret,caretIL.Create(OpCodes.Ldfld,bubble.Fields.Single(f=>f.Name=="inputField")));
        caretIL.InsertBefore(originalCaret,caretIL.Create(OpCodes.Call,mod.ImportReference(layout.Methods.Single(m=>m.Name=="UsesInlineCaret"))));
        caretIL.InsertBefore(originalCaret,caretIL.Create(OpCodes.Brfalse,originalCaret));caretIL.InsertBefore(originalCaret,caretIL.Create(OpCodes.Ret));
        caretIL.InsertBefore(caret,caretIL.Create(OpCodes.Ldloc_0));caretIL.InsertBefore(caret,caretIL.Create(OpCodes.Brtrue,caret));
        caretIL.InsertBefore(caret,caretIL.Create(OpCodes.Ret));
        // The original unfocused-Update branch disabled the field again immediately after trying to focus it.
        // Let Unity own subsequent clicks and IME focus. Warm-up and completed replies already call AllowInput.
        var update=chat.Methods.Single(m=>m.Name=="Update");
        var refresh=update.Body.Instructions.Single(i=>IsCall(i,"RefreshAvatarIfChanged"));
        var done=(Instruction)update.Body.Instructions.Single(i=>IsCall(i,"inputFocused")).Next.Operand;
        update.Body.GetILProcessor().InsertAfter(refresh,Instruction.Create(OpCodes.Br,done));
        var open=new MethodDefinition("OnEnable",MethodAttributes.Private|MethodAttributes.HideBySig,mod.TypeSystem.Void);
        chat.Methods.Add(open);var body=open.Body.GetILProcessor();var ret=Instruction.Create(OpCodes.Ret);
        body.Append(body.Create(OpCodes.Ldarg_0));body.Append(body.Create(OpCodes.Ldfld,chat.Fields.Single(f=>f.Name=="warmUpDone")));
        body.Append(body.Create(OpCodes.Brfalse,ret));body.Append(body.Create(OpCodes.Ldarg_0));
        body.Append(body.Create(OpCodes.Ldfld,chat.Fields.Single(f=>f.Name=="blockInput")));body.Append(body.Create(OpCodes.Brtrue,ret));
        body.Append(body.Create(OpCodes.Ldarg_0));body.Append(body.Create(OpCodes.Call,allow));body.Append(ret);
        var start=chat.Methods.Single(m=>m.Name=="Start");start.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="Loading...").Operand="正在加载本地聊天…";
        var first=start.Body.Instructions[0];var setup=start.Body.GetILProcessor();
        setup.InsertBefore(first,setup.Create(OpCodes.Ldarg_0));setup.InsertBefore(first,setup.Create(OpCodes.Call,mod.ImportReference(extension.MainModule.GetType("PetChatLayout").Methods.Single(m=>m.Name=="Attach"))));
        setup.InsertBefore(first,setup.Create(OpCodes.Ldarg_0));setup.InsertBefore(first,setup.Create(OpCodes.Ldstr,"输入消息，按回车发送"));
        setup.InsertBefore(first,setup.Create(OpCodes.Stfld,chat.Fields.Single(f=>f.Name=="inputPlaceholder")));
    }

    // Integrate personal recordings where the release normally enumerates and loads dance AssetBundles.
    static void LinkSongMenu(ModuleDefinition mod, AssemblyDefinition extension, MethodDefinition setup)
    {
        var api=extension.MainModule.GetType("NativeSongs");
        Func<string,MethodReference> call=name=>mod.ImportReference(api.Methods.Single(m=>m.Name==name));
        var init=setup.Body.GetILProcessor();var first=setup.Body.Instructions[0];
        init.InsertBefore(first,init.Create(OpCodes.Ldarg_0));init.InsertBefore(first,init.Create(OpCodes.Call,call("Prepare")));

        var circle=mod.GetType("Xamin.CircleSelector");
        var build=circle.Methods.Single(m=>m.Name=="BuildButtons");var bi=build.Body.GetILProcessor();
        var count=build.Body.Instructions.First(i=>i.OpCode==OpCodes.Stfld && ((FieldReference)i.Operand).Name=="buttonCount");
        if(count.Previous.OpCode!=OpCodes.Ldloc_0 || !build.Body.Variables[1].VariableType.FullName.Contains("List`1<UnityEngine.GameObject>"))throw new InvalidDataException("Unexpected radial button list");
        count.Previous.OpCode=OpCodes.Ldarg_0;
        bi.InsertBefore(count,bi.Create(OpCodes.Ldloc_1));
        bi.InsertBefore(count,bi.Create(OpCodes.Call,mod.ImportReference(extension.MainModule.GetType("PetActionMenu").Methods.Single(m=>m.Name=="AddSegments"))));
        bi.InsertBefore(count,bi.Create(OpCodes.Dup));bi.InsertBefore(count,bi.Create(OpCodes.Stloc_0));
        var limit=build.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4_S && (sbyte)i.Operand==11);
        limit.Operand=(sbyte)13;
        var hide=circle.Methods.Single(m=>m.Name=="ShouldHideButton");
        var radial=hide.Body.GetILProcessor();var regular=hide.Body.Instructions[0];
        radial.InsertBefore(regular,radial.Create(OpCodes.Ldarg_1));
        radial.InsertBefore(regular,radial.Create(OpCodes.Call,call("IsSongButton")));
        radial.InsertBefore(regular,radial.Create(OpCodes.Brfalse,regular));
        radial.InsertBefore(regular,radial.Create(OpCodes.Ldc_I4_0));radial.InsertBefore(regular,radial.Create(OpCodes.Ret));
        var host=mod.GetType("CustomDancePlayer.AvatarDanceHandler");
        foreach(var part in SelfAndChildren(host))
            foreach(var method in part.Methods.Where(m=>m.HasBody))
                foreach(var inst in method.Body.Instructions.Where(i=>IsCall(i,"UnloadAudioData"))) {
                    inst.OpCode=OpCodes.Call;inst.Operand=call("ReleaseAudio");
                }
        var entry=host.NestedTypes.Single(t=>t.Name=="DanceEntry");
        Func<string,FieldDefinition> field=name=>entry.Fields.Single(f=>f.Name==name);
        var scan=host.Methods.Single(m=>m.Name=="LoadAllSources");
        var add=scan.Body.GetILProcessor();var done=scan.Body.Instructions.Last();
        add.InsertBefore(done,add.Create(OpCodes.Ldarg_0));
        foreach(string name in new[]{"entries","byId"}) {
            add.InsertBefore(done,add.Create(OpCodes.Ldarg_0));
            add.InsertBefore(done,add.Create(OpCodes.Ldfld,host.Fields.Single(f=>f.Name==name)));
        }
        add.InsertBefore(done,add.Create(OpCodes.Call,call("AddToMenu")));

        var flow=host.NestedTypes.Single(t=>t.Name.Contains("<SmoothPlayFlow>")).Methods.Single(m=>m.Name=="MoveNext");
        var il=flow.Body.GetILProcessor();
        var bundle=flow.Body.Instructions.First(i=>i.OpCode==OpCodes.Ldfld && i.Operand==field("bundle")).Previous;
        var common=flow.Body.Instructions.Single(i=>IsCall(i,"EnsureAnimatorReady")).Previous;
        // Local 3 is the selected DanceEntry in this release. The guard before writing tests its type.
        if(bundle.OpCode!=OpCodes.Ldloc_3 || flow.Body.Variables[3].VariableType.FullName!=entry.FullName) throw new InvalidDataException("Selected dance entry changed");
        il.InsertBefore(bundle,il.Create(OpCodes.Ldloc_3));
        il.InsertBefore(bundle,il.Create(OpCodes.Ldfld,field("stableId")));
        il.InsertBefore(bundle,il.Create(OpCodes.Call,call("IsLocal")));
        il.InsertBefore(bundle,il.Create(OpCodes.Brfalse,bundle));
        il.InsertBefore(bundle,il.Create(OpCodes.Ldloc_3));
        il.InsertBefore(bundle,il.Create(OpCodes.Ldloc_3));
        il.InsertBefore(bundle,il.Create(OpCodes.Ldfld,field("stableId")));
        il.InsertBefore(bundle,il.Create(OpCodes.Call,call("AudioFor")));
        il.InsertBefore(bundle,il.Create(OpCodes.Stfld,field("audio")));
        il.InsertBefore(bundle,il.Create(OpCodes.Br,common));
        var playingDance=flow.Body.Instructions.Last(i=>IsCall(i,"SetDancing")).Previous;
        if(playingDance.OpCode!=OpCodes.Ldc_I4_1)throw new InvalidDataException("Play state changed");
        playingDance.OpCode=OpCodes.Ldloc_3;
        var ptr=il.Create(OpCodes.Ldfld,field("stableId"));il.InsertAfter(playingDance,ptr);
        var mine=il.Create(OpCodes.Call,call("IsLocal"));il.InsertAfter(ptr,mine);
        var zero=il.Create(OpCodes.Ldc_I4_0);il.InsertAfter(mine,zero);il.InsertAfter(zero,il.Create(OpCodes.Ceq));

        // The four local tracks use the live humanoid solver instead of the release's custom-clip layer.
        var update=host.Methods.Single(m=>m.Name=="Update");var tick=update.Body.GetILProcessor();
        var flag=update.Body.Instructions.First(i=>i.OpCode==OpCodes.Ldloc_0 && i.Next.OpCode.FlowControl==FlowControl.Cond_Branch);
        var get=host.Methods.Single(m=>m.Name=="GetCurrentStableId");
        var load=tick.Create(OpCodes.Ldarg_0);tick.InsertAfter(flag,load);
        var getId=tick.Create(OpCodes.Call,get);tick.InsertAfter(load,getId);
        var check=tick.Create(OpCodes.Call,call("IsLocal"));tick.InsertAfter(getId,check);tick.InsertAfter(check,tick.Create(OpCodes.Or));
    }

    static bool IsCall(Instruction inst,string name)
    {
        var target=inst.Operand as MethodReference;
        return target!=null && target.Name==name && (inst.OpCode==OpCodes.Call || inst.OpCode==OpCodes.Callvirt);
    }
}
