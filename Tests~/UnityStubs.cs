// Just enough of UnityEngine for the game's pure-logic scripts to compile and run under plain
// .NET/Mono, so they can be tested on every pull request without a Unity licence.
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public static class Mathf
    {
        public const float PI = 3.14159274f;
        public static float Sqrt(float value) => (float)System.Math.Sqrt(value);
        public static float Sin(float value) => (float)System.Math.Sin(value);
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
    }

    // in-memory, so every test can start from a clean save
    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public static int GetInt(string key, int fallback = 0) => values.TryGetValue(key, out object v) ? (int)v : fallback;
        public static void SetInt(string key, int value) => values[key] = value;
        public static string GetString(string key, string fallback = "") => values.TryGetValue(key, out object v) ? (string)v : fallback;
        public static void SetString(string key, string value) => values[key] = value;
        public static void DeleteAll() => values.Clear();
        public static void Save() { }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
    }

    public static class GUIUtility
    {
        public static string systemCopyBuffer = "";
    }

    // enough of drawing for the gun finishes to compile; nothing is drawn here
    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f);
    }

    public class Material
    {
        public bool HasProperty(string name) => false;
        public Color GetColor(string name) => Color.white;
    }

    public class MaterialPropertyBlock
    {
        public void SetColor(string name, Color value) { }
        public void SetFloat(string name, float value) { }
    }

    public class Renderer
    {
        public Material sharedMaterial;
        public void SetPropertyBlock(MaterialPropertyBlock block) { }
    }

    public class ParticleSystemRenderer : Renderer { }
}
