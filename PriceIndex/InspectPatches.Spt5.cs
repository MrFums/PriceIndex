using System.Collections.Generic;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime;

namespace PriceIndex
{
    internal static partial class InspectPatches
    {
        private const int MostRowCurrencies = 500;

        private static Il2CppSystem.Enum _fleaId;
        private static Il2CppSystem.Enum _traderId;

        private static Il2CppSystem.Enum FleaId => _fleaId ??= RowId();

        private static Il2CppSystem.Enum TraderId => _traderId ??= RowId();

        private static readonly Dictionary<Ref, string> RowCurrency = new Dictionary<Ref, string>();

        private static Il2CppSystem.Enum RowId()
        {
            return Il2CppSystem.Enum.ToObject(Il2CppType.Of<EItemAttributeId>(), (int)EItemAttributeId.MoneySum).Cast<Il2CppSystem.Enum>();
        }

        private static void ApplyIcons(Harmony harmony)
        {
        }

        private static ItemAttribute NewRow(bool flea, string currency)
        {
            var row = new ItemAttribute(flea ? FleaId : TraderId);
            if (RowCurrency.Count >= MostRowCurrencies)
                RowCurrency.Clear();
            RowCurrency[row.Pointer] = currency;
            return row;
        }

        private static bool IsPrice(ItemAttribute attribute, out string currency)
        {
            currency = null;
            return attribute != null && RowCurrency.TryGetValue(attribute.Pointer, out currency);
        }
    }
}
