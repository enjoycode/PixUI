using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PixUI;

public sealed class StylePropertyStore
{
    private Entry[]? _entries;
    private int _entryCount;
    private const int DefaultInitialCapacity = 2;

    public State? SetValue(StylePropertyId propertyId, State value)
    {
        State? oldValue = null;
        var index = FindEntry(propertyId);
        if (index >= 0)
        {
            ref var entry = ref UnsafeGetEntryRef(index);
            oldValue = entry.Value;
            entry = new Entry(propertyId, value);
        }
        else
        {
            InsertEntry(new Entry(propertyId, value), ~index);
        }

        return oldValue;
    }

    public bool TryGetValue<TValue>(StylePropertyId propertyId, [MaybeNullWhen(false)] out State<TValue> value)
    {
        if (TryGetEntry(propertyId, out var state))
        {
            value = (State<TValue>)state;
            return true;
        }

        value = null;
        return false;
    }

    public bool RemoveValue(StylePropertyId propertyId, [MaybeNullWhen(false)] out State value)
    {
        var index = FindEntry(propertyId);
        if (index >= 0)
        {
            value = UnsafeGetEntryRef(index).Value;
            RemoveEntryAt(index);
            return true;
        }

        value = null;
        return false;
    }

    public void OnOwnerDispose(object owner)
    {
        if (_entries == null || _entryCount == 0) return;
        for (var i = 0; i < _entryCount; i++)
        {
            ref var entry = ref UnsafeGetEntryRef(i);
            entry.Value.RemoveAllListener(owner);
            entry = default;
        }

        _entryCount = 0;
    }

    private bool TryGetEntry(int propertyId, [MaybeNullWhen(false)] out State value)
    {
        // <!> Very performance critical code: FindEntry has been manually inlined here.
        // This gives a ~20% speedup in micro-benchmarks.

        var lo = 0;
        var hi = _entryCount - 1;

        if (hi >= 0)
        {
            ref var entry0 = ref UnsafeGetEntryRef(0);

            do
            {
                // hi and lo are never negative: there's no overflow using unsigned math
                var i = (int)(((uint)hi + (uint)lo) >> 1);

                // nuint cast to force zero extend instead of sign extend
                ref var entry = ref Unsafe.Add(ref entry0, (nuint)i);

                var entryId = entry.Id;
                if (entryId == propertyId)
                {
                    value = entry.Value;
                    return true;
                }

                if (entryId < propertyId)
                {
                    lo = i + 1;
                }
                else
                {
                    hi = i - 1;
                }
            } while (lo <= hi);
        }

        value = null;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int FindEntry(int propertyId)
    {
        var lo = 0;
        var hi = _entryCount - 1;

        if (hi >= 0)
        {
            ref var entry0 = ref UnsafeGetEntryRef(0);

            do
            {
                // hi and lo are never negative: there's no overflow using unsigned math
                var i = (int)(((uint)hi + (uint)lo) >> 1);
                // nuint cast to force zero extend instead of sign extend
                ref var entry = ref Unsafe.Add(ref entry0, (nuint)i);

                var entryId = entry.Id;
                if (entryId == propertyId)
                {
                    return i;
                }

                if (entryId < propertyId)
                {
                    lo = i + 1;
                }
                else
                {
                    hi = i - 1;
                }
            } while (lo <= hi);
        }

        return ~lo;
    }

    private void InsertEntry(Entry entry, int entryIndex)
    {
        if (_entryCount > 0)
        {
            if (_entryCount == _entries!.Length)
            {
                var newSize = _entryCount == DefaultInitialCapacity
                    ? DefaultInitialCapacity * 2
                    : (int)(_entryCount * 1.5);

                var destEntries = new Entry[newSize];
                Array.Copy(_entries, 0, destEntries, 0, entryIndex);
                destEntries[entryIndex] = entry;
                Array.Copy(_entries, entryIndex, destEntries, entryIndex + 1, _entryCount - entryIndex);
                _entries = destEntries;
            }
            else
            {
                Array.Copy(_entries, entryIndex, _entries, entryIndex + 1, _entryCount - entryIndex);
                UnsafeGetEntryRef(entryIndex) = entry;
            }
        }
        else
        {
            _entries ??= new Entry[DefaultInitialCapacity];
            UnsafeGetEntryRef(0) = entry;
        }

        _entryCount++;
    }

    private void RemoveEntryAt(int index)
    {
        if (_entries is null) throw new IndexOutOfRangeException();

        Array.Copy(_entries, index + 1, _entries, index, _entryCount - index - 1);
        _entryCount--;
        UnsafeGetEntryRef(_entryCount) = default;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref Entry UnsafeGetEntryRef(int index)
    {
#if !DEBUG
        // This type is performance critical: in release mode, skip any bound check the JIT compiler couldn't elide.
        // The index parameter should always be correct when calling this method: no unchecked user input should get here.
        return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_entries!), (uint)index);
#else
        return ref _entries![index];
#endif
    }

    private readonly struct Entry
    {
        public readonly int Id;
        public readonly State Value;

        public Entry(int id, State value)
        {
            Id = id;
            Value = value;
        }
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly struct StylePropertyId : IEquatable<StylePropertyId>
{
    private StylePropertyId(int id)
    {
        Value = id;
    }

    public readonly int Value;

    public static implicit operator StylePropertyId(int value) => new(value);
    public static implicit operator int(StylePropertyId id) => id.Value;

    public bool Equals(StylePropertyId other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is StylePropertyId other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(StylePropertyId left, StylePropertyId right) => left.Equals(right);

    public static bool operator !=(StylePropertyId left, StylePropertyId right) => !(left == right);
}