using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using GorillaFlux.Core;
using GorillaTag;
using GorillaTag.CosmeticSystem;

namespace GorillaFlux.Features.Cosmetics;

internal sealed class CosmeticLookupFeature : Feature
{
    private static CosmeticLookupFeature? _active;
    private readonly ConfigEntry<bool> _enabled;
    private readonly ConditionalWeakTable<AllCosmeticsArraySO, Entry> _entries = new();

    internal CosmeticLookupFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Loading", "CacheCosmeticLookups", true, "Reuse successful cosmetic catalog lookups while the same catalog array is loaded.");
    }

    internal override string Name => "Cosmetic lookup cache";
    internal override bool IsEnabled => _enabled.Value;
    internal static CosmeticLookupFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Require(typeof(CosmeticLookupPatch));
    }

    internal override void OnDisable() => _active = null;

    internal bool TryGet(AllCosmeticsArraySO catalog, string id, out CosmeticSO? cosmetic)
    {
        cosmetic = null;
        if (string.IsNullOrEmpty(id) || catalog.sturdyAssetRefs is not { } source)
            return false;
        var entry = _entries.GetValue(catalog, static _ => new Entry());
        lock (entry)
        {
            entry.ResetIfChanged(source);
            if (!entry.Results.TryGetValue(id, out var cached))
                return false;
            var cachedAssetDestroyed = cached == null;
            if (cachedAssetDestroyed)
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
        if (string.IsNullOrEmpty(id) || cosmetic == null || catalog.sturdyAssetRefs is not { } source)
            return;
        var entry = _entries.GetValue(catalog, static _ => new Entry());
        lock (entry)
        {
            entry.ResetIfChanged(source);
            entry.Results[id] = cosmetic;
        }
    }

    private sealed class Entry
    {
        private GTDirectAssetRef<CosmeticSO>[]? _source;

        internal Dictionary<string, CosmeticSO> Results { get; } = new(StringComparer.Ordinal);

        internal void ResetIfChanged(GTDirectAssetRef<CosmeticSO>[] source)
        {
            if (ReferenceEquals(_source, source))
                return;
            _source = source;
            Results.Clear();
        }
    }
}
