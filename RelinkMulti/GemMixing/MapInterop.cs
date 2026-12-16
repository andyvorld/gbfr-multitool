using System.Collections;
using System.Runtime.InteropServices;

namespace RelinkMulti.GemMixing;

public static class MapInterop
{
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct UnorderedMap<T> where T : unmanaged
    {
        public Node<T>* Head;
        public uint Count;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Node<T> where T : unmanaged
    {
        public Node<T>* Next;
        public Node<T>* Prev;
        public T Key;
        public IntPtr Val;
    }

    private class WrappedDict<T>(UnorderedMap<T> map) : IEnumerable<KeyValuePair<T, IntPtr>> where T : unmanaged
    {
        private unsafe class Enumerator(UnorderedMap<T> map) : IEnumerator<KeyValuePair<T, nint>>
        {
            private UnorderedMap<T> _map = map;
            private int _count = 0;

            private Node<T>* _current = map.Head;
            public KeyValuePair<T, nint> Current => new(_current->Key, _current->Val);

            object IEnumerator.Current => Current;

            public void Dispose() { }

            public bool MoveNext()
            {
                _current = _current->Next;
                _count++;

                return _count <= _map.Count;
            }

            public void Reset()
            {
                _count = 0;
                _current = _map.Head;
            }
        }

        public IEnumerator<KeyValuePair<T, nint>> GetEnumerator()
            => new Enumerator(map);

        IEnumerator IEnumerable.GetEnumerator()
             => GetEnumerator();
    }

    public static IEnumerable<KeyValuePair<T, IntPtr>> CreateDictionary<T>(in UnorderedMap<T> unorderedMap) where T : unmanaged
        => new WrappedDict<T>(unorderedMap);
}
