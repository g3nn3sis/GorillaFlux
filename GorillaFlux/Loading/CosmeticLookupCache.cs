using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GorillaTag;
using GorillaTag.CosmeticSystem;

namespace GorillaFlux;

internal sealed class CosmeticLookupCache
{
    private readonly ConditionalWeakTable<AllCosmeticsArraySO, Entry> _entries = new();

    internal bool TryGet(AllCosmeticsArraySO catalog, string id, out CosmeticSO? cosmetic)
    {
        cosmetic = null;
        if (string.IsNullOrEmpty(id))
            return false;
        var source = catalog.sturdyAssetRefs;
        if (source == null)
            return false;
        var entry = _entries.GetValue(catalog, _ => new Entry());
        lock (entry)
        {
            ResetIfChanged(entry, source);
            if (!entry.Results.TryGetValue(id, out var cached))
                return false;
            if (cached == null)
            {
                entry.Results.Remove(id);
                return false;
            }
            cosmetic = cached;
            return true;
        }
    }

    internal void Remember(AllCosmeticsArraySO catalog, string id, CosmeticSO? cosmetic)
    {
        if (string.IsNullOrEmpty(id) || cosmetic == null)
            return;
        var source = catalog.sturdyAssetRefs;
        if (source == null)
            return;
        var entry = _entries.GetValue(catalog, _ => new Entry());
        lock (entry)
        {
            ResetIfChanged(entry, source);
            entry.Results[id] = cosmetic;
        }
    }

    private static void ResetIfChanged(Entry entry, GTDirectAssetRef<CosmeticSO>[] source)
    {
        if (ReferenceEquals(entry.Source, source))
            return;
        entry.Source = source;
        entry.Results.Clear();
    }

    private sealed class Entry
    {
        internal GTDirectAssetRef<CosmeticSO>[]? Source;
        internal Dictionary<string, CosmeticSO> Results { get; } = new(StringComparer.Ordinal);
    }
}
