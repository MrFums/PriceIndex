using System;
using EFT.UI.DragAndDrop;
using HarmonyLib;

namespace PriceIndex
{
    internal static partial class IconPatches
    {
        private static void ApplySearched(Harmony harmony)
        {
            var setSearched = AccessTools.DeclaredPropertySetter(typeof(ItemView), nameof(ItemView.IsSearched))
                              ?? throw new MissingMethodException(nameof(ItemView), "set_" + nameof(ItemView.IsSearched));
            harmony.Patch(setSearched, postfix: new HarmonyMethod(typeof(IconPatches), nameof(CellPostfix)));
        }

        private static void WatchHidden(ItemView cell)
        {
        }

        private static void CheckHidden()
        {
        }
    }
}
