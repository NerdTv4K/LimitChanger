using System;
using System.Collections;
using System.IO;
using System.Reflection;
using ColossalFramework;

// Works(number) = the table of the class accepts this object number. In full mode it must be true for every number up to 262 143.
namespace Grow
{
    static class Game
    {
        // Goes through the game, so the converter knows that this is the number of a road segment or a building.
        public static ushort Segment(ushort n) { var i = new InstanceID(); i.NetSegment = n; return i.NetSegment; }
        public static ushort Building(ushort n) { var i = new InstanceID(); i.Building = n; return i.Building; }
    }
    static class StaticField { static bool[] t = new bool[65536]; public static bool Works(ushort s) { s = Game.Segment(s); t[s] = true; return t[s]; } }
    static class ReadonlyInitializer { static readonly int[] t = new int[ushort.MaxValue + 1]; public static bool Works(ushort s) { s = Game.Segment(s); t[s] = 7; return t[s] == 7; } }
    static class MaxValueSize { static readonly int[] t = new int[ushort.MaxValue]; public static bool Works(ushort s) { s = Game.Segment(s); t[s] = 7; return t[s] == 7; } }
    static class OldGameSize { static readonly int[] t = new int[36864]; public static bool Works(ushort s) { s = Game.Segment(s); t[s] = 7; return t[s] == 7; } }
    static class SmallGameSize { static readonly byte[] t = new byte[16384]; public static bool Works(ushort s) { var i = new InstanceID(); i.Vehicle = s; t[i.Vehicle] = 7; return t[i.Vehicle] == 7; } }
    static class InstanceField
    {
        struct Data { public int A; public float B; }
        sealed class Manager { public Data[] Items; public Manager() { Items = new Data[49152]; } }
        static readonly Manager m = new Manager();
        public static bool Works(ushort s) { s = Game.Building(s); m.Items[s].B = 2f; m.Items[s].A++; return m.Items[s].B == 2f; }
    }
    static class Prop { static readonly bool[] t = new bool[65536]; public static bool Works(ushort s) { var i = new InstanceID(); i.Prop = s; t[i.Prop] = true; return t[i.Prop]; } }
    static class LocalTable { public static bool Works(ushort s) { var seen = new bool[65536]; s = Game.Segment(s); if (seen[s]) return false; seen[s] = true; return seen[s]; } }
    static class Nested
    {
        static bool[][] t; static Nested() { t = new bool[4][]; for (int k = 0; k < 4; k++) t[k] = new bool[65536]; }
        public static bool Works(ushort s) { s = Game.Segment(s); t[2][s] = true; return t[2][s] && !t[1][s]; }
    }
    static class MadeByHelper
    {
        static T[] Make<T>(int n) { return new T[n]; }
        static int[] MakeInts(int n) { return new int[n]; }
        static readonly int[] t = MakeInts(65536);
        public static bool Works(ushort s) { s = Game.Segment(s); t[s] = 3; return t[s] == 3; }
    }
    static class FilledByHelper
    {
        static bool[] t = new bool[65536];
        static void Put(bool[] where, int index, bool v) { where[index] = v; }
        static bool Take(bool[] where, int index) { return where[index]; }
        public static bool Works(ushort s) { s = Game.Segment(s); Put(t, s, true); return Take(t, s); }
    }
    static class TwoDimensions { static readonly int[,] t = new int[65536, 2]; public static bool Works(ushort s) { s = Game.Segment(s); t[s, 1] = 4; return t[s, 1] == 4 && t[s, 0] == 0; } }
    static class Bits { static readonly BitArray t = new BitArray(65536); public static bool Works(ushort s) { s = Game.Segment(s); t[s] = true; return t.Get(s); } }
    static class Created { static readonly int[] t = (int[])Array.CreateInstance(typeof(int), 65536); public static bool Works(ushort s) { s = Game.Segment(s); t[s] = 1; return t[s] == 1; } }
    static class Resized { static int[] t = new int[0]; public static bool Works(ushort s) { Array.Resize(ref t, 65536); s = Game.Segment(s); t[s] = 1; return t[s] == 1; } }
    static class BothEnds
    {
        static readonly int[] t = new int[65536 * 2]; static int Slot(ushort s, bool start) { return s * 2 + (start ? 0 : 1); }
        public static bool Works(ushort s) { s = Game.Segment(s); t[Slot(s, false)] = 5; t[Slot(s, true)] = 6; return t[Slot(s, false)] == 5; }
    }
    static class BitMap { static readonly ulong[] t = new ulong[1024]; public static bool Works(ushort s) { s = Game.Segment(s); t[s >> 6] |= 1UL << (s & 63); return (t[s >> 6] & (1UL << (s & 63))) != 0; } }
    static class LoopAndClear
    {
        static readonly bool[] t = new bool[65536];
        static int Count() { int n = 0; for (int i = 0; i < 65536; i++) if (t[i]) n++; return n; }
        public static bool Works(ushort s) { s = Game.Segment(s); t[s] = true; bool one = Count() == 1; Array.Clear(t, 0, 65536); return one && !t[s] && Count() == 0; }
    }
    static class Guard { static readonly bool[] t = new bool[65536]; public static bool Works(int n) { ushort s = Game.Segment((ushort)n); if (s >= t.Length || (int)s >= 65536) return false; t[s] = true; return t[s]; } }
    static class SizeInField
    {
        static readonly int Size = 65536; static readonly bool[] a = new bool[Size]; static readonly int[] b = new int[Size];
        public static bool Works(ushort s) { s = Game.Segment(s); a[s] = true; b[s] = 2; int n = 0; for (int i = 0; i < Size; i++) if (a[i]) n++; a[s] = false; return n == 1 && b[s] == 2; }
    }
    static class Copied
    {
        static bool[] t = new bool[65536];
        public static bool Works(ushort s) { s = Game.Segment(s); t[s] = true; var copy = new bool[65536]; Array.Copy(t, copy, 65536); return copy[s]; }
    }
    static class ThroughInterface
    {
        interface IStore { bool Has(ushort id); void Set(ushort id); }
        sealed class Store : IStore { readonly bool[] t = new bool[65536]; public bool Has(ushort id) { return t[id]; } public void Set(ushort id) { t[id] = true; } }
        static readonly IStore store = new Store();
        public static bool Works(ushort s) { s = Game.Segment(s); store.Set(s); return store.Has(s); }
    }
    static class InLambda { static readonly bool[] t = new bool[65536]; public static bool Works(ushort s) { s = Game.Segment(s); Func<bool> f = () => { t[s] = true; return t[s]; }; return f(); } }
    static class SparseSave
    {
        // Only the numbers are written: a bigger table does not change the save.
        static readonly bool[] t = new bool[65536];
        static byte[] Save() { var m = new MemoryStream(); var w = new BinaryWriter(m); for (int i = 0; i < t.Length; i++) if (t[i]) w.Write(i); return m.ToArray(); }
        public static bool Works(ushort s) { s = Game.Segment(s); t[s] = true; var b = Save(); t[s] = false; return b.Length == 4 && BitConverter.ToInt32(b, 0) == s; }
    }
    static class NumberToReflection
    {
        static uint got; static void Take(uint citizen) { got = citizen; }
        public static bool Works(int n)
        {
            var i = new InstanceID(); i.CitizenInstance = (ushort)n; int id = i.CitizenInstance; got = 0;
            typeof(NumberToReflection).GetMethod("Take", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { (ushort)id });
            return got == (uint)n;
        }
    }
    static class NumberAsText { public static bool Works(ushort s) { uint before = s; s = Game.Segment(s); return s.ToString() == before.ToString() && s.Equals(Game.Segment(s)) && s.CompareTo(Game.Segment(s)) == 0; } }
}

