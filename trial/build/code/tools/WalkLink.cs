using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class WalkLink
{
    public static void Install(ModuleDefinition mod,AssemblyDefinition extension)
    {
        var type=mod.GetType("AvatarLocomotionController");
        var update=type.Methods.Single(m=>m.Name=="Update");
        var resolved=update.Body.Instructions.Single(i=>i.OpCode==OpCodes.Call && ((MethodReference)i.Operand).Name=="ResolveBoundsRenderersSmart");
        var original=resolved.Next;
        var walking=type.Fields.Single(f=>f.Name=="_walking");
        var stop=type.Methods.Single(m=>m.Name=="StopWalking");
        var pause=mod.ImportReference(extension.MainModule.GetType("WalkPolicy").Methods.Single(m=>m.Name=="ShouldPause"));
        var il=update.Body.GetILProcessor();
        var ret=il.Create(OpCodes.Ret);
        il.InsertBefore(original,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(original,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(original,il.Create(OpCodes.Ldfld,walking));
        il.InsertBefore(original,il.Create(OpCodes.Call,pause));
        il.InsertBefore(original,il.Create(OpCodes.Brfalse,original));
        il.InsertBefore(original,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(original,il.Create(OpCodes.Ldfld,walking));
        il.InsertBefore(original,il.Create(OpCodes.Brfalse,ret));
        il.InsertBefore(original,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(original,il.Create(OpCodes.Call,stop));
        il.InsertBefore(original,ret);
    }
}
