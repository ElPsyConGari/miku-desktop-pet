using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class OutfitLink
{
    public static void Install(ModuleDefinition mod,AssemblyDefinition extension)
    {
        var handler=mod.GetType("PetVoiceReactionHandler");
        var update=handler.Methods.Single(m=>m.Name=="Update");
        var gender=update.Body.Instructions.Single(i=>i.OpCode==OpCodes.Call &&
            ((MethodReference)i.Operand).Name=="IsRegionAllowedByGender");
        var avatar=handler.Fields.Single(f=>f.Name=="avatarAnimator");
        var regionName=handler.NestedTypes.Single(t=>t.Name=="VoiceRegion").Fields.Single(f=>f.Name=="name");
        var allow=extension.MainModule.GetType("SkirtClick").Methods.Single(m=>m.Name=="AllowsNativeHover");
        // The existing loop has just tested gender for this region and left its result on the stack.
        var regionLoad=gender.Previous;
        var region=regionLoad.Operand as VariableDefinition;
        if(region==null || region.VariableType.FullName!=regionName.DeclaringType.FullName)
            throw new System.IO.InvalidDataException("Cannot identify the original hover region.");
        var il=update.Body.GetILProcessor();
        var next=gender.Next;
        il.InsertBefore(next,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(next,il.Create(OpCodes.Ldfld,avatar));
        il.InsertBefore(next,il.Create(OpCodes.Ldloc,region));
        il.InsertBefore(next,il.Create(OpCodes.Ldfld,regionName));
        il.InsertBefore(next,il.Create(OpCodes.Call,mod.ImportReference(allow)));
    }
}
