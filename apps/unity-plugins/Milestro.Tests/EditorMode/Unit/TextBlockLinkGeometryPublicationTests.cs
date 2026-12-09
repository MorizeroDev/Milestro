using System;
using Milestro.Components.Internal;
using Milestro.RichTextParser;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    public class TextBlockLinkGeometryPublicationTests
    {
        [Test]
        public void PublicationStateIsValueTypeAndDefaultStateHasNoLinkWork()
        {
            Assert.That(typeof(TextBlockLinkGeometryPublication).IsValueType, Is.True);
            var publication = new TextBlockLinkGeometryPublication();
            Assert.That(publication.HasInFlight, Is.False);
            Assert.That(publication.InFlightCount, Is.Zero);
            Assert.That(publication.LatestSubmittedToken, Is.Zero);
            Assert.That(publication.TryGetPublished(out _, out _), Is.False);
            Assert.That(publication.TryGetPresentation(out _), Is.False);
        }

        [Test]
        public void SubmitPublishesSnapshotImmediatelyInSameFrameBeforeRenderCompletion()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var snapshot = Snapshot(new Rect(3f, 4f, 50f, 60f),
                new Vector2(7f, 8f),
                new Vector2Int(90, 100));

            var token = publication.Submit(hasGeometry: true, snapshot);
            Assert.That(token, Is.Not.Zero);
            Assert.That(publication.HasInFlight, Is.True);
            Assert.That(publication.InFlightCount, Is.EqualTo(1));
            Assert.That(publication.LatestSubmittedToken, Is.EqualTo(token));

            Assert.That(publication.TryGetPublished(out var published, out var generation), Is.True);
            Assert.That(generation, Is.Not.Zero);
            Assert.That(published.Paragraphs, Is.SameAs(snapshot.Paragraphs));
            Assert.That(published.Links, Is.SameAs(snapshot.Links));
            Assert.That(published.PaintPosition, Is.EqualTo(snapshot.PaintPosition));
            Assert.That(published.ClipRect, Is.EqualTo(snapshot.ClipRect));
            Assert.That(published.VisibleOutputSize, Is.EqualTo(snapshot.VisibleOutputSize));

            Assert.That(publication.TryGetPresentation(out var presented), Is.True);
            Assert.That(presented.PaintPosition, Is.EqualTo(snapshot.PaintPosition));

            Assert.That(publication.TryComplete(token + 1,
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out _),
                Is.False);

            Assert.That(publication.TryComplete(token,
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out var isLatest),
                Is.True);
            Assert.That(isLatest, Is.True);
            Assert.That(publication.HasInFlight, Is.False);
            Assert.That(publication.TryGetPublished(out published, out var completedGeneration), Is.True);
            Assert.That(completedGeneration, Is.EqualTo(generation));
            Assert.That(published.ClipRect, Is.EqualTo(snapshot.ClipRect));
        }

        [Test]
        public void SameFrameUnflushedOverwriteReplacesTailTokenAndPublishesNewestGeometry()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var first = Snapshot(new Rect(1f, 2f, 10f, 20f), Vector2.zero, new Vector2Int(20, 30));
            var second = Snapshot(new Rect(5f, 6f, 40f, 50f), new Vector2(3f, 4f), new Vector2Int(60, 70));

            var firstToken = publication.Submit(hasGeometry: true, first, replaceLastInFlight: false);
            Assert.That(publication.TryGetPublished(out _, out var firstGeneration), Is.True);

            var secondToken = publication.Submit(hasGeometry: true, second, replaceLastInFlight: true);
            Assert.That(secondToken, Is.GreaterThan(firstToken));
            Assert.That(publication.InFlightCount, Is.EqualTo(1),
                "Replacing an un-flushed atlas update must keep a 1-to-1 in-flight callback count.");
            Assert.That(publication.LatestSubmittedToken, Is.EqualTo(secondToken));

            Assert.That(publication.TryGetPublished(out var published, out var secondGeneration), Is.True);
            Assert.That(secondGeneration, Is.GreaterThan(firstGeneration));
            Assert.That(published.ClipRect, Is.EqualTo(second.ClipRect));
            Assert.That(published.PaintPosition, Is.EqualTo(second.PaintPosition));

            Assert.That(publication.TryCompleteNext(
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out var completedToken,
                    out var isLatest),
                Is.True);
            Assert.That(completedToken, Is.EqualTo(secondToken));
            Assert.That(isLatest, Is.True);
            Assert.That(publication.HasInFlight, Is.False);
        }

        [Test]
        public void MultiInFlightSubmissionsNeverBlockAndSupersededFailureDoesNotAffectLatestPublication()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var first = Snapshot(new Rect(1f, 2f, 3f, 4f), Vector2.one, new Vector2Int(10, 20));
            var second = Snapshot(new Rect(5f, 6f, 7f, 8f), Vector2.zero, new Vector2Int(30, 40));

            var firstToken = publication.Submit(hasGeometry: true, first, replaceLastInFlight: false);
            var secondToken = publication.Submit(hasGeometry: true, second, replaceLastInFlight: false);
            Assert.That(publication.InFlightCount, Is.EqualTo(2));
            Assert.That(publication.LatestSubmittedToken, Is.EqualTo(secondToken));
            Assert.That(publication.TryGetPublished(out var publishedBefore, out var generationBefore), Is.True);
            Assert.That(publishedBefore.ClipRect, Is.EqualTo(second.ClipRect));

            Assert.That(publication.TryCompleteNext(
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed,
                    out var completedFirst,
                    out var firstIsLatest),
                Is.True);
            Assert.That(completedFirst, Is.EqualTo(firstToken));
            Assert.That(firstIsLatest, Is.False,
                "An older superseded submission failing must not be treated as the latest submission.");
            Assert.That(publication.InFlightCount, Is.EqualTo(1));
            Assert.That(publication.TryGetPublished(out var publishedAfterStaleFail, out var generationAfterStaleFail),
                Is.True);
            Assert.That(generationAfterStaleFail, Is.EqualTo(generationBefore));
            Assert.That(publishedAfterStaleFail.ClipRect, Is.EqualTo(second.ClipRect));

            Assert.That(publication.TryCompleteNext(
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out var completedSecond,
                    out var secondIsLatest),
                Is.True);
            Assert.That(completedSecond, Is.EqualTo(secondToken));
            Assert.That(secondIsLatest, Is.True);
            Assert.That(publication.HasInFlight, Is.False);
        }

        [Test]
        public void OverflowInFlightQueueDrainsInStrictFifoOrderAndIdentifiesLatestToken()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var tokens = new long[6];
            for (var i = 0; i < tokens.Length; ++i)
            {
                tokens[i] = publication.Submit(
                    hasGeometry: true,
                    Snapshot(new Rect(i, i, 10f + i, 20f + i), Vector2.zero, new Vector2Int(50, 50)));
            }

            Assert.That(publication.InFlightCount, Is.EqualTo(tokens.Length));
            for (var i = 0; i < tokens.Length; ++i)
            {
                Assert.That(publication.TryCompleteNext(
                        UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped,
                        out var completedToken,
                        out var isLatest),
                    Is.True);
                Assert.That(completedToken, Is.EqualTo(tokens[i]));
                Assert.That(isLatest, Is.EqualTo(i == tokens.Length - 1));
            }

            Assert.That(publication.HasInFlight, Is.False);
            Assert.That(publication.TryCompleteNext(
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out _,
                    out _),
                Is.False);
        }

        [Test]
        public void SubmissionWithoutGeometryImmediatelyInvalidatesPreviousPublication()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var oldSnapshot = Snapshot(new Rect(1f, 2f, 3f, 4f), Vector2.one, new Vector2Int(10, 20));

            publication.Submit(hasGeometry: true, oldSnapshot);
            Assert.That(publication.TryGetPublished(out _, out var firstGeneration), Is.True);

            publication.Submit(hasGeometry: false, default);
            Assert.That(publication.TryGetPublished(out _, out var clearedGeneration), Is.False,
                "A submitted frame without hit geometry must immediately clear stale published geometry.");
            Assert.That(clearedGeneration, Is.GreaterThan(firstGeneration));
            Assert.That(publication.TryGetPresentation(out _), Is.False);
        }

        [Test]
        public void ClearInFlightAndResetRejectLateCompletionAndReleaseQueue()
        {
            var publication = new TextBlockLinkGeometryPublication();
            var snapshot = Snapshot(new Rect(1f, 1f, 10f, 10f), Vector2.zero, new Vector2Int(20, 20));

            var token = publication.Submit(hasGeometry: true, snapshot);
            publication.ClearInFlight();
            Assert.That(publication.HasInFlight, Is.False);
            Assert.That(publication.TryComplete(token,
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out _),
                Is.False);
            Assert.That(publication.TryGetPublished(out _, out _), Is.True,
                "Clearing in-flight callbacks on surface resize must not discard published geometry until invalidated.");

            var teardownToken = publication.Submit(hasGeometry: true, snapshot);
            publication.Reset();
            Assert.That(publication.HasInFlight, Is.False);
            Assert.That(publication.TryComplete(teardownToken,
                    UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn,
                    out _),
                Is.False);
            Assert.That(publication.TryGetPublished(out _, out _), Is.False);
            Assert.That(publication.TryGetPresentation(out _), Is.False);
        }

        [Test]
        public void ViewportSnapshotComparisonDetectsEveryGeometryChangingInput()
        {
            var baseline = TextBlockRenderViewport.Fixed(new Vector2Int(100, 50),
                default,
                Vector2.zero,
                Vector2.zero);
            var same = TextBlockRenderViewport.Fixed(new Vector2Int(100, 50),
                default,
                Vector2.zero,
                Vector2.zero);

            Assert.That(baseline.Matches(same), Is.True);
            Assert.That(baseline.Matches(TextBlockRenderViewport.Fixed(new Vector2Int(101, 50),
                default,
                Vector2.zero,
                Vector2.zero)), Is.False);
            Assert.That(baseline.Matches(TextBlockRenderViewport.Fixed(new Vector2Int(100, 50),
                default,
                new Vector2(1f, 0f),
                Vector2.zero)), Is.False);
            Assert.That(baseline.Matches(TextBlockRenderViewport.Fixed(new Vector2Int(100, 50),
                default,
                Vector2.zero,
                new Vector2(0f, 1f))), Is.False);
            Assert.That(baseline.Matches(TextBlockRenderViewport.Invisible(new Vector2Int(100, 50), default)), Is.False);
        }

        private static TextBlockLinkGeometrySnapshot Snapshot(Rect clip,
            Vector2 paint,
            Vector2Int visibleOutput)
        {
            return new TextBlockLinkGeometrySnapshot(1,
                null!,
                new[] { new LinkAnnotation("href", "id", 0, 1, 0) },
                Array.Empty<TextBlockLinkGeometry>(),
                paint,
                clip,
                visibleOutput);
        }
    }
}
