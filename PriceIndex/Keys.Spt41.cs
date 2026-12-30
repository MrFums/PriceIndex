using UnityEngine;

namespace PriceIndex
{
    internal static partial class Keys
    {
        private static bool Held(KeyCode key) => Input.GetKey(key);
    }
}
