using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GorillaFlux.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace GorillaFlux.Features.Loading;

internal sealed class BuilderTextureArrayFeature : Feature
{
    private const string TextureArrayProperty = "_BaseMapArray";
    private const string TextureArrayIndexProperty = "_BaseMapArrayIndex";
    private static BuilderTextureArrayFeature? _active;
    private readonly ConfigEntry<bool> _enabled;
    private readonly ConfigEntry<bool> _copyOnGpu;
    private readonly List<Texture2D> _builtFrom = new();
    private Texture2DArray? _built;
    private int _builtWidth;
    private int _builtHeight;

    internal BuilderTextureArrayFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Loading", "ShareMonkeBlocksTextureArray", true, "Build the Monke Blocks piece texture array once with 8-bit pixel copies and reuse it for every table built from the same textures. The pixels are identical to the game's own build; it removes about 0.7 s of main-thread work after the first frame.");
        _copyOnGpu = Config.Bind("Loading", "CopyMonkeBlocksTexturesOnGpu", true, "Copy the compressed Monke Blocks piece textures straight into a compressed array on the GPU instead of decoding them on the CPU. Removes about 0.4 s of startup work and about 67 MB of video memory. Full-size texels are identical; smaller mip levels come from the game's own compressed mips instead of being regenerated, so distant pieces can differ very slightly. Falls back to the CPU build when the textures do not all share one format and size.");
    }

    internal override string Name => "Monke Blocks texture array";
    internal override bool IsEnabled => _enabled.Value;
    internal static BuilderTextureArrayFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Require(typeof(BuilderTextureArrayPatch));
    }

    internal override void OnDisable()
    {
        _active = null;
        _built = null;
        _builtFrom.Clear();
    }

    internal bool BuildSharedMaterial(BuilderTableDataRenderData? renderData)
    {
        if (renderData == null || renderData.sharedTexArray != null)
            return false;
        var startedAt = Clock.Now;
        string source;
        if (CanReuseFor(renderData))
        {
            renderData.sharedTexArray = _built;
            source = "reused";
        }
        else if (_copyOnGpu.Value && CopyOnGpu(renderData) is { } copied)
        {
            Remember(copied, renderData);
            source = $"copied on the GPU as {copied.graphicsFormat}";
        }
        else
        {
            Remember(BuildArray(renderData), renderData);
            source = "built on the CPU";
        }
        BindMaterials(renderData);
        Log.LogInfo($"Monke Blocks texture array for {renderData.textures.Count} textures {source} in {Clock.MsSince(startedAt):F0}ms.");
        return true;
    }

    private static void BindMaterials(BuilderTableDataRenderData renderData)
    {
        renderData.sharedMaterial.SetTexture(TextureArrayProperty, renderData.sharedTexArray);
        renderData.sharedMaterialIndirect.SetTexture(TextureArrayProperty, renderData.sharedTexArray);
        renderData.sharedMaterialIndirect.enableInstancing = true;
        for (var index = 0; index < renderData.textures.Count; index++)
        {
            var material = new Material(renderData.sharedMaterial);
            material.SetInt(TextureArrayIndexProperty, index);
            renderData.perTextureMaterial.Add(material);
            var block = new MaterialPropertyBlock();
            block.SetInt(TextureArrayIndexProperty, index);
            renderData.perTexturePropertyBlock.Add(block);
        }
    }

    private bool CanReuseFor(BuilderTableDataRenderData renderData)
    {
        var builtArrayStillExists = _built != null;
        if (!builtArrayStillExists || _builtWidth != renderData.texWidth || _builtHeight != renderData.texHeight)
            return false;
        var textures = renderData.textures;
        if (textures.Count != _builtFrom.Count)
            return false;
        for (var index = 0; index < textures.Count; index++)
            if (!ReferenceEquals(textures[index], _builtFrom[index]))
                return false;
        return true;
    }

    private static Texture2DArray BuildArray(BuilderTableDataRenderData renderData)
    {
        var textures = renderData.textures;
        var array = new Texture2DArray(renderData.texWidth, renderData.texHeight, textures.Count, TextureFormat.RGBA32, mipChain: true);
        renderData.sharedTexArray = array;
        array.filterMode = FilterMode.Point;
        for (var index = 0; index < textures.Count; index++)
            array.SetPixels32(textures[index].GetPixels32(), index);
        array.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return array;
    }

    private static Texture2DArray? CopyOnGpu(BuilderTableDataRenderData renderData)
    {
        var textures = renderData.textures;
        var gpuCanCopyIntoArrays = (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) != 0;
        if (!gpuCanCopyIntoArrays || textures.Count == 0 || textures[0] == null)
            return null;
        var format = textures[0].graphicsFormat;
        var fullMipCount = FullMipCount(renderData.texWidth, renderData.texHeight);
        foreach (var texture in textures)
            if (!MatchesArraySlice(texture, format, renderData.texWidth, renderData.texHeight, fullMipCount))
                return null;
        var array = new Texture2DArray(renderData.texWidth, renderData.texHeight, textures.Count, format, TextureCreationFlags.MipChain | TextureCreationFlags.DontInitializePixels);
        renderData.sharedTexArray = array;
        array.filterMode = FilterMode.Point;
        for (var index = 0; index < textures.Count; index++)
            Graphics.CopyTexture(textures[index], 0, array, index);
        return array;
    }

    private static bool MatchesArraySlice(Texture2D? texture, GraphicsFormat format, int width, int height, int mipCount) =>
        texture != null && texture.graphicsFormat == format && texture.width == width && texture.height == height && texture.mipmapCount == mipCount;

    private static int FullMipCount(int width, int height)
    {
        var mipCount = 1;
        for (var size = Math.Max(width, height); size > 1; size >>= 1)
            mipCount++;
        return mipCount;
    }

    private void Remember(Texture2DArray array, BuilderTableDataRenderData renderData)
    {
        _built = array;
        _builtWidth = renderData.texWidth;
        _builtHeight = renderData.texHeight;
        _builtFrom.Clear();
        _builtFrom.AddRange(renderData.textures);
    }
}
