using System;
using System.Collections.Generic;
using System.Text;
using Milestro.Binding;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using Milestro.Util;
using Paraparty.UnityNative;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace Milestro.Skia
{
    public static class FontRegistry
    {
        private static readonly object FontFamilyConfigurationSyncLock = new object();

        public static unsafe Font ResolveFont(string familyName,
                                              int weight = FontWeight.Normal,
                                              float size = 16f,
                                              bool fallbackToSystem = true)
        {
            FontFamilyParser.TryParseFontFamilyList(familyName ?? "", out var familyTokens);
            return ResolveFontFamilyTokens(familyTokens, weight, size, fallbackToSystem);
        }

        public static Font ResolveFontFromFamilies(IEnumerable<string> familyNames,
                                                   int weight = FontWeight.Normal,
                                                   float size = 16f,
                                                   bool fallbackToSystem = true)
        {
            return ResolveFontFamilyTokens(FontFamilyDeclaration.ToBareTokens(familyNames),
                weight,
                size,
                fallbackToSystem);
        }

        public static Font ResolveFontFromFamilyTokens(IEnumerable<FontFamilyToken> familyTokens,
                                                       int weight = FontWeight.Normal,
                                                       float size = 16f,
                                                       bool fallbackToSystem = true)
        {
            return ResolveFontFamilyTokens(familyTokens,
                weight,
                size,
                fallbackToSystem);
        }

        internal static void ApplyTextStyleFontFamilyTokens(IntPtr textStyle, IEnumerable<FontFamilyToken> familyTokens)
        {
            SyncFontFamilyConfiguration();
            unsafe
            {
                var payload = BuildFontFamilyPayload(familyTokens);
                using var families = new UnmanagedStringArray(payload.Names);
                fixed (int* kinds = payload.Kinds)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetFontFamilyTokens(textStyle,
                        families.Ptr,
                        kinds,
                        families.Length));
                }
            }
        }

        internal static void ApplyStrutStyleFontFamilyTokens(IntPtr strutStyle, IEnumerable<FontFamilyToken> familyTokens)
        {
            SyncFontFamilyConfiguration();
            unsafe
            {
                var payload = BuildFontFamilyPayload(familyTokens);
                using var families = new UnmanagedStringArray(payload.Names);
                fixed (int* kinds = payload.Kinds)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutStrutStyleSetFontFamilyTokens(strutStyle,
                        families.Ptr,
                        kinds,
                        families.Length));
                }
            }
        }

        private static unsafe Font ResolveFontFamilyTokens(IEnumerable<FontFamilyToken> familyTokens,
                                                          int weight,
                                                          float size,
                                                          bool fallbackToSystem)
        {
            SyncFontFamilyConfiguration();
            var payload = BuildFontFamilyPayload(familyTokens);
            using var families = new UnmanagedStringArray(payload.Names);
            fixed (int* kinds = payload.Kinds)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryResolveTypefaceFromFamilyTokens(out var font,
                    families.Ptr,
                    kinds,
                    families.Length,
                    weight,
                    size,
                    fallbackToSystem ? 1 : 0));
                return new Font(font);
            }
        }

        internal static void SyncFontFamilyConfiguration()
        {
            lock (FontFamilyConfigurationSyncLock)
            {
                var configuration = MilestroConfiguration.Configuration?.FontFamily;
                if (configuration == null || !configuration.HasKeywordMappings)
                {
                    unsafe
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryResetFontFamilyKeywordMappings());
                    }
                    return;
                }
                var keywords = new List<string>();
                var keywordSizes = new List<ulong>();
                var names = new List<string>();
                var kinds = new List<int>();
                var counts = new List<uint>();
                foreach (var mapping in configuration.GetKeywordMappings())
                {
                    keywords.Add(mapping.Key);
                    keywordSizes.Add((ulong)Encoding.UTF8.GetByteCount(mapping.Key));
                    var start = names.Count;
                    foreach (var token in mapping.Value)
                    {
                        if (token.Value.Length == 0)
                        {
                            continue;
                        }
                        names.Add(token.Value);
                        kinds.Add((int)token.Kind);
                    }
                    counts.Add(checked((uint)(names.Count - start)));
                }
                unsafe
                {
                    using var keywordArray = new UnmanagedStringArray(keywords);
                    using var familyArray = new UnmanagedStringArray(names);
                    var kindArray = kinds.ToArray();
                    var keywordSizeArray = keywordSizes.ToArray();
                    var countArray = counts.ToArray();
                    fixed (int* kindPtr = kindArray)
                    fixed (ulong* keywordSizePtr = keywordSizeArray)
                    fixed (uint* countPtr = countArray)
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryReplaceFontFamilyKeywordMappings(
                            keywordArray.Ptr, keywordSizePtr, familyArray.Ptr, kindPtr, countPtr, keywordArray.Length));
                    }
                }
            }
        }

        private static FontFamilyPayload BuildFontFamilyPayload(IEnumerable<FontFamilyToken> familyTokens)
        {
            var names = new List<string>();
            var kinds = new List<int>();
            if (familyTokens != null)
            {
                foreach (var token in familyTokens)
                {
                    if (token.Value.Length == 0)
                    {
                        continue;
                    }

                    names.Add(token.Value);
                    kinds.Add((int)token.Kind);
                }
            }

            return new FontFamilyPayload(names, kinds.ToArray());
        }

        private sealed class FontFamilyPayload
        {
            public FontFamilyPayload(List<string> names, int[] kinds)
            {
                Names = names;
                Kinds = kinds;
            }

            public List<string> Names { get; }

            public int[] Kinds { get; }
        }

        public static void RegisterFontFromPath(string path)
        {
            var payload = Encoding.UTF8.GetBytes(path ?? "");
            unsafe
            {
                fixed (byte* pathPtr = payload)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryRegisterFontFromFile(pathPtr,
                        (ulong)payload.Length));
                }
            }
        }

        /// <summary>
        /// Registers a font from raw font file bytes (TTF/OTF/TTC/WOFF2), for example data loaded from
        /// Android StreamingAssets, Addressables or an encrypted AssetBundle. The bytes are copied, so the
        /// source buffer may be released or reused as soon as the call returns.
        /// </summary>
        /// <param name="data">Complete font file contents.</param>
        /// <param name="alias">
        /// Optional unique registration key. Registering the same alias again is a no-op. When null or empty,
        /// a hash of <paramref name="data"/> is used instead, so identical bytes are registered only once.
        /// </param>
        public static void RegisterFontFromMemory(byte[] data, string? alias = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            RegisterFontFromMemory(new ReadOnlySpan<byte>(data), alias);
        }

        /// <inheritdoc cref="RegisterFontFromMemory(byte[], string)"/>
        public static void RegisterFontFromMemory(ReadOnlySpan<byte> data, string? alias = null)
        {
            if (data.IsEmpty)
            {
                throw new ArgumentException("Font data must not be empty.", nameof(data));
            }

            unsafe
            {
                fixed (byte* dataPtr = data)
                {
                    RegisterFontFromMemoryPointer(dataPtr, (ulong)data.Length, alias);
                }
            }
        }

        /// <inheritdoc cref="RegisterFontFromMemory(byte[], string)"/>
        public static void RegisterFontFromMemory(NativeArray<byte> data, string? alias = null)
        {
            if (!data.IsCreated || data.Length == 0)
            {
                throw new ArgumentException("Font data must be a created, non-empty NativeArray.", nameof(data));
            }

            unsafe
            {
                RegisterFontFromMemoryPointer((byte*)data.GetUnsafeReadOnlyPtr(), (ulong)data.Length, alias);
            }
        }

        /// <summary>
        /// Registers the bytes of a <see cref="TextAsset"/> (for example a font renamed to <c>.bytes</c>)
        /// without allocating a managed copy.
        /// </summary>
        public static void RegisterFont(TextAsset fontAsset, string? alias = null)
        {
            if (fontAsset == null)
            {
                throw new ArgumentNullException(nameof(fontAsset));
            }

            RegisterFontFromMemory(fontAsset.GetData<byte>(), alias);
        }

        private static unsafe void RegisterFontFromMemoryPointer(byte* data, ulong size, string? alias)
        {
            var aliasPayload = Encoding.UTF8.GetBytes(alias ?? "");
            fixed (byte* aliasPtr = aliasPayload)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryRegisterFontFromMemory(data,
                    size,
                    aliasPtr,
                    (ulong)aliasPayload.Length));
            }
        }

        public static List<string> GetRegisteredFontFamilyNames()
        {
            var list = IntPtr.Zero;
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryGetRegisteredFontFamilyList(out list));
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFamilyListGetSize(list, out var size));

                var fontFamilyNames = new List<string>(ToListCapacity(size));
                for (ulong i = 0; i < size; i++)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFamilyListRefElementAt(list, out var familyInfo, i));
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFamilyInfoGetName(familyInfo,
                        out var namePtr,
                        out var nameSize));
                    fontFamilyNames.Add(NativeUtf8Util.ReadBorrowed(namePtr, nameSize));
                }

                return fontFamilyNames;
            }
            finally
            {
                if (list != IntPtr.Zero)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFamilyListDestroy(ref list));
                }
            }
        }

        public static List<FontFaceInfo> GetRegisteredFontFaces()
        {
            var list = IntPtr.Zero;
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontRegistryGetRegisteredFontFaceList(out list));
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceListGetSize(list, out var size));

                var fontFaces = new List<FontFaceInfo>(ToListCapacity(size));
                for (ulong i = 0; i < size; i++)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceListRefElementAt(list, out var faceInfo, i));
                    fontFaces.Add(ReadFontFaceInfo(faceInfo));
                }

                return fontFaces;
            }
            finally
            {
                if (list != IntPtr.Zero)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceListDestroy(ref list));
                }
            }
        }

        private static FontFaceInfo ReadFontFaceInfo(IntPtr faceInfo)
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetSourcePath(faceInfo,
                out var sourcePathPtr,
                out var sourcePathSize));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetFamilyName(faceInfo,
                out var familyNamePtr,
                out var familyNameSize));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetFaceIndex(faceInfo, out var faceIndex));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetInstanceIndex(faceInfo, out var instanceIndex));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetPackedIndex(faceInfo, out var packedIndex));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetWeight(faceInfo, out var weight));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetWidth(faceInfo, out var width));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetSlant(faceInfo, out var slant));
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaFontFaceInfoGetFixedPitch(faceInfo, out var fixedPitch));

            return new FontFaceInfo
            {
                SourcePath = NativeUtf8Util.ReadBorrowed(sourcePathPtr, sourcePathSize),
                FamilyName = NativeUtf8Util.ReadBorrowed(familyNamePtr, familyNameSize),
                FaceIndex = faceIndex,
                InstanceIndex = instanceIndex,
                PackedIndex = packedIndex,
                Weight = weight,
                Width = width,
                Slant = slant,
                FixedPitch = fixedPitch != 0,
            };
        }

        private static int ToListCapacity(ulong size)
        {
            return size > int.MaxValue ? int.MaxValue : (int)size;
        }
    }
}
