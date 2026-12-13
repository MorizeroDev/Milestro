using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Events;
using Milestro.Model;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_6000_3_OR_NEWER && MILESTRO_UNITY_ACCESSIBILITY
using UnityEngine.Accessibility;
#endif

namespace Milestro.Tests
{
    public class TextBlockHyperlinkInteractionTests
    {
        private const BindingFlags DeclaredInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        [Test]
        public void FacadeUsesSerializableGetterOnlyNamedUnityEvent()
        {
            Assert.That(typeof(LinkClickedEventArgs).IsSealed, Is.True);
            Assert.That(typeof(LinkClickedEventArgs).IsSerializable, Is.True);
            Assert.That(typeof(LinkClickedEvent).IsSealed, Is.True);
            Assert.That(typeof(LinkClickedEvent).IsSerializable, Is.True);
            Assert.That(typeof(LinkHoverEvent).IsSerializable, Is.True);
            Assert.That(typeof(LinkHoverEventArgs).IsSerializable, Is.True);

            AssertGetterOnlyProperty(typeof(LinkClickedEventArgs), nameof(LinkClickedEventArgs.Href), typeof(string));
            AssertGetterOnlyProperty(typeof(LinkClickedEventArgs), nameof(LinkClickedEventArgs.Id), typeof(string));
            AssertGetterOnlyProperty(typeof(LinkHoverEventArgs), nameof(LinkHoverEventArgs.Href), typeof(string));
            AssertGetterOnlyProperty(typeof(LinkHoverEventArgs), nameof(LinkHoverEventArgs.Id), typeof(string));
            AssertGetterOnlyProperty(typeof(LinkHoverEventArgs), nameof(LinkHoverEventArgs.Hovered), typeof(bool));

            var fixture = CreateFixture();
            try
            {
                var field = typeof(TextBlock).GetField("m_OnLinkClicked", DeclaredInstance);
                Assert.That(field, Is.Not.Null);
                Assert.That(field!.IsPrivate, Is.True);
                Assert.That(field.FieldType, Is.EqualTo(typeof(LinkClickedEvent)));
                Assert.That(field.GetCustomAttributes(typeof(SerializeField), inherit: false).Any(), Is.True);

                var property = typeof(TextBlock).GetProperty("onLinkClicked", DeclaredInstance);
                Assert.That(property, Is.Not.Null);
                Assert.That(property!.PropertyType, Is.EqualTo(typeof(LinkClickedEvent)));
                Assert.That(property.GetMethod, Is.Not.Null);
                Assert.That(property.GetMethod!.IsPublic, Is.True);
                Assert.That(property.SetMethod, Is.Null);
                Assert.That(fixture.TextBlock.onLinkClicked, Is.SameAs(fixture.TextBlock.onLinkClicked));
                Assert.That(fixture.TextBlock.onLinkHoverChanged, Is.SameAs(fixture.TextBlock.onLinkHoverChanged));

                Assert.That(typeof(TextBlock).GetEvents(BindingFlags.Instance |
                                                       BindingFlags.Public |
                                                       BindingFlags.DeclaredOnly),
                    Is.Empty,
                    "TextBlock must not expose a second public C# event channel.");
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void SameRangePressAndReleaseInvokesPayloadOnce()
        {
            var fixture = CreateFixture();
            try
            {
                LinkClickedEventArgs? received = null;
                fixture.TextBlock.onLinkClicked.AddListener(value => received = value);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: -1);

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerUp(pointer);
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(received, Is.Not.Null);
                Assert.That(received!.Href, Is.EqualTo("same-target"));
                Assert.That(received.Id, Is.EqualTo("same-id"));
                Assert.That(fixture.Target.HitTestCalls, Is.EqualTo(2));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [TestCase(-1)]
        [TestCase(17)]
        public void HoverNotifiesOnlyWhenEnteringLeavingOrChangingOccurrence(int pointerId)
        {
            using var fixture = CreateFixture();
            var received = new List<LinkHoverEventArgs>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(received.Add);
            var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId);

            fixture.TextBlock.OnPointerEnter(pointer);
            fixture.TextBlock.OnPointerMove(pointer);
            var indicator = fixture.TextBlock.GetComponentInChildren<TextBlockLinkHoverIndicator>(true);
            Assert.That(indicator, Is.Not.Null);
            Assert.That(indicator!.enabled, Is.True);
            Assert.That(indicator.raycastTarget, Is.False);

            pointer.position = fixture.ScreenPoint(0.75f, 0.5f);
            fixture.TextBlock.OnPointerMove(pointer);
            fixture.TextBlock.OnPointerExit(pointer);
            fixture.TextBlock.OnPointerExit(pointer);

            Assert.That(received.Select(value => value.Hovered), Is.EqualTo(new[] { true, false, true, false }));
            Assert.That(received.All(value => value.Href == "same-target" && value.Id == "same-id"), Is.True);
            Assert.That(indicator.enabled, Is.False);
        }

        [Test]
        public void StationaryHoverRechecksLinksAfterScrollAndRestoresOnScrollBack()
        {
            using var fixture = CreateFixture();
            fixture.Target.UseGeometryHitTesting = true;
            fixture.Target.SetVerticalScrollLimit(100f);
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value => received.Add(value.Hovered));
            var pointer = fixture.PointerAt(0.25f, 0.2f, pointerId: -1);
            fixture.TextBlock.OnPointerEnter(pointer);

            fixture.Producer.scrollY = 50f;
            fixture.TickTextBlock();
            fixture.Producer.scrollY = 0f;
            fixture.TickTextBlock();

            Assert.That(received, Is.EqualTo(new[] { true, false, true }));
        }

        [Test]
        public void PendingGeometryHidesFeedbackAndResumesWithoutDuplicateHoverEvents()
        {
            using var fixture = CreateFixture();
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value => received.Add(value.Hovered));
            fixture.TextBlock.OnPointerEnter(fixture.PointerAt(0.25f, 0.5f, pointerId: -1));
            var indicator = fixture.TextBlock.GetComponentInChildren<TextBlockLinkHoverIndicator>(true);

            fixture.Target.GeometryAvailable = false;
            fixture.TickTextBlock();
            Assert.That(indicator!.enabled, Is.False);
            fixture.Target.MarkPaintChanged();
            fixture.Target.GeometryAvailable = true;
            fixture.TickTextBlock();

            Assert.That(indicator.enabled, Is.True);
            Assert.That(received, Is.EqualTo(new[] { true }));
        }

