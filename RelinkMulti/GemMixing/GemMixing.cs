using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using Reloaded.Memory;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;
using static Reloaded.Hooks.Definitions.X64.FunctionAttribute;
using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions.Enums;
using Reloaded.Memory.Interfaces;
using RelinkMulti.Configuration;
using System.Diagnostics.CodeAnalysis;

namespace RelinkMulti.GemMixing;

file static class IEnumerableExtensions
{
    extension<TKey, TVal>(IEnumerable<KeyValuePair<TKey, TVal>> seq) where TKey : IEquatable<TKey> where TVal : struct
    {
        public TVal this[TKey indexer]
            => seq.First(x => x.Key.Equals(indexer)).Value;

        public bool TryGetValue(TKey indexer, out TVal val)
        {
            foreach (var el in seq)
            {
                if (el.Key.Equals(indexer))
                {
                    val = el.Value;
                    return true;
                }
            }

            val = default;
            return false;
        }
    }
}

public unsafe static class GemMixingHooks
{
    private static GemMixContext* GemMixContext;
    private static SelectionContext** ppSelectionContext;
    private static GlobalContext** ppGlobalState;
    private static RngContext** ppRngContext;

    public delegate void AddScan(string id, Action<nint> onSuccess, Action? onFail = null);

    [Function(CallingConventions.Microsoft)]
    private delegate void OnSelectionDelegate(IntPtr context, UInt64 param2, UInt64 param3, ulong param4);
    private static IHook<OnSelectionDelegate> _onSelectionHook = null!;
    public static void OnSelection(IntPtr context, UInt64 param2, UInt64 param3, ulong param4)
    {
        GemMixContext = (GemMixContext*)context;

        _onSelectionHook.OriginalFunction(context, param2, param3, param4);

        if (TryPredictSigil(out var prediction))
        {
            int target = 0;
            for (int i = 0; i < (int)GemMixContext->SkillCombos; i++)
            {
                var _skill1 = GemMixContext->SkillEntry[i].Skill1Hash;
                var _skill2 = GemMixContext->SkillEntry[i].Skill2Hash;

                if ((_skill1, _skill2) == prediction)
                    target = i;
            }

            nint _ptr = (nint)(void*)&context;
            for (int i = 0; i < target; i++)
                IncrementSelectionFn?.Invoke(_ptr);
        }
        else
        {
            Logger.Error("Failed to predict");
        }
    }

    [Function([Register.rcx], Register.rax, shadowSpace: false)]
    private delegate void IncrementSelection(IntPtr context);
    private static IncrementSelection IncrementSelectionFn = null!;

    private static bool TryPredictSigil([NotNullWhen(true)] out (uint, uint)? prediction)
    {
        prediction = null;
        if (ppSelectionContext is null || ppGlobalState is null || ppRngContext is null)
            return false;

        var sigil1 = (*ppSelectionContext)->Sigil1;
        var sigil2 = (*ppSelectionContext)->Sigil2;

        var itemMap = MapInterop.CreateDictionary(in (*ppGlobalState)->ItemMap);
        var inventoryMap = MapInterop.CreateDictionary(in (*ppGlobalState)->InventoryMap);
        var pairCountMap = MapInterop.CreateDictionary(in (*ppGlobalState)->PairCountMap);

        (ulong traitSum, uint val) partialSum(uint sigil)
        {
            var iv = (GemInventoryEntry*)inventoryMap[sigil];
            var val = ((GemEntry*)itemMap[iv->GemId])->GemId; // IDK why this is here, decompiler shows that it makes a round trip to get the same value out?

            return ((ulong)iv->Skill1Hash + iv->Skill2Hash, val);
        }

        var (traitSum1, val1) = partialSum(sigil1);
        var (traitSum2, val2) = partialSum(sigil2);

        ulong sigilPair = traitSum1 + traitSum2 + unchecked(val1 + val2);

        int n = 1;
        if (pairCountMap.TryGetValue(sigilPair, out var ptr))
        {
            n = *(int*)(ptr + 0x18) + 1;
        }

        static uint xorshift32(uint s)
        {
            unchecked
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 15;
                return s;
            }
        }

        ulong warm = (ulong)(n * 9) + sigilPair + (*ppGlobalState)->Unk;
        var rngState = (*ppRngContext)->States[0x81];

        // Warm up
        for (int i = 0; i < (int)(warm % 1000); i++)
        {
            rngState = xorshift32(rngState);
        }

        // Roll level
        rngState = xorshift32(rngState);

