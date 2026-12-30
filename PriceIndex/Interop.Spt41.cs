global using Ref = System.Object;
global using GameLists = System.Collections.Generic;
global using Vector3s = UnityEngine.Vector3[];
global using Color32s = UnityEngine.Color32[];
global using JsonName = Newtonsoft.Json.JsonPropertyAttribute;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Ragfair;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace PriceIndex
{
    internal static partial class Interop
    {
        private static readonly JsonSerializerSettings NoNulls = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };

        public static readonly Type[] TooltipShow = { typeof(string), typeof(Vector2?), typeof(float), typeof(float?) };

        public static T TryCast<T>(this object obj) where T : class => obj as T;

        public static IEnumerable<T> Items<T>(IEnumerable<T> source) => source ?? Array.Empty<T>();

        public static bool Same(object a, object b) => ReferenceEquals(a, b);

        public static bool Same(UnityEngine.Object a, UnityEngine.Object b) => a == b;

        public static bool IsMenuWorld(GameWorld world, TarkovApplication app)
        {
            return ReferenceEquals(world, app?.NarrateControllerAccess?._gameWorld);
        }

        public static Ref Key(object obj) => obj;

        public static int Hash(object obj) => RuntimeHelpers.GetHashCode(obj);

        public static bool Alive(UnityEngine.Object obj) => obj != null;

        public static bool Equal(Color a, Color b) => a == b;

        public static GameObject NewObject(string name, params Type[] components) => new GameObject(name, components);

        public static T Add<T>(GameObject go) where T : Component => go.AddComponent<T>();

        public static T ReadJson<T>(string text) => JsonConvert.DeserializeObject<T>(text);

        public static string WriteJson(object value, bool nulls = true) => JsonConvert.SerializeObject(value, nulls ? null : NoNulls);

        public static Task<T> Await<T>(Task<T> task) => task;

        public static bool IsCurrency(Item item) => CurrencyUtil.TryGetCurrencyType(item.TemplateId, out _);

        public static Sprite CurrencySign(string currency) => EFTHardSettings.Instance.StaticIcons.GetSmallCurrencySign(new MongoID(currency), nullable: true);

        public static bool TryGetOffer(Trader trader, Item item, out int amount, out string currency)
        {
            amount = 0;
            currency = null;
            Trader.ItemPrice? price;
            try
            {
                price = trader.GetUserItemPrice(item);
            }
            catch (OverflowException)
            {
                return false;
            }

            if (!price.HasValue || !price.Value.CurrencyId.HasValue)
                return false;

            amount = price.Value.Amount;
            currency = price.Value.CurrencyId.Value.ToString();
            return true;
        }

        public static void WhyNotOnFlea(RagFair ragFair, Item item, ItemController controller, out string reason)
        {
            RagFair.CanBeSelectedAtRagfair(item, controller, out reason);
        }

        public static Item ItemOf(ItemSpecificationPanel panel) => Fields.PanelItem(panel);

        public static SimpleTooltip TooltipOf(ItemSpecificationPanel panel) => Fields.PanelTooltip(panel);

        public static ViewList<ItemAttribute, CompactCharacteristicPanel> CompactRowsOf(ItemSpecificationPanel panel) => Fields.CompactRows(panel);

        public static bool Highlighted(ItemView view) => Fields.ViewHighlighted(view) || Fields.ViewHighlightedGlobally(view);

        public static Color BackgroundOf(ItemView view) => Fields.BackgroundColour(view);

        public static Color OriginalBackgroundOf(ItemView view) => Fields.OriginalBackgroundColour(view);
    }

    internal static class Fields
    {
        public static readonly AccessTools.FieldRef<ItemSpecificationPanel, Item> PanelItem =
            AccessTools.FieldRefAccess<ItemSpecificationPanel, Item>("_item");

        public static readonly AccessTools.FieldRef<ItemSpecificationPanel, SimpleTooltip> PanelTooltip =
            AccessTools.FieldRefAccess<ItemSpecificationPanel, SimpleTooltip>("_secondaryTooltip");

        public static readonly AccessTools.FieldRef<ItemSpecificationPanel, ViewList<ItemAttribute, CompactCharacteristicPanel>> CompactRows =
            AccessTools.FieldRefAccess<ItemSpecificationPanel, ViewList<ItemAttribute, CompactCharacteristicPanel>>("_compactBarAttributeViewers");

        public static readonly AccessTools.FieldRef<ItemView, bool> ViewHighlighted =
            AccessTools.FieldRefAccess<ItemView, bool>("Highlighted");

        public static readonly AccessTools.FieldRef<ItemView, bool> ViewHighlightedGlobally =
            AccessTools.FieldRefAccess<ItemView, bool>("HighlightedGlobally");

        public static readonly AccessTools.FieldRef<ItemView, Color> BackgroundColour =
            AccessTools.FieldRefAccess<ItemView, Color>("BackgroundColor");

        public static readonly AccessTools.FieldRef<ItemView, Color> OriginalBackgroundColour =
            AccessTools.FieldRefAccess<ItemView, Color>("OriginalBackgroundColor");
    }

    internal sealed class Parts<T> where T : Component
    {
        public T Find(GameObject owner) => owner.GetComponent<T>();

        public void Set(GameObject owner, T part)
        {
        }

        public void Prune()
        {
        }
    }

    internal sealed class ItemTable<T> where T : class
    {
        private readonly ConditionalWeakTable<Item, T> _rows = new ConditionalWeakTable<Item, T>();

        public bool TryGetValue(Item item, out T value) => _rows.TryGetValue(item, out value);

        public void Remove(Item item) => _rows.Remove(item);

        public void Add(Item item, T value) => _rows.Add(item, value);
    }
}
