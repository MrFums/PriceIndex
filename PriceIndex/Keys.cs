#if SPT5
using BepInEx.Unity.IL2CPP.Configuration;
#else
using BepInEx.Configuration;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PriceIndex
{
    internal static partial class Keys
    {
        private static KeyCode _key;
        private static bool _held;

        public static bool Pressed(KeyboardShortcut shortcut)
        {
            KeyCode key = shortcut.MainKey;
            if (key == KeyCode.None)
            {
                _key = key;
                return false;
            }

            bool held = Held(key);
            bool pressed = held && !_held && key == _key;
            _key = key;
            _held = held;
            if (!pressed)
                return false;

            foreach (KeyCode modifier in shortcut.Modifiers)
            {
                if (!Held(modifier))
                    return false;
            }

            return !Typing();
        }

        private static bool Typing()
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events == null ? null : events.currentSelectedGameObject;
            TMP_InputField field = selected == null ? null : selected.GetComponent<TMP_InputField>();
            return field != null && field.isFocused;
        }
    }
}
