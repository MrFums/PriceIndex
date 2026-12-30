using UnityEngine;

namespace PriceIndex
{
    internal static partial class Interop
    {
        public static RectTransform Rect(Component component)
        {
            return component == null ? null : component.transform.TryCast<RectTransform>();
        }

        public static Color32 Rgba(byte r, byte g, byte b, byte a)
        {
            Color32 colour = default;
            colour.r = r;
            colour.g = g;
            colour.b = b;
            colour.a = a;
            return colour;
        }

        public static Color Colour(float r, float g, float b, float a)
        {
            Color result = default;
            result.r = r;
            result.g = g;
            result.b = b;
            result.a = a;
            return result;
        }

        public static Color ToColor(Color32 colour)
        {
            Color result = default;
            result.r = colour.r / 255f;
            result.g = colour.g / 255f;
            result.b = colour.b / 255f;
            result.a = colour.a / 255f;
            return result;
        }

        public static Vector2 V2(float x, float y)
        {
            Vector2 v = default;
            v.x = x;
            v.y = y;
            return v;
        }
    }
}