// Same sizes, but the index is not the number of an object that has a new range. Size() must stay.
namespace Stay
{
    static class HeightMap { static readonly ushort[] t = new ushort[65536]; public static int Size() { for (int z = 0; z < 256; z++) for (int x = 0; x < 256; x++) t[z * 256 + x] = (ushort)x; return t.Length; } }
    static class Texture { public static int Size() { var c = new UnityEngine.Color32[256 * 256]; for (int i = 0; i < c.Length; i++) c[i].r = 1; return c.Length; } }
    static class HeightCurve { static readonly float[] t = new float[65536]; static float At(ushort raw) { return t[raw]; } public static int Size() { At(5); return t.Length; } }
    static class Hashed { static readonly int[] t = new int[65536]; public static int Size() { ushort s = Grow.Game.Segment(9); t[(s * 31 + 7) & 0xFFFF]++; t[(s ^ 77) & 65535]++; t[(s * 7) % 65536]++; return t.Length; } }
    static class Lines { static readonly bool[] t = new bool[65536]; public static int Size() { var i = new InstanceID(); i.TransportLine = 7; t[i.TransportLine] = true; return t.Length; } }
    static class ByCell { static readonly int[] t = new int[65536]; public static int Size() { ushort s = Grow.Game.Segment(9); t[CellOf(s)] = s; return t.Length; } static int CellOf(int number) { return number / 256 * 256 + number % 256; } }
    static class Flag { public static int Size() { int flags = Grow.Game.Segment(9); if ((flags & 65536) != 0) return 0; return (flags | 65536) - flags; } }
    static class SharedWithTexture
    {
        static readonly int Size0 = 65536; static readonly bool[] t = new bool[Size0]; static readonly byte[] pixels = new byte[Size0];
        public static int Size() { t[Grow.Game.Segment(3)] = true; for (int z = 0; z < 256; z++) pixels[z * 256] = 1; return t.Length + pixels.Length - 65536; }
    }
    static class SavedWhole
    {
        static bool[] t = new bool[65536];
        static void Save(BinaryWriter w) { for (int i = 0; i < 65536; i++) w.Write(t[i]); }
        static void Load(BinaryReader r) { for (int i = 0; i < 65536; i++) t[i] = r.ReadBoolean(); }
        public static int Size() { t[Grow.Game.Segment(3)] = true; var m = new MemoryStream(); Save(new BinaryWriter(m)); m.Position = 0; Load(new BinaryReader(m)); return (int)m.Length; }
    }
    static class SavedByLength
    {
        static byte[] t = new byte[65536];
        static void Save(BinaryWriter w) { w.Write(t.Length); w.Write(t); }
        public static int Size() { t[Grow.Game.Segment(3)] = 1; var m = new MemoryStream(); Save(new BinaryWriter(m)); return (int)m.Length - 4; }
    }
    static class GivenOutside { static int[] t = new int[65536]; public static int Size() { t[Grow.Game.Segment(3)] = 1; var b = new byte[4 * 65536]; Buffer.BlockCopy(t, 0, b, 0, b.Length); return b.Length / 4; } }
}

// Numbered Harmony parameters. Not run here: the test reads their types.
namespace Patches
{
    static class ByNumber
    {
        public static void Prefix0(ushort __0) { Last = __0; } public static void Prefix3(object __instance, int __0, ushort __3) { Last = __3; }
        public static void PrefixLine(ushort __0) { var i = new InstanceID(); i.TransportLine = __0; Last = i.TransportLine; }
        public static void ChangesNumber(ref ushort __0) { __0 = 1; }
        public static uint Last;
        static void Apply() { new HarmonyLib.Harmony("x").Patch(null, new HarmonyLib.HarmonyMethod(typeof(ByNumber).GetMethod("Prefix0"))); }
    }
}