        var traits = new List<uint> { sigil1, sigil2 }
        .Select(sigil =>
        {
            var entry = (GemInventoryEntry*)inventoryMap[sigil];
            return (Skill1: entry->Skill1Hash, Skill2: entry->Skill2Hash);
        })
        .Select(s =>
        {
            if (s.Skill2 < s.Skill1)
                return (Skill1: s.Skill2, Skill2: s.Skill1);
            return s;
        })
        .Order(Comparer<(uint Skill1, uint Skill2)>.Create((a, b) =>
        {
            if (a.Skill1 != b.Skill1)
                return Comparer<uint>.Default.Compare(a.Skill1, b.Skill1);

            return Comparer<uint>.Default.Compare(a.Skill2, b.Skill2);
        }))
        .Select(s =>
        {
            rngState = xorshift32(rngState);
            return (rngState & 1) switch
            {
                0 => s.Skill1,
                _ => s.Skill2
            };
        }).Order().ToArray();

        for (int i = 0; i < traits.Length; i++)
        {
            rngState = xorshift32(rngState);
            var remainder = traits.Length - i;
            var j = i + rngState % remainder;

            (traits[i], traits[j]) = (traits[j], traits[i]);
        }

        prediction = (traits[0], traits[1]);
        return true;
    }

    [Function(CallingConventions.Microsoft)]
    private delegate void SigilSortDelegate(IntPtr bufferStart, IntPtr bufferEnd, ulong bufferSize);
    private static IAsmHook _sigilSortHook = null!;
    private static IReverseWrapper<SigilSortDelegate> _sigilSortReverseWrapper = null!;
    public static void SigilSort(IntPtr bufferStart, IntPtr bufferEnd, ulong bufferSize)
    {
        if (GemMixContext is null)
        {
            Logger.Error("GemMixContext is null");
            return;
        }

        // Something went wrong hooked function is meant to be given
        // array start pointer
        // array end point
        // array size -- (??) Not sure why 2
        if ((ulong)(bufferEnd - bufferStart) != bufferSize * sizeof(uint))
        {
            Logger.Error("SigilSort arguments are unexpected");
            return;
        }

        if (bufferSize < 2)
        {
            Logger.Error("Got less than 2 elements to sigil sort");
            return;
        }

        Span<uint> arr = new((void*)bufferStart, (int)bufferSize);

        int idx = Math.Clamp(GemMixContext->SelectedIndex, 0, (int)GemMixContext->SkillCombos);
        arr[0] = GemMixContext->SkillEntry[idx].Skill1Hash;
        arr[1] = GemMixContext->SkillEntry[idx].Skill2Hash;
    }

    public static void Hook(AddScan addScan, IReloadedHooks hooks, GemConfig config)
    {
        if (config.AllowSigilSelection || config.AllowSigilPrediction)
        {
            addScan("OnSelectionPat", addr =>
            {
                _onSelectionHook = hooks.CreateHook<OnSelectionDelegate>(OnSelection, addr).Activate();
            });
        }

        if (config.AllowSigilSelection)
        {
            addScan("OnSigilMixShufflePat", addr =>
            {
                string[] volatileRegs = ["rax", "rcx", "rdx"];

                _sigilSortReverseWrapper = hooks.CreateReverseWrapper<SigilSortDelegate>(SigilSort);
                string[] asm = [
                    "use64",
                    "push rbp",
                    "mov rbp, rsp",
                    "sub rsp, 32",
                    .. volatileRegs.Select(x => $"push {x}"),
                    $"mov rax, {_sigilSortReverseWrapper.NativeFunctionPtr}",
                    "call rax",
                    .. volatileRegs.Select(x => $"pop {x}").Reverse(),
                    "mov rsp, rbp",
                    "pop rbp",
                ];

                _sigilSortHook = hooks.CreateAsmHook(asm, addr, AsmHookBehaviour.DoNotExecuteOriginal, 13).Activate();

                Memory.Instance.SafeWrite((nuint)(addr + 13), [0xEB]);
            });
        }

        if (config.AllowSigilPrediction)
        {
            addScan("IncrementSelectionPat", addr =>
            {
                var ptr = hooks.CreateWrapper<IncrementSelection>(addr);
                IncrementSelectionFn = Marshal.GetDelegateForFunctionPointer<IncrementSelection>(ptr);
            });

            static IntPtr GetPtrFromMov(IntPtr movAddr)
            {
                byte[] buf = new byte[4];
                Memory.Instance.ReadRaw((nuint)(movAddr + 3), buf);
                var rip = BitConverter.ToInt32(buf);

                return movAddr + 7 + rip;
            }

            addScan("RngContextPat", addr =>
            {
                ppRngContext = (RngContext**)GetPtrFromMov(addr);
            });

            addScan("GlobalStatePat", addr =>
            {
                ppGlobalState = (GlobalContext**)GetPtrFromMov(addr + 5);
            });

            addScan("SelectionContextPat", addr =>
            {
                ppSelectionContext = (SelectionContext**)GetPtrFromMov(addr + 8);
            });
        }
    }
}
