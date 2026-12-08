using System;
using System.Collections.Generic;
using System.IO;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Unicode;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using Path = System.IO.Path;

namespace Milestro.Tests
{
    public sealed class FontRegistryMemoryTests
    {
        private const string FontFileName = "LiberationSans-Bold.ttf.bytes";
        private const string ExpectedFamily = "Liberation Sans";

        [OneTimeSetUp]
        public void InitializeTextResources()
        {
            if (!Icu.IsLoaded())
            {
                var data = Resources.Load<TextAsset>("Milestro/icudtl.dat");
                Assert.That(data, Is.Not.Null, "The text fixture requires ICU data.");
                Icu.LoadIcuFronMemory(data.bytes);
            }
        }

        [Test]
        public void ByteArrayRegistrationCopiesTheBufferAndDeduplicatesByAlias()
        {
            var bytes = File.ReadAllBytes(FindFontFile());
            FontRegistry.RegisterFontFromMemory(bytes, "milestro-test-memory-array");

            // The registry owns a copy: wiping the caller's buffer must not break the font.
            Array.Clear(bytes, 0, bytes.Length);
            Assert.That(FontRegistry.GetRegisteredFontFamilyNames(), Does.Contain(ExpectedFamily));

            Assert.DoesNotThrow(() => FontRegistry.RegisterFontFromMemory(File.ReadAllBytes(FindFontFile()),
                "milestro-test-memory-array"));

            using var paragraph = BuildParagraph("Memory font");
            paragraph.Layout(400f);
            Assert.That(paragraph.GetRectsForRange(0, 6), Is.Not.Empty);
        }

        [Test]
        public void NativeArrayAndSpanRegistrationWorkWithoutAlias()
        {
            var bytes = File.ReadAllBytes(FindFontFile());
            using var native = new NativeArray<byte>(bytes, Allocator.Temp);
            Assert.DoesNotThrow(() => FontRegistry.RegisterFontFromMemory(native));
            Assert.DoesNotThrow(() => FontRegistry.RegisterFontFromMemory(new ReadOnlySpan<byte>(bytes)));
            Assert.That(FontRegistry.GetRegisteredFontFamilyNames(), Does.Contain(ExpectedFamily));
        }

        [Test]
        public void InvalidDataIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => FontRegistry.RegisterFontFromMemory((byte[])null!));
            Assert.Throws<ArgumentException>(() => FontRegistry.RegisterFontFromMemory(Array.Empty<byte>()));
            Assert.Throws<ArgumentException>(() => FontRegistry.RegisterFontFromMemory(default(NativeArray<byte>)));
            Assert.Throws<ArgumentNullException>(() => FontRegistry.RegisterFont((TextAsset)null!));
            Assert.Throws<Exception>(() => FontRegistry.RegisterFontFromMemory(new byte[512], "milestro-test-garbage"));
        }

        [Test]
        public void TextAssetThatIsNotAFontIsRejected()
        {
            var icu = Resources.Load<TextAsset>("Milestro/icudtl.dat");
            Assert.That(icu, Is.Not.Null);
            Assert.Throws<Exception>(() => FontRegistry.RegisterFont(icu));
        }

        private static string FindFontFile()
        {
            for (var directory = new DirectoryInfo(Application.dataPath); directory != null;
                 directory = directory.Parent)
            {
                var font = Path.Combine(directory.FullName, "tests", "data", "font", FontFileName);
                if (File.Exists(font)) return font;
            }

            Assert.Fail($"The text fixture requires tests/data/font/{FontFileName}.");
            return "";
        }

        private static Paragraph BuildParagraph(string text)
        {
            using var paragraphStyle = new ParagraphStyle();
            using var textStyle = new TextStyle { FontSize = 36f };
            textStyle.SetFontFamilies(new List<string> { ExpectedFamily });
            using var builder = new ParagraphBuilder(paragraphStyle);
            builder.PushStyle(textStyle);
            builder.AddText(text);
            return builder.Build();
        }
    }
}
