#nullable enable
using System;
using System.Runtime.InteropServices;

namespace AOT
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(Type type) { }
    }
}

namespace Newtonsoft.Json
{
    [AttributeUsage(AttributeTargets.All)]
    public sealed class JsonPropertyAttribute : Attribute
    {
        public JsonPropertyAttribute(string? name = null) { }
    }
    [AttributeUsage(AttributeTargets.All)]
    public sealed class JsonIgnoreAttribute : Attribute { }
    public static class JsonConvert
    {
        public static string SerializeObject(object? o) => o?.ToString() ?? "null";
    }
}

namespace Unity.Collections
{
    public enum Allocator { Invalid = 0, None = 1, Temp = 2, TempJob = 3, Persistent = 4 }

    public unsafe struct NativeArray<T> : IDisposable where T : unmanaged
    {
        private IntPtr _ptr;
        private int _length;

        public NativeArray(int length, Allocator allocator)
        {
            _length = length;
            _ptr = length > 0 ? Marshal.AllocHGlobal(length * sizeof(T)) : IntPtr.Zero;
            if (_ptr != IntPtr.Zero) new Span<byte>((void*)_ptr, length * sizeof(T)).Clear();
        }

        public NativeArray(T[] src, Allocator allocator) : this(src.Length, allocator)
        {
            if (src.Length > 0)
            {
                fixed (T* p = src)
                {
                    Buffer.MemoryCopy(p, (void*)_ptr, (long)src.Length * sizeof(T), (long)src.Length * sizeof(T));
                }
            }
        }

        public bool IsCreated => _ptr != IntPtr.Zero;
        public int Length => _length;
        internal void* UnsafePtr => (void*)_ptr;

        public T this[int index]
        {
            get => ((T*)_ptr)[index];
            set => ((T*)_ptr)[index] = value;
        }

        public static void Copy(T[] src, int srcIndex, NativeArray<T> dst, int dstIndex, int length)
        {
            if (length <= 0) return;
            fixed (T* pSrc = &src[srcIndex])
            {
                Buffer.MemoryCopy(pSrc, (T*)dst._ptr + dstIndex, (long)length * sizeof(T), (long)length * sizeof(T));
            }
        }

        public void Dispose()
        {
            if (_ptr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_ptr);
                _ptr = IntPtr.Zero;
                _length = 0;
            }
        }
    }
}

namespace Unity.Collections.LowLevel.Unsafe
{
    public static unsafe class NativeArrayUnsafeUtility
    {
        public static void* GetUnsafePtr<T>(this Unity.Collections.NativeArray<T> array) where T : unmanaged => array.UnsafePtr;
        public static void* GetUnsafeReadOnlyPtr<T>(this Unity.Collections.NativeArray<T> array) where T : unmanaged => array.UnsafePtr;
    }
}

namespace UnityEngine.Networking
{
    public class UnityWebRequest : IDisposable
    {
        public enum Result { InProgress, Success, ConnectionError, ProtocolError, DataProcessingError }
        public Result result => Result.ConnectionError;
        public string error => "unsupported";
        public DownloadHandler? downloadHandler => null;
        public static UnityWebRequest Get(string uri) => new UnityWebRequest();
        public AsyncOp SendWebRequest() => new AsyncOp();
        public void Abort() { }
        public void Dispose() { }
        public class AsyncOp { public bool isDone => true; }
    }
    public class DownloadHandler { public byte[] data => Array.Empty<byte>(); }
    public static class UnityWebRequestTexture { public static UnityWebRequest GetTexture(string uri, bool nonReadable = false) => new UnityWebRequest(); }
    public static class DownloadHandlerTexture { public static UnityEngine.Texture2D? GetContent(UnityWebRequest req) => null; }
}

namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.All)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class MinAttribute : Attribute { public MinAttribute(float m) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class TextAreaAttribute : Attribute { public TextAreaAttribute(int a = 3, int b = 3) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string h) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class InspectorNameAttribute : Attribute { public InspectorNameAttribute(string n) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class FormerlySerializedAsAttribute : Attribute { public FormerlySerializedAsAttribute(string n) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class CreateAssetMenuAttribute : Attribute { public string? fileName; public string? menuName; public int order; }
    public class PropertyAttribute : Attribute { }

    public static class Application
    {
        public static bool isPlaying => true;
        public static string streamingAssetsPath => "";
        public static string persistentDataPath => System.IO.Path.GetTempPath();
    }

    public class Object
    {
        public string name { get; set; } = "";
        public static void DestroyImmediate(Object? obj) { }
        public static void Destroy(Object? obj) { }
        public static implicit operator bool(Object? obj) => obj != null;
    }

    public class ScriptableObject : Object { }
    public enum SpriteMeshType { FullRect, Tight }
    public class Sprite : Object
    {
        public Rect rect;
        public Texture2D? texture;
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit = 100f, uint extrude = 0, SpriteMeshType meshType = SpriteMeshType.Tight)
            => new Sprite { texture = texture, rect = rect };
    }
    public class Material : Object { }
    public class Shader : Object { }
    public class Component : Object { }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class TextAsset : Object
    {
        public byte[] bytes { get; set; } = Array.Empty<byte>();
        public long dataSize => bytes.Length;
        public string text => System.Text.Encoding.UTF8.GetString(bytes);
        public Unity.Collections.NativeArray<T> GetData<T>() where T : unmanaged => default;
    }

    public enum TextureFormat { RGBA32 = 4, BGRA32 = 14, Alpha8 = 1 }
    public class Texture : Object { public int width; public int height; }
    public class Texture2D : Texture
    {
        public Color32[] Pixels;
        public Texture2D(int w, int h, TextureFormat f = TextureFormat.RGBA32, bool mip = false)
        {
            width = w; height = h; Pixels = new Color32[w * h];
        }
        public Unity.Collections.NativeArray<T> GetPixelData<T>(int mip) where T : unmanaged => default;
        public void LoadRawTextureData(byte[] data) { }
        public unsafe void LoadRawTextureData(IntPtr data, int size) { }
        public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false) { }
    }

    public static class Debug
    {
        public static void Log(object? msg, Object? ctx = null) => Console.Error.WriteLine($"[Log] {msg}");
        public static void LogWarning(object? msg, Object? ctx = null) => Console.Error.WriteLine($"[Warn] {msg}");
        public static void LogError(object? msg, Object? ctx = null) => Console.Error.WriteLine($"[Error] {msg}");
        public static void LogException(Exception ex, Object? ctx = null) => Console.Error.WriteLine($"[Ex] {ex}");
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Color32 : IEquatable<Color32>
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => new Color32(
            (byte)Math.Clamp((int)Math.Round(c.r * 255f), 0, 255),
            (byte)Math.Clamp((int)Math.Round(c.g * 255f), 0, 255),
            (byte)Math.Clamp((int)Math.Round(c.b * 255f), 0, 255),
            (byte)Math.Clamp((int)Math.Round(c.a * 255f), 0, 255));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public bool Equals(Color32 o) => r == o.r && g == o.g && b == o.b && a == o.a;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
        public static Color clear => new Color(0, 0, 0, 0);
        public static Color red => new Color(1, 0, 0, 1);
        public static Color green => new Color(0, 1, 0, 1);
        public static Color blue => new Color(0, 0, 1, 1);
        public static Color yellow => new Color(1f, 0.92f, 0.016f, 1f);
        public static Color cyan => new Color(0, 1, 1, 1);
        public static Color magenta => new Color(1, 0, 1, 1);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f, 1f);
        public static Color grey => gray;
        public Color linear => new Color(GammaToLinear(r), GammaToLinear(g), GammaToLinear(b), a);
        public Color gamma => new Color(LinearToGamma(r), LinearToGamma(g), LinearToGamma(b), a);
        private static float GammaToLinear(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        private static float LinearToGamma(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public bool Equals(Color o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public override bool Equals(object? obj) => obj is Color c && Equals(c);
        public override int GetHashCode() => HashCode.Combine(r, g, b, a);
        public static bool operator ==(Color a, Color b) => a.Equals(b);
        public static bool operator !=(Color a, Color b) => !a.Equals(b);
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string htmlString, out Color color)
        {
            color = default;
            if (string.IsNullOrEmpty(htmlString)) return false;
            var s = htmlString.Trim();
            if (s.StartsWith("#"))
            {
                var hex = s.Substring(1);
                if (hex.Length == 3 || hex.Length == 4)
                {
                    int r = Convert.ToInt32(new string(hex[0], 2), 16);
                    int g = Convert.ToInt32(new string(hex[1], 2), 16);
                    int b = Convert.ToInt32(new string(hex[2], 2), 16);
                    int a = hex.Length == 4 ? Convert.ToInt32(new string(hex[3], 2), 16) : 255;
                    color = new Color(r / 255f, g / 255f, b / 255f, a / 255f);
                    return true;
                }
                if (hex.Length == 6 || hex.Length == 8)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    int a = hex.Length == 8 ? Convert.ToInt32(hex.Substring(6, 2), 16) : 255;
                    color = new Color(r / 255f, g / 255f, b / 255f, a / 255f);
                    return true;
                }
                return false;
            }
            switch (s.ToLowerInvariant())
            {
                case "white": color = Color.white; return true;
                case "black": color = Color.black; return true;
                case "red": color = Color.red; return true;
                case "green": color = Color.green; return true;
                case "blue": color = Color.blue; return true;
                case "yellow": color = Color.yellow; return true;
                case "cyan": color = Color.cyan; return true;
                case "magenta": color = Color.magenta; return true;
                case "gray": case "grey": color = Color.gray; return true;
                case "clear": case "transparent": color = Color.clear; return true;
                default: return false;
            }
        }
    }

    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
        public bool Equals(Vector2 o) => x == o.x && y == o.y;
        public override bool Equals(object? obj) => obj is Vector2 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);
        public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s);
    }

    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new Vector2Int(0, 0);
        public bool Equals(Vector2Int o) => x == o.x && y == o.y;
        public override bool Equals(object? obj) => obj is Vector2Int v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y);
    }

    public struct Rect : IEquatable<Rect>
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public float xMin { get => x; set { float old = xMax; x = value; width = old - x; } }
        public float yMin { get => y; set { float old = yMax; y = value; height = old - y; } }
        public float xMax { get => x + width; set => width = value - x; }
        public float yMax { get => y + height; set => height = value - y; }
        public Vector2 position => new Vector2(x, y);
        public Vector2 size => new Vector2(width, height);
        public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) => new Rect(xmin, ymin, xmax - xmin, ymax - ymin);
        public static Rect zero => new Rect(0, 0, 0, 0);
        public bool Equals(Rect o) => x == o.x && y == o.y && width == o.width && height == o.height;
        public override bool Equals(object? obj) => obj is Rect r && Equals(r);
        public override int GetHashCode() => HashCode.Combine(x, y, width, height);
    }

    public struct RectInt
    {
        public int x, y, width, height;
        public RectInt(int x, int y, int width, int height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    }

    public static class Mathf
    {
        public const float PI = MathF.PI;
        public const float Deg2Rad = MathF.PI / 180f;
        public const float Rad2Deg = 180f / MathF.PI;
        public const float Epsilon = 1e-6f;
        public static float Abs(float v) => MathF.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static float Max(float a, float b) => MathF.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Clamp(float v, float min, float max) => Math.Clamp(v, min, max);
        public static int Clamp(int v, int min, int max) => Math.Clamp(v, min, max);
        public static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);
        public static float Floor(float v) => MathF.Floor(v);
        public static int FloorToInt(float v) => (int)MathF.Floor(v);
        public static float Ceil(float v) => MathF.Ceiling(v);
        public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static float Round(float v) => MathF.Round(v);
        public static int RoundToInt(float v) => (int)MathF.Round(v);
        public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static float Sqrt(float v) => MathF.Sqrt(v);
        public static float Sin(float v) => MathF.Sin(v);
        public static float Cos(float v) => MathF.Cos(v);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static bool Approximately(float a, float b) => MathF.Abs(b - a) < MathF.Max(1e-6f * MathF.Max(MathF.Abs(a), MathF.Abs(b)), 1e-6f);
        public static bool IsPowerOfTwo(int v) => v > 0 && (v & (v - 1)) == 0;
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0.0f, length);
    }

    public class Mesh : Object { }
    public enum ColorSpace { Gamma = 0, Linear = 1 }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum KeyCode { None = 0 }
    public interface ISerializationCallbackReceiver { void OnBeforeSerialize(); void OnAfterDeserialize(); }
    public struct GradientColorKey { public Color color; public float time; public GradientColorKey(Color c, float t) { color = c; time = t; } }
    public struct GradientAlphaKey { public float alpha; public float time; public GradientAlphaKey(float a, float t) { alpha = a; time = t; } }
    public class Gradient
    {
        public GradientColorKey[] colorKeys { get; set; } = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) };
        public GradientAlphaKey[] alphaKeys { get; set; } = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) };
        public Color Evaluate(float time) => Color.white;
        public void SetKeys(GradientColorKey[] c, GradientAlphaKey[] a) { colorKeys = c; alphaKeys = a; }
    }
    public class RectOffset
    {
        public int left, right, top, bottom;
        public RectOffset() { }
        public RectOffset(int l, int r, int t, int b) { left = l; right = r; top = t; bottom = b; }
        public int horizontal => left + right;
        public int vertical => top + bottom;
    }
}

namespace UnityEngine.Events
{
    public class UnityEvent { }
    public class UnityEvent<T> { }
    public class UnityEvent<T0, T1> { }
}

namespace Milestro.Components.Internal
{
    internal enum TextPipelineStage { GlyphLayout, GlyphRaster, ParagraphLayout, GlyphSnapshotExport, GlyphRasterization }
    internal enum TextPipelineCounter { GlyphLayouts, GlyphRasters, GlyphAtlasGlyphs, ParagraphLayouts, GlyphSnapshotExports, GlyphRasterizations }
    internal static class TextPipelineDiagnostics
    {
        internal static IDisposable Measure(TextPipelineStage s) => DummyScope.Instance;
        internal static void Record(TextPipelineCounter c, long v = 1) { }
        private sealed class DummyScope : IDisposable { internal static readonly DummyScope Instance = new(); public void Dispose() { } }
    }
}
