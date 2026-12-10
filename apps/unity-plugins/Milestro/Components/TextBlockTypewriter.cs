using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Util;
using UnityEngine;
using UnityEngine.Events;

namespace Milestro.Components
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Milestro/Text Block Typewriter")]
    public class TextBlockTypewriter : MonoBehaviour
    {
        private const float Epsilon = 1e-5f;

        [Serializable]
        public struct PunctuationPauseRule
        {
            public string characters;
            public float multiplier;

            public PunctuationPauseRule(string characters, float multiplier)
            {
                this.characters = characters ?? string.Empty;
                this.multiplier = multiplier;
            }
        }

        private readonly struct ResolvedTimelineEvent
        {
            public ResolvedTimelineEvent(int graphemeIndex, NarrativeTimelineEvent timelineEvent)
            {
                GraphemeIndex = graphemeIndex;
                Event = timelineEvent;
            }

            public int GraphemeIndex { get; }
            public NarrativeTimelineEvent Event { get; }
        }

        [SerializeField][Min(0f)] private float m_charactersPerSecond = 30f;
        [SerializeField][Min(0f)] private float m_fadeGraphemes;
        [SerializeField] private float m_fadeOffsetY;
        [SerializeField] private bool m_useUnscaledTime = true;
        [SerializeField] private bool m_playOnEnable;
        [SerializeField] private bool m_enablePunctuationPauses = true;
        [SerializeField][Min(1f)] private float m_sentenceEndPauseMultiplier = 6f;
        [SerializeField][Min(1f)] private float m_clausePauseMultiplier = 3f;
        [SerializeField][Min(1f)] private float m_dashEllipsisPauseMultiplier = 4f;
        [SerializeField] private List<PunctuationPauseRule> m_customPunctuationPauses = new List<PunctuationPauseRule>();
        [SerializeField] private UnityEvent<string, string>? m_onEvent = new UnityEvent<string, string>();
        [SerializeField] private UnityEvent? m_onCompleted = new UnityEvent();

        [NonSerialized] private TextBlockRenderTextureProducer? m_producerCache;
        [NonSerialized] private readonly Dictionary<char, float> m_runtimePunctuationOverrides = new Dictionary<char, float>();
        [NonSerialized] private readonly List<ResolvedTimelineEvent> m_resolvedEvents = new List<ResolvedTimelineEvent>();
        [NonSerialized] private readonly List<UnitySkiaRenderTextureSurface.RevealPauseSegment> m_activePauses =
            new List<UnitySkiaRenderTextureSurface.RevealPauseSegment>(UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount);
        [NonSerialized] private bool m_hasSnapshot;
        [NonSerialized] private long m_capturedContentVersion;
        [NonSerialized] private int m_totalGraphemes;
        [NonSerialized] private float m_cursor;
        [NonSerialized] private float m_settledGraphemes;
        [NonSerialized] private int m_nextEventIndex;
        [NonSerialized] private int m_lastPunctuationGrapheme = -1;

        public float charactersPerSecond
        {
            get => m_charactersPerSecond;
            set => m_charactersPerSecond = FloatUtil.IsFinite(value) ? Mathf.Max(0f, value) : 30f;
        }

        public float fadeGraphemes
        {
            get => m_fadeGraphemes;
            set
            {
                var next = FloatUtil.IsFinite(value) ? Mathf.Max(0f, value) : 0f;
                if (Mathf.Approximately(m_fadeGraphemes, next))
                {
                    return;
                }

                m_fadeGraphemes = next;
                if (m_hasSnapshot && !IsCompleted)
                {
                    var producer = ResolveProducer();
                    if (producer != null)
                    {
                        producer.revealFadeGraphemes = m_fadeGraphemes;
                    }
                }
            }
        }

        public float fadeOffsetY
        {
            get => m_fadeOffsetY;
            set
            {
                var next = FloatUtil.IsFinite(value) ? value : 0f;
                if (Mathf.Approximately(m_fadeOffsetY, next))
                {
                    return;
                }

                m_fadeOffsetY = next;
                if (m_hasSnapshot && !IsCompleted)
                {
                    var producer = ResolveProducer();
                    if (producer != null)
                    {
                        producer.revealFadeOffsetY = m_fadeOffsetY;
                    }
                }
            }
        }

        public bool useUnscaledTime
        {
            get => m_useUnscaledTime;
            set => m_useUnscaledTime = value;
        }

        public bool playOnEnable
        {
            get => m_playOnEnable;
            set => m_playOnEnable = value;
        }

        public bool enablePunctuationPauses
        {
            get => m_enablePunctuationPauses;
            set => m_enablePunctuationPauses = value;
        }

        public float sentenceEndPauseMultiplier
        {
            get => m_sentenceEndPauseMultiplier;
            set => m_sentenceEndPauseMultiplier = FloatUtil.IsFinite(value) ? Mathf.Max(1f, value) : 6f;
        }

        public float clausePauseMultiplier
        {
            get => m_clausePauseMultiplier;
            set => m_clausePauseMultiplier = FloatUtil.IsFinite(value) ? Mathf.Max(1f, value) : 3f;
        }

        public float dashEllipsisPauseMultiplier
        {
            get => m_dashEllipsisPauseMultiplier;
            set => m_dashEllipsisPauseMultiplier = FloatUtil.IsFinite(value) ? Mathf.Max(1f, value) : 4f;
        }

        public IList<PunctuationPauseRule> customPunctuationPauses =>
            m_customPunctuationPauses ??= new List<PunctuationPauseRule>();

        public UnityEvent<string, string> onEvent => m_onEvent ??= new UnityEvent<string, string>();

        public UnityEvent onCompleted => m_onCompleted ??= new UnityEvent();

        public bool IsPlaying { get; private set; }

        public bool IsCompleted { get; private set; }

        public float CurrentSpeedMultiplier { get; private set; } = 1f;

        public float RemainingWaitSeconds { get; private set; }

        public float RevealedGraphemes => IsCompleted ? m_totalGraphemes : Mathf.Min(m_totalGraphemes, m_cursor);

        public void SetPunctuationPauseMultiplier(char character, float multiplier)
        {
            if (!FloatUtil.IsFinite(multiplier) || multiplier <= 1f)
            {
                m_runtimePunctuationOverrides[character] = 1f;
                return;
            }

            m_runtimePunctuationOverrides[character] = multiplier;
        }

        public void ClearCustomPunctuationPauses()
        {
            m_runtimePunctuationOverrides.Clear();
            m_customPunctuationPauses?.Clear();
        }

        private void OnEnable()
        {
            if (m_playOnEnable)
            {
                Play();
            }
        }

        private void Update()
        {
            if (!IsPlaying || IsCompleted)
            {
                return;
            }

            var dt = m_useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt > 0f)
            {
                Step(dt);
            }
        }

        public void ResetToStart()
        {
            IsPlaying = false;
            IsCompleted = false;
            CurrentSpeedMultiplier = 1f;
            RemainingWaitSeconds = 0f;
            m_cursor = 0f;
            m_settledGraphemes = 0f;
            m_activePauses.Clear();
            m_nextEventIndex = 0;
            m_lastPunctuationGrapheme = -1;

            var producer = ResolveProducer();
            if (producer != null)
            {
                CaptureDocumentSnapshot(producer);
                producer.revealFadeGraphemes = Mathf.Max(0f, m_fadeGraphemes);
                producer.revealFadeOffsetY = m_fadeOffsetY;
                ApplyRevealState(producer);
            }
            else
            {
                m_hasSnapshot = false;
                m_totalGraphemes = 0;
                m_resolvedEvents.Clear();
            }
        }

        public void Play()
        {
            ResetToStart();
            IsPlaying = true;
            var producer = ResolveProducer();
            if (producer != null)
            {
                ProcessMilestones(producer, ref ZeroDeltaRef());
            }
        }

        public void Pause()
        {
            if (!IsPlaying)
            {
                return;
            }

            IsPlaying = false;
        }

        public void Resume()
        {
            if (IsCompleted || IsPlaying)
            {
                return;
            }

            var producer = ResolveProducer();
            if (!m_hasSnapshot && producer != null)
            {
                Play();
                return;
            }

            IsPlaying = true;
            if (producer != null)
            {
                ProcessMilestones(producer, ref ZeroDeltaRef());
            }
        }

        public void SkipToEnd(bool fireRemainingEvents = true)
        {
            var producer = ResolveProducer();
            if (producer != null && (!m_hasSnapshot || HasContentChanged(producer)))
            {
                CaptureDocumentSnapshot(producer);
            }

            if (IsCompleted)
            {
                if (producer != null)
                {
                    producer.revealGraphemes = -1f;
                }
                return;
            }

            RemainingWaitSeconds = 0f;
            while (m_nextEventIndex < m_resolvedEvents.Count)
            {
                var ev = m_resolvedEvents[m_nextEventIndex++].Event;
                switch (ev.Kind)
                {
                    case NarrativeEventKind.Speed:
                        CurrentSpeedMultiplier = FloatUtil.IsFinite(ev.Value) ? Mathf.Max(0f, ev.Value) : 1f;
                        break;
                    case NarrativeEventKind.Event:
                        if (fireRemainingEvents)
                        {
                            onEvent.Invoke(ev.Id, ev.Argument ?? string.Empty);
                        }
                        break;
                }
            }

            m_cursor = m_totalGraphemes;
            CompletePlayback(producer);
        }

        public void Step(float deltaTime)
        {
            if (!IsPlaying || IsCompleted || !FloatUtil.IsFinite(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            var producer = ResolveProducer();
            if (producer == null)
            {
                return;
            }

            if (!m_hasSnapshot || HasContentChanged(producer))
            {
                CaptureDocumentSnapshot(producer);
                m_cursor = 0f;
                m_settledGraphemes = 0f;
                m_activePauses.Clear();
                m_nextEventIndex = 0;
                m_lastPunctuationGrapheme = -1;
                CurrentSpeedMultiplier = 1f;
                RemainingWaitSeconds = 0f;
            }

            producer.revealFadeGraphemes = Mathf.Max(0f, m_fadeGraphemes);
            producer.revealFadeOffsetY = m_fadeOffsetY;

            var remainingDelta = deltaTime;
            ProcessMilestones(producer, ref remainingDelta);
        }

        private void ProcessMilestones(TextBlockRenderTextureProducer producer, ref float remainingDelta)
        {
            var safetyIterations = 0;
            var maxIterations = (m_totalGraphemes + m_resolvedEvents.Count + 8) * 4;

            while (IsPlaying && !IsCompleted && safetyIterations++ < maxIterations)
            {
                if (RemainingWaitSeconds > 0f)
                {
                    if (remainingDelta < RemainingWaitSeconds)
                    {
                        RemainingWaitSeconds -= remainingDelta;
                        AdvancePauseFade(remainingDelta, m_cursor);
                        remainingDelta = 0f;
                        ApplyRevealState(producer);
                        return;
                    }

                    var waitConsumed = RemainingWaitSeconds;
                    remainingDelta -= waitConsumed;
                    RemainingWaitSeconds = 0f;
                    AdvancePauseFade(waitConsumed, m_cursor);
                }

                var triggeredWait = false;
                while (m_nextEventIndex < m_resolvedEvents.Count &&
                       m_cursor + Epsilon >= m_resolvedEvents[m_nextEventIndex].GraphemeIndex)
                {
                    var ev = m_resolvedEvents[m_nextEventIndex++].Event;
                    switch (ev.Kind)
                    {
                        case NarrativeEventKind.Wait:
                            if (FloatUtil.IsFinite(ev.Value) && ev.Value > 0f)
                            {
                                RemainingWaitSeconds += ev.Value;
                                triggeredWait = true;
                            }
                            break;
                        case NarrativeEventKind.Speed:
                            CurrentSpeedMultiplier = FloatUtil.IsFinite(ev.Value) ? Mathf.Max(0f, ev.Value) : 1f;
                            break;
                        case NarrativeEventKind.Event:
                            onEvent.Invoke(ev.Id, ev.Argument ?? string.Empty);
                            if (!IsPlaying || IsCompleted)
                            {
                                return;
                            }
                            break;
                    }

                    if (triggeredWait)
                    {
                        break;
                    }
                }

                if (triggeredWait)
                {
                    continue;
                }

                var completedGraphemes = Mathf.FloorToInt(m_cursor + Epsilon);
                if (m_enablePunctuationPauses &&
                    completedGraphemes >= 1 &&
                    completedGraphemes < m_totalGraphemes)
                {
                    var justRevealedGrapheme = completedGraphemes - 1;
                    if (m_lastPunctuationGrapheme < justRevealedGrapheme)
                    {
                        m_lastPunctuationGrapheme = justRevealedGrapheme;
                        var multiplier = ResolvePunctuationMultiplier(producer, justRevealedGrapheme);
                        if (multiplier > 1f)
                        {
                            var rate = EffectiveCharactersPerSecond();
                            if (rate > Epsilon)
                            {
                                RemainingWaitSeconds += (multiplier - 1f) / rate;
                                continue;
                            }
                        }
                    }
                }

                var completionTarget = CompletionTarget();
                if (m_cursor + Epsilon >= completionTarget &&
                    m_nextEventIndex >= m_resolvedEvents.Count &&
                    RemainingWaitSeconds <= 0f)
                {
                    m_cursor = completionTarget;
                    CompletePlayback(producer);
                    return;
                }

                if (remainingDelta <= 0f)
                {
                    ApplyRevealState(producer);
                    return;
                }

                var effectiveRate = EffectiveCharactersPerSecond();
                if (effectiveRate <= Epsilon)
                {
                    AdvancePauseFade(remainingDelta, m_cursor);
                    remainingDelta = 0f;
                    ApplyRevealState(producer);
                    return;
                }

                var nextMilestone = ResolveNextMilestone(completionTarget);
                var neededGraphemes = Mathf.Max(0f, nextMilestone - m_cursor);
                var maxAdvance = remainingDelta * effectiveRate;
                if (maxAdvance + Epsilon < neededGraphemes)
                {
                    m_cursor += maxAdvance;
                    PruneSettledPauses();
                    remainingDelta = 0f;
                    ApplyRevealState(producer);
                    return;
                }

                var consumedSeconds = neededGraphemes / effectiveRate;
                m_cursor = nextMilestone;
                PruneSettledPauses();
                remainingDelta = Mathf.Max(0f, remainingDelta - consumedSeconds);
            }

            if (!IsCompleted)
            {
                ApplyRevealState(producer);
            }
        }

        private float CompletionTarget()
        {
            if (m_totalGraphemes <= 0)
            {
                return 0f;
            }

            var fade = Mathf.Max(0f, m_fadeGraphemes);
            if (fade <= 0f || m_settledGraphemes + Epsilon >= m_totalGraphemes)
            {
                return m_totalGraphemes;
            }

            var extraAtEnd = 0f;
            for (var i = 0; i < m_activePauses.Count; ++i)
            {
                if (m_activePauses[i].Boundary + Epsilon >= m_totalGraphemes)
                {
                    extraAtEnd += m_activePauses[i].ExtraFade;
                }
            }

            return m_totalGraphemes + Mathf.Max(0f, fade - extraAtEnd);
        }

        private void AdvancePauseFade(float deltaSeconds, float boundary)
        {
            if (deltaSeconds <= 0f || m_fadeGraphemes <= 0f || boundary <= 0f || boundary <= m_settledGraphemes + Epsilon)
            {
                return;
            }

            var rate = EffectiveCharactersPerSecond();
            if (rate <= Epsilon)
            {
                rate = FloatUtil.IsFinite(m_charactersPerSecond) ? Mathf.Max(0f, m_charactersPerSecond) : 0f;
            }

            if (rate <= Epsilon)
            {
                return;
            }

            var advance = deltaSeconds * rate;
            if (advance <= 0f)
            {
                return;
            }

            if (m_activePauses.Count > 0 &&
                Mathf.Abs(m_activePauses[m_activePauses.Count - 1].Boundary - boundary) <= Epsilon)
            {
                var last = m_activePauses[m_activePauses.Count - 1];
                m_activePauses[m_activePauses.Count - 1] = new UnitySkiaRenderTextureSurface.RevealPauseSegment(
                    last.Boundary,
                    Mathf.Min(m_fadeGraphemes, last.ExtraFade + advance));
            }
            else
            {
                if (m_activePauses.Count >= UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount)
                {
                    m_settledGraphemes = Mathf.Max(m_settledGraphemes, m_activePauses[0].Boundary);
                    m_activePauses.RemoveAt(0);
                }

                m_activePauses.Add(new UnitySkiaRenderTextureSurface.RevealPauseSegment(
                    boundary,
                    Mathf.Min(m_fadeGraphemes, advance)));
            }

            PruneSettledPauses();
        }

        private void PruneSettledPauses()
        {
            if (m_activePauses.Count == 0)
            {
                return;
            }

            if (m_fadeGraphemes <= 0f)
            {
                m_activePauses.Clear();
                return;
            }

            var suffixExtra = 0f;
            for (var i = m_activePauses.Count - 1; i >= 0; --i)
            {
                var seg = m_activePauses[i];
                suffixExtra += seg.ExtraFade;
                var lastGraphemeBeforeBoundary = Mathf.CeilToInt(seg.Boundary - Epsilon) - 1;
                if (lastGraphemeBeforeBoundary < 0 ||
                    m_cursor + suffixExtra - lastGraphemeBeforeBoundary >= m_fadeGraphemes - Epsilon)
                {
                    m_settledGraphemes = Mathf.Max(m_settledGraphemes, seg.Boundary);
                    m_activePauses.RemoveRange(0, i + 1);
                    break;
                }
            }
        }

        private void ApplyRevealState(TextBlockRenderTextureProducer producer)
        {
            var buffer = default(UnitySkiaRenderTextureSurface.RevealPauseBuffer);
            var count = Mathf.Min(m_activePauses.Count, UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount);
            for (var i = 0; i < count; ++i)
            {
                buffer.Set(i, m_activePauses[i]);
            }

            producer.SetRevealProgress(m_cursor, m_settledGraphemes, buffer, count);
        }

        private float ResolveNextMilestone(float completionTarget)
        {
            var next = completionTarget;

            if (m_nextEventIndex < m_resolvedEvents.Count)
            {
                var eventGrapheme = (float)m_resolvedEvents[m_nextEventIndex].GraphemeIndex;
                if (eventGrapheme > m_cursor + Epsilon && eventGrapheme < next)
                {
                    next = eventGrapheme;
                }
            }

            if (m_enablePunctuationPauses)
            {
                var nextBoundary = Mathf.Floor(m_cursor + Epsilon) + 1f;
                if (nextBoundary > m_cursor + Epsilon &&
                    nextBoundary < m_totalGraphemes &&
                    nextBoundary < next)
                {
                    next = nextBoundary;
                }
            }

            return next;
        }

        private float EffectiveCharactersPerSecond()
        {
            var baseRate = FloatUtil.IsFinite(m_charactersPerSecond) ? Mathf.Max(0f, m_charactersPerSecond) : 0f;
            var multiplier = FloatUtil.IsFinite(CurrentSpeedMultiplier) ? Mathf.Max(0f, CurrentSpeedMultiplier) : 0f;
            return baseRate * multiplier;
        }

        private float ResolvePunctuationMultiplier(TextBlockRenderTextureProducer producer, int graphemeIndex)
        {
            if (!producer.TryGetGraphemeText(graphemeIndex, out var graphemeText) ||
                string.IsNullOrEmpty(graphemeText))
            {
                return 1f;
            }

            var ch = graphemeText[0];
            if (m_runtimePunctuationOverrides.TryGetValue(ch, out var runtimeOverride))
            {
                return Mathf.Max(1f, runtimeOverride);
            }

            if (m_customPunctuationPauses != null)
            {
                for (var index = 0; index < m_customPunctuationPauses.Count; ++index)
                {
                    var rule = m_customPunctuationPauses[index];
                    if (!string.IsNullOrEmpty(rule.characters) &&
                        rule.characters.IndexOf(ch) >= 0 &&
                        FloatUtil.IsFinite(rule.multiplier))
                    {
                        return Mathf.Max(1f, rule.multiplier);
                    }
                }
            }

            switch (ch)
            {
                case '.':
                case '!':
                case '?':
                case '。':
                case '！':
                case '？':
                    return Mathf.Max(1f, m_sentenceEndPauseMultiplier);
                case ',':
                case ';':
                case ':':
                case '，':
                case '、':
                case '；':
                case '：':
                    return Mathf.Max(1f, m_clausePauseMultiplier);
                case '—':
                case '…':
                    return Mathf.Max(1f, m_dashEllipsisPauseMultiplier);
                default:
                    return 1f;
            }
        }

        private void CompletePlayback(TextBlockRenderTextureProducer? producer)
        {
            IsPlaying = false;
            IsCompleted = true;
            RemainingWaitSeconds = 0f;
            m_settledGraphemes = 0f;
            m_activePauses.Clear();
            if (producer != null)
            {
                producer.revealGraphemes = -1f;
            }

            onCompleted.Invoke();
        }

        private void CaptureDocumentSnapshot(TextBlockRenderTextureProducer producer)
        {
            producer.EnsureLayoutPrepared();
            m_totalGraphemes = producer.TotalGraphemeCount;
            m_capturedContentVersion = producer.TryGetContentSnapshot(out var snapshot)
                ? snapshot.ContentVersion
                : 0;

            m_resolvedEvents.Clear();
            var events = producer.TimelineEvents;
            for (var index = 0; index < events.Count; ++index)
            {
                var ev = events[index];
                var graphemeIndex = producer.GetGraphemeIndexAtUtf16(ev.Utf16Offset);
                m_resolvedEvents.Add(new ResolvedTimelineEvent(graphemeIndex, ev));
            }

            m_hasSnapshot = true;
        }

        private bool HasContentChanged(TextBlockRenderTextureProducer producer)
        {
            producer.EnsureLayoutPrepared();
            var currentVersion = producer.TryGetContentSnapshot(out var snapshot)
                ? snapshot.ContentVersion
                : 0;
            return currentVersion != m_capturedContentVersion;
        }

        private TextBlockRenderTextureProducer? ResolveProducer()
        {
            if (m_producerCache != null)
            {
                return m_producerCache;
            }

            m_producerCache = GetComponent<TextBlockRenderTextureProducer>();
            if (m_producerCache != null)
            {
                return m_producerCache;
            }

            var textBlock = GetComponent<TextBlock>();
            if (textBlock != null)
            {
                m_producerCache = textBlock.ProducerComponent();
                return m_producerCache;
            }

            var worldSpace = GetComponent<WorldSpaceTextBlock>();
            if (worldSpace != null)
            {
                m_producerCache = worldSpace.EnsureReadyProducer();
                return m_producerCache;
            }

            return null;
        }

        private static float s_zeroDelta;

        private static ref float ZeroDeltaRef()
        {
            s_zeroDelta = 0f;
            return ref s_zeroDelta;
        }
    }
}
