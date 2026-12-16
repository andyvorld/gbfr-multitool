using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RelinkMulti.GemMixing;

[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 36)]
public struct SkillEntry
{
    [FieldOffset(0)]
    public uint Skill1Hash;

    [FieldOffset(8)]
    public uint Skill2Hash;
}

[InlineArray(12)]
public struct SkillEntries
{
    public SkillEntry Skills;
}

[StructLayout(LayoutKind.Explicit)]
public struct GemMixContext
{
    [FieldOffset(0x398)]
    public ulong SkillCombos;

    [FieldOffset(0x3A0)]
    public SkillEntries SkillEntry;

    [FieldOffset(0x4C4)]
    public int SelectedIndex;
}

[StructLayout(LayoutKind.Explicit)]
public struct GemInventoryEntry
{
    [FieldOffset(0x00)]
    public uint Skill1Hash;

    [FieldOffset(0x04)]
    public uint Skill1Level;

    [FieldOffset(0x08)]
    public uint Skill2Hash;

    [FieldOffset(0x0A)]
    public uint Skill2Level;

    [FieldOffset(0x10)]
    public uint GemId;
}

[StructLayout(LayoutKind.Explicit)]
public struct GemEntry
{
    [FieldOffset(0x08)]
    public uint GemId;
}

[StructLayout(LayoutKind.Explicit)]
public struct SelectionContext
{
    [FieldOffset(0x7B4)]
    public uint Sigil1;

    [FieldOffset(0x7B8)]
    public uint Sigil2;
}

[StructLayout(LayoutKind.Explicit)]
public struct GlobalContext
{
    [FieldOffset(0x08)]
    public MapInterop.UnorderedMap<UInt32> ItemMap;

    [FieldOffset(0x2D8)]
    public uint Unk;

    [FieldOffset(0x2E8)]
    public MapInterop.UnorderedMap<UInt64> PairCountMap;

    [FieldOffset(0x37F88)]
    public MapInterop.UnorderedMap<UInt32> InventoryMap;
}

[StructLayout(LayoutKind.Explicit)]
public unsafe struct RngContext
{
    [FieldOffset(0x00)]
    public fixed uint States[0x83];
}