        [Test]
        public void ReplacingContentAndDisablingTextBlockEndHover()
        {
            using var fixture = CreateFixture();
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value => received.Add(value.Hovered));
            var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: -1);
            fixture.TextBlock.OnPointerEnter(pointer);

            fixture.Target.SetContent("plain text");
            fixture.TickTextBlock();
            fixture.Target.SetContent("first", new RichTextParser.LinkAnnotation("next-target", "", 0, 5, 0));
            fixture.TickTextBlock();
            fixture.TextBlock.enabled = false;
            fixture.TextBlock.enabled = true;
            fixture.TickTextBlock();

            Assert.That(received, Is.EqualTo(new[] { true, false, true, false }));
        }

        [Test]
        public void HoverExitListenerDisablingComponentPreventsNextLinkEntry()
        {
            using var fixture = CreateFixture();
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value =>
            {
                received.Add(value.Hovered);
                if (!value.Hovered)
                {
                    fixture.TextBlock.enabled = false;
                }
            });
            var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: -1);
            fixture.TextBlock.OnPointerEnter(pointer);
            pointer.position = fixture.ScreenPoint(0.75f, 0.5f);

            fixture.TextBlock.OnPointerMove(pointer);

            Assert.That(received, Is.EqualTo(new[] { true, false }));
            Assert.That(fixture.TextBlock.GetComponentInChildren<TextBlockLinkHoverIndicator>(true).enabled, Is.False);
        }

        [Test]
        public void HoverListenerDestroyingTextBlockReturnsWithoutPostCallbackAccess()
        {
            using var fixture = CreateFixture();
            var calls = 0;
            fixture.TextBlock.onLinkHoverChanged.AddListener(value =>
            {
                if (value.Hovered)
                {
                    ++calls;
                    UnityEngine.Object.DestroyImmediate(fixture.TextBlock);
                }
            });

            Assert.That(() => fixture.TextBlock.OnPointerEnter(fixture.PointerAt(0.25f, 0.5f, pointerId: -1)),
                Throws.Nothing);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void HoverUsesBuiltInHandCursorAndReleasesItsTextureOnDestroy()
        {
            var fixture = CreateFixture();
            Texture2D? cursor = null;
            try
            {
                Assert.That(fixture.TextBlock.linkHoverCursorEnabled, Is.True);
                Assert.That(fixture.TextBlock.linkHoverCursor, Is.Null);
                Assert.That(fixture.TextBlock.linkHoverColor.a, Is.GreaterThan(0f));
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: -1);
                fixture.TextBlock.OnPointerEnter(pointer);
                cursor = (Texture2D?)typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                    .GetValue(fixture.TextBlock);

                Assert.That(cursor, Is.Not.Null);
                Assert.That(cursor!.isReadable, Is.True);
                Assert.That(cursor.format, Is.EqualTo(TextureFormat.RGBA32));
                fixture.TextBlock.OnPointerMove(pointer);
                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.SameAs(cursor));

                fixture.TextBlock.OnPointerExit(pointer);
                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.Null);
            }
            finally
            {
                fixture.Dispose();
            }

            Assert.That(cursor == null, Is.True);
        }

        [Test]
        public void CursorCanBeDisabledWithoutSuppressingHoverPresentationOrEvents()
        {
            using var fixture = CreateFixture();
            fixture.TextBlock.linkHoverCursorEnabled = false;
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value => received.Add(value.Hovered));
            fixture.TextBlock.OnPointerEnter(fixture.PointerAt(0.25f, 0.5f, pointerId: -1));

            Assert.That(typeof(TextBlock).GetField("defaultLinkHoverCursor", DeclaredInstance)!
                .GetValue(fixture.TextBlock), Is.Null);
            Assert.That(fixture.TextBlock.GetComponentInChildren<TextBlockLinkHoverIndicator>(true).enabled, Is.True);
            fixture.TextBlock.linkHoverCursorEnabled = true;
            Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                .GetValue(fixture.TextBlock), Is.Not.Null);
            fixture.TextBlock.linkHoverCursorEnabled = false;
            Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                .GetValue(fixture.TextBlock), Is.Null);
            Assert.That(received, Is.EqualTo(new[] { true }));
        }

        [Test]
        public void CustomCursorOverridesHandAndClearingItRestoresDefaultHotspot()
        {
            var fixture = CreateFixture();
            var customCursor = new Texture2D(4, 4, TextureFormat.RGBA32, mipChain: false);
            customCursor.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            try
            {
                fixture.TextBlock.linkHoverCursor = customCursor;
                fixture.TextBlock.linkHoverCursorHotspot = new Vector2(2f, 3f);
                fixture.TextBlock.OnPointerEnter(fixture.PointerAt(0.25f, 0.5f, pointerId: -1));

                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.SameAs(customCursor));
                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursorHotspot", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.EqualTo(new Vector2(2f, 3f)));

                fixture.TextBlock.linkHoverCursor = null;
                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursor", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.Not.SameAs(customCursor));
                Assert.That(typeof(TextBlock).GetField("appliedLinkHoverCursorHotspot", DeclaredInstance)!
                    .GetValue(fixture.TextBlock), Is.EqualTo(TextBlockLinkHoverCursor.Hotspot));

                fixture.Dispose();
                Assert.That(customCursor != null, Is.True);
            }
            finally
            {
                fixture.Dispose();
                UnityEngine.Object.DestroyImmediate(customCursor);
            }
        }

        [Test]
        public void TransparentHoverStylesKeepEventsWithoutCreatingIndicator()
        {
            using var fixture = CreateFixture();
            fixture.TextBlock.linkHoverColor = Color.clear;
            fixture.TextBlock.linkHoverUnderlineThickness = 0f;
            var calls = 0;
            fixture.TextBlock.onLinkHoverChanged.AddListener(_ => ++calls);

            fixture.TextBlock.OnPointerEnter(fixture.PointerAt(0.25f, 0.5f, pointerId: -1));

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(fixture.TextBlock.GetComponentInChildren<TextBlockLinkHoverIndicator>(true), Is.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LinkHoverIndicatorPlacesUnderlineOnTheLayoutPhysicalSide(bool vertical)
        {
            var indicatorObject = new GameObject("hover indicator geometry",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextBlockLinkHoverIndicator));
            try
            {
                var indicator = indicatorObject.GetComponent<TextBlockLinkHoverIndicator>();
                var source = new Rect(10f, 20f, 40f, 60f);
                indicator.SetPresentation(new[] { source }, Color.clear, Color.red, 4f, vertical);

                var helper = new VertexHelper();
                var populate = typeof(TextBlockLinkHoverIndicator).GetMethod("OnPopulateMesh",
                    DeclaredInstance);
                Assert.That(populate, Is.Not.Null);
                populate!.Invoke(indicator, new object[] { helper });
                var vertices = new List<UIVertex>();
                helper.GetUIVertexStream(vertices);

                Assert.That(vertices, Is.Not.Empty);
                var minimum = vertices.Aggregate(vertices[0].position,
                    (current, vertex) => Vector3.Min(current, vertex.position));
                var maximum = vertices.Aggregate(vertices[0].position,
                    (current, vertex) => Vector3.Max(current, vertex.position));
                Assert.That(minimum.y, Is.EqualTo(source.yMin).Within(0.01f));
                if (vertical)
                {
                    Assert.That(minimum.x, Is.EqualTo(source.xMin).Within(0.01f));
                    Assert.That(maximum.x, Is.EqualTo(source.xMin + 4f).Within(0.01f));
                    Assert.That(maximum.y, Is.EqualTo(source.yMax).Within(0.01f));
                }
                else
                {
                    Assert.That(minimum.x, Is.EqualTo(source.xMin).Within(0.01f));
                    Assert.That(maximum.x, Is.EqualTo(source.xMax).Within(0.01f));
                    Assert.That(maximum.y, Is.EqualTo(source.yMin + 4f).Within(0.01f));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(indicatorObject);
            }
        }

        [Test]
        public void LinkHoverIndicatorSeparatesFillFromPlaceholderSkippedUnderlinesAndMergesAdjacentHorizontalRuns()
        {
            var indicatorObject = new GameObject("hover indicator placeholder geometry",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextBlockLinkHoverIndicator));
            try
            {
                var indicator = indicatorObject.GetComponent<TextBlockLinkHoverIndicator>();
                var fill = new[] { new Rect(10f, 20f, 130f, 22f) };
                var underline = new[]
                {
                    new Rect(10f, 20f, 30f, 22f),
                    new Rect(40f, 20f, 20f, 22f),
                    new Rect(92f, 20f, 48f, 22f)
                };
                indicator.SetPresentation(fill,
                    underline,
                    new Color(0.2f, 0.5f, 1f, 0.1f),
                    Color.cyan,
                    2f,
                    isVerticalLayout: false);

                var helper = new VertexHelper();
                var populate = typeof(TextBlockLinkHoverIndicator).GetMethod("OnPopulateMesh", DeclaredInstance);
                Assert.That(populate, Is.Not.Null);
                populate!.Invoke(indicator, new object[] { helper });
                var vertices = new List<UIVertex>();
                helper.GetUIVertexStream(vertices);

                // 1 fill quad (6 verts) + 2 underline quads after merging [10..40] and [40..60] (12 verts) = 18 verts.
                Assert.That(vertices, Has.Count.EqualTo(18));
                Assert.That(vertices[6].position.x, Is.EqualTo(10f).Within(0.01f));
                Assert.That(vertices[8].position.x, Is.EqualTo(60f).Within(0.01f));
                Assert.That(vertices[6].position.y, Is.EqualTo(20f).Within(0.01f));
                Assert.That(vertices[7].position.y, Is.EqualTo(22f).Within(0.01f));
                Assert.That(vertices[12].position.x, Is.EqualTo(92f).Within(0.01f));
                Assert.That(vertices[14].position.x, Is.EqualTo(140f).Within(0.01f));
                Assert.That(vertices[12].position.y, Is.EqualTo(20f).Within(0.01f));
                Assert.That(vertices[13].position.y, Is.EqualTo(22f).Within(0.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(indicatorObject);
            }
        }

        [Test]
        public void HoverRespectsFlowSliceAndIgnoresOtherPointerExits()
        {
            using var fixture = CreateFixture();
            fixture.TextBlock.SetFlowModeActive(true);
            fixture.TextBlock.SetFlowVisibleRange(true, 20f, 60f, 40f);
            var received = new List<bool>();
            fixture.TextBlock.onLinkHoverChanged.AddListener(value => received.Add(value.Hovered));
            var pointer = fixture.PointerAtFlowLocalDistance(30f, pointerId: 42);

            fixture.TextBlock.OnPointerEnter(pointer);
            fixture.TextBlock.OnPointerExit(fixture.PointerAt(0.25f, 0.5f, pointerId: 43));
            Assert.That(fixture.Target.LastNormalizedPoint.y, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(received, Is.EqualTo(new[] { true }));
            pointer.position = fixture.ScreenPointFromTop(0.25f, 10f);
            fixture.TextBlock.OnPointerMove(pointer);

            Assert.That(received, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void ListenerReenteringSameClickCannotRedeliverObservedPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                var reentered = false;
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 20);
                fixture.TextBlock.onLinkClicked.AddListener(_ =>
                {
                    ++calls;
                    if (!reentered)
                    {
                        reentered = true;
                        fixture.TextBlock.OnPointerClick(pointer);
                    }
                });

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ListenerCreatedSamePointerPressSurvivesOuterClick()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 21);
                fixture.TextBlock.onLinkClicked.AddListener(_ =>
                {
                    ++calls;
                    if (calls == 1)
                    {
                        fixture.TextBlock.OnPointerDown(pointer);
                    }
                });

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.EqualTo(2));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ListenerChangingTextCannotMakeObservedPressRetryable()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 22);
                fixture.TextBlock.onLinkClicked.AddListener(_ =>
                {
                    ++calls;
                    fixture.Producer.content = "listener changed text";
                });

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ListenerDisablingTextBlockCannotDeleteLaterPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 23);
                fixture.TextBlock.onLinkClicked.AddListener(_ =>
                {
                    ++calls;
                    fixture.TextBlock.enabled = false;
                });

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.enabled = true;
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.EqualTo(2));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ListenerDestroyingTextBlockReturnsWithoutPostCallbackAccess()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 24);
                fixture.TextBlock.onLinkClicked.AddListener(_ =>
                {
                    ++calls;
                    UnityEngine.Object.DestroyImmediate(fixture.TextBlock);
                });

                fixture.TextBlock.OnPointerDown(pointer);
                Assert.That(() => fixture.TextBlock.OnPointerClick(pointer), Throws.Nothing);
                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ThrowingListenerConsumesOldPressAndAllowsLaterPress()
        {
            var fixture = CreateFixture();
            try
            {
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 25);
                UnityAction<LinkClickedEventArgs> throwing = _ =>
                    throw new InvalidOperationException("listener failure");
                fixture.TextBlock.onLinkClicked.AddListener(throwing);

                fixture.TextBlock.OnPointerDown(pointer);
                Assert.Throws<InvalidOperationException>(() => fixture.TextBlock.OnPointerClick(pointer));
                Assert.That(() => fixture.TextBlock.OnPointerClick(pointer), Throws.Nothing);

                fixture.TextBlock.onLinkClicked.RemoveListener(throwing);
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void EqualPayloadDifferentOccurrenceDoesNotInvoke()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 4);
                fixture.TextBlock.OnPointerDown(pointer);

                pointer.position = fixture.ScreenPoint(0.75f, 0.5f);
                fixture.TextBlock.OnPointerClick(pointer);
                pointer.position = fixture.ScreenPoint(0.25f, 0.5f);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void MissingReleaseHitConsumesObservedPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 26);
                fixture.TextBlock.OnPointerDown(pointer);

                pointer.position = fixture.ScreenPoint(0.5f, 0.5f);
                fixture.TextBlock.OnPointerClick(pointer);
                pointer.position = fixture.ScreenPoint(0.25f, 0.5f);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void ContentGenerationChangeCancelsOldPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 5);
                fixture.TextBlock.OnPointerDown(pointer);

                fixture.Producer.content = "new layout generation";
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void DragCancelledClickAndDisableBothClearPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 6);
                fixture.TextBlock.OnPointerDown(pointer);
                pointer.eligibleForClick = false;
                fixture.TextBlock.OnPointerClick(pointer);

                pointer.eligibleForClick = true;
                fixture.TextBlock.OnPointerClick(pointer);
                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.enabled = false;
                fixture.TextBlock.enabled = true;
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void EventSystemCancelClearsEveryPendingPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var first = fixture.PointerAt(0.25f, 0.5f, pointerId: 61);
                var second = fixture.PointerAt(0.25f, 0.5f, pointerId: 62);
                fixture.TextBlock.OnPointerDown(first);
                fixture.TextBlock.OnPointerDown(second);

                fixture.TextBlock.OnCancel(new BaseEventData(fixture.EventSystem));
                fixture.TextBlock.OnPointerClick(first);
                fixture.TextBlock.OnPointerClick(second);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PointerUpWithoutClickClearsPressOnNextFrame()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: 7);
                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerUp(pointer);

                yield return null;
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void FlowSliceMapsOnlyVisibleMeshToNormalizedTargetCoordinates()
        {
            var fixture = CreateFixture();
            try
            {
                fixture.TextBlock.SetFlowModeActive(true);
                fixture.TextBlock.SetFlowVisibleRange(true, 20f, 60f, 40f);
                var pointer = fixture.PointerAtFlowLocalDistance(30f, pointerId: 8);

                fixture.TextBlock.OnPointerDown(pointer);

                Assert.That(fixture.Target.HitTestCalls, Is.EqualTo(1));
                Assert.That(fixture.Target.LastNormalizedPoint.x, Is.EqualTo(0.25f).Within(0.001f));
                Assert.That(fixture.Target.LastNormalizedPoint.y, Is.EqualTo(0.25f).Within(0.001f));

                pointer.position = fixture.ScreenPointFromTop(0.25f, 10f);
                fixture.TextBlock.OnPointerDown(pointer);
                Assert.That(fixture.Target.HitTestCalls, Is.EqualTo(1),
                    "Flow content outside the visible slice must not reach range hit testing.");
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void SecondaryMouseButtonNeverStartsLinkPress()
        {
            var fixture = CreateFixture();
            try
            {
                var calls = 0;
                fixture.TextBlock.onLinkClicked.AddListener(_ => ++calls);
                var pointer = fixture.PointerAt(0.25f, 0.5f, pointerId: -2);
                pointer.button = PointerEventData.InputButton.Right;

                fixture.TextBlock.OnPointerDown(pointer);
                fixture.TextBlock.OnPointerClick(pointer);

                Assert.That(calls, Is.Zero);
                Assert.That(fixture.Target.HitTestCalls, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void KeyboardAndControllerNavigateActivateAndShowFocus()
        {
            var fixture = CreateFixture();
            try
            {
                fixture.Target.SetContent("firstsecond",
                    new RichTextParser.LinkAnnotation("first-target", "first-id", 0, 5, 0),
                    new RichTextParser.LinkAnnotation("second-target", "second-id", 5, 11, 1));
                var accessibility = fixture.TextBlock.gameObject.AddComponent<TextBlockAccessibility>();
                var received = new List<string>();
                fixture.TextBlock.onLinkClicked.AddListener(value => received.Add(value.Href));

                accessibility.OnSelect(new BaseEventData(fixture.EventSystem));
                var indicator = fixture.TextBlock.GetComponentInChildren<TextBlockLinkFocusIndicator>(true);
                Assert.That(indicator, Is.Not.Null);
                Assert.That(indicator!.enabled, Is.True);

                accessibility.OnSubmit(new BaseEventData(fixture.EventSystem));
                accessibility.OnMove(new AxisEventData(fixture.EventSystem) { moveDir = MoveDirection.Right });
                accessibility.OnSubmit(new BaseEventData(fixture.EventSystem));

                Assert.That(received, Is.EqualTo(new[] { "first-target", "second-target" }));
                accessibility.OnDeselect(new BaseEventData(fixture.EventSystem));
                Assert.That(indicator.enabled, Is.False);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void NavigatingToOffscreenLinkScrollsItIntoView()
        {
            var fixture = CreateFixture();
            try
            {
                fixture.Target.SetGeometry(
                    new TextBlockLinkGeometry(0,
                        new[] { new Rect(10f, 10f, 80f, 20f) },
                        Array.Empty<TextBlockLinkBlockRange>()),
                    new TextBlockLinkGeometry(1,
                        new[] { new Rect(10f, 140f, 80f, 20f) },
                        Array.Empty<TextBlockLinkBlockRange>()));
                fixture.Target.SetVerticalScrollLimit(100f);
                var accessibility = fixture.TextBlock.gameObject.AddComponent<TextBlockAccessibility>();

                accessibility.OnSelect(new BaseEventData(fixture.EventSystem));
                accessibility.OnMove(new AxisEventData(fixture.EventSystem) { moveDir = MoveDirection.Down });

                Assert.That(fixture.Producer.scrollY, Is.EqualTo(60f).Within(0.001f));
            }
            finally
            {
                fixture.Dispose();
            }
        }

#if UNITY_6000_3_OR_NEWER && MILESTRO_UNITY_ACCESSIBILITY
        [Test]
        public void ScreenReaderHierarchyExposesTextAndLinksAndClearsOnDisable()
        {
            var fixture = CreateFixture();
            var previousHierarchy = AssistiveSupport.activeHierarchy;
            var hierarchy = new AccessibilityHierarchy();
            try
            {
                AssistiveSupport.activeHierarchy = hierarchy;
                fixture.Target.SetContent("a first b second c",
                    new RichTextParser.LinkAnnotation("first-target", "first-id", 2, 7, 0),
                    new RichTextParser.LinkAnnotation("second-target", "second-id", 10, 16, 1));
                var accessibility = fixture.TextBlock.gameObject.AddComponent<TextBlockAccessibility>();
                typeof(TextBlockAccessibility).GetMethod("Update", DeclaredInstance)!
                    .Invoke(accessibility, null);

                Assert.That(hierarchy.rootNodes.Count, Is.EqualTo(1));
                var container = hierarchy.rootNodes[0];
                Assert.That(container.role, Is.EqualTo(AccessibilityRole.Container));
                Assert.That(container.children.Select(node => node.role),
                    Is.EqualTo(new[]
                    {
                        AccessibilityRole.StaticText,
                        AccessibilityRole.Button,
                        AccessibilityRole.StaticText,
                        AccessibilityRole.Button,
                        AccessibilityRole.StaticText
                    }));
                Assert.That(container.children.Select(node => node.label),
                    Is.EqualTo(new[] { "a ", "first", " b ", "second", " c" }));
                Assert.That(container.children[1].hint, Is.EqualTo("Link"));
                hierarchy.RefreshNodeFrames();
                Assert.That(container.children[1].frame.width, Is.GreaterThan(0f));
                Assert.That(container.children[1].frame.height, Is.GreaterThan(0f));

                accessibility.enabled = false;
                Assert.That(hierarchy.rootNodes, Is.Empty);
            }
            finally
            {
                fixture.Dispose();
                AssistiveSupport.activeHierarchy = previousHierarchy;
            }
        }
#endif

        private static void AssertGetterOnlyProperty(Type owner, string name, Type propertyType)
        {
            var property = owner.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null);
            Assert.That(property!.PropertyType, Is.EqualTo(propertyType));
            Assert.That(property.GetMethod, Is.Not.Null);
            Assert.That(property.SetMethod, Is.Null);
        }

        private static Fixture CreateFixture()
        {
            return new Fixture();
        }

        private sealed class Fixture : IDisposable
        {
            private readonly GameObject root;
            private readonly EventSystem eventSystem;

            internal Fixture()
            {
                root = new GameObject("TextBlock hyperlink test canvas",
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster));
                root.SetActive(false);
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

                var eventObject = new GameObject("TextBlock hyperlink test EventSystem", typeof(EventSystem));
                eventObject.transform.SetParent(root.transform, false);
                eventSystem = eventObject.GetComponent<EventSystem>();

                var child = new GameObject("TextBlock hyperlink test target", typeof(RectTransform));
                child.transform.SetParent(root.transform, false);
                var rectTransform = child.GetComponent<RectTransform>();
                rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rectTransform.sizeDelta = new Vector2(200f, 100f);
                rectTransform.anchoredPosition = Vector2.zero;

                Producer = child.AddComponent<TextBlockRenderTextureProducer>();
                TextBlock = child.AddComponent<TextBlock>();
                Target = new LinkRenderTarget();
                Producer.DisposeRenderTarget();
                Producer.renderTargetFactory = () => Target;
                root.SetActive(true);
            }

            internal TextBlock TextBlock { get; }
            internal TextBlockRenderTextureProducer Producer { get; }
            internal LinkRenderTarget Target { get; }
            internal EventSystem EventSystem => eventSystem;

            internal void TickTextBlock()
            {
                typeof(TextBlock).GetMethod("Update", DeclaredInstance)!.Invoke(TextBlock, null);
            }

            internal PointerEventData PointerAt(float normalizedX, float normalizedY, int pointerId)
            {
                return new PointerEventData(eventSystem)
                {
                    pointerId = pointerId,
                    button = PointerEventData.InputButton.Left,
                    eligibleForClick = true,
                    position = ScreenPoint(normalizedX, normalizedY)
                };
            }

            internal PointerEventData PointerAtFlowLocalDistance(float distanceFromTop, int pointerId)
            {
                return new PointerEventData(eventSystem)
                {
                    pointerId = pointerId,
                    button = PointerEventData.InputButton.Left,
                    eligibleForClick = true,
                    position = ScreenPointFromTop(0.25f, distanceFromTop)
                };
            }

            internal Vector2 ScreenPoint(float normalizedX, float normalizedY)
            {
                var rect = TextBlock.rectTransform.rect;
                return ScreenPointForLocal(new Vector2(rect.xMin + rect.width * normalizedX,
                    rect.yMax - rect.height * normalizedY));
            }

            internal Vector2 ScreenPointFromTop(float normalizedX, float distanceFromTop)
            {
                var rect = TextBlock.rectTransform.rect;
                return ScreenPointForLocal(new Vector2(rect.xMin + rect.width * normalizedX,
                    rect.yMax - distanceFromTop));
            }

            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            private Vector2 ScreenPointForLocal(Vector2 localPoint)
            {
                var worldPoint = TextBlock.rectTransform.TransformPoint(localPoint);
                return RectTransformUtility.WorldToScreenPoint(null, worldPoint);
            }
        }

        private sealed class LinkRenderTarget : ITextBlockRenderTarget
        {
            private long generation = 1;
            private long contentVersion = 1;
            private string plainText = "firstsecond";
            private RichTextParser.LinkAnnotation[] links =
            {
                new RichTextParser.LinkAnnotation("same-target", "same-id", 0, 5, 0),
                new RichTextParser.LinkAnnotation("same-target", "same-id", 5, 11, 1)
            };
            private IReadOnlyList<TextBlockLinkGeometry> geometry = new[]
            {
                new TextBlockLinkGeometry(0,
                    new[] { new Rect(10f, 10f, 80f, 20f) },
                    Array.Empty<TextBlockLinkBlockRange>()),
                new TextBlockLinkGeometry(1,
                    new[] { new Rect(110f, 60f, 80f, 20f) },
                    Array.Empty<TextBlockLinkBlockRange>())
            };

            public Texture? OutputTexture => null;
            public Rect OutputUvRect => new Rect(0f, 0f, 1f, 1f);
            public int OutputWidth => 200;
            public int OutputHeight => 100;
            public bool HasOutput => false;
            public bool HasPendingWork => true;
            public long OutputVersion => 0;
            public Vector2 ScrollOffset { get; private set; }
            public Vector2 ContentSize => new Vector2(200f, 100f);
            public Vector2 ViewportSize => new Vector2(200f, 100f);
            public Vector2 MaxScrollOffset { get; private set; }
            public TextBlockHorizontalScrollState HorizontalScrollState => default;
            public bool IsVertical => false;
            public Exception? LastLayoutError => null;
            internal int HitTestCalls { get; private set; }
            internal Vector2 LastNormalizedPoint { get; private set; }
            internal bool UseGeometryHitTesting { get; set; }
            internal bool GeometryAvailable { get; set; } = true;

            public event Action<Milestro.Skia.UnitySkiaRenderTextureSurface.RenderSubmissionStatus>?
                RenderEventCompleted;

            public void MarkPropertiesChanged()
            {
                ++generation;
            }

            public void MarkContentChanged()
            {
                ++generation;
            }

            public void MarkPaintChanged()
            {
                ++generation;
            }

            public void InvalidateFailedOutput()
            {
                ++generation;
            }

            public bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit)
            {
                ++HitTestCalls;
                LastNormalizedPoint = normalizedViewportPoint;
                if (!GeometryAvailable)
                {
                    hit = default;
                    return false;
                }

                var occurrence = normalizedViewportPoint.x < 0.45f ? 0 :
                    normalizedViewportPoint.x > 0.55f ? 1 : -1;
                if (UseGeometryHitTesting)
                {
                    var point = new Vector2(normalizedViewportPoint.x * 200f,
                        normalizedViewportPoint.y * 100f) + ScrollOffset;
                    occurrence = -1;
                    foreach (var candidate in geometry)
                    {
                        if (candidate.Rects.Any(rect => rect.Contains(point)))
                        {
                            occurrence = candidate.Occurrence;
                            break;
                        }
                    }
                }

                foreach (var annotation in links)
                {
                    if (annotation.Occurrence == occurrence)
                    {
                        hit = new TextBlockLinkHit(annotation.Href, annotation.Id, occurrence, generation);
                        return true;
                    }
                }

                hit = default;
                return false;
            }

            public bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot)
            {
                snapshot = new TextBlockContentSnapshot(contentVersion, plainText, links);
                return true;
            }

            public bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long publishedGeneration)
            {
                publishedGeneration = generation;
                snapshot = new TextBlockLinkGeometrySnapshot(contentVersion,
                    null!,
                    links,
                    geometry,
                    new Vector2(0f, -ScrollOffset.y),
                    new Rect(0f, 0f, 200f, 100f),
                    new Vector2Int(200, 100));
                return GeometryAvailable;
            }

            internal void SetContent(string text, params RichTextParser.LinkAnnotation[] annotations)
            {
                plainText = text;
                links = annotations;
                ++contentVersion;
                ++generation;
            }

            internal void SetGeometry(params TextBlockLinkGeometry[] value)
            {
                geometry = value;
            }

            internal void SetVerticalScrollLimit(float value)
            {
                MaxScrollOffset = new Vector2(0f, value);
            }

            public bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot)
            {
                return TryGetLinkGeometrySnapshot(out snapshot, out _);
            }

            public bool Rebuild(TextBlockRenderViewport viewport,
                ColorSpace colorSpace,
                TextBlockRenderTargetSettings settings,
                bool forceText,
                UnityEngine.Object? logContext)
            {
                ScrollOffset = new Vector2(ScrollOffset.x,
                    Mathf.Clamp(viewport.RequestedScrollY, 0f, MaxScrollOffset.y));
                return true;
            }

            public void Dispose()
            {
            }
        }
    }
}
