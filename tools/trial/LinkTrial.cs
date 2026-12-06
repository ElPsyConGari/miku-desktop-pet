using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class LinkTrial
{
    static ILProcessor ResetMethod(MethodDefinition method)
    {
        method.Body = new MethodBody(method);
        return method.Body.GetILProcessor();
    }

    static void ConfigureLightweightChat(ModuleDefinition module, ModuleDefinition ui)
    {
        var model = module.GetType("LLMUnity.LLM");
        // Unity instantiates these scene components even before the chat window is opened.
        foreach(var name in new[]{"Awake","Update","OnDestroy"}){
            var il=ResetMethod(model.Methods.Single(m=>m.Name==name));il.Emit(OpCodes.Ret);
        }
        var character=module.GetType("LLMUnity.LLMCharacter");
        var start=ResetMethod(character.Methods.Single(m=>m.Name=="Awake"));
        start.Emit(OpCodes.Ldarg_0);
        start.Emit(OpCodes.Call,module.ImportReference(ui.GetType("PetChatProfile").Methods.Single(m=>m.Name=="ConfigureCharacter")));
        start.Emit(OpCodes.Ldarg_0);
        start.Emit(OpCodes.Call,character.Methods.Single(m=>m.Name=="InitHistory"));
        start.Emit(OpCodes.Ret);
        var light=ui.GetType("TrialChat");
        ResetMethod(character.Methods.Single(m=>m.Name=="CancelRequestsLocal")).Emit(OpCodes.Ret);
        foreach(var name in new[]{"Warmup","Chat"}){
            bool warm=name=="Warmup";
            var method=character.Methods.Single(m=>m.Name==name && (!warm || m.Parameters.Count==1));
            var il=ResetMethod(method);
            if(!warm)il.Emit(OpCodes.Ldarg_0);
            foreach(var p in method.Parameters)il.Emit(OpCodes.Ldarg,p);
            string target=warm?"Warmup":"Reply";
            il.Emit(OpCodes.Call,module.ImportReference(light.Methods.Single(m=>m.Name==target)));
            il.Emit(OpCodes.Ret);
        }
    }
    // VRMLoader disables this component while cloning its serialized fields, before Start supplies the animator.
    static void GuardUnboundAnimator(ModuleDefinition module)
    {
        var hide = module.GetType("AvatarHideHandler");
        var animator = hide.Fields.Single(field => field.Name == "animator");
        var method = hide.Methods.Single(candidate => candidate.Name == "SetHide");
        var exists = module.GetMemberReferences().OfType<MethodReference>().First(reference =>
            reference.FullName == "System.Boolean UnityEngine.Object::op_Implicit(UnityEngine.Object)");
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldfld, animator));
        il.InsertBefore(first, il.Create(OpCodes.Call, exists));
        il.InsertBefore(first, il.Create(OpCodes.Brtrue, first));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
    }
    static void ReplaceBody(MethodDefinition method,MethodReference call,bool passBool)
    {
        method.Body.Instructions.Clear();
        method.Body.ExceptionHandlers.Clear();
        method.Body.Variables.Clear();
        var il=method.Body.GetILProcessor();
        if(passBool)il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call,call);il.Emit(OpCodes.Ret);
    }
    static int Main(string[] args)
    {
        using(var helper=ModuleDefinition.ReadModule(args[0]))
        using(var module=ModuleDefinition.ReadModule(args[1])){
            var trial=helper.GetType("MikuTrialPaths");
            Func<string,MethodReference> hook=name=>module.ImportReference(trial.Methods.Single(m=>m.Name==name));
            int redirected=0;
            foreach(var type in module.GetTypes()){
                foreach(var method in type.Methods.Where(m=>m.HasBody)){
                    foreach(var instruction in method.Body.Instructions){
                        var call=instruction.Operand as MethodReference;
                        if(call==null || instruction.OpCode!=OpCodes.Call)continue;
                        if(call.FullName=="System.String UnityEngine.Application::get_persistentDataPath()"){
                            instruction.Operand=hook("DataDirectory");redirected++;
                        }else if(call.FullName=="System.String UnityEngine.Application::get_temporaryCachePath()"){
                            instruction.Operand=hook("CacheDirectory");
                        }else if(method.DeclaringType.FullName=="PetChatProfile" && method.Name=="ConfigureModel" && call.Name=="ProfileDirectory"){
                            instruction.Operand=hook("ModelConfigDirectory");
                        }else if(call.DeclaringType.FullName=="UnityEngine.PlayerPrefs" && call.Name!="Save"){
                            var wrapper=hook(call.Name);
                            if(wrapper.Parameters.Count!=call.Parameters.Count)throw new InvalidDataException(call.FullName);
                            instruction.Operand=wrapper;
                        }
                    }
                }
            }
            if(redirected==0)throw new InvalidDataException("Unexpected upstream profile layout in "+module.Name);
            if(module.Name=="undream.llmunity.Runtime.dll")
                using(var ui=ModuleDefinition.ReadModule(args[3]))ConfigureLightweightChat(module,ui);
            if(module.Name=="Assembly-CSharp.dll"){
                GuardUnboundAnimator(module);
                var apply=module.GetType("SystemStartHandler").Methods.Single(m=>m.Name=="TryApplyRegistry");
                ReplaceBody(apply,hook("Autostart"),true);
            }
            if(module.Name=="YYBDesktop.dll"){
                var gear=module.GetType("PetActions").Methods.Single(m=>m.Name=="get_EquipmentPath");
                ReplaceBody(gear,hook("EquipmentPath"),false);
                var chat=module.GetType("PetChatProfile").Methods.Single(m=>m.Name=="ProfileDirectory");
                ReplaceBody(chat,hook("DataDirectory"),false);
            }
            module.Write(args[2]);
            Console.WriteLine("Trial profile isolation: "+module.Name+" ("+redirected+" storage calls)");
        }
        return 0;
    }
}
