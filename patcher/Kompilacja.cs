using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace LimityBezGranic.Patch
{
    // Lokalne mody ze źródłami (.cs w Addons\Mods\<mod>\Source) gra kompiluje przy starcie (Starter.Awake →
    // PluginManager.CompileScripts). Jako odwołania podaje Assembly.Location zestawów ICities, ColossalManaged
    // i Assembly-CSharp. W pełnym trybie PatchLoader wczytuje je z pamięci, więc Location jest puste,
    // kompilator dostaje sam folder Managed ("error CS0006: cannot find metadata file ...\Managed")
    // i lokalny mod się nie buduje. Zamiast Location podajemy nazwę pliku – gra dokleja wtedy folder Managed
    // (oryginalne pliki z dysku, te same, z którymi kompilowany jest każdy mod z Warsztatu).
    internal static class Kompilacja
    {
        internal static void Przerob(ModuleDefinition mod, List<string> raport, List<string> bledy)
        {
            int zmian = 0;
            var starter = mod.GetType("Starter");
            if (starter == null) { bledy.Add("Kompilacja: brak typu Starter"); return; }
            var typy = new List<TypeDefinition> { starter };
            typy.AddRange(starter.NestedTypes);
            foreach (var t in typy)
                foreach (var m in t.Methods.Where(x => x.HasBody))
                {
                    var ins = m.Body.Instructions;
                    if (!ins.Any(i => i.Operand is MethodReference r && r.Name == "SetAdditionalAssemblies")) continue;
                    for (int i = 0; i + 3 < ins.Count; i++)
                    {
                        if (ins[i].OpCode.Code != Code.Ldtoken || !(ins[i].Operand is TypeReference typ)) continue;
                        if (!(ins[i + 1].Operand is MethodReference a1) || a1.Name != "GetTypeFromHandle") continue;
                        if (!(ins[i + 2].Operand is MethodReference a2) || a2.Name != "get_Assembly") continue;
                        if (!(ins[i + 3].Operand is MethodReference a3) || a3.Name != "get_Location") continue;
                        var zestaw = typ.Scope is ModuleDefinition ? mod.Assembly.Name.Name : (typ.Scope as AssemblyNameReference)?.Name;
                        if (string.IsNullOrEmpty(zestaw)) continue;
                        ins[i].OpCode = OpCodes.Ldstr; ins[i].Operand = zestaw + ".dll";
                        for (int k = 1; k <= 3; k++) { ins[i + k].OpCode = OpCodes.Nop; ins[i + k].Operand = null; }
                        zmian++;
                    }
                    // UnityEngine: gra dokłada typeof(GameObject).Assembly.Location, ale FPS Booster wczytuje UnityEngine
                    // z pamięci (własna łatka) – pusta ścieżka i „The name `UnityEngine' does not exist”. Bez pełnego trybu
                    // FPS Booster sam podaje Managed\UnityEngine.dll (UpdateCompilerAdditionalAssembliesPath), przy pełnym
                    // trybie to mu się nie udaje (ICities bez ścieżki) – dokładamy ten sam plik jako czwarty element.
                    if (zmian >= 3)
                    {
                        var wyw = ins.FirstOrDefault(i => i.Operand is MethodReference r && r.Name == "SetAdditionalAssemblies");
                        var nowa = ins.FirstOrDefault(i => i.OpCode.Code == Code.Newarr && i.Next != null && i.Next.OpCode.Code == Code.Dup &&
                                                           i.Previous != null && i.Previous.OpCode.Code == Code.Ldc_I4_3 && ins.IndexOf(i) < ins.IndexOf(wyw));
                        if (wyw != null && nowa != null && ins.IndexOf(wyw) - ins.IndexOf(nowa) < 40)
                        {
                            nowa.Previous.OpCode = OpCodes.Ldc_I4_4;
                            var il = m.Body.GetILProcessor();
                            il.InsertBefore(wyw, il.Create(OpCodes.Dup));
                            il.InsertBefore(wyw, il.Create(OpCodes.Ldc_I4_3));
                            il.InsertBefore(wyw, il.Create(OpCodes.Ldstr, "UnityEngine.dll"));
                            il.InsertBefore(wyw, il.Create(OpCodes.Stelem_Ref));
                            raport.Add("Kompilacja lokalnych modów: dodano UnityEngine.dll");
                        }
                    }
                }
            if (zmian > 0) raport.Add("Kompilacja lokalnych modów: odwołania do zestawów gry przez nazwę pliku (" + zmian + ")");
            else bledy.Add("Kompilacja: nie znaleziono odwołań Assembly.Location w Starter");
        }
    }
}
