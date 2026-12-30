global using Ref = System.IntPtr;
global using GameLists = Il2CppSystem.Collections.Generic;
global using Vector3s = Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<UnityEngine.Vector3>;
global using Color32s = Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<UnityEngine.Color32>;
global using JsonName = System.Text.Json.Serialization.JsonPropertyNameAttribute;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Ragfair;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PriceIndex
{
    internal static partial class Interop
    {
        private static readonly JsonSerializerOptions Reading = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private static readonly JsonSerializerOptions NoNulls = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        public static readonly Type[] TooltipShow =
        {
            typeof(string), typeof(Il2CppSystem.Nullable<Vector2>), typeof(float), typeof(Il2CppSystem.Nullable<float>), typeof(bool)
        };

        public static IEnumerable<T> Items<T>(GameLists.IEnumerable<T> source) where T : Il2CppObjectBase
        {
            if (source == null)
                yield break;

            var enumerator = source.GetEnumerator();
            var plain = enumerator.Cast<Il2CppSystem.Collections.IEnumerator>();
            while (plain.MoveNext())
                yield return enumerator.Current;
        }

        public static bool Same(Il2CppObjectBase a, Il2CppObjectBase b)
        {
            if (a == null || b == null)
                return a == null && b == null;
            return a.Pointer == b.Pointer;
        }

        public static bool IsMenuWorld(GameWorld world, TarkovApplication app)
        {
            return Same(world, app?.HideoutControllerAccess?._hideoutGameLoader?._hideoutGameWorld)
                   || world.Pointer == TraderWorld(app?.NarrateControllerAccess);
        }

        private static IntPtr _traderWorldField;

        private static IntPtr TraderWorld(TarkovApplication.NarrateController visits)
        {
            if (visits == null)
                return IntPtr.Zero;
            if (_traderWorldField == IntPtr.Zero)
                _traderWorldField = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<TarkovApplication.NarrateController>.NativeClassPtr, "_gameWorld");
            return System.Runtime.InteropServices.Marshal.ReadIntPtr(visits.Pointer + (int)IL2CPP.il2cpp_field_get_offset(_traderWorldField));
        }

        public static Ref Key(Il2CppObjectBase obj)
        {
            return obj == null ? IntPtr.Zero : obj.Pointer;
        }

        public static int Hash(Il2CppObjectBase obj)
        {
            return Key(obj).GetHashCode();
        }

        public static bool Alive(UnityEngine.Object obj)
        {
            return obj != null && obj.Pointer != IntPtr.Zero && obj;
        }

        public static bool Equal(Color a, Color b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        public static GameObject NewObject(string name, params Type[] components)
        {
            var types = new Il2CppReferenceArray<Il2CppSystem.Type>(components.Length);
            for (int i = 0; i < components.Length; i++)
                types[i] = Il2CppType.From(components[i]);
            return new GameObject(name, types);
        }

        public static T Add<T>(GameObject go) where T : Component
        {
            Component added = go.AddComponent(Il2CppType.Of<T>());
            return added == null ? null : added.TryCast<T>();
        }

        public static T ReadJson<T>(string text)
        {
            return JsonSerializer.Deserialize<T>(text, Reading);
        }

        public static string WriteJson(object value, bool nulls = true)
        {
            return JsonSerializer.Serialize(value, nulls ? null : NoNulls);
        }

        public static Task<T> Await<T>(Il2CppSystem.Threading.Tasks.Task<T> task)
        {
            return MainThread.Await(task);
        }

        public static bool IsCurrency(Item item)
        {
            return CurrencyUtil.TryGetCurrencyType(new Il2CppSystem.Nullable<MongoID>(item.TemplateId), out _);
        }

        public static Sprite CurrencySign(string currency)
        {
            MongoID id = currency == Currency.Dollar ? CurrencyUtil.DOLLAR_ID
                : currency == Currency.Euro ? CurrencyUtil.EURO_ID
                : CurrencyUtil.ROUBLE_ID;
            return EFTHardSettings.Instance.StaticIcons.GetSmallCurrencySign(new Il2CppSystem.Nullable<MongoID>(id), true);
        }

        public static bool TryGetOffer(Trader trader, Item item, out int amount, out string currency)
        {
            amount = 0;
            currency = null;
            Il2CppSystem.Nullable<Trader.ItemPrice> price;
            try
            {
                price = trader.GetUserItemPrice(item);
            }
            catch (Exception e) when (e is OverflowException || e is Il2CppException)
            {
                return false;
            }

            if (price == null || !price.HasValue)
                return false;
            Trader.ItemPrice offer = price.Value;
            if (offer.CurrencyId == null || !offer.CurrencyId.HasValue)
                return false;

            amount = offer.Amount;
            currency = offer.CurrencyId.Value.ToString();
            return true;
        }

        public static void WhyNotOnFlea(RagFair ragFair, Item item, ItemController controller, out string reason)
        {
            reason = null;
            if (ragFair != null)
                ragFair.CanBeSelectedAtRagfair(item, controller, out reason);
        }

        public static Item ItemOf(ItemSpecificationPanel panel) => panel._item;

        public static SimpleTooltip TooltipOf(ItemSpecificationPanel panel) => panel._secondaryTooltip;

        public static ViewList<ItemAttribute, CompactCharacteristicPanel> CompactRowsOf(ItemSpecificationPanel panel) => panel._compactBarAttributeViewers;

        public static bool Highlighted(ItemView view) => view.Highlighted || view.HighlightedGlobally;

        public static Color BackgroundOf(ItemView view) => view.BackgroundColor;

        public static Color OriginalBackgroundOf(ItemView view) => view.OriginalBackgroundColor;
    }

    internal sealed class Parts<T> where T : Component
    {
        private readonly Dictionary<Ref, T> _made = new Dictionary<Ref, T>();

        public T Find(GameObject owner)
        {
            if (!_made.TryGetValue(owner.Pointer, out T part))
                return null;
            if (Interop.Alive(part))
                return part;
            _made.Remove(owner.Pointer);
            return null;
        }

        public void Set(GameObject owner, T part)
        {
            _made[owner.Pointer] = part;
        }

        public void Prune()
        {
            IconPatches.Prune(_made);
        }
    }

    internal sealed class ItemTable<T>
    {
        private const int Most = 4000;

        private readonly Dictionary<Ref, (Item Item, T Value)> _rows = new Dictionary<Ref, (Item, T)>();

        public bool TryGetValue(Item item, out T value)
        {
            bool found = _rows.TryGetValue(item.Pointer, out var row);
            value = row.Value;
            return found;
        }

        public void Remove(Item item)
        {
            _rows.Remove(item.Pointer);
        }

        public void Add(Item item, T value)
        {
            if (_rows.Count >= Most)
                _rows.Clear();
            _rows[item.Pointer] = (item, value);
        }
    }
}
