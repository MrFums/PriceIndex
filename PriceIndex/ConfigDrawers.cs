using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace PriceIndex
{
    internal sealed class ConfigurationManagerAttributes
    {
        public int? Order;
        public Action<ConfigEntryBase> CustomDrawer;
        public bool? HideDefaultButton;
    }

    internal static class PresetButtons
    {
        private static readonly (Preset Preset, string Label)[] Shown =
        {
            (Preset.Minimal, "Minimal"),
            (Preset.Default, "Default"),
            (Preset.Colours, "Colours"),
            (Preset.ColoursNoTags, "Colours, no tags")
        };

        public static void Draw(ConfigEntryBase entryBase)
        {
            GUILayout.BeginHorizontal();
            foreach (var shown in Shown)
            {
                if (GUILayout.Button(shown.Label))
                    Plugin.ApplyPreset(shown.Preset);
            }
            GUILayout.EndHorizontal();
        }
    }

    internal static class ColourField
    {
        private static readonly Dictionary<ConfigEntryBase, string> Typed = new Dictionary<ConfigEntryBase, string>();
        private static readonly HashSet<ConfigEntryBase> Open = new HashSet<ConfigEntryBase>();
        private static GUIStyle _swatch;

        private static GUIStyle Swatch
        {
            get
            {
                if (_swatch == null)
                {
                    _swatch = new GUIStyle();
                    _swatch.normal.background = Texture2D.whiteTexture;
                    _swatch.hover.background = Texture2D.whiteTexture;
                    _swatch.active.background = Texture2D.whiteTexture;
                    _swatch.margin = new RectOffset(4, 4, 3, 3);
                }

                return _swatch;
            }
        }

        public static void Draw(ConfigEntryBase entryBase)
        {
            var entry = (ConfigEntry<string>)entryBase;
            if (!Hex.TryParse(entry.Value, out Color32 colour))
                Hex.TryParse((string)entry.DefaultValue, out colour);

            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();

            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = Interop.ToColor(colour);
            if (GUILayout.Button(GUIContent.none, Swatch, GUILayout.Width(70), GUILayout.Height(18)))
            {
                if (!Open.Remove(entry))
                    Open.Add(entry);
            }
            GUI.backgroundColor = previous;

            if (Typed.TryGetValue(entry, out string typing) && Hex.TryParse(typing, out Color32 typed) && !Same(typed, colour))
            {
                Typed.Remove(entry);
                typing = null;
            }

            string shown = typing ?? Hex.Of(colour);
            string edited = GUILayout.TextField(shown, 9, GUILayout.Width(80));
            if (edited != shown)
            {
                Typed[entry] = edited;
                if (edited.Trim().TrimStart('#').Length == 6 && Hex.TryParse(edited, out Color32 parsed))
                    entry.Value = Hex.Of(parsed);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (Open.Contains(entry))
            {
                byte r = Slider("R", colour.r);
                byte g = Slider("G", colour.g);
                byte b = Slider("B", colour.b);
                if (r != colour.r || g != colour.g || b != colour.b)
                {
                    Typed.Remove(entry);
                    entry.Value = Hex.Of(Interop.Rgba(r, g, b, 0xff));
                }
            }

            GUILayout.EndVertical();
        }

        private static byte Slider(string name, byte value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(16));
            float result = GUILayout.HorizontalSlider(value / 255f, 0f, 1f, GUILayout.ExpandWidth(true));
            byte picked = (byte)Math.Round(Math.Clamp(result, 0f, 1f) * 255f);
            GUILayout.Label(picked.ToString(), GUILayout.Width(30));
            GUILayout.EndHorizontal();
            return picked;
        }

        private static bool Same(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }
    }
}
