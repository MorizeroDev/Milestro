using System;
using System.Collections.Generic;
using System.Text;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Input;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Util;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace Milestro.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Milestro/Text Input")]
    public partial class TextInput : RenderTextureGraphic,
        IPointerDownHandler,
        IPointerClickHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IScrollHandler,
        ISelectHandler,
        IDeselectHandler,
        ITextScrollTarget,
        ITextPreparationParticipant
    {
        private const char ReplacementCharacter = '\ufffd';
        private const float DefaultScrollWheelStepPixels = 48f;
        private const float DefaultKeyboardScrollInterlockTimeoutSeconds = 0.03f;
        private const float DefaultScrollTweenDurationSeconds = 0.14f;

        [TextArea(1, 8)]
        [SerializeField]
        [FormerlySerializedAs("text")]
        private string m_text = "";

        [SerializeField]
        [FormerlySerializedAs("margin")]
        private Margin m_margin = new Margin();

        [SerializeField]
        [FormerlySerializedAs("fontFamilies")]
        private List<string> m_fontFamilies = new List<string>() { "system-ui" };

        [SerializeField]
        [FormerlySerializedAs("size")]
        private float m_size = 36;

        [SerializeField]
        [FormerlySerializedAs("textColor")]
        private Color m_textColor = Color.white;

        [SerializeField]
        [FormerlySerializedAs("caretColor")]
        private Color m_caretColor = Color.white;

        [SerializeField]
        private Color m_selectionColor = new Color(0.2f, 0.49f, 1.0f, 0.4f);

        [SerializeField]
        [FormerlySerializedAs("caretWidth")]
        private float m_caretWidth = 2;

        [SerializeField]
        private bool m_hideCaret;

        [SerializeField]
        private TextInputAlignment m_textAlignment = TextInputAlignment.Left;
        [SerializeField] private TextInputParagraphDirection m_paragraphDirection = TextInputParagraphDirection.Ltr;

        [SerializeField]
        private TextInputLineMode m_lineMode = TextInputLineMode.SingleLine;

        [SerializeField]
        private TextInputWrapMode m_wrapMode = TextInputWrapMode.NoWrap;

        [SerializeField]
        private TextOverflow m_textOverflow = TextOverflow.Clip;

        [SerializeField]
        private string m_ellipsisString = "\u2026";

        [SerializeField]
        private bool m_readOnly;

        [SerializeField]
        private bool m_interactable = true;

        private TextInputEditKeyFilter? m_editKeyFilter;
        private KeyCode suppressedRepeatKey;
#if UNITY_EDITOR
        private bool inspectorSyncedInteractable = true;
        private bool inspectorSyncedHideSoftKeyboard;
#endif

        /// <summary>Remembers the settings a live input already acted on, so Inspector edits of other fields leave it alone.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void RecordInspectorSyncedState()
        {
#if UNITY_EDITOR
            inspectorSyncedInteractable = m_interactable;
            inspectorSyncedHideSoftKeyboard = m_shouldHideSoftKeyboard;
#endif
        }

        [SerializeField]
        private bool m_maskInput;

        [SerializeField]
        private char m_maskChar = '*';

        [SerializeField]
        private bool m_allowCopy = true;

        [SerializeField]
        private bool m_selectionEnabled = true;

        [SerializeField]
        private bool m_smoothScroll = true;

        [SerializeField]
        [Min(0f)]
        private float m_scrollTweenDurationSeconds = DefaultScrollTweenDurationSeconds;

        [SerializeField]
        private ScrollElasticSettings? m_scrollElastic = new ScrollElasticSettings();

        public ScrollElasticSettings scrollElastic
        {
            get => ScrollElasticSettings.Resolve(ref m_scrollElastic);
            set
            {
                m_scrollElastic = value;
                ScrollElasticSettings.Resolve(ref m_scrollElastic);
            }
        }

        [SerializeField]
        [FormerlySerializedAs("blinkInterval")]
        private float m_blinkInterval = 0.5f;

        [SerializeField]
        [FormerlySerializedAs("locale")]
        private string m_locale = "zh-Hans";

        [SerializeField] private UnityEvent<string> m_OnValueChanged = new UnityEvent<string>();
        [SerializeField] private UnityEvent<string> m_OnEndEdit = new UnityEvent<string>();
        [SerializeField] private UnityEvent m_OnFocusGained = new UnityEvent();
        [SerializeField] private UnityEvent m_OnFocusLost = new UnityEvent();

        [NonSerialized] private RectTransform rectTransformCache;
        [NonSerialized] private ManagedRenderTextureSurface? surface;
        [NonSerialized] private readonly Vector3[] screenSpaceWorldCorners = new Vector3[4];
        [NonSerialized] private EditableText? editableText;
        [NonSerialized] private HybridInputDispatcher.HybridInputSinkRegistration? inputRegistration;
        [NonSerialized] private InputSink? inputSink;
        [NonSerialized] private readonly TextInputFrameState inputFrameState = new TextInputFrameState();
        [NonSerialized]
        private readonly TextInputTouchKeyboardController touchKeyboardController =
            new TextInputTouchKeyboardController();
        [NonSerialized] private ColorSpace? m_colorSpaceOverride;
        [NonSerialized] private bool styleDirty = true;
        [NonSerialized] private bool layoutDirty = true;
        [NonSerialized] private bool paintDirty = true;
        [NonSerialized] private bool caretVisible = true;
        [NonSerialized] private float nextBlinkTime;
        [NonSerialized] private int selectionRevision;
        [NonSerialized] private bool compositionActive;
        [NonSerialized] private string lastCompositionText = "";
        [NonSerialized] private char pendingHighSurrogate;
        [NonSerialized] private float pendingHighSurrogateTime;
        [NonSerialized] private char pendingGuiHighSurrogate;
        [NonSerialized] private float pendingGuiHighSurrogateTime;
        [NonSerialized] private readonly ScrollAxisLock scrollAxisLock = new ScrollAxisLock();
        [NonSerialized] private readonly ScrollTween scrollTweenX = new ScrollTween();
        [NonSerialized] private readonly ScrollTween scrollTweenY = new ScrollTween();
        [NonSerialized] private readonly ScrollElasticAxis scrollElasticX = new ScrollElasticAxis();
        [NonSerialized] private readonly ScrollElasticAxis scrollElasticY = new ScrollElasticAxis();
        [NonSerialized]
        private readonly List<MonoBehaviour> parentScrollHandlerScratch = new List<MonoBehaviour>(8);
        [NonSerialized]
        private readonly ScrollElasticReleasePolicy scrollElasticReleaseX =
            new ScrollElasticReleasePolicy();
        [NonSerialized]
        private readonly ScrollElasticReleasePolicy scrollElasticReleaseY =
            new ScrollElasticReleasePolicy();
        [NonSerialized] private readonly StringBuilder queuedGuiCommittedInput = new StringBuilder();
        [NonSerialized] private float nextLeftRepeatTime;
        [NonSerialized] private float nextRightRepeatTime;
        [NonSerialized] private float nextUpRepeatTime;
        [NonSerialized] private float nextDownRepeatTime;
        [NonSerialized] private float nextHomeRepeatTime;
        [NonSerialized] private float nextEndRepeatTime;
        [NonSerialized] private float nextBackspaceRepeatTime;
        [NonSerialized] private float nextPageUpRepeatTime;
        [NonSerialized] private bool multiClickHandled;
        [NonSerialized] private float nextPageDownRepeatTime;
        [NonSerialized] private float nextDeleteRepeatTime;
        [NonSerialized] private bool pointerSelecting;
        [NonSerialized] private bool keyboardScrollInterlockActive;
        [NonSerialized] private float keyboardScrollInterlockUntilTime = -1f;
        private const int MaxConsecutiveFailedRenderRetries = 3;
        [NonSerialized] private int m_consecutiveFailedRenderRetries;
        [NonSerialized] private ulong m_failedRetryDeviceEpoch;
        [NonSerialized] private bool m_retryPaintPending;
        [NonSerialized] private bool m_rebuildingResources;
        [NonSerialized] private int m_inFlightSubmissions;
#if UNITY_EDITOR
        private const int MaxEditorSkippedRenderRetries = 2;
        [NonSerialized] private bool m_editorRebuildQueued;
        [NonSerialized] private int m_editorSkippedRenderRetries;
#endif

        internal bool IsDispatcherFocused => inputRegistration?.IsFocused == true;

        public bool isFocused => IsDispatcherFocused;

        public bool isComposing => enabled && compositionActive;

        public bool hasSelection
        {
            get
            {
                var editor = editableText;
                return enabled && m_selectionEnabled && editor != null && editor.Selection.HasSelection;
            }
        }

        public int selectionStart
        {
            get
            {
                GetSelectionStateUtf16(out var start, out _, out _);
                return start;
            }
        }

        public int selectionEnd
        {
            get
            {
                GetSelectionStateUtf16(out _, out var end, out _);
                return end;
            }
        }

        public int caretPosition
        {
            get
            {
                GetSelectionStateUtf16(out _, out _, out var caret);
                return caret;
            }
        }

        public string text
        {
            get => Text;
            set => Text = value;
        }

        public bool Focus()
        {
            softKeyboardOverride = null;
            return BeginEditingFromAccessibility();
        }

        /// <summary>Focuses the input; <paramref name="openSoftKeyboard"/> overrides <see cref="shouldHideSoftKeyboard"/> for this call.</summary>
        public bool Focus(bool openSoftKeyboard)
        {
            if (!isActiveAndEnabled || !m_interactable)
            {
                return false;
            }

            if (openSoftKeyboard)
            {
                CancelPendingSoftKeyboardClose();
            }

            var wasFocused = IsDispatcherFocused;
            softKeyboardOverride = openSoftKeyboard;
            ++explicitFocusDepth;
            try
            {
                if (!BeginEditingFromAccessibility())
                {
                    // A focus request queued behind a running input transaction (for example
                    // from another input's onSubmit) still gains focus later; keep the override
                    // for that moment. Any other refusal drops it.
                    if (inputRegistration?.IsFocusPending != true)
                    {
                        softKeyboardOverride = null;
                    }

                    return false;
                }
            }
            finally
            {
                --explicitFocusDepth;
            }

            if (wasFocused && inputRegistration?.IsFocusPending != true)
            {
                ApplySoftKeyboardOverride();
            }

            return true;
        }

        public void Blur() => EndEditingFromAccessibility();

        public void SelectAll()
        {
            if (!enabled || !m_interactable || !m_selectionEnabled || compositionActive)
            {
                return;
            }

            var editor = editableText;
            if (editor == null)
            {
                return;
            }

            ++selectionRevision;
            ApplySelectionChange(editor.SelectAll());
        }

        public void MoveCaretToEnd()
        {
            if (!enabled || !m_interactable || compositionActive)
            {
                return;
            }

            var editor = editableText;
            if (editor == null)
            {
                return;
            }

            ++selectionRevision;
            ApplySelectionChange(editor.MoveDocumentEnd(extendSelection: false));
        }

        internal EditableText? AccessibilityEditableText => editableText;

        internal bool IsCaretDrawn => IsDispatcherFocused && caretVisible && !m_hideCaret;

        internal void GetSelectionStateUtf16(out int start, out int end, out int caret)
        {
            var editor = editableText;
            if (!enabled || editor == null)
            {
                start = 0;
                end = 0;
                caret = 0;
                return;
            }

            var text = editor.Text;
            caret = ClampUtf16Offset(editor.Cursor.Utf16Offset, text);
            var selection = editor.Selection;
            if (m_selectionEnabled && selection.HasSelection)
            {
                start = ClampUtf16Offset(editor.Utf8ToUtf16(selection.StartUtf8), text);
                end = ClampUtf16Offset(editor.Utf8ToUtf16(selection.EndUtf8), text);
                if (end < start)
                {
                    (start, end) = (end, start);
                }
                return;
            }

            start = caret;
            end = caret;
        }

        internal bool BeginEditingFromAccessibility()
        {
            if (!isActiveAndEnabled || !m_interactable)
            {
                return false;
            }

            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject != gameObject)
            {
                eventSystem.SetSelectedGameObject(gameObject);
            }

            return AcquireDispatcherFocus();
        }

        internal void EndEditingFromAccessibility()
        {
            ReleaseInputFocus();
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }

        public UnityEvent<string> onValueChanged => m_OnValueChanged ??= new UnityEvent<string>();
        public UnityEvent<string> onEndEdit => m_OnEndEdit ??= new UnityEvent<string>();
        public UnityEvent onFocusGained => m_OnFocusGained ??= new UnityEvent();
        public UnityEvent onFocusLost => m_OnFocusLost ??= new UnityEvent();

        public string Text
        {
            get => m_text;
            set => SetText(value, notify: true);
        }

        public void SetTextWithoutNotify(string value)
        {
            SetText(value, notify: false);
        }

        private void SetText(string value, bool notify)
        {
            var managedCanonical = NormalizeFormText(value);
            if (!TryValidateEdit(m_text, 0, m_text.Length, managedCanonical, managedCanonical,
                    TextInputEditSource.Programmatic, out var validatedText))
            {
                return;
            }
            managedCanonical = validatedText;
            if (string.Equals(m_text, managedCanonical, StringComparison.Ordinal) &&
                (editableText == null || string.Equals(editableText.Text, managedCanonical, StringComparison.Ordinal)))
            {
                return;
            }

            var canonical = managedCanonical;
            if (editableText != null)
            {
                editableText.Text = managedCanonical;
                canonical = editableText.Text;
            }

            if (string.Equals(m_text, canonical, StringComparison.Ordinal))
            {
                return;
            }

            CancelScrollTweens();
            compositionActive = false;
            lastCompositionText = "";
            ResetSurrogateInputState();
            ResetKeyRepeatState();
            CommitCanonicalText(canonical, notify, sessionBound: false);
        }

        private bool CommitCanonicalText(string canonical, bool notify, bool sessionBound)
        {
            canonical ??= string.Empty;
            if (string.Equals(m_text, canonical, StringComparison.Ordinal))
            {
                return false;
            }

            m_text = canonical;
            UpdatePlaceholder();
            SyncTouchKeyboardState();
            paintDirty = true;
            if (notify)
            {
                inputSink ??= new InputSink(this);
                HybridInputRuntime.NotifyValueChanged(inputSink, canonical, sessionBound);
            }
            return true;
        }

        public Margin margin
        {
            get => m_margin;
            set => m_margin = value;
        }

        public List<string> fontFamilies
        {
            get => m_fontFamilies;
            set => m_fontFamilies = value;
        }

        public float size
        {
            get => m_size;
            set => m_size = value;
        }

        public Color textColor
        {
            get => m_textColor;
            set => m_textColor = value;
        }

        public Color caretColor
        {
            get => m_caretColor;
            set => m_caretColor = value;
        }

        public Color selectionColor
        {
            get => m_selectionColor;
            set
            {
                if (m_selectionColor == value)
                {
                    return;
                }

                m_selectionColor = value;
                editableText?.SetSelectionColor(m_selectionColor);
                paintDirty = true;
            }
        }

        public float caretWidth
        {
            get => m_caretWidth;
            set => m_caretWidth = value;
        }

        public bool hideCaret
        {
            get => m_hideCaret;
            set
            {
                if (m_hideCaret == value)
                {
                    return;
                }

                m_hideCaret = value;
                if (!m_hideCaret && IsDispatcherFocused)
                {
                    ResetBlink();
                }
                else
                {
                    editableText?.SetCaretVisible(IsCaretDrawn);
                }

                paintDirty = true;
            }
        }

        public TextInputAlignment textAlignment
        {
            get => m_textAlignment;
            set
            {
                if (m_textAlignment == value)
                {
                    return;
                }

                m_textAlignment = value;
                CancelScrollTweens();
                styleDirty = true;
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public TextInputParagraphDirection paragraphDirection
        {
            get => m_paragraphDirection;
            set
            {
                if (m_paragraphDirection == value)
                {
                    return;
                }

                m_paragraphDirection = value;
                CancelScrollTweens();
                styleDirty = true;
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public TextInputLineMode lineMode
        {
            get => m_lineMode;
            set
            {
                if (m_lineMode == value)
                {
                    return;
                }

                m_lineMode = value;
                ApplyKeyboardOptions();
                CoerceWrapModeForLineMode();
                SetText(m_text, notify: true);
                compositionActive = false;
                lastCompositionText = "";
                ResetSurrogateInputState();
                ResetKeyRepeatState();
                UpdatePlaceholder();
                CancelScrollTweens();
                editableText?.SetSoftWrap(EffectiveSoftWrap());
                styleDirty = true;
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public TextInputWrapMode wrapMode
        {
            get => m_wrapMode;
            set
            {
                if (m_wrapMode == value)
                {
                    return;
                }

                m_wrapMode = m_lineMode == TextInputLineMode.SingleLine ? TextInputWrapMode.NoWrap : value;
                CancelScrollTweens();
                editableText?.SetSoftWrap(EffectiveSoftWrap());
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public TextOverflow textOverflow
        {
            get => m_textOverflow;
            set
            {
                if (m_textOverflow == value)
                {
                    return;
                }

                m_textOverflow = value;
                editableText?.SetTextOverflow(m_textOverflow);
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public string ellipsisString
        {
            get => m_ellipsisString;
            set
            {
                var next = value ?? "";
                if (m_ellipsisString == next)
                {
                    return;
                }

                m_ellipsisString = next;
                editableText?.SetEllipsis(m_ellipsisString);
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public bool readOnly
        {
            get => m_readOnly;
            set
            {
                if (m_readOnly == value)
                {
                    return;
                }

                m_readOnly = value;
                if (m_readOnly)
                {
                    ClearPendingTextInput();
                    editableText?.ClearComposition();
                    editableText?.BreakUndoGroup();
                }
                ApplyImeCompositionMode();
                ApplyKeyboardOptions();
                paintDirty = true;
            }
        }

        /// <summary>
        /// When <c>false</c> the text keeps rendering, but the input cannot be clicked, focused, selected or edited.
        /// Turning it off while focused drops focus and closes the touch keyboard.
        /// </summary>
        public bool interactable
        {
            get => m_interactable;
            set
            {
                if (m_interactable == value)
                {
                    return;
                }

                m_interactable = value;
                RecordInspectorSyncedState();
                if (!m_interactable)
                {
                    DropFocusForNonInteractable();
                }
            }
        }

        /// <summary>
        /// Called for editing keys while the input is focused and not composing.
        /// Return <c>false</c> to skip the key so the caret and text stay untouched.
        /// </summary>
        public TextInputEditKeyFilter? editKeyFilter
        {
            get => m_editKeyFilter;
            set => m_editKeyFilter = value;
        }

        public bool maskInput
        {
            get => m_maskInput;
            set
            {
                if (m_maskInput == value)
                {
                    return;
                }

                m_maskInput = value;
                ApplyKeyboardOptions();
                CancelScrollTweens();
                editableText?.SetMaskInput(m_maskInput);
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public bool isPassword
        {
            get => m_maskInput;
            set => maskInput = value;
        }

        public char maskChar
        {
            get => m_maskChar;
            set
            {
                if (m_maskChar == value)
                {
                    return;
                }

                m_maskChar = value == '\0' ? '*' : value;
                CancelScrollTweens();
                editableText?.SetMaskChar(m_maskChar);
                layoutDirty = true;
                paintDirty = true;
            }
        }

        public bool allowCopy
        {
            get => m_allowCopy;
            set => m_allowCopy = value;
        }

        public bool selectionEnabled
        {
            get => m_selectionEnabled;
            set
            {
                if (m_selectionEnabled == value)
                {
                    return;
                }

                m_selectionEnabled = value;
                ++selectionRevision;
                ClearSelectionIfDisabled();
                SyncTouchKeyboardSelection();
                paintDirty = true;
            }
        }

        public bool smoothScroll
        {
            get => m_smoothScroll;
            set => m_smoothScroll = value;
        }

        public float scrollTweenDurationSeconds
        {
            get => m_scrollTweenDurationSeconds;
            set => m_scrollTweenDurationSeconds = value;
        }

        public float blinkInterval
        {
            get => m_blinkInterval;
            set => m_blinkInterval = value;
        }

        public string locale
        {
            get => m_locale;
            set => m_locale = value;
        }

        public bool srgb
        {
            get => SurfaceColorSpace() == ColorSpace.Linear;
            set
            {
                m_colorSpaceOverride = value ? ColorSpace.Linear : ColorSpace.Gamma;
                paintDirty = true;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RecordInspectorSyncedState();
            ElasticSettings();
            rectTransformCache = GetComponent<RectTransform>();
            inputRegistration?.Dispose();
            inputSink ??= new InputSink(this);
            inputRegistration = HybridInputRuntime.RegisterSink(inputSink);
            styleDirty = true;
            layoutDirty = true;
            paintDirty = true;
            ResetRenderRetryState();
            ResetBlink();
            RebuildResources();
            UpdatePlaceholder();
            if (EventSystem.current?.currentSelectedGameObject == gameObject)
            {
                AcquireDispatcherFocus();
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            TextPreparationScheduler.Cancel(this);
            ReleaseInputFocus();
            inputRegistration?.Dispose();
            inputRegistration = null;
            Texture = null;
            RetireEditableText();
            DisposeSurface();
            CancelScrollTweens();
            scrollAxisLock.Reset();
            ResetKeyboardScrollInterlock();
            ResetRenderRetryState();
            styleDirty = true;
            layoutDirty = true;
            paintDirty = true;
        }

        bool ITextPreparationParticipant.IsPreparationActive => this && isActiveAndEnabled;

        void ITextPreparationParticipant.PrepareText() => RebuildResources();

        private void Update()
        {
            if (m_rebuildingResources)
            {
                return;
            }
            if (softKeyboardOverride.HasValue && !IsDispatcherFocused && inputRegistration?.IsFocusPending != true)
            {
                // The queued focus request this choice belonged to was superseded or dropped.
                softKeyboardOverride = null;
            }
            if (m_consecutiveFailedRenderRetries > MaxConsecutiveFailedRenderRetries &&
                UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch() != m_failedRetryDeviceEpoch)
            {
                ResetRenderRetryState();
                paintDirty = true;
            }

            PollTouchKeyboardSession();
            if (IsDispatcherFocused)
            {
                if (CanReadInput())
                {
                    UpdateCaretBlink();
                }
            }

            if (editableText != null && !styleDirty && !layoutDirty)
            {
                TickScrollTweens(editableText);
                TickElastic(editableText);
            }

            RebuildResources();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!m_interactable)
            {
                return;
            }

            pointerSelecting = false;
            if (eventData.clickCount >= 2 && TrySelectByMultiClick(eventData))
            {
                multiClickHandled = true;
                return;
            }

            multiClickHandled = false;
            HitTestPointer(eventData, false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!m_interactable || pointerSelecting || multiClickHandled)
            {
                return;
            }

            HitTestPointer(eventData, false);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!m_interactable || multiClickHandled)
            {
                return;
            }

            pointerSelecting = m_selectionEnabled;
            HitTestPointer(eventData, m_selectionEnabled);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!m_interactable || !m_selectionEnabled || multiClickHandled)
            {
                return;
            }

            pointerSelecting = true;
            HitTestPointer(eventData, true);
        }

        /// <summary>Double click selects the word, triple (or more) click selects the paragraph.</summary>
        private bool TrySelectByMultiClick(PointerEventData eventData)
        {
            if (!m_selectionEnabled)
            {
                return false;
            }

            CancelScrollTweens();
            RebuildResources();
            var eventSystem = EventSystem.current;
            eventSystem?.SetSelectedGameObject(gameObject, eventData);
            AcquireDispatcherFocus();
            if (editableText == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransformCache,
                    eventData.position,
                    eventData.pressEventCamera,
                    out var localPoint))
            {
                return false;
            }

            var contentPoint = ToContentPoint(localPoint);
            var changed = eventData.clickCount >= 3
                ? editableText.SelectParagraphAt(contentPoint)
                : editableText.SelectWordAt(contentPoint);
            compositionActive = false;
            lastCompositionText = "";
            ResetSurrogateInputState();
            ResetKeyRepeatState();
            ResetBlink();
            if (changed)
            {
                SyncTouchKeyboardState();
            }

            paintDirty = true;
            return true;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            pointerSelecting = false;
            ReleaseElasticImmediately();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }

            if (TrySuppressKeyboardInterlockedScroll(eventData))
            {
                return;
            }

            var scrollInput = HybridInputRuntime.ResolveScrollInput(eventData);
            var axis = scrollAxisLock.Resolve(scrollInput.Delta,
                ScrollEventUtil.IsHorizontalScrollModifierDown(),
                out var contentOffsetDelta,
                out var lockedScrollDelta);
            if (axis == ScrollAxis.None)
            {
                ScrollEventUtil.PassScrollToParent(transform, eventData, lockedScrollDelta);
                return;
            }

            RebuildResources();
            if (editableText == null)
            {
                ScrollEventUtil.PassScrollToParent(transform, eventData, lockedScrollDelta);
                return;
            }

            var stepPixels = ScrollWheelStepPixels();
            var shouldTweenPointerScroll = ShouldTweenPointerScroll(scrollInput.Delta);
            var elasticSettings = ElasticSettings();
            var allowElastic = scrollInput.Metadata.Capability != HybridScrollCapability.Unsupported &&
                               elasticSettings.Enabled &&
                               !ScrollEventUtil.HasActiveParentScrollHandler(transform, parentScrollHandlerScratch);
            if (!allowElastic)
            {
                SettleElastic();
            }
            if (SettleUnavailableElasticAxes(editableText))
            {
                RebuildResources();
            }
            var handledX = (axis == ScrollAxis.Horizontal || axis == ScrollAxis.Free) &&
                           TryScrollX(editableText,
                               contentOffsetDelta.x,
                               stepPixels,
                               shouldTweenPointerScroll,
                               allowElastic,
                               elasticSettings);
            var handledY = (axis == ScrollAxis.Vertical || axis == ScrollAxis.Free) &&
                           TryScrollY(editableText,
                               contentOffsetDelta.y,
                               stepPixels,
                               shouldTweenPointerScroll,
                               allowElastic,
                               elasticSettings);
            if (!handledX && !handledY)
            {
                ScrollEventUtil.PassScrollToParent(transform, eventData, lockedScrollDelta);
                return;
            }

            if (!shouldTweenPointerScroll)
            {
                paintDirty = true;
                RebuildResources();
            }

            if (axis == ScrollAxis.Free)
            {
                ScrollEventUtil.PassScrollToParent(transform,
                    eventData,
                    new Vector2(handledX ? 0f : lockedScrollDelta.x, handledY ? 0f : lockedScrollDelta.y));
            }

            ObserveElasticRelease(axis, scrollInput.Metadata, elasticSettings.ReleaseDelaySeconds);
            eventData.Use();
        }

        public Vector2 GetScrollPercent()
        {
            if (!TryGetScrollMetrics(out var metrics))
            {
                return Vector2.zero;
            }

            return new Vector2(ResolveScrollPercentX(metrics), ResolveScrollPercentY(metrics));
        }

        public float GetScrollPercentX()
        {
            return TryGetScrollMetrics(out var metrics) ? ResolveScrollPercentX(metrics) : 0f;
        }

        public float GetScrollPercentY()
        {
            return TryGetScrollMetrics(out var metrics) ? ResolveScrollPercentY(metrics) : 0f;
        }

        public void ScrollToPercent(Vector2 percent, bool animated = false)
        {
            SettleElastic();
            if (!TryGetScrollEditor(out var editor, out var metrics))
            {
                return;
            }

            var shouldAnimate = animated && ShouldTweenScroll();
            var changed = SetScrollPercentX(editor, metrics, percent.x, shouldAnimate);
            changed |= SetScrollPercentY(editor, metrics, percent.y, shouldAnimate);
            if (changed)
            {
                paintDirty = true;
                RebuildResources();
            }
        }

        public void ScrollToPercentX(float percent, bool animated = false)
        {
            SettleElastic();
            if (!TryGetScrollEditor(out var editor, out var metrics) ||
                !SetScrollPercentX(editor, metrics, percent, animated && ShouldTweenScroll()))
            {
                return;
            }

            paintDirty = true;
            RebuildResources();
        }

        public void ScrollToPercentY(float percent, bool animated = false)
        {
            SettleElastic();
            if (!TryGetScrollEditor(out var editor, out var metrics) ||
                !SetScrollPercentY(editor, metrics, percent, animated && ShouldTweenScroll()))
            {
                return;
            }

            paintDirty = true;
            RebuildResources();
        }

        public bool TryGetScrollState(out TextScrollState state)
        {
            if (!TryGetScrollMetrics(out var metrics))
            {
                state = default;
                return false;
            }

            state = new TextScrollState(metrics.ScrollX,
                metrics.ScrollY,
                metrics.ViewportWidth,
                metrics.ViewportHeight,
                metrics.ContentWidth,
                Mathf.Max(metrics.ViewportHeight, metrics.Height));
            return true;
        }

        private bool TryScrollX(EditableText editor,
            float contentOffsetDelta,
            float stepPixels,
            bool tweenScroll,
            bool allowElastic,
            ScrollElasticSettings elasticSettings)
        {
            if (Mathf.Approximately(contentOffsetDelta, 0f))
            {
                return false;
            }

            var metrics = editor.GetMetrics();
            scrollTweenX.CancelIfExternallyMoved(metrics.ScrollX);
            var deltaPixels = contentOffsetDelta * stepPixels;
            var maxScrollX = MaxScrollX(metrics);
            var effectiveScrollX = tweenScroll && scrollTweenX.IsActive()
                ? metrics.ScrollX + scrollTweenX.PendingDeltaFrom(metrics.ScrollX)
                : metrics.ScrollX;
            if (allowElastic && (scrollElasticX.IsActive ||
                                 effectiveScrollX + deltaPixels < 0f ||
                                 effectiveScrollX + deltaPixels > maxScrollX))
            {
                if (!scrollElasticX.Apply(effectiveScrollX,
                        maxScrollX,
                        deltaPixels,
                        elasticSettings,
                        out var nextEffectiveScrollX))
                {
                    return false;
                }

                ApplyElasticLogicalOffset(scrollTweenX,
                    editor,
                    metrics.ScrollX,
                    effectiveScrollX,
                    nextEffectiveScrollX,
                    maxScrollX,
                    tweenScroll,
                    horizontal: true);
                MarkElasticPresentationChanged();
                return true;
            }

            if (tweenScroll)
            {
                return scrollTweenX.ScrollBy(metrics.ScrollX, deltaPixels, maxScrollX) ||
                       scrollTweenX.IsActive();
            }

            scrollTweenX.Cancel();
            return editor.ScrollByX(deltaPixels);
        }

        private bool TryScrollY(EditableText editor,
            float contentOffsetDelta,
            float stepPixels,
            bool tweenScroll,
            bool allowElastic,
            ScrollElasticSettings elasticSettings)
        {
            if (Mathf.Approximately(contentOffsetDelta, 0f))
            {
                return false;
            }

            var metrics = editor.GetMetrics();
            scrollTweenY.CancelIfExternallyMoved(metrics.ScrollY);
            var deltaPixels = contentOffsetDelta * stepPixels;
            var maxScrollY = MaxScrollY(metrics);
            var effectiveScrollY = tweenScroll && scrollTweenY.IsActive()
                ? metrics.ScrollY + scrollTweenY.PendingDeltaFrom(metrics.ScrollY)
                : metrics.ScrollY;
            if (allowElastic && (scrollElasticY.IsActive ||
                                 effectiveScrollY + deltaPixels < 0f ||
                                 effectiveScrollY + deltaPixels > maxScrollY))
            {
                if (!scrollElasticY.Apply(effectiveScrollY,
                        maxScrollY,
                        deltaPixels,
                        elasticSettings,
                        out var nextEffectiveScrollY))
                {
                    return false;
                }

                ApplyElasticLogicalOffset(scrollTweenY,
                    editor,
                    metrics.ScrollY,
                    effectiveScrollY,
                    nextEffectiveScrollY,
                    maxScrollY,
                    tweenScroll,
                    horizontal: false);
                MarkElasticPresentationChanged();
                return true;
            }

            if (tweenScroll)
            {
                return scrollTweenY.ScrollBy(metrics.ScrollY, deltaPixels, maxScrollY) ||
                       scrollTweenY.IsActive();
            }

            scrollTweenY.Cancel();
            return editor.ScrollByY(deltaPixels);
        }

        private bool TryGetScrollMetrics(out EditableTextMetrics metrics)
        {
            return TryGetScrollEditor(out _, out metrics);
        }

        private bool TryGetScrollEditor(out EditableText editor, out EditableTextMetrics metrics)
        {
            if (!isActiveAndEnabled)
            {
                editor = null!;
                metrics = default;
                return false;
            }

            if (rectTransformCache == null)
            {
                rectTransformCache = GetComponent<RectTransform>();
            }

            RebuildResources();
            if (editableText == null)
            {
                editor = null!;
                metrics = default;
                return false;
            }

            editor = editableText;
            metrics = editor.GetMetrics();
            return true;
        }

        private static float ResolveScrollPercentX(EditableTextMetrics metrics)
        {
            return FloatUtil.ScrollOffsetToPercent(metrics.ScrollX, MaxScrollX(metrics));
        }

        private static float ResolveScrollPercentY(EditableTextMetrics metrics)
        {
            return FloatUtil.ScrollOffsetToPercent(metrics.ScrollY, MaxScrollY(metrics));
        }

        private bool SetScrollPercentX(EditableText editor, EditableTextMetrics metrics, float percent, bool animated)
        {
            var nextScrollX = FloatUtil.PercentToScrollOffset(percent, MaxScrollX(metrics));
            if (!scrollTweenX.ScrollTo(metrics.ScrollX,
                    nextScrollX,
                    MaxScrollX(metrics),
                    out nextScrollX,
                    animated))
            {
                return false;
            }

            return editor.ScrollByX(nextScrollX - metrics.ScrollX);
        }

        private bool SetScrollPercentY(EditableText editor, EditableTextMetrics metrics, float percent, bool animated)
        {
            var nextScrollY = FloatUtil.PercentToScrollOffset(percent, MaxScrollY(metrics));
            if (!scrollTweenY.ScrollTo(metrics.ScrollY,
                    nextScrollY,
                    MaxScrollY(metrics),
                    out nextScrollY,
                    animated))
            {
                return false;
            }

            return editor.ScrollByY(nextScrollY - metrics.ScrollY);
        }

        private void TickScrollTweens(EditableText editor)
        {
            if (!scrollTweenX.IsActive() && !scrollTweenY.IsActive())
            {
                return;
            }

            var metrics = editor.GetMetrics();
            var changed = false;
            if (TickScrollTween(scrollTweenX, metrics.ScrollX, MaxScrollX(metrics), out var nextScrollX))
            {
                changed |= editor.ScrollByX(nextScrollX - metrics.ScrollX);
            }

            if (TickScrollTween(scrollTweenY, metrics.ScrollY, MaxScrollY(metrics), out var nextScrollY))
            {
                changed |= editor.ScrollByY(nextScrollY - metrics.ScrollY);
            }

            if (changed)
            {
                paintDirty = true;
            }
        }

        private bool TickScrollTween(ScrollTween tween, float currentValue, float maxValue, out float nextValue)
        {
            return tween.Tick(currentValue,
                maxValue,
                Time.deltaTime,
                out nextValue);
        }

        private bool ShouldTweenScroll()
        {
            return Application.isPlaying && m_smoothScroll && ScrollTweenDurationSeconds() > 0f;
        }

        private bool ShouldTweenPointerScroll(Vector2 scrollDelta)
        {
            return ShouldTweenScroll() &&
                   !ScrollEventUtil.ShouldBypassTweenForPointerScroll(scrollDelta);
        }

        private void CancelScrollTweens()
        {
            scrollTweenX.Cancel();
            scrollTweenY.Cancel();
            SettleElastic();
        }

        private static void ApplyElasticLogicalOffset(ScrollTween tween,
            EditableText editor,
            float currentOffset,
            float effectiveOffset,
            float nextEffectiveOffset,
            float maxOffset,
            bool tweenScroll,
            bool horizontal)
        {
            if (tweenScroll)
            {
                tween.ScrollBy(currentOffset, nextEffectiveOffset - effectiveOffset, maxOffset);
                return;
            }

            tween.Cancel();
            if (horizontal)
            {
                editor.ScrollByX(nextEffectiveOffset - currentOffset);
            }
            else
            {
                editor.ScrollByY(nextEffectiveOffset - currentOffset);
            }
        }

        private void ObserveElasticRelease(ScrollAxis axis,
            HybridScrollMetadata metadata,
            float releaseDelaySeconds)
        {
            var eventTime = Time.unscaledTimeAsDouble;
            if (axis == ScrollAxis.Horizontal || axis == ScrollAxis.Free)
            {
                ObserveElasticRelease(scrollElasticX,
                    scrollElasticReleaseX,
                    metadata,
                    releaseDelaySeconds,
                    eventTime);
            }
            if (axis == ScrollAxis.Vertical || axis == ScrollAxis.Free)
            {
                ObserveElasticRelease(scrollElasticY,
                    scrollElasticReleaseY,
                    metadata,
                    releaseDelaySeconds,
                    eventTime);
            }
        }

        private static void ObserveElasticRelease(ScrollElasticAxis elasticAxis,
            ScrollElasticReleasePolicy releasePolicy,
            HybridScrollMetadata metadata,
            float releaseDelaySeconds,
            double eventTime)
        {
            if (elasticAxis.IsActive)
            {
                releasePolicy.Observe(metadata, eventTime, releaseDelaySeconds);
            }
            else
            {
                releasePolicy.Cancel();
            }
        }

        private void TickElastic(EditableText editor)
        {
            if (!HasElasticState())
            {
                return;
            }

            var settings = ElasticSettings();
            if (HybridInputRuntime.Diagnostics.ScrollCapability == HybridScrollCapability.Unsupported ||
                !settings.Enabled ||
                ScrollEventUtil.HasActiveParentScrollHandler(transform, parentScrollHandlerScratch))
            {
                SettleElastic();
                return;
            }

            SettleUnavailableElasticAxes(editor);

            if (scrollElasticReleaseX.TryBeginReturn(Time.unscaledTimeAsDouble))
            {
                scrollElasticX.BeginReturn(settings);
            }
            if (scrollElasticReleaseY.TryBeginReturn(Time.unscaledTimeAsDouble))
            {
                scrollElasticY.BeginReturn(settings);
            }

            var changed = scrollElasticX.TickReturn(Time.unscaledDeltaTime, settings);
            changed |= scrollElasticY.TickReturn(Time.unscaledDeltaTime, settings);
            if (changed)
            {
                MarkElasticPresentationChanged();
            }
        }

        private void ReleaseElasticImmediately()
        {
            var now = Time.unscaledTimeAsDouble;
            if (scrollElasticX.IsActive)
            {
                scrollElasticReleaseX.ReleaseImmediately(now);
            }
            if (scrollElasticY.IsActive)
            {
                scrollElasticReleaseY.ReleaseImmediately(now);
            }
        }

        private void SettleElastic()
        {
            scrollElasticReleaseX.Cancel();
            scrollElasticReleaseY.Cancel();
            var changed = scrollElasticX.Settle();
            changed |= scrollElasticY.Settle();
            if (changed)
            {
                MarkElasticPresentationChanged();
            }
        }

        private ScrollElasticSettings ElasticSettings()
        {
            return scrollElastic;
        }

        private bool HasElasticState()
        {
            return scrollElasticX.IsActive ||
                   scrollElasticY.IsActive ||
                   scrollElasticReleaseX.IsPending ||
                   scrollElasticReleaseY.IsPending;
        }

        private bool SettleUnavailableElasticAxes(EditableText editor)
        {
            var metrics = editor.GetMetrics();
            var changed = SettleElasticAxesForRange(MaxScrollX(metrics), MaxScrollY(metrics));
            if (changed)
            {
                MarkElasticPresentationChanged();
            }
            return changed;
        }

        internal bool SettleElasticAxesForRange(float maxScrollX, float maxScrollY)
        {
            var changed = scrollElasticX.SettleIfUnavailable(maxScrollX, scrollElasticReleaseX);
            changed |= scrollElasticY.SettleIfUnavailable(maxScrollY, scrollElasticReleaseY);
            return changed;
        }

        private void MarkElasticPresentationChanged()
        {
            paintDirty = true;
            if (IsDispatcherFocused && inputRegistration != null)
            {
                UpdateCompositionCursorPosition();
            }
        }

        internal static Vector2 ResolveElasticContentPresentationDelta(Vector2 elasticOffset)
        {
            return -elasticOffset;
        }

        internal static Vector2 ResolveElasticLocalPresentationDelta(Vector2 elasticOffset)
        {
            var contentDelta = ResolveElasticContentPresentationDelta(elasticOffset);
            return new Vector2(contentDelta.x, -contentDelta.y);
        }

        internal static Vector2 ResolveElasticPresentationScreenPoint(RectTransform rectTransform,
            Vector2 logicalLocalPoint,
            Vector2 elasticOffset,
            Camera? camera)
        {
            var presentedLocalPoint = logicalLocalPoint + ResolveElasticLocalPresentationDelta(elasticOffset);
            return RectTransformUtility.WorldToScreenPoint(camera,
                rectTransform.TransformPoint(presentedLocalPoint));
        }

        internal static Vector2 ConvertScreenPointToImeCursorPosition(Vector2 screenPoint,
            float screenHeight)
        {
            return new Vector2(screenPoint.x, screenHeight - screenPoint.y);
        }

        private float ScrollTweenDurationSeconds()
        {
            return FloatUtil.IsFinite(m_scrollTweenDurationSeconds)
                ? Mathf.Max(0f, m_scrollTweenDurationSeconds)
                : DefaultScrollTweenDurationSeconds;
        }

        private static float ScrollWheelStepPixels()
        {
            var stepPixels = MilestroConfiguration.Configuration.TextInput.ScrollWheelStepPixels;
            return FloatUtil.IsFinite(stepPixels) ? Mathf.Max(1f, stepPixels) : DefaultScrollWheelStepPixels;
        }

        private static float MaxScrollX(EditableTextMetrics metrics)
        {
            return MaxScroll(metrics.ContentWidth, metrics.ViewportWidth);
        }

        private static float MaxScrollY(EditableTextMetrics metrics)
        {
            return MaxScroll(metrics.Height, metrics.ViewportHeight);
        }

        private static float MaxScroll(float contentSize, float viewportSize)
        {
            if (!FloatUtil.IsFinite(contentSize) || !FloatUtil.IsFinite(viewportSize))
            {
                return 0f;
            }

            return Mathf.Max(0f, contentSize - viewportSize);
        }

        private void HitTestPointer(PointerEventData eventData, bool extendSelection)
        {
            CancelScrollTweens();
            RebuildResources();
            var eventSystem = EventSystem.current;
            var wasAlreadySelected = eventSystem != null && eventSystem.currentSelectedGameObject == gameObject;
            eventSystem?.SetSelectedGameObject(gameObject, eventData);
            if (wasAlreadySelected)
            {
                AcquireDispatcherFocus();
            }

            if (editableText == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransformCache,
                    eventData.position,
                    eventData.pressEventCamera,
                    out var localPoint))
            {
                return;
            }

            var contentPoint = ToContentPoint(localPoint);
            var effectiveExtendSelection = extendSelection && m_selectionEnabled;
            var changed = editableText.HitTest(contentPoint, effectiveExtendSelection);
            if (effectiveExtendSelection && TryAutoScrollForDrag(contentPoint))
            {
                changed |= editableText.HitTest(contentPoint, true);
            }
            compositionActive = false;
            lastCompositionText = "";
            ResetSurrogateInputState();
            ResetKeyRepeatState();
            ResetBlink();
            if (changed)
            {
                SyncTouchKeyboardState();
            }
            paintDirty = true;
        }

        private bool TryAutoScrollForDrag(Vector2 contentPoint)
        {
            if (editableText == null)
            {
                return false;
            }

            var contentHeight = ContentSize().y;
            var deltaY = 0f;
            if (contentPoint.y < 0f)
            {
                deltaY = contentPoint.y;
            }
            else if (contentPoint.y > contentHeight)
            {
                deltaY = contentPoint.y - contentHeight;
            }

            if (Mathf.Approximately(deltaY, 0f))
            {
                return false;
            }

            return editableText.ScrollByY(deltaY);
        }

        private void OnGUI()
        {
            // Legacy Input.inputString can replacement-encode supplementary-plane text;
            // IMGUI text events can still expose the original surrogate halves.
            if (!IsDispatcherFocused || m_readOnly || !CanReadInput())
            {
                return;
            }

            var currentEvent = Event.current;
            if (currentEvent == null || currentEvent.type != EventType.KeyDown)
            {
                return;
            }

            QueueSupplementaryGuiCharacter(currentEvent.character);
        }

        public void OnSelect(BaseEventData eventData)
        {
            AcquireDispatcherFocus();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            ReleaseInputFocus();
        }

        private void OnInputFrame(HybridInputFrame frame)
        {
            if (!IsDispatcherFocused)
            {
                return;
            }
            if (!CanReadInput())
            {
                return;
            }

            ReadKeyboardInput(frame);
            RebuildResources();
        }

        private void OnInputReset(HybridInputResetReason reason)
        {
            var releaseFocus = reason != HybridInputResetReason.ApplicationFocusLost &&
                               reason != HybridInputResetReason.DeviceChanged;
            ResetLocalInputState(releaseFocus);
            if (isActiveAndEnabled)
            {
                RebuildResources();
            }
        }

#if UNITY_EDITOR
        /// <summary>Applies Inspector edits of interactable / soft keyboard settings to a live input.</summary>
        private void SyncInspectorEditedInputState()
        {
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                return;
            }

            // Act only on settings the Inspector actually changed since they were last applied.
            if (m_interactable != inspectorSyncedInteractable)
            {
                inspectorSyncedInteractable = m_interactable;
                if (!m_interactable)
                {
                    DropFocusForNonInteractable();
                    return;
                }
            }

            if (m_shouldHideSoftKeyboard != inspectorSyncedHideSoftKeyboard)
            {
                inspectorSyncedHideSoftKeyboard = m_shouldHideSoftKeyboard;
                ApplySoftKeyboardPreference();
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            // First, so pending soft keyboard text is taken before the keyboard settings below
            // write the model value back to a visible keyboard.
            SyncInspectorEditedInputState();
            ElasticSettings().Validate();
            ValidateFormSettings();
            CoerceWrapModeForLineMode();
            SetText(m_text, notify: false);
            if (m_readOnly)
            {
                ClearPendingTextInput();
                editableText?.ClearComposition();
                editableText?.BreakUndoGroup();
            }
            if (m_maskChar == '\0')
            {
                m_maskChar = '*';
            }
            ValidateMargin();
            ApplyEditableTextAutoMargin();
            editableText?.SetMaskInput(m_maskInput);
            editableText?.SetMaskChar(m_maskChar);
            editableText?.SetTextOverflow(m_textOverflow);
            editableText?.SetEllipsis(m_ellipsisString);
            editableText?.SetCaretVisible(IsCaretDrawn);
            ClearSelectionIfDisabled();
            ApplyImeCompositionMode();
            ApplyKeyboardOptions();
            UpdatePlaceholder();
            m_scrollTweenDurationSeconds = FloatUtil.IsFinite(m_scrollTweenDurationSeconds)
                ? Mathf.Max(0f, m_scrollTweenDurationSeconds)
                : DefaultScrollTweenDurationSeconds;
            if (surface != null) UvRect = surface.DisplayUvRect;
            ResetRenderRetryState();
            styleDirty = true;
            layoutDirty = true;
            paintDirty = true;
        }
#endif

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (isActiveAndEnabled)
            {
                layoutDirty = true;
                paintDirty = true;
                ResetRenderRetryState();
                CancelScrollTweens();
                scrollAxisLock.Reset();
                SetVerticesDirty();
#if UNITY_EDITOR
                QueueEditorRebuild();
#endif
            }
        }

#if UNITY_EDITOR
        private void QueueEditorRebuild()
        {
            if (Application.isPlaying || m_editorRebuildQueued)
            {
                return;
            }

            m_editorRebuildQueued = true;
            EditorApplication.delayCall += RebuildResourcesFromEditorDelayCall;
        }

        private void RebuildResourcesFromEditorDelayCall()
        {
            m_editorRebuildQueued = false;
            if (!this || !isActiveAndEnabled)
            {
                return;
            }

            RebuildResources();
        }
#endif

        private void OnDispatcherFocusGained()
        {
            inputFrameState.Reset();
            editableText?.SetFocused(true);
            UpdateCompositionCursorPosition();
            ApplyImeCompositionMode();
            ApplyKeyboardOptions();
            OpenTouchKeyboardSession();
            ResetBlink();
            paintDirty = true;
            onFocusGained.Invoke();
        }

        private void OnDispatcherEndEdit(string finalText)
        {
            onEndEdit.Invoke(finalText);
        }

        private void OnDispatcherFocusLost()
        {
            if (inputRegistration?.IsFocusPending != true)
            {
                softKeyboardOverride = null;
            }
            CloseTouchKeyboardSession();
            onFocusLost.Invoke();
        }

        private void OnDispatcherValueChanged(string value)
        {
            onValueChanged.Invoke(value);
        }

        private void DropFocusForNonInteractable()
        {
            pointerSelecting = false;
            multiClickHandled = false;
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }

            ReleaseInputFocus();
        }

        private bool AllowEditKey(TextInputEditKey key)
        {
            var filter = m_editKeyFilter;
            if (!m_interactable)
            {
                return false;
            }

            if (filter == null)
            {
                return true;
            }

            try
            {
                return filter(key) && m_interactable;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
        }

        private void ReleaseInputFocus()
        {
            softKeyboardOverride = null;
            if (IsDispatcherFocused && inputRegistration != null)
            {
                inputRegistration.ReleaseFocus();
                return;
            }

            if (inputRegistration?.IsFocusPending == true)
            {
                // Withdraw a focus request still queued behind a running input transaction.
                inputRegistration.ReleaseFocus();
            }

            ResetLocalInputState(releaseFocus: true);
        }

        private bool AcquireDispatcherFocus()
        {
            if (explicitFocusDepth == 0)
            {
                // Only Focus(bool) may carry a soft keyboard choice into a focus request.
                softKeyboardOverride = null;
            }

            if (!m_interactable)
            {
                return false;
            }

            if (inputRegistration != null)
            {
                return inputRegistration.AcquireFocus();
            }

            inputSink ??= new InputSink(this);
            inputRegistration = HybridInputRuntime.RegisterSink(inputSink);
            return inputRegistration.AcquireFocus();
        }

        private void ResetLocalInputState(bool releaseFocus)
        {
            CloseTouchKeyboardSession();
            submitRequested = false;
            compositionActive = false;
            lastCompositionText = "";
            inputFrameState.Reset();
            ResetSurrogateInputState();
            ResetKeyRepeatState();
            suppressedRepeatKey = KeyCode.None;
            if (releaseFocus)
            {
                caretVisible = false;
            }
            if (editableText != null)
            {
                editableText.BreakUndoGroup();
                editableText.ClearComposition();
                if (releaseFocus)
                {
                    editableText.ClearSelection();
                    editableText.SetCaretVisible(false);
                    editableText.SetFocused(false);
                }
            }
            paintDirty = true;
            UpdatePlaceholder();
        }

        private bool CanReadInput()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null || !eventSystem.isActiveAndEnabled ||
                eventSystem.currentSelectedGameObject != gameObject)
            {
                return false;
            }

#if UNITY_EDITOR
            if (Application.isPlaying && HybridInputRuntime.ApplicationFocusOverrideForTests != true)
            {
                var focusedWindow = EditorWindow.focusedWindow;
                if (focusedWindow == null || focusedWindow.GetType().Name != "GameView")
                {
                    return false;
                }
            }
#endif

            return true;
        }

        private void ResetBlink()
        {
            caretVisible = true;
            nextBlinkTime = Time.unscaledTime + Mathf.Max(0.05f, m_blinkInterval);
            editableText?.SetCaretVisible(IsCaretDrawn);
        }

        private void UpdateCaretBlink()
        {
            if (m_hideCaret)
            {
                return;
            }

            if (Time.unscaledTime < nextBlinkTime)
            {
                return;
            }

            caretVisible = !caretVisible;
            nextBlinkTime = Time.unscaledTime + Mathf.Max(0.05f, m_blinkInterval);
            editableText?.SetCaretVisible(IsCaretDrawn);
            paintDirty = true;
        }

        private void ReadKeyboardInput(HybridInputFrame frame)
        {
            submitRequested = false;
            var providerInput = inputFrameState.Apply(frame);
            if (m_readOnly)
            {
                ClearPendingTextInput();
                var readOnlyChanged = ClearActiveComposition();
                readOnlyChanged |= ReadEditingKeys(frame, false, false, ResolveEnterAllowed(frame, false, string.Empty));
                ApplyInputChange(readOnlyChanged, sessionBound: true);
                return;
            }

            var committedGroupChanged = false;
            var hadCompositionBeforeInput = compositionActive ||
                                            inputFrameState.HadComposition;
            var committedText = ReadCommittedText(frame, providerInput);
            var enterAllowed = ResolveEnterAllowed(frame, hadCompositionBeforeInput, committedText);
            if (!m_interactable)
            {
                return;
            }

            if (!enterAllowed)
            {
                committedText = committedText.Replace("\r", "").Replace("\n", "");
            }
            var committedTextHadLineBreak = ContainsLineBreak(committedText);
            if (committedText.Length > 0 && editableText != null)
            {
                if (compositionActive)
                {
                    committedGroupChanged |= InsertValidatedText(committedText, commitComposition: true);
                    compositionActive = false;
                    lastCompositionText = "";
                }
                else
                {
                    committedGroupChanged |= InsertValidatedText(committedText);
                }

                if (!string.IsNullOrEmpty(inputFrameState.CompositionText))
                {
                    committedGroupChanged |= UpdateComposition(inputFrameState.CompositionText);
                }
            }
            else
            {
                committedGroupChanged |= UpdateComposition(inputFrameState.CompositionText);
            }

            if (committedGroupChanged)
            {
                ApplyInputChange(changed: true, sessionBound: true);
            }
            var editingGroupChanged = ReadEditingKeys(frame,
                hadCompositionBeforeInput,
                committedTextHadLineBreak,
                enterAllowed);
            if (editingGroupChanged)
            {
                ApplyInputChange(changed: true, sessionBound: true);
            }
            if (!committedGroupChanged && !editingGroupChanged)
            {
                if (editableText != null)
                {
                    UpdateCompositionCursorPosition();
                }
                UpdatePlaceholder();
            }
            if (submitRequested)
            {
                submitRequested = false;
                Submit();
            }
        }

        private bool ResolveEnterAllowed(HybridInputFrame frame, bool hadComposition, string committedText)
        {
            if (hadComposition || !string.IsNullOrEmpty(inputFrameState.CompositionText))
            {
                return true;
            }

            // A held Enter key repeats as committed line breaks without new key presses.
            var pressed = frame.WasKeyPressed(KeyCode.Return) || frame.WasKeyPressed(KeyCode.KeypadEnter);
            var heldOrReleased = frame.IsKeyPressed(KeyCode.Return) || frame.IsKeyPressed(KeyCode.KeypadEnter) ||
                                 frame.WasKeyReleased(KeyCode.Return) || frame.WasKeyReleased(KeyCode.KeypadEnter);
            var heldRepeat = heldOrReleased && ContainsLineBreak(committedText);
            return !(pressed || heldRepeat) || AllowEditKey(TextInputEditKey.Enter);
        }

        private bool ReadEditingKeys(HybridInputFrame frame,
            bool suppressForComposition,
            bool suppressEnterInsertion,
            bool enterAllowed)
        {
            if (suppressForComposition || compositionActive || editableText == null)
            {
                ResetKeyRepeatState();
                return false;
            }

            if (suppressedRepeatKey != KeyCode.None &&
                (!frame.IsKeyPressed(suppressedRepeatKey) || frame.WasKeyPressed(suppressedRepeatKey)))
            {
                suppressedRepeatKey = KeyCode.None;
            }

            if (TryHandleUndoRedoShortcut(frame, out var historyChanged))
            {
                return historyChanged;
            }

            if (TryHandleClipboardShortcut(frame, out var clipboardChanged))
            {
                return clipboardChanged;
            }

            var changed = false;
            if ((frame.WasKeyPressed(KeyCode.Return) || frame.WasKeyPressed(KeyCode.KeypadEnter)) && enterAllowed)
            {
                ResetSurrogateInputState();
                if (!m_readOnly && ShouldSubmitOnEnter(frame))
                {
                    submitRequested = true;
                    return changed;
                }
                if (!m_readOnly && m_lineMode == TextInputLineMode.MultiLine && !suppressEnterInsertion)
                {
                    changed |= InsertValidatedText("\n");
                }
            }

            if (TextInputShortcutUtil.IsSelectAllDown(frame) && AllowEditKey(TextInputEditKey.SelectAll))
            {
                ResetSurrogateInputState();
                if (m_selectionEnabled)
                {
                    changed |= editableText.SelectAll();
                }
            }

            var extendSelection = m_selectionEnabled && TextInputShortcutUtil.IsSelectionExtendDown(frame);
            var rtlParagraph = IsRtlParagraph();
            if (ShouldProcessRepeatingKey(frame, KeyCode.LeftArrow, ref nextLeftRepeatTime) && AllowEditKey(TextInputEditKey.LeftArrow))
            {
                ResetSurrogateInputState();
                changed |= rtlParagraph
                    ? MoveRightArrow(frame, editableText, extendSelection)
                    : MoveLeftArrow(frame, editableText, extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.RightArrow, ref nextRightRepeatTime) && AllowEditKey(TextInputEditKey.RightArrow))
            {
                ResetSurrogateInputState();
                changed |= rtlParagraph
                    ? MoveLeftArrow(frame, editableText, extendSelection)
                    : MoveRightArrow(frame, editableText, extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.UpArrow, ref nextUpRepeatTime) && AllowEditKey(TextInputEditKey.UpArrow))
            {
                ResetSurrogateInputState();
                changed |= MoveUpArrow(frame, editableText, extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.DownArrow, ref nextDownRepeatTime) && AllowEditKey(TextInputEditKey.DownArrow))
            {
                ResetSurrogateInputState();
                changed |= MoveDownArrow(frame, editableText, extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.Home, ref nextHomeRepeatTime) && AllowEditKey(TextInputEditKey.Home))
            {
                ResetSurrogateInputState();
                changed |= TextInputShortcutUtil.IsDocumentBoundaryModifierDown(frame)
                    ? editableText.MoveDocumentStart(extendSelection)
                    : editableText.MoveLineStart(extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.End, ref nextEndRepeatTime) && AllowEditKey(TextInputEditKey.End))
            {
                ResetSurrogateInputState();
                changed |= TextInputShortcutUtil.IsDocumentBoundaryModifierDown(frame)
                    ? editableText.MoveDocumentEnd(extendSelection)
                    : editableText.MoveLineEnd(extendSelection);
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.PageUp, ref nextPageUpRepeatTime) && AllowEditKey(TextInputEditKey.PageUp))
            {
                ResetSurrogateInputState();
                if (m_lineMode == TextInputLineMode.MultiLine)
                {
                    changed |= editableText.MovePageUp(extendSelection);
                }
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.PageDown, ref nextPageDownRepeatTime) && AllowEditKey(TextInputEditKey.PageDown))
            {
                ResetSurrogateInputState();
                if (m_lineMode == TextInputLineMode.MultiLine)
                {
                    changed |= editableText.MovePageDown(extendSelection);
                }
            }
            if (ShouldProcessRepeatingKey(frame, KeyCode.Backspace, ref nextBackspaceRepeatTime) && AllowEditKey(TextInputEditKey.Backspace))
            {
                ResetSurrogateInputState();
                if (!m_readOnly)
                {
                    changed |= TextInputShortcutUtil.IsWordNavigationModifierDown(frame)
                        ? editableText.DeleteWordBackward()
                        : editableText.DeleteBackward();
                }
            }
            if (suppressedRepeatKey != KeyCode.Delete &&
                ShouldProcessRepeatingKey(frame, KeyCode.Delete, ref nextDeleteRepeatTime) &&
                AllowEditKey(TextInputEditKey.Delete))
            {
                ResetSurrogateInputState();
                if (!m_readOnly)
                {
                    changed |= TextInputShortcutUtil.IsWordNavigationModifierDown(frame)
                        ? editableText.DeleteWordForward()
                        : editableText.DeleteForward();
                }
            }
            return changed;
        }

        private bool IsRtlParagraph()
        {
            switch (m_paragraphDirection)
            {
                case TextInputParagraphDirection.Rtl:
                    return true;
                case TextInputParagraphDirection.Ltr:
                    return false;
                default:
                    return TextInputParagraphDirectionUtil.IsFirstStrongRtl(m_text);
            }
        }

        private bool MoveLeftArrow(HybridInputFrame frame, EditableText editor, bool extendSelection)
        {
            if (TextInputShortcutUtil.IsWordNavigationModifierDown(frame))
            {
                return editor.MovePreviousWord(extendSelection);
            }

            return TextInputShortcutUtil.IsMacBoundaryArrowModifierDown(frame)
                ? editor.MoveLineStart(extendSelection)
                : editor.MovePrevious(extendSelection);
        }

        private bool MoveRightArrow(HybridInputFrame frame, EditableText editor, bool extendSelection)
        {
            if (TextInputShortcutUtil.IsWordNavigationModifierDown(frame))
            {
                return editor.MoveNextWord(extendSelection, TextInputShortcutUtil.IsMacPlatform());
            }

            return TextInputShortcutUtil.IsMacBoundaryArrowModifierDown(frame)
                ? editor.MoveLineEnd(extendSelection)
                : editor.MoveNext(extendSelection);
        }

        private static bool MoveUpArrow(HybridInputFrame frame, EditableText editor, bool extendSelection)
        {
            return TextInputShortcutUtil.IsMacBoundaryArrowModifierDown(frame)
                ? editor.MoveDocumentStart(extendSelection)
                : editor.MoveUp(extendSelection);
        }

        private static bool MoveDownArrow(HybridInputFrame frame, EditableText editor, bool extendSelection)
        {
            return TextInputShortcutUtil.IsMacBoundaryArrowModifierDown(frame)
                ? editor.MoveDocumentEnd(extendSelection)
                : editor.MoveDown(extendSelection);
        }

        private bool TryHandleUndoRedoShortcut(HybridInputFrame frame, out bool changed)
        {
            changed = false;
            if (editableText == null)
            {
                return false;
            }

            if (TextInputShortcutUtil.IsUndoDown(frame))
            {
                if (!AllowEditKey(TextInputEditKey.Undo))
                {
                    return true;
                }

                ResetSurrogateInputState();
                ResetKeyRepeatState();
                if (m_readOnly)
                {
                    return true;
                }
                changed = editableText.Undo();
                return true;
            }

            if (TextInputShortcutUtil.IsRedoDown(frame))
            {
                if (!AllowEditKey(TextInputEditKey.Redo))
                {
                    return true;
                }

                ResetSurrogateInputState();
                ResetKeyRepeatState();
                if (m_readOnly)
                {
                    return true;
                }
                changed = editableText.Redo();
                return true;
            }

            return false;
        }

        private bool TryHandleClipboardShortcut(HybridInputFrame frame, out bool changed)
        {
            changed = false;
            if (editableText == null)
            {
                return false;
            }

            if (TextInputShortcutUtil.IsCopyDown(frame))
            {
                if (!AllowEditKey(TextInputEditKey.Copy))
                {
                    return true;
                }

                ResetSurrogateInputState();
                ResetKeyRepeatState();
                if (!m_allowCopy)
                {
                    return true;
                }

                var selectedText = editableText.SelectedText;
                if (selectedText.Length > 0)
                {
                    GUIUtility.systemCopyBuffer = selectedText;
                }
                return true;
            }

            if (TextInputShortcutUtil.IsCutDown(frame))
            {
                if (!AllowEditKey(TextInputEditKey.Cut))
                {
                    if (frame.WasKeyPressed(KeyCode.Delete))
                    {
                        suppressedRepeatKey = KeyCode.Delete;
                    }

                    return true;
                }

                ResetSurrogateInputState();
                ResetKeyRepeatState();
                if (!m_allowCopy)
                {
                    return true;
                }

                if (!editableText.Selection.HasSelection)
                {
                    return true;
                }

                var selectedText = editableText.SelectedText;
                GUIUtility.systemCopyBuffer = selectedText;
                if (m_readOnly)
                {
                    return true;
                }

                editableText.BreakUndoGroup();
                changed = editableText.DeleteForward();
                editableText.BreakUndoGroup();
                return true;
            }

            if (TextInputShortcutUtil.IsPasteDown(frame))
            {
                if (!AllowEditKey(TextInputEditKey.Paste))
                {
                    return true;
                }

                ResetSurrogateInputState();
                ResetKeyRepeatState();
                if (m_readOnly)
                {
                    return true;
                }

                var clipboardText = CanonicalizeTextForLineMode(GUIUtility.systemCopyBuffer, m_lineMode);
                if (clipboardText.Length == 0)
                {
                    return true;
                }

                editableText.BreakUndoGroup();
                changed = InsertValidatedText(clipboardText, source: TextInputEditSource.Paste);
                editableText.BreakUndoGroup();
                return true;
            }

            return false;
        }

        private bool ClearActiveComposition()
        {
            compositionActive = false;
            lastCompositionText = "";
            return editableText != null && editableText.ClearComposition();
        }

        private void ClearPendingTextInput()
        {
            compositionActive = false;
            lastCompositionText = "";
            inputFrameState.Reset();
            ResetSurrogateInputState();
            UpdatePlaceholder();
        }

        private void ClearSelectionIfDisabled()
        {
            if (m_selectionEnabled || editableText == null)
            {
                return;
            }

            editableText.ClearSelection();
        }

        private void ApplyImeCompositionMode()
        {
            if (!IsDispatcherFocused)
            {
                return;
            }

            inputRegistration?.SetImeEnabled(!m_readOnly);
        }

        private bool ShouldProcessRepeatingKey(HybridInputFrame frame, KeyCode key, ref float nextRepeatTime)
        {
            var now = Time.unscaledTime;
            if (frame.WasKeyPressed(key))
            {
                nextRepeatTime = now + MilestroConfiguration.Configuration.TextInput.KeyRepeatInitialDelay;
                return true;
            }

            if (!frame.IsKeyPressed(key))
            {
                nextRepeatTime = 0;
                return false;
            }
#if ENABLE_IN
#endif

            if (nextRepeatTime <= 0)
            {
                nextRepeatTime = now + MilestroConfiguration.Configuration.TextInput.KeyRepeatInitialDelay;
                return false;
            }

            if (now < nextRepeatTime)
            {
                return false;
            }

            nextRepeatTime = now + MilestroConfiguration.Configuration.TextInput.KeyRepeatInterval;
            return true;
        }

        private void ResetKeyRepeatState()
        {
            nextLeftRepeatTime = 0;
            nextRightRepeatTime = 0;
            nextUpRepeatTime = 0;
            nextDownRepeatTime = 0;
            nextHomeRepeatTime = 0;
            nextEndRepeatTime = 0;
            nextBackspaceRepeatTime = 0;
            nextDeleteRepeatTime = 0;
            nextPageUpRepeatTime = 0;
            nextPageDownRepeatTime = 0;
        }

        private void ApplyInputChange(bool changed, bool sessionBound)
        {
            if (editableText != null)
            {
                UpdateCompositionCursorPosition();
            }

            if (!changed)
            {
                UpdatePlaceholder();
                return;
            }

            ApplyInputFormatter();
            var textChanged = editableText != null && CommitCanonicalText(editableText.Text, notify: true, sessionBound);
            UpdatePlaceholder();
            if ((changed || textChanged) && editableText != null)
            {
                SyncTouchKeyboardState();
                editableText.EnsureCaretVisible();
                CancelScrollTweens();
                BeginKeyboardScrollInterlock();
                ResetBlink();
                paintDirty = true;
            }
        }

        private void ApplySelectionChange(bool changed)
        {
            var editor = editableText;
            if (editor == null || !changed)
            {
                return;
            }

            ResetSurrogateInputState();
            ResetKeyRepeatState();
            editor.EnsureCaretVisible();
            CancelScrollTweens();
            SyncTouchKeyboardSelection();
            if (IsDispatcherFocused)
            {
                UpdateCompositionCursorPosition();
                ResetBlink();
            }
            paintDirty = true;
        }

        private bool TrySuppressKeyboardInterlockedScroll(PointerEventData eventData)
        {
            if (!keyboardScrollInterlockActive)
            {
                return false;
            }

            var now = Time.unscaledTime;
            if (!IsHorizontalCaretNavigationDown() && now > keyboardScrollInterlockUntilTime)
            {
                ResetKeyboardScrollInterlock();
                return false;
            }

            if (!HasHorizontalContentScroll(eventData.scrollDelta, ScrollEventUtil.IsHorizontalScrollModifierDown()))
            {
                return false;
            }

            scrollAxisLock.Reset();
            eventData.Use();
            return true;
        }

        private void BeginKeyboardScrollInterlock()
        {
            keyboardScrollInterlockActive = true;
            keyboardScrollInterlockUntilTime = Time.unscaledTime + KeyboardScrollInterlockTimeoutSeconds();
            scrollAxisLock.Reset();
        }

        private void ResetKeyboardScrollInterlock()
        {
            keyboardScrollInterlockActive = false;
            keyboardScrollInterlockUntilTime = -1f;
        }

        private static bool HasHorizontalContentScroll(Vector2 scrollDelta, bool forceHorizontal)
        {
            var hasHorizontalDelta = FloatUtil.IsFinite(scrollDelta.x) && !Mathf.Approximately(scrollDelta.x, 0f);
            var hasVerticalDelta = FloatUtil.IsFinite(scrollDelta.y) && !Mathf.Approximately(scrollDelta.y, 0f);
            return hasHorizontalDelta || (forceHorizontal && hasVerticalDelta);
        }

        private static float KeyboardScrollInterlockTimeoutSeconds()
        {
            var timeoutSeconds = MilestroConfiguration.Configuration.TextInput.KeyboardScrollInterlockTimeoutSeconds;
            return FloatUtil.IsFinite(timeoutSeconds) ? Mathf.Max(0f, timeoutSeconds) : DefaultKeyboardScrollInterlockTimeoutSeconds;
        }

        private static bool IsHorizontalCaretNavigationDown()
        {
            return HybridInputRuntime.IsKeyPressed(KeyCode.LeftArrow) ||
                   HybridInputRuntime.IsKeyPressed(KeyCode.RightArrow);
        }

        private bool UpdateComposition(string rawCompositionText)
        {
            if (editableText == null)
            {
                compositionActive = false;
                lastCompositionText = "";
                return false;
            }

            if (rawCompositionText.Length > 0)
            {
                ResetSurrogateInputState();
                compositionActive = true;
                var compositionText = CanonicalizeTextForLineMode(rawCompositionText,
                    m_lineMode);
                if (compositionText.Length == 0)
                {
                    if (lastCompositionText.Length == 0)
                    {
                        return false;
                    }

                    lastCompositionText = "";
                    return editableText.ClearComposition();
                }
                if (compositionText == lastCompositionText)
                {
                    return false;
                }

                lastCompositionText = compositionText;
                return editableText.SetComposition(compositionText);
            }

            if (!compositionActive)
            {
                return false;
            }

            compositionActive = false;
            lastCompositionText = "";
            ResetSurrogateInputState();
            return editableText.ClearComposition();
        }

        private void UpdateCompositionCursorPosition()
        {
            if (!IsDispatcherFocused || editableText == null || rectTransformCache == null)
            {
                return;
            }

            var rect = editableText.GetCompositionRect();
            var metrics = editableText.GetMetrics();
            var logicalContentPoint = new Vector2(rect.xMax - metrics.ScrollX,
                rect.yMax - metrics.ScrollY);
            var elasticOffset = new Vector2(scrollElasticX.Offset, scrollElasticY.Offset);
            var logicalLocalPoint = ContentPointToLocalPoint(logicalContentPoint);
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var screenPoint = ResolveElasticPresentationScreenPoint(rectTransformCache,
                logicalLocalPoint,
                elasticOffset,
                camera);
            inputRegistration?.SetImeCursorPosition(ConvertScreenPointToImeCursorPosition(screenPoint,
                Screen.height));
        }

        private static bool IsEscapeSequenceLead(char ch)
        {
            return ch == '[' || ch == 'O';
        }

        private static bool IsEscapeSequenceParameter(char ch)
        {
            return (ch >= '0' && ch <= '9') || ch == ';' || ch == '?' || ch == '=';
        }

        private static int SkipEscapeSequence(string input, int escapeIndex)
        {
            var index = escapeIndex + 1;
            if (index >= input.Length || !IsEscapeSequenceLead(input[index]))
            {
                return index;
            }

            ++index;
            while (index < input.Length && IsEscapeSequenceParameter(input[index]))
            {
                ++index;
            }

            return index < input.Length ? index + 1 : index;
        }

        private static bool IsCommittedTextControl(char ch)
        {
            if (ch == '\n' || ch == '\r')
            {
                return false;
            }

            return char.IsControl(ch) || ch == '\u007f';
        }

        private static bool IsCommittedTextAppKitFunctionKey(char ch)
        {
            // AppKit Function-Key Unicode Values can reach Input.inputString on macOS.
            return ch >= '\uf700' && ch <= '\uf747';
        }

        private void QueueSupplementaryGuiCharacter(char ch)
        {
            ExpirePendingGuiHighSurrogateToQueue();

            if (ch == '\0')
            {
                return;
            }

            if (char.IsHighSurrogate(ch))
            {
                SetPendingGuiHighSurrogate(ch);
                return;
            }

            if (char.IsLowSurrogate(ch))
            {
                if (pendingGuiHighSurrogate != '\0')
                {
                    queuedGuiCommittedInput.Append(pendingGuiHighSurrogate);
                    queuedGuiCommittedInput.Append(ch);
                    ClearPendingGuiHighSurrogate();
                }
                return;
            }

            ClearPendingGuiHighSurrogate();
        }

        private string ReadCommittedText(HybridInputFrame frame, string providerInput)
        {
            if (TextInputShortcutUtil.IsCommittedTextInputSuppressed(frame))
            {
                ResetSurrogateInputState();
                return string.Empty;
            }

            var queuedGuiInput = TakeQueuedGuiCommittedInput();
            if (queuedGuiInput.Length == 0)
            {
                return FilterCommittedInput(providerInput);
            }

            var mergedInput = MergeSupplementaryFallback(providerInput, queuedGuiInput);
            return FilterCommittedInput(mergedInput, keepReplacementCharacter: true);
        }

        private string TakeQueuedGuiCommittedInput()
        {
            ExpirePendingGuiHighSurrogateToQueue();
            if (queuedGuiCommittedInput.Length == 0)
            {
                return string.Empty;
            }

            var queuedInput = queuedGuiCommittedInput.ToString();
            queuedGuiCommittedInput.Length = 0;
            return queuedInput;
        }

        private void ExpirePendingGuiHighSurrogateToQueue()
        {
            if (!IsPendingSurrogateExpired(pendingGuiHighSurrogate, pendingGuiHighSurrogateTime))
            {
                return;
            }

            queuedGuiCommittedInput.Append(ReplacementCharacter);
            ClearPendingGuiHighSurrogate();
        }

        private static string MergeSupplementaryFallback(string legacyInput, string queuedInput)
        {
            if (string.IsNullOrEmpty(legacyInput))
            {
                return queuedInput ?? string.Empty;
            }

            if (string.IsNullOrEmpty(queuedInput))
            {
                return legacyInput;
            }

            var builder = new StringBuilder(legacyInput.Length + queuedInput.Length);
            var queuedIndex = 0;
            for (var i = 0; i < legacyInput.Length; ++i)
            {
                var ch = legacyInput[i];
                if (IsSupplementaryPlaceholder(ch))
                {
                    var placeholderCount = 1;
                    while (i + 1 < legacyInput.Length && IsSupplementaryPlaceholder(legacyInput[i + 1]))
                    {
                        ++i;
                        ++placeholderCount;
                    }

                    var replacementCount = Math.Max(1, (placeholderCount + 1) / 2);
                    for (var j = 0; j < replacementCount && queuedIndex < queuedInput.Length; ++j)
                    {
                        AppendNextQueuedGuiScalar(builder, queuedInput, ref queuedIndex);
                    }
                    continue;
                }

                builder.Append(ch);
            }

            while (queuedIndex < queuedInput.Length)
            {
                AppendNextQueuedGuiScalar(builder, queuedInput, ref queuedIndex);
            }

            return builder.ToString();
        }

        private static bool IsSupplementaryPlaceholder(char ch)
        {
            return char.IsSurrogate(ch) || ch == ReplacementCharacter;
        }

        private static void AppendNextQueuedGuiScalar(StringBuilder builder, string queuedInput, ref int index)
        {
            var ch = queuedInput[index++];
            builder.Append(ch);
            if (char.IsHighSurrogate(ch) &&
                index < queuedInput.Length &&
                char.IsLowSurrogate(queuedInput[index]))
            {
                builder.Append(queuedInput[index++]);
            }
        }

        private void ResetSurrogateInputState()
        {
            pendingHighSurrogate = '\0';
            pendingHighSurrogateTime = 0;
            pendingGuiHighSurrogate = '\0';
            pendingGuiHighSurrogateTime = 0;
            queuedGuiCommittedInput.Length = 0;
        }

        private string FilterCommittedInput(string input, bool keepReplacementCharacter = false)
        {
            var committedInput = input ?? string.Empty;
            var hasInput = committedInput.Length > 0;
            var hasExpiredPendingHigh = IsPendingSurrogateExpired(pendingHighSurrogate, pendingHighSurrogateTime);
            if (!hasInput && !hasExpiredPendingHigh)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(committedInput.Length + (hasExpiredPendingHigh ? 1 : 0));
            if (hasExpiredPendingHigh)
            {
                builder.Append(ReplacementCharacter);
                ClearPendingHighSurrogate();
            }

            if (!hasInput)
            {
                return builder.ToString();
            }

            for (var i = 0; i < committedInput.Length; ++i)
            {
                var ch = committedInput[i];
                if (ch == '\u001b')
                {
                    ClearPendingHighSurrogate();
                    i = SkipEscapeSequence(committedInput, i) - 1;
                    continue;
                }
                if (ch == '\r' || ch == '\n')
                {
                    ClearPendingHighSurrogate();
                    if (m_lineMode == TextInputLineMode.MultiLine && !m_submitOnEnter)
                    {
                        builder.Append('\n');
                    }
                    if (ch == '\r' && i + 1 < committedInput.Length && committedInput[i + 1] == '\n')
                    {
                        ++i;
                    }
                    continue;
                }
                if (IsCommittedTextControl(ch) || IsCommittedTextAppKitFunctionKey(ch))
                {
                    ClearPendingHighSurrogate();
                    continue;
                }
                if (ch == ReplacementCharacter && !keepReplacementCharacter)
                {
                    continue;
                }
                if (char.IsHighSurrogate(ch))
                {
                    if (pendingHighSurrogate != '\0')
                    {
                        SetPendingHighSurrogate(ch);
                        continue;
                    }

                    if (i + 1 >= committedInput.Length)
                    {
                        SetPendingHighSurrogate(ch);
                        continue;
                    }

                    var low = committedInput[i + 1];
                    if (char.IsLowSurrogate(low))
                    {
                        builder.Append(ch);
                        builder.Append(low);
                        ++i;
                    }
                    else
                    {
                        SetPendingHighSurrogate(ch);
                    }
                    continue;
                }
                if (char.IsLowSurrogate(ch))
                {
                    if (pendingHighSurrogate != '\0')
                    {
                        builder.Append(pendingHighSurrogate);
                        builder.Append(ch);
                        ClearPendingHighSurrogate();
                    }
                    continue;
                }
                ClearPendingHighSurrogate();
                builder.Append(ch);
            }
            return builder.ToString();
        }

        internal static string CanonicalizeTextForLineMode(string input, TextInputLineMode lineMode)
        {
            var text = Utf16Util.RemoveUnpairedSurrogates(input ?? string.Empty);
            if (text.Length == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; ++i)
            {
                var ch = text[i];
                if (ch == '\r' || ch == '\n')
                {
                    if (lineMode == TextInputLineMode.MultiLine)
                    {
                        builder.Append('\n');
                    }
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        ++i;
                    }
                    continue;
                }

                builder.Append(ch);
            }

            return builder.ToString();
        }

        private static bool ContainsLineBreak(string input)
        {
            return !string.IsNullOrEmpty(input) && input.IndexOf('\n') >= 0;
        }

        private void CoerceWrapModeForLineMode()
        {
            if (m_lineMode == TextInputLineMode.SingleLine)
            {
                m_wrapMode = TextInputWrapMode.NoWrap;
            }
        }

        private bool EffectiveSoftWrap()
        {
            return m_lineMode == TextInputLineMode.MultiLine && m_wrapMode == TextInputWrapMode.Wrap;
        }

        private static bool IsPendingSurrogateExpired(char pending, float pendingTime)
        {
            return pending != '\0' &&
                   Time.unscaledTime - pendingTime >=
                   MilestroConfiguration.Configuration.TextInput.SurrogatePairTimeout;
        }

        private void SetPendingHighSurrogate(char ch)
        {
            pendingHighSurrogate = ch;
            pendingHighSurrogateTime = Time.unscaledTime;
        }

        private void ClearPendingHighSurrogate()
        {
            pendingHighSurrogate = '\0';
            pendingHighSurrogateTime = 0;
        }

        private void SetPendingGuiHighSurrogate(char ch)
        {
            pendingGuiHighSurrogate = ch;
            pendingGuiHighSurrogateTime = Time.unscaledTime;
        }

        private void ClearPendingGuiHighSurrogate()
        {
            pendingGuiHighSurrogate = '\0';
            pendingGuiHighSurrogateTime = 0;
        }

        private void RebuildResources()
        {
            if (m_rebuildingResources)
            {
                return;
            }

            m_rebuildingResources = true;
            try
            {
                RebuildResourcesCore();
            }
            finally
            {
                m_rebuildingResources = false;
            }
        }

        private void RebuildResourcesCore()
        {
            if (styleDirty || layoutDirty || (paintDirty && !m_retryPaintPending))
            {
                ResetRenderRetryState();
            }

            var sizePixels = CurrentSize();
            var surfaceColorSpace = SurfaceColorSpace();
            var currentSurface = surface;
            if (currentSurface == null)
            {
                currentSurface = new ManagedRenderTextureSurface();
                SetSurface(currentSurface);
            }

            var surfaceChanged = false;
            var surfaceReady = ScreenSpaceRasterMetrics.TryMeasure(rectTransformCache,
                                   screenSpaceWorldCorners,
                                   out var rasterMeasurement) &&
                               currentSurface.TryEnsureScreenSpace(sizePixels,
                                   rasterMeasurement.DesiredScale,
                                   surfaceColorSpace,
                                   this,
                                   out surfaceChanged);
            if (surfaceChanged)
            {
                m_inFlightSubmissions = 0;
                paintDirty = true;
            }
            else if (surfaceReady && !currentSurface.HasPresentableOutput)
            {
                paintDirty = true;
            }

            if (styleDirty || editableText == null)
            {
                RecreateEditableText();
                styleDirty = false;
                layoutDirty = true;
                paintDirty = true;
            }

            if (editableText == null)
            {
                return;
            }

            ValidateMargin();
            if (layoutDirty)
            {
                CancelScrollTweens();
                editableText.SetViewport(ContentSize());
                ApplyEditableTextAutoMargin();
                editableText.EnsureCaretVisible();
                layoutDirty = false;
                paintDirty = true;
            }

            if (!paintDirty)
            {
                if (surfaceReady && currentSurface.HasPresentableOutput &&
                    (Texture != currentSurface.Texture || UvRect != currentSurface.DisplayUvRect))
                {
                    ApplySurfaceToGraphic();
                }
                return;
            }

            if (!surfaceReady)
            {
                if (!currentSurface.HasPresentableOutput && Texture != null)
                {
                    Texture = null;
                }
                paintDirty = true;
                return;
            }

            m_retryPaintPending = false;
            editableText.SetCaretVisible(IsCaretDrawn);
            var submitted = surface!.TrySubmit(BuildRenderCommands(), out var replacedPending);
            if (!submitted)
            {
                if (!surface.HasPresentableOutput && Texture != null)
                {
                    Texture = null;
                }
                paintDirty = true;
#if UNITY_EDITOR
                QueueEditorRebuild();
#endif
                return;
            }

            if (!replacedPending || m_inFlightSubmissions == 0)
            {
                ++m_inFlightSubmissions;
            }
            ApplySurfaceToGraphic();
            paintDirty = false;
        }

        private void SetSurface(ManagedRenderTextureSurface nextSurface)
        {
            surface = nextSurface;
            surface.RenderEventCompleted += OnRenderEventCompleted;
            surface.SurfaceLost += OnSurfaceLost;
        }

        private void DisposeSurface()
        {
            m_inFlightSubmissions = 0;
            if (surface == null)
            {
                return;
            }

            surface.RenderEventCompleted -= OnRenderEventCompleted;
            surface.SurfaceLost -= OnSurfaceLost;
            surface.Dispose();
            surface = null;
        }

        private void ResetRenderRetryState()
        {
            m_consecutiveFailedRenderRetries = 0;
            m_retryPaintPending = false;
#if UNITY_EDITOR
            m_editorSkippedRenderRetries = 0;
#endif
        }

        private void OnSurfaceLost()
        {
            if (!this)
            {
                return;
            }

            m_inFlightSubmissions = 0;
            ResetRenderRetryState();
            paintDirty = true;
            if (Texture != null)
            {
                Texture = null;
            }
            if (!isActiveAndEnabled)
            {
                return;
            }

            TextPreparationScheduler.Request(this);
#if UNITY_EDITOR
            QueueEditorRebuild();
#endif
        }

        private void OnRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            if (!this)
            {
                return;
            }

            if (m_inFlightSubmissions <= 0)
            {
                return;
            }

            --m_inFlightSubmissions;
            var isLatest = m_inFlightSubmissions == 0;
            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                ResetRenderRetryState();
#if UNITY_EDITOR
                if (!Application.isPlaying && isActiveAndEnabled)
                {
                    SetVerticesDirty();
                    SetMaterialDirty();
                    UnitySkiaRenderTextureSurface.QueueEditorViewRepaint();
                }
#endif
                return;
            }

            if (!isLatest)
            {
                return;
            }

            if (surface == null || !surface.HasPresentableOutput)
            {
                if (Texture != null)
                {
                    Texture = null;
                }
            }

            if (!isActiveAndEnabled)
            {
                paintDirty = true;
                return;
            }

            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped)
            {
                paintDirty = true;
                m_retryPaintPending = true;
                TextPreparationScheduler.Request(this);
#if UNITY_EDITOR
                if (!Application.isPlaying && m_editorSkippedRenderRetries < MaxEditorSkippedRenderRetries)
                {
                    ++m_editorSkippedRenderRetries;
                    QueueEditorRebuild();
                }
#endif
                return;
            }

            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed)
            {
                var currentEpoch = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
                if (m_consecutiveFailedRenderRetries > 0 && currentEpoch != m_failedRetryDeviceEpoch)
                {
                    m_consecutiveFailedRenderRetries = 0;
                }
                m_failedRetryDeviceEpoch = currentEpoch;
                ++m_consecutiveFailedRenderRetries;
                if (m_consecutiveFailedRenderRetries <= MaxConsecutiveFailedRenderRetries)
                {
                    paintDirty = true;
                    m_retryPaintPending = true;
                    TextPreparationScheduler.Request(this);
#if UNITY_EDITOR
                    QueueEditorRebuild();
#endif
                }
            }
        }

        private void RecreateEditableText()
        {
            RetireEditableText();

            var paragraphStyle = new ParagraphStyle();
            paragraphStyle.TextAlign = ToParagraphTextAlign(m_textAlignment);
            if (m_lineMode == TextInputLineMode.SingleLine)
            {
                paragraphStyle.MaxLines = 1;
            }
            else
            {
                paragraphStyle.ClearMaxLines();
            }

            var textStyle = new TextStyle();
            textStyle.SetFontFamilies(m_fontFamilies);
            textStyle.FontSize = m_size;
            textStyle.Locale = m_locale;
            textStyle.Color = m_textColor;
            paragraphStyle.SetTextStyle(textStyle);

            editableText = new EditableText(paragraphStyle, textStyle);
            CoerceWrapModeForLineMode();
            var managedCanonical = NormalizeFormText(m_text, applyCustomValidation: false);
            editableText.SetSoftWrap(EffectiveSoftWrap());
            editableText.SetParagraphDirection((int)m_paragraphDirection);
            editableText.SetFocused(IsDispatcherFocused);
            editableText.SetTextOverflow(m_textOverflow);
            editableText.SetEllipsis(m_ellipsisString);
            editableText.SetMaskInput(m_maskInput);
            editableText.SetMaskChar(m_maskChar);
            editableText.Text = managedCanonical;
            CommitCanonicalText(editableText.Text, notify: false, sessionBound: false);
            compositionActive = false;
            lastCompositionText = "";
            editableText.SetCaretColor(m_caretColor);
            editableText.SetSelectionColor(m_selectionColor);
            editableText.SetCaretWidth(m_caretWidth);
            editableText.SetCaretVisible(IsCaretDrawn);
            editableText.SetViewport(ContentSize());
            ApplyEditableTextAutoMargin();
            ClearSelectionIfDisabled();
            UpdatePlaceholder();
        }

        private static TextAlign ToParagraphTextAlign(TextInputAlignment alignment)
        {
            switch (alignment)
            {
                case TextInputAlignment.Center:
                    return TextAlign.Center;
                case TextInputAlignment.Right:
                    return TextAlign.Right;
                case TextInputAlignment.Start:
                    return TextAlign.Start;
                case TextInputAlignment.End:
                    return TextAlign.End;
                case TextInputAlignment.Left:
                default:
                    return TextAlign.Left;
            }
        }

        private UnitySkiaRenderCommandList BuildRenderCommands()
        {
            var commands = new UnitySkiaRenderCommandList();
            if (editableText != null)
            {
                commands.DrawEditableText(editableText,
                    ContentRect(),
                    ResolveElasticContentPresentationDelta(new Vector2(scrollElasticX.Offset, scrollElasticY.Offset)));
            }
            return commands;
        }

        private Vector2Int CurrentSize()
        {
            var rect = rectTransformCache.rect;
            return new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(rect.width)),
                Mathf.Max(1, Mathf.CeilToInt(rect.height)));
        }

        private Vector2 ContentSize()
        {
            var currentSize = CurrentSize();
            var margin = CurrentResolvedMargin(currentSize);
            return new Vector2(Mathf.Max(1f, currentSize.x - margin.FixedHorizontalSize),
                Mathf.Max(1f, currentSize.y - margin.FixedVerticalSize));
        }

        private Rect ContentRect()
        {
            var size = ContentSize();
            var margin = CurrentResolvedMargin();
            return new Rect(margin.Left, margin.Top, size.x, size.y);
        }

        private Vector2 ToContentPoint(Vector2 localPoint)
        {
            var rect = rectTransformCache.rect;
            var margin = CurrentResolvedMargin();
            return new Vector2(localPoint.x - rect.xMin - margin.Left,
                rect.yMax - localPoint.y - margin.Top);
        }

        private Vector2 ContentPointToLocalPoint(Vector2 contentPoint)
        {
            var rect = rectTransformCache.rect;
            var margin = CurrentResolvedMargin();
            return new Vector2(rect.xMin + margin.Left + contentPoint.x,
                rect.yMax - margin.Top - contentPoint.y);
        }

        private ResolvedMargin CurrentResolvedMargin()
        {
            return CurrentResolvedMargin(CurrentSize());
        }

        private ResolvedMargin CurrentResolvedMargin(Vector2Int currentSize)
        {
            ValidateMargin();
            return m_margin.Resolve(new MarginResolveContext(currentSize.x, currentSize.y, m_size));
        }

        private ColorSpace SurfaceColorSpace()
        {
            return m_colorSpaceOverride ?? UnitySkiaRenderTextureDescriptor.DefaultColorSpace;
        }

        private void ApplySurfaceToGraphic()
        {
            Texture = surface!.Texture;
            UvRect = surface.DisplayUvRect;
        }

        private void ValidateMargin()
        {
            if (m_margin == null)
            {
                m_margin = new Margin();
            }
            m_margin.Normalize();
        }

        private void ApplyEditableTextAutoMargin()
        {
            editableText?.SetAutoMargin(m_margin.Left.Auto,
                m_margin.Top.Auto,
                m_margin.Right.Auto,
                m_margin.Bottom.Auto);
        }

        private void RetireEditableText()
        {
            var oldEditableText = editableText;
            editableText = null;
            CancelScrollTweens();
            if (oldEditableText == null)
            {
                return;
            }

            if (surface != null)
            {
                surface.DisposeResourceAfterPendingDraws(oldEditableText);
            }
            else
            {
                oldEditableText.Dispose();
            }
        }

        private sealed class InputSink : IHybridInputSubmitSink, IHybridInputKeyboardSink
        {
            private readonly TextInput owner;

            internal InputSink(TextInput owner)
            {
                this.owner = owner;
            }

            public GameObject Owner => owner != null ? owner.gameObject : null!;
            public bool IsActiveAndEnabled => owner != null && owner.isActiveAndEnabled;
            public bool CanConsumeInputNow => owner != null && owner.CanReadInput();
            public string CommittedText => owner != null ? owner.m_text : string.Empty;
            public HybridInputKeyboardOptions KeyboardOptions => owner.GetKeyboardOptions();

            public void OnInputFrame(HybridInputFrame frame)
            {
                owner.OnInputFrame(frame);
            }

            public void OnInputReset(HybridInputResetReason reason)
            {
                if (owner != null)
                {
                    owner.OnInputReset(reason);
                }
            }

            public void OnFocusGained()
            {
                owner.OnDispatcherFocusGained();
            }

            public void OnEndEdit(string finalText)
            {
                owner.OnDispatcherEndEdit(finalText);
            }

            public void OnFocusLost()
            {
                owner.OnDispatcherFocusLost();
            }

            public void OnValueChanged(string value)
            {
                owner.OnDispatcherValueChanged(value);
            }

            public void OnSubmit(string value)
            {
                owner.onSubmit.Invoke(value);
            }
        }
    }
}
