#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Input;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Canvas = UnityEngine.Canvas;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public abstract class TextInputPlayModeTestBase
    {
        protected const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        // 'A' (1) + '中' (1) + U+1F600 (2) + 'e' (1) + U+0301 (1) + 'B' (1) = 7 UTF-16 code units.
        protected const string MixedUtf16Text = "A中\U0001F600e\u0301B";

        protected GameObject canvasObject = null!;
        protected GameObject eventSystemObject = null!;
        protected EventSystem eventSystem = null!;
        protected ScriptedInputProvider provider = null!;
        protected IDisposable? providerRegistration;
        protected readonly List<GameObject> spawnedObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            HybridInputRuntime.ResetState();
            HybridInputRuntime.SetApplicationFocusOverrideForTests(true);

            eventSystemObject = new GameObject("TextInput Editing API EventSystem",
                typeof(EventSystem),
                typeof(TestInputModule));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
            spawnedObjects.Add(eventSystemObject);

            provider = new ScriptedInputProvider();
            providerRegistration = HybridInputRuntime.RegisterProvider(provider);
            HybridInputRuntime.SetProviderOverride(provider.Id);

            canvasObject = new GameObject("TextInput Editing API Canvas",
                typeof(RectTransform),
                typeof(Canvas));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            spawnedObjects.Add(canvasObject);
        }

        [TearDown]
        public void TearDown()
        {
            HybridInputRuntime.SetProviderOverride(null);
            providerRegistration?.Dispose();
            providerRegistration = null;
            HybridInputRuntime.SetApplicationFocusOverrideForTests(null);
            HybridInputRuntime.ResetState();

            for (var i = spawnedObjects.Count - 1; i >= 0; --i)
            {
                if (spawnedObjects[i] != null)
                {
                    Object.DestroyImmediate(spawnedObjects[i]);
                }
            }
            spawnedObjects.Clear();
        }

        protected TextInput CreateTextInput(string name,
            string text,
            float width = 320f,
            float height = 64f,
            float fontSize = 24f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvasObject.transform, false);
            var rectTransform = go.GetComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.sizeDelta = new Vector2(width, height);
            var input = go.AddComponent<TextInput>();
            input.size = fontSize;
            input.SetTextWithoutNotify(text);
            return input;
        }

        protected IEnumerator WaitForRenderedTexture(TextInput input, bool forceRepaint = false)
        {
            if (forceRepaint)
            {
                SetField(input, "paintDirty", true);
            }
            Canvas.ForceUpdateCanvases();
            for (var frame = 0; frame < 90; ++frame)
            {
                RenderTextureAtlas.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                var inFlight = (int)typeof(TextInput).GetField("m_inFlightSubmissions", PrivateInstance)!.GetValue(input)!;
                var paintDirty = (bool)typeof(TextInput).GetField("paintDirty", PrivateInstance)!.GetValue(input)!;
                if (input.Texture != null && !paintDirty && inFlight == 0)
                {
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail($"TextInput '{input.name}' did not complete GPU rendering within 90 frames.");
        }

        protected void DragPointer(TextInput input, Vector2 start, Vector2 end)
        {
            var down = new PointerEventData(eventSystem) { position = start, pressPosition = start, clickCount = 1 };
            input.OnPointerDown(down);
            var beginDrag = new PointerEventData(eventSystem) { position = start, pressPosition = start, dragging = true };
            input.OnBeginDrag(beginDrag);
            var drag = new PointerEventData(eventSystem) { position = end, pressPosition = start, dragging = true };
            input.OnDrag(drag);
            var endDrag = new PointerEventData(eventSystem) { position = end, pressPosition = start, dragging = false };
            input.OnEndDrag(endDrag);
        }

        protected IEnumerator SendKey(KeyCode key, params KeyCode[] modifiers)
        {
            var held = new KeyCode[modifiers.Length + 1];
            Array.Copy(modifiers, held, modifiers.Length);
            held[modifiers.Length] = key;
            provider.QueueFrame(new[] { HybridInputEvent.KeyState(key, true, Time.unscaledTimeAsDouble) }, held);
            yield return null;
            provider.QueueFrame(Array.Empty<HybridInputEvent>(), Array.Empty<KeyCode>());
            yield return null;
        }

        protected IEnumerator SendEvents(params HybridInputEvent[] events)
        {
            provider.QueueFrame(events, Array.Empty<KeyCode>());
            yield return null;
            provider.QueueFrame(Array.Empty<HybridInputEvent>(), Array.Empty<KeyCode>());
            yield return null;
        }

        protected IEnumerator SendEventsWithHeld(HybridInputEvent[] events, params KeyCode[] held)
        {
            provider.QueueFrame(events, held);
            yield return null;
        }

        protected static FakeKeyboardSource AttachFakeKeyboard(TextInput input, bool shouldHideMobileInput)
        {
            var source = new FakeKeyboardSource();
            input.shouldHideMobileInput = shouldHideMobileInput;
            SetField(input, "touchKeyboardController", new TextInputTouchKeyboardController(source));
            return source;
        }

        protected static bool IsTouchKeyboardActive(TextInput input)
        {
            var controller = (TextInputTouchKeyboardController)typeof(TextInput)
                .GetField("touchKeyboardController", PrivateInstance)!.GetValue(input)!;
            return controller.IsActive;
        }

        protected static EditableText? GetEditor(TextInput input)
        {
            return (EditableText?)typeof(TextInput).GetField("editableText", PrivateInstance)!.GetValue(input);
        }

        protected static void SetField(TextInput input, string name, object? value)
        {
            typeof(TextInput).GetField(name, PrivateInstance)!.SetValue(input, value);
        }

        protected static bool? GetSoftKeyboardOverride(TextInput input)
        {
            return (bool?)typeof(TextInput).GetField("softKeyboardOverride", PrivateInstance)!.GetValue(input);
        }

        protected static bool HasPendingFocus(TextInput input)
        {
            var registration = typeof(TextInput).GetField("inputRegistration", PrivateInstance)!.GetValue(input);
            return registration != null &&
                   (bool)registration.GetType().GetProperty("IsFocusPending", PrivateInstance)!.GetValue(registration)!;
        }

        protected readonly struct PixelStats
        {
            public readonly int WhitePixels;
            public readonly int RedPixels;
            public readonly int BluePixels;

            public PixelStats(int whitePixels, int redPixels, int bluePixels)
            {
                WhitePixels = whitePixels;
                RedPixels = redPixels;
                BluePixels = bluePixels;
            }
        }

        protected static PixelStats ReadPixelStats(TextInput input)
        {
            var texture = input.Texture;
            Assert.That(texture, Is.Not.Null, "Expected non-null rendered texture.");
            var width = texture!.width;
            var height = texture.height;
            var tempRenderTexture = RenderTexture.GetTemporary(width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            var readback = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            var previousActive = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, tempRenderTexture);
                RenderTexture.active = tempRenderTexture;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readback.Apply();
                var pixels = readback.GetPixels32();
                var white = 0;
                var red = 0;
                var blue = 0;
                for (var i = 0; i < pixels.Length; ++i)
                {
                    var p = pixels[i];
                    if (p.a < 20)
                    {
                        continue;
                    }
                    if (p.r > 180 && p.g > 180 && p.b > 180)
                    {
                        ++white;
                    }
                    else if (p.r > 160 && p.g < 60 && p.b < 60)
                    {
                        ++red;
                    }
                    else if (p.b > 150 && p.r < 60 && p.g < 60)
                    {
                        ++blue;
                    }
                }
                return new PixelStats(white, red, blue);
            }
            finally
            {
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(tempRenderTexture);
                Object.DestroyImmediate(readback);
            }
        }

        protected sealed class TestInputModule : BaseInputModule
        {
            public override void Process()
            {
            }
        }

        protected sealed class SpyMutatingFormatter : TextInputFormatter
        {
            public int FormatCalls { get; private set; }
            public bool MutateOnFormat { get; set; }

            public void ResetCounts()
            {
                FormatCalls = 0;
            }

            public override string Format(string text, int caret, out int newCaret)
            {
                ++FormatCalls;
                if (!MutateOnFormat)
                {
                    newCaret = caret;
                    return text;
                }
                newCaret = text.Length + 1;
                return text + "!";
            }
        }

        protected sealed class ScriptedInputProvider : IHybridInputProvider, IHybridInputFocusSessionProvider,
            IHybridInputKeyboardProvider
        {
            private IHybridInputEventSink? sessionSink;
            private readonly Queue<(HybridInputEvent[] events, KeyCode[] held)> frames =
                new Queue<(HybridInputEvent[], KeyCode[])>();

            public string Id => "editing-api-playmode-test";
            public int Priority => 100;
            public HybridInputProviderKind Kind => HybridInputProviderKind.Custom;
            public HybridInputCapabilities Capabilities =>
                HybridInputCapabilities.KeyState |
                HybridInputCapabilities.CommittedText |
                HybridInputCapabilities.Composition |
                HybridInputCapabilities.ImeControl;
            public HybridScrollCapability ScrollCapability => HybridScrollCapability.Unsupported;

            public void QueueFrame(HybridInputEvent[] events, KeyCode[] held)
            {
                frames.Enqueue((events, held));
            }

            public HybridInputProviderMatch Match(HybridInputEnvironment environment) =>
                HybridInputProviderMatch.Exact;

            public void Start(IHybridInputEventSink sink)
            {
            }

            public void Stop()
            {
                sessionSink = null;
                frames.Clear();
            }

            public void BeginFocusSession(IHybridInputEventSink nextSessionSink)
            {
                sessionSink = nextSessionSink;
            }

            public void EndFocusSession()
            {
                sessionSink = null;
            }

            public void SetImeEnabled(bool enabled)
            {
            }

            public void SetImeCursorPosition(Vector2 screenPosition)
            {
            }

            public void SetKeyboardOptions(HybridInputKeyboardOptions options)
            {
            }

            public void Collect(HybridInputCollectContext context)
            {
                if (frames.Count == 0)
                {
                    return;
                }

                var (events, held) = frames.Dequeue();
                if (sessionSink == null)
                {
                    return;
                }

                for (var i = 0; i < events.Length; ++i)
                {
                    sessionSink.Enqueue(events[i]);
                }
                sessionSink.ReplacePressedKeys(held);
            }
        }

        protected sealed class FakeKeyboardSource : ITextInputTouchKeyboardSource
        {
            public bool IsSupported => true;
            public bool IsInPlaceEditingAllowed => false;
            public bool TouchSupported => true;
            public RuntimePlatform Platform => RuntimePlatform.IPhonePlayer;
            public bool HideInput { get; set; }
            public int OpenCount { get; private set; }
            public FakeKeyboardHandle Keyboard { get; private set; } = null!;

            // Explicit: the interface returns an internal type, which a public member of this
            // protected nested class must not expose (CS0050).
            ITextInputTouchKeyboardHandle ITextInputTouchKeyboardSource.Open(string text,
                TouchScreenKeyboardType keyboardType,
                bool autocorrection,
                bool multiline,
                bool secure,
                bool alert,
                string textPlaceholder,
                int characterLimit)
            {
                ++OpenCount;
                Keyboard = new FakeKeyboardHandle(text, characterLimit);
                return Keyboard;
            }
        }

        protected sealed class FakeKeyboardHandle : ITextInputTouchKeyboardHandle
        {
            internal FakeKeyboardHandle(string text, int characterLimit)
            {
                Text = text;
                CharacterLimit = characterLimit;
            }

            public TouchScreenKeyboard? Keyboard => null;
            public string Text { get; set; }
            public bool Active { get; set; } = true;
            public TouchScreenKeyboard.Status Status { get; set; } = TouchScreenKeyboard.Status.Visible;
            public int CharacterLimit { get; set; }
            public bool CanGetSelection => true;
            public bool CanSetSelection => true;
            public RangeInt Selection { get; set; }
        }
    }
}
