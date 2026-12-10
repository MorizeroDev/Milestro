#nullable enable
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.UI
{
    /// <summary>
    /// Drives a root <see cref="CanvasScaler"/> in <see cref="CanvasScaler.ScaleMode.ConstantPixelSize"/>
    /// using the real OS / monitor DPI scale factor so 1 logical Canvas unit equals 1 CSS / desktop logical pixel,
    /// while the reading stage uses the actual viewport dimensions without artificial resolution shrinking.
    /// </summary>
    public sealed class ShowcaseDpiScaler : MonoBehaviour
    {
        private const float PollIntervalSeconds = 0.25f;
        private const float MinDpiScale = 1f;
        private const float MaxDpiScale = 3.5f;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static IntPtr s_cachedWindowHandle;

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint GetDpiForSystem();
#endif

        private CanvasScaler? _scaler;
        private Action? _onLogicalSizeChanged;
        private float _pollTimer;
        private int _lastScreenWidth;
        private int _lastScreenHeight;

        public float CurrentDpiScale { get; private set; } = 1f;

        public Vector2 LogicalScreenSize
        {
            get
            {
                var scale = Mathf.Max(0.1f, CurrentDpiScale);
                return new Vector2(Screen.width / scale, Screen.height / scale);
            }
        }

        public void Initialize(CanvasScaler scaler, Action? onLogicalSizeChanged = null)
        {
            _scaler = scaler ?? throw new ArgumentNullException(nameof(scaler));
            _onLogicalSizeChanged = onLogicalSizeChanged;

            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.referencePixelsPerUnit = 100f;

            ApplyScaleAndScreenState(force: true);
        }

        private void Update()
        {
            if (_scaler == null)
            {
                return;
            }

            var sizeChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
            _pollTimer += Time.unscaledDeltaTime;

            if (sizeChanged || _pollTimer >= PollIntervalSeconds)
            {
                _pollTimer = 0f;
                ApplyScaleAndScreenState(force: false);
            }
        }

        private void ApplyScaleAndScreenState(bool force)
        {
            if (_scaler == null)
            {
                return;
            }

            var nextScale = ResolveSystemDpiScale();
            var scaleChanged = Mathf.Abs(nextScale - CurrentDpiScale) > 0.005f;
            var sizeChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;

            if (!force && !scaleChanged && !sizeChanged)
            {
                return;
            }

            CurrentDpiScale = nextScale;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            if (_scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize)
            {
                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            }

            _scaler.scaleFactor = CurrentDpiScale;

            if (force || scaleChanged || sizeChanged)
            {
                if (_scaler.transform is RectTransform rootRect)
                {
                    LayoutRebuilder.MarkLayoutForRebuild(rootRect);
                }

                _onLogicalSizeChanged?.Invoke();
            }
        }

        public static float ResolveSystemDpiScale()
        {
#if UNITY_EDITOR
            var editorPixelsPerPoint = UnityEditor.EditorGUIUtility.pixelsPerPoint;
            if (editorPixelsPerPoint > 1.001f)
            {
                return Mathf.Clamp(editorPixelsPerPoint, MinDpiScale, MaxDpiScale);
            }
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (TryResolveWindowsDpiScale(out var windowsDpiScale))
            {
                return windowsDpiScale;
            }
#endif

#if UNITY_EDITOR
            if (editorPixelsPerPoint > 0.1f)
            {
                return Mathf.Clamp(editorPixelsPerPoint, MinDpiScale, MaxDpiScale);
            }
#endif

            var screenDpi = Screen.dpi;
            if (screenDpi > 0f)
            {
                return Mathf.Clamp(screenDpi / 96f, MinDpiScale, MaxDpiScale);
            }

            return 1f;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static bool TryResolveWindowsDpiScale(out float scale)
        {
            scale = 1f;
            try
            {
                var hwnd = GetActiveWindow();
                if (hwnd != IntPtr.Zero)
                {
                    s_cachedWindowHandle = hwnd;
                }
                else if (s_cachedWindowHandle != IntPtr.Zero && IsWindow(s_cachedWindowHandle))
                {
                    hwnd = s_cachedWindowHandle;
                }

                uint dpi = 0;
                if (hwnd != IntPtr.Zero)
                {
                    dpi = GetDpiForWindow(hwnd);
                }

                if (dpi == 0)
                {
                    dpi = GetDpiForSystem();
                }

                if (dpi > 0)
                {
                    scale = Mathf.Clamp(dpi / 96f, MinDpiScale, MaxDpiScale);
                    return true;
                }
            }
            catch
            {
                // Fall back to Screen.dpi if Win32 per-monitor DPI APIs are unavailable.
            }

            return false;
        }
#endif
    }
}
