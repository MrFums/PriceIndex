using System;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace PriceIndex
{
    internal static partial class InspectPatches
    {
        internal enum PriceRow
        {
            Flea,
            Trader
        }

        private sealed class PriceAttribute : ItemAttribute
        {
            public string Currency;

            public PriceAttribute(Enum id) : base(id)
            {
            }
        }

        private static void ApplyIcons(Harmony harmony)
        {
            var icon = AccessTools.DeclaredMethod(typeof(StaticIcons), nameof(StaticIcons.GetAttributeIcon))
                       ?? throw new MissingMethodException(nameof(StaticIcons), nameof(StaticIcons.GetAttributeIcon));
            harmony.Patch(icon, prefix: new HarmonyMethod(typeof(InspectPatches), nameof(IconPrefix)));
        }

        private static bool IconPrefix(Enum id, ref Sprite __result)
        {
            if (!(id is PriceRow))
                return true;

            __result = null;
            return false;
        }

        private static ItemAttribute NewRow(bool flea, string currency)
        {
            return new PriceAttribute(flea ? PriceRow.Flea : PriceRow.Trader) { Currency = currency };
        }

        private static bool IsPrice(ItemAttribute attribute, out string currency)
        {
            currency = (attribute as PriceAttribute)?.Currency;
            return currency != null;
        }
    }
}
