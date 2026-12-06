using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class LimbLink
{
    public static void Install(ModuleDefinition mod,AssemblyDefinition extension)
    {
        var type=mod.GetType("HandHolder");
        var avatar=type.Fields.Single(f=>f.Name=="avatarAnimator");
        var capture=mod.ImportReference(extension.MainModule.GetType("BodyTouch").Methods.Single(m=>m.Name=="OwnsLimbInput"));
        foreach(var method in type.Methods.Where(m=>m.Name=="Update" || m.Name=="OnAnimatorIK")) {
            var il=method.Body.GetILProcessor();
            var first=method.Body.Instructions[0];
            il.InsertBefore(first,il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first,il.Create(OpCodes.Ldfld,avatar));
            il.InsertBefore(first,il.Create(OpCodes.Call,capture));
            il.InsertBefore(first,il.Create(OpCodes.Brfalse,first));
            il.InsertBefore(first,il.Create(OpCodes.Ret));
        }
    }
}
