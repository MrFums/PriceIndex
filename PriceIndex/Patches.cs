using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PriceIndex
{
    internal static partial class InspectPatches
    {
        private const string LineName = "PriceIndexLine";

        private static readonly Dictionary<Ref, ItemSpecificationPanel> Waiting = new Dictionary<Ref, ItemSpecificationPanel>();

        private static readonly List<Line> Lines = new List<Line>();

        public static void Apply(Harmony harmony)
        {
            var recreate = AccessTools.DeclaredMethod(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.RecreateAttributeBars))
                           ?? throw new MissingMethodException(nameof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.RecreateAttributeBars));

            harmony.Patch(recreate,
                prefix: new HarmonyMethod(typeof(InspectPatches), nameof(RecreatePrefix)),
                postfix: new HarmonyMethod(typeof(InspectPatches), nameof(RecreatePostfix)));
            ApplyIcons(harmony);
        }

        private static void RecreatePrefix(ItemSpecificationPanel __instance, ref ItemAttribute[] __state)
        {
            __state = null;
            try
            {
                Item item = Interop.ItemOf(__instance);
                if (Plugin.Inspect.Value != InspectStyle.StatsGrid || !Shows(__instance, item))
                    return;

                __state = Rows(__instance, item);
                foreach (ItemAttribute row in __state)
                    item.Attributes.Add(row);
            }
            catch (Exception e)
            {
                __state = null;
                Plugin.Log.LogError($"Could not add prices to the inspect window: {e}");
            }
        }

        private static void RecreatePostfix(ItemSpecificationPanel __instance, ItemAttribute[] __state)
        {
            try
            {
                Item item = Interop.ItemOf(__instance);
                if (__state != null)
                {
                    foreach (ItemAttribute row in __state)
                        item?.Attributes.Remove(row);
                    SetIcons(Interop.CompactRowsOf(__instance));
                }

                InspectStyle style = Plugin.Inspect.Value;
                bool line = (style == InspectStyle.LineUnderStats || style == InspectStyle.LineAboveStats) && Shows(__instance, item);
                ShowLine(__instance, line ? Rows(__instance, item) : null, style);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Could not finish the prices in the inspect window: {e}");
            }
        }

        private static bool Shows(ItemSpecificationPanel panel, Item item)
        {
            return PriceInfo.Shows(item, Plugin.InspectIn.Value) && panel.Examined && !Prices.Unsellable(item);
        }

        private static ItemAttribute[] Rows(ItemSpecificationPanel panel, Item item)
        {
            PriceInfo info = PriceInfo.For(item, Redraw.OnPrice, true);
            if (info.Loading || info.Refreshing)
                Waiting[Interop.Key(panel)] = panel;

            Color32? tint = Tiers.ForText(info);
            ItemAttribute trader = Row(false, info.TraderName, Tiers.Wrap(info.TraderValue, tint), info.TraderTip, info.TraderCurrency);
            if (!Prices.FleaShown)
                return new[] { trader };

            return new[]
            {
                Row(true, info.FleaName, Tiers.Wrap(info.FleaValue, tint), info.FleaTip, info.FleaCurrency),
                trader
            };
        }

        private static ItemAttribute Row(bool flea, string name, string value, string tooltip, string currency)
        {
            ItemAttribute row = NewRow(flea, currency);
            row.Name = name;
            row.DisplayNameFunc = (Func<string>)(() => name);
            row.StringValue = (Func<string>)(() => value);
            row.FullStringValue = (Func<string>)(() => tooltip);
            row.DisplayType = (Func<EItemAttributeDisplayType>)(() => EItemAttributeDisplayType.Compact);
            return row;
        }

        private static void SetIcons(ViewList<ItemAttribute, CompactCharacteristicPanel> rows)
        {
            if (rows == null)
                return;

            foreach (var pair in rows)
                SetIcon(pair.Key, pair.Value);
        }

        private static void SetIcon(ItemAttribute attribute, CompactCharacteristicPanel row)
        {
            if (!IsPrice(attribute, out string currency) || row == null || row.Icon == null)
                return;

            Sprite sign = Interop.CurrencySign(currency);
            row.Icon.sprite = sign;
            row.Icon.gameObject.SetActive(sign != null);
            if (sign != null)
                row.Icon.SetNativeSize();
        }

        private sealed class Line
        {
            public ItemSpecificationPanel Panel;
            public GridLayoutGroup Grid;
            public GridLayoutGroup Copy;
            public CompactCharacteristicPanel[] Rows;
        }

        private static void ShowLine(ItemSpecificationPanel panel, ItemAttribute[] rows, InspectStyle style)
        {
            Line line = Lines.FirstOrDefault(l => Interop.Same(l.Panel, panel));
            if (rows == null)
            {
                if (line != null && Interop.Alive(line.Copy))
                    line.Copy.gameObject.SetActive(false);
                return;
            }

            if (line == null || !Interop.Alive(line.Copy))
            {
                line = CreateLine(panel);
                if (line == null)
                    return;
            }

            Transform grid = line.Grid.transform;
            Transform copy = line.Copy.transform;
            if (style == InspectStyle.LineAboveStats)
                PlaceBefore(copy, TopOfStats(panel, grid));
            else
                PlaceAfter(copy, grid);

            line.Copy.gameObject.SetActive(true);
            line.Copy.constraintCount = line.Grid.constraintCount;
            CloseGap(line, style == InspectStyle.LineAboveStats);

            SimpleTooltip tooltip = Interop.TooltipOf(panel);
            for (int i = 0; i < line.Rows.Length; i++)
            {
                CompactCharacteristicPanel row = line.Rows[i];
                row.gameObject.SetActive(i < rows.Length);
                if (i >= rows.Length)
                    continue;
                row.Show(rows[i], tooltip, true);
                row.CompareWith(null);
                SetIcon(rows[i], row);
            }
        }

        private static Line CreateLine(ItemSpecificationPanel panel)
        {
            Transform gridTransform = panel._compactPanel;
            GridLayoutGroup grid = gridTransform != null ? gridTransform.GetComponent<GridLayoutGroup>() : null;
            if (grid == null || gridTransform.parent == null || panel._compactCharTemplate == null)
                return null;

            GameObject copy = UnityEngine.Object.Instantiate(gridTransform.gameObject, gridTransform.parent, false);
            copy.name = LineName;
            for (int i = copy.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);

            var layout = copy.GetComponent<GridLayoutGroup>();
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;

            var rows = new CompactCharacteristicPanel[2];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = UnityEngine.Object.Instantiate(panel._compactCharTemplate, copy.transform, false);
                rows[i].name = LineName + "Row" + i;
            }

            Lines.RemoveAll(l => !Interop.Alive(l.Panel) || !Interop.Alive(l.Copy));
            var line = new Line { Panel = panel, Grid = grid, Copy = layout, Rows = rows };
            Lines.Add(line);
            return line;
        }

        private static void CloseGap(Line line, bool above)
        {
            var window = line.Grid.transform.parent.GetComponent<VerticalLayoutGroup>();
            RectOffset grid = line.Grid.padding;
            int pull = (int)Math.Round(line.Grid.spacing.y - (window != null ? window.spacing : 0f), MidpointRounding.ToEven);
            line.Copy.padding = above
                ? new RectOffset(grid.left, grid.right, grid.top, pull - grid.top)
                : new RectOffset(grid.left, grid.right, pull - grid.bottom, grid.bottom);
        }

        private static Transform TopOfStats(ItemSpecificationPanel panel, Transform grid)
        {
            Transform top = grid;
            foreach (Component part in new Component[] { panel._charPanelContainer, panel._charDurability, panel._charMastering })
            {
                if (part != null && Interop.Same(part.transform.parent, grid.parent) && part.gameObject.activeSelf
                    && part.transform.GetSiblingIndex() < top.GetSiblingIndex())
                    top = part.transform;
            }

            return top;
        }

        private static void PlaceBefore(Transform moving, Transform target)
        {
            int index = target.GetSiblingIndex();
            moving.SetSiblingIndex(moving.GetSiblingIndex() < index ? index - 1 : index);
        }

        private static void PlaceAfter(Transform moving, Transform target)
        {
            int index = target.GetSiblingIndex();
            moving.SetSiblingIndex(moving.GetSiblingIndex() < index ? index : index + 1);
        }

        public static void Update()
        {
            foreach (Line line in Lines)
            {
                if (Interop.Alive(line.Copy) && Interop.Alive(line.Grid) && line.Copy.constraintCount != line.Grid.constraintCount)
                    line.Copy.constraintCount = line.Grid.constraintCount;
            }
        }

        public static void RedrawWaiting()
        {
            var panels = Waiting.Values.ToList();
            Waiting.Clear();
            foreach (ItemSpecificationPanel panel in panels)
            {
                if (!Interop.Alive(panel) || !panel.isActiveAndEnabled || Interop.ItemOf(panel) == null)
                    continue;

                try
                {
                    panel.RecreateAttributeBars();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"Could not update the prices in the inspect window: {e}");
                }
            }
        }
    }

    internal static class TooltipPatches
    {
        private const string Label = "#9a9a8e";
        private const string Value = "#e6e4d8";

        private static GridItemView _showing;

        private static Item _item;
        private static bool _money;
        private static string _name;
        private static string _baseText;
        private static string _shownText;

        public static void Apply(Harmony harmony)
        {
            var showTooltip = AccessTools.DeclaredMethod(typeof(GridItemView), nameof(GridItemView.ShowTooltip))
                              ?? throw new MissingMethodException(nameof(GridItemView), nameof(GridItemView.ShowTooltip));
            var tooltipShow = AccessTools.Method(typeof(SimpleTooltip), nameof(SimpleTooltip.Show), Interop.TooltipShow)
                              ?? throw new MissingMethodException(nameof(SimpleTooltip), nameof(SimpleTooltip.Show));

            harmony.Patch(showTooltip,
                prefix: new HarmonyMethod(typeof(TooltipPatches), nameof(ShowTooltipPrefix)),
                postfix: new HarmonyMethod(typeof(TooltipPatches), nameof(ShowTooltipPostfix)));
            harmony.Patch(tooltipShow, prefix: new HarmonyMethod(typeof(TooltipPatches), nameof(TooltipShowPrefix)));
        }

        private static void ShowTooltipPrefix(GridItemView __instance)
        {
            _showing = __instance;
        }

        private static void ShowTooltipPostfix()
        {
            _showing = null;
        }

        private static void TooltipShowPrefix(ref string text, ref float delay)
        {
            GridItemView view = _showing;
            _showing = null;
            if (view == null || text == null)
                return;

            try
            {
                Item item = view.Item;
                bool money = PriceInfo.ShowsMoney(item, Plugin.HoverIn.Value);
                string name = view.GetItemName();
                if (!money && !PriceInfo.Shows(item, Plugin.HoverIn.Value) || !view.Examined
                    || name == null || !text.StartsWith(name, StringComparison.Ordinal))
                    return;

                _item = item;
                _money = money;
                _name = name;
                _baseText = text;
                text = _shownText = Compose();
                delay = 0f;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Tooltip price failed: {e}");
            }
        }

        public static void RedrawWaiting()
        {
            SimpleTooltip tooltip = ItemUiContext.Instance?.Tooltip;
            if (tooltip == null || _item == null || !tooltip.Displayed || tooltip._label.text != _shownText)
                return;

            _shownText = Compose();
            tooltip.SetText(_shownText);
        }

        private static string Compose()
        {
            if (_money)
                return ComposeMoney();

            PriceInfo info = PriceInfo.For(_item, Redraw.OnPrice, true);
            Color32? nameTint = !Tiers.NamesOnHover ? null : Tiers.ShowsBanned(_item) ? Tiers.Banned : Tiers.ForName(info);
            string head = Head(nameTint);
            if (info.Unsellable)
                return head;

            Color32? tint = Tiers.ForText(info);
            string value = tint != null ? Tiers.Hexcode(tint.Value) : Value;
            var lines = new StringBuilder("\n");
            if (Prices.FleaShown)
                lines.Append(Colour(Label, info.FleaName + "  ")).Append(Colour(value, info.FleaText)).Append('\n');
            return head + lines.Append(Colour(Label, info.TraderName + "  ")).Append(Colour(value, info.TraderText)).ToString();
        }

        private static string ComposeMoney()
        {
            double? worth = Prices.MoneyRoubles(_item);
            Color32? tint = Tiers.ForMoney(Prices.MoneyColourRoubles(_item));
            string head = Head(Tiers.NamesOnHover ? tint : null);
            if (worth == null)
                return head;

            string value = Tiers.TextOn && tint != null ? Tiers.Hexcode(tint.Value) : Value;
            string shown = Prices.Shown;
            double amount = _item.StringTemplateId == shown ? Math.Max(1, _item.StackObjectsCount) : Prices.FromRoubles(worth.Value, shown);
            return head + "\n" + Colour(Label, "Worth  ") + Colour(value, Prices.Money(amount, shown));
        }

        private static string Head(Color32? tint)
        {
            return tint != null && _baseText.StartsWith(_name, StringComparison.Ordinal)
                ? Tiers.Wrap(_name, tint) + _baseText.Substring(_name.Length)
                : _baseText;
        }

        private static string Colour(string colour, string text)
        {
            return "<color=" + colour + ">" + text + "</color>";
        }
    }

    internal static partial class IconPatches
    {
        private const string LabelName = "PriceIndexPriceTag";
        internal const float Padding = 2f;

        private const double FrameBudget = 2d;

        private static readonly Dictionary<Ref, ItemView> Waiting = new Dictionary<Ref, ItemView>();
        private static readonly Dictionary<Ref, ItemView> Drawn = new Dictionary<Ref, ItemView>();
        private static readonly Queue<ItemView> Due = new Queue<ItemView>();
        private static readonly HashSet<Ref> InLine = new HashSet<Ref>();
        private static readonly Parts<CellTint> Tints = new Parts<CellTint>();
        private static readonly Parts<Placement> Tags = new Parts<Placement>();

        public static void Apply(Harmony harmony)
        {
            var setPanel = AccessTools.DeclaredMethod(typeof(ItemView), nameof(ItemView.SetQuestItemViewPanel))
                           ?? throw new MissingMethodException(nameof(ItemView), nameof(ItemView.SetQuestItemViewPanel));
            harmony.Patch(setPanel, postfix: new HarmonyMethod(typeof(IconPatches), nameof(CellPostfix)));
            ApplySearched(harmony);
        }

        private static int _frame = -1;
        private static readonly Dictionary<Ref, (Ref Item, bool Searched, bool Examined)> DrawnThisFrame =
            new Dictionary<Ref, (Ref, bool, bool)>();

        private static void CellPostfix(ItemView __instance)
        {
            if (__instance == null)
                return;
            if (Plugin.Frame != _frame)
            {
                _frame = Plugin.Frame;
                DrawnThisFrame.Clear();
            }

            var state = (Interop.Key(__instance.Item), __instance.IsSearched, __instance.Examined);
            if (DrawnThisFrame.TryGetValue(Interop.Key(__instance), out var drawn) && drawn == state)
                return;
            DrawnThisFrame[Interop.Key(__instance)] = state;
            Draw(__instance);
        }

        private static void Draw(ItemView cell)
        {
            try
            {
                UpdateCell(cell);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Could not put a price on an item: {e}");
            }
        }

        private static void UpdateCell(ItemView cell)
        {
            if (cell == null || cell.BottomPanel == null)
                return;

            bool grid = cell.TryCast<GridItemView>() != null;
            if (grid)
            {
                Drawn[Interop.Key(cell)] = cell;
                WatchHidden(cell);
            }

            Item item = cell.Item;
            bool hiddenStock = !Plugin.OnTraderStock.Value && item?.Owner?.OwnerType == EOwnerType.Trader;
            if (!hiddenStock && ShowsMoney(cell, grid, item))
            {
                double? roubles = Prices.MoneyColourRoubles(item);
                if (roubles == null)
                    Waiting[Interop.Key(cell)] = cell;
                Color32? worth = Tiers.ForMoney(roubles);
                TintCell(cell, Tiers.NamesOnItems ? worth : null, Tiers.ItemBackgroundOn ? worth : null);
                Transform moneyTag = cell.transform.Find(LabelName);
                if (moneyTag != null)
                    moneyTag.gameObject.SetActive(false);
                return;
            }

            bool locked = false;
            bool allowed = !hiddenStock && (Plugin.OnModding.Value || cell.TryCast<ModdingSelectableItemView>() == null);
            bool shows = allowed && Shows(cell, grid, item, Plugin.ColoursIn.Value);
            bool tagged = allowed && !Plugin.TagsHidden && Plugin.IconPrice.Value != IconPrice.Off && Shows(cell, grid, item, Plugin.IconIn.Value);
            bool named = shows && Tiers.NamesOnItems;
            bool backed = shows && Tiers.ItemBackgroundOn;
            bool needsFlea = NeedsFlea(tagged, named, backed);
            bool warms = !tagged && !hiddenStock && Warms(cell, grid, item);
            PriceInfo info = tagged || named || backed || warms ? PriceInfo.ForIcon(item, needsFlea || warms, warms && !needsFlea) : null;
            if (info != null && info.Loading)
                Waiting[Interop.Key(cell)] = cell;

            Color32? back = backed ? Tiers.ForItem(info) : null;
            Color32? name = named ? Tiers.ForName(info) : null;
            if (shows && Tiers.ShowsBanned(item))
            {
                back = Tiers.Banned;
                if (named)
                    name = Tiers.Banned;
            }
            TintCell(cell, name, back);

            Color32? tier = null;
            string text = tagged ? Text(info, out locked, out tier) : null;
            if (locked && Tiers.PricesOn)
                tier = Tiers.Blocked;

            Transform existing = cell.transform.Find(LabelName);
            if (string.IsNullOrEmpty(text))
            {
                if (existing != null)
                    existing.gameObject.SetActive(false);
                return;
            }

            Placement tag = existing != null ? Tags.Find(existing.gameObject) : null;
            if (existing != null && tag == null)
            {
                UnityEngine.Object.Destroy(existing.gameObject);
                existing.name = LabelName + "Old";
            }
            if (tag == null)
                tag = Create(cell);
            if (tag == null)
                return;

            tag.Label.text = text;
            tag.SetStyle(Plugin.TagStyle.Value == TagStyle.Tab, TagSprite());
            Color32 textColour = locked ? LockedColour : tag.Tab ? TabText : TextColour;
            Color background = tag.Tab ? TabBackground : DefaultBackground;
            bool bold = false;
            if (tier != null)
            {
                bold = true;
                if (Tiers.TagBackgroundOn)
                {
                    background = Interop.ToColor(Tiers.Backing(tier.Value));
                    textColour = LightText;
                }
                else
                {
                    background = TintedTextBackground;
                    textColour = tier.Value;
                }
            }

            tag.FontSize = (tag.Tab ? tag.NameSize * TabTextScale : tag.BaseSize * TextScale) * Plugin.TagSize.Value / 100f;
            tag.Label.fontSize = tag.FontSize;
            tag.Label.fontStyle = bold ? tag.BaseStyle | FontStyles.Bold : tag.BaseStyle;
            tag.Label.color = Interop.ToColor(textColour);
            tag.Tag.color = background;
            tag.gameObject.SetActive(true);
            tag.transform.SetAsLastSibling();
            tag.Follow();
        }

        public static bool FleaWanted
        {
            get
            {
                bool tagged = Plugin.IconPrice.Value != IconPrice.Off && Plugin.IconIn.Value != ShowIn.None;
                bool coloured = Plugin.ColoursIn.Value != ShowIn.None;
                bool hover = Plugin.HoverIn.Value != ShowIn.None || Plugin.Inspect.Value != InspectStyle.Off && Plugin.InspectIn.Value != ShowIn.None;
                bool needsFlea = NeedsFlea(tagged, coloured && Tiers.NamesOnItems, coloured && Tiers.ItemBackgroundOn);
                return needsFlea || !tagged && hover;
            }
        }

        private static bool NeedsFlea(bool tagged, bool named, bool backed)
        {
            bool tag = tagged && Plugin.IconPrice.Value != IconPrice.Trader;
            bool colour = (named || backed || tagged && Tiers.PricesOn) && Plugin.ColourSource.Value != ColourBy.Trader;
            return tag || colour;
        }

        private static bool Shows(ItemView cell, bool grid, Item item, ShowIn where)
        {
            return grid && cell.IsSearched && cell.Examined && PriceInfo.Shows(item, where)
                   && cell.ItemContext != null && cell.ItemContext.HasViewComponent(EItemViewComponent.QuestItem);
        }

        private static bool ShowsMoney(ItemView cell, bool grid, Item item)
        {
            return grid && cell.IsSearched && cell.Examined && PriceInfo.ShowsMoney(item, Plugin.ColoursIn.Value);
        }

        private static bool Warms(ItemView cell, bool grid, Item item)
        {
            return grid && cell.IsSearched && cell.Examined
                   && (PriceInfo.Shows(item, Plugin.HoverIn.Value)
                       || Plugin.Inspect.Value != InspectStyle.Off && PriceInfo.Shows(item, Plugin.InspectIn.Value));
        }

        private static void TintCell(ItemView cell, Color32? name, Color32? back)
        {
            CellTint holder = Tints.Find(cell.gameObject);
            if (holder == null)
            {
                if (name == null && back == null)
                    return;
                holder = Interop.Add<CellTint>(cell.gameObject);
                if (holder == null)
                    return;
                holder.Caption = cell.TryCast<GridItemView>()?.Caption;
                holder.View = cell;
                Tints.Set(cell.gameObject, holder);
            }

            holder.Name = name;
            holder.Back = back;
            holder.Apply();
        }

        private static string Text(PriceInfo info, out bool locked, out Color32? tier)
        {
            locked = false;
            tier = Tiers.ForTag(info);

            double? roubles;
            bool trader = false;
            switch (Prices.FleaShown ? Plugin.IconPrice.Value : IconPrice.Trader)
            {
                case IconPrice.Flea:
                    roubles = info.FleaTotal;
                    locked = info.FleaLocked;
                    break;
                case IconPrice.Trader:
                    roubles = info.TraderRoubles;
                    trader = true;
                    break;
                default:
                    if (info.Loading)
                        return null;
                    double? flea = info.FleaLocked ? null : info.FleaTotal;
                    if (flea != null || info.TraderRoubles != null)
                    {
                        roubles = Math.Max(flea ?? 0, info.TraderRoubles ?? 0);
                        trader = info.TraderRoubles != null && info.TraderRoubles >= (flea ?? 0);
                    }
                    else
                    {
                        roubles = info.FleaTotal;
                        locked = info.FleaLocked && info.FleaTotal != null;
                    }
                    break;
            }

            if (roubles == null || roubles <= 0)
                return null;

            string shown = Prices.Shown;
            double amount = trader && shown != Currency.Rouble && info.TraderPays == shown && info.TraderAmount != null
                ? info.TraderAmount.Value
                : Prices.FromRoubles(roubles.Value, shown);
            if (Plugin.Stacks.Value == StackPrice.Single)
                amount /= info.Count;
            if (Plugin.TagPerSlot.Value)
                amount /= info.Slots;

            return Prices.Tag(amount, shown);
        }

        private static Placement Create(ItemView cell)
        {
            TextMeshProUGUI count = cell.BottomPanel.ItemValue;
            if (count == null)
                return null;

            GameObject tag = Interop.NewObject(LabelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = Interop.Rect(tag.transform);
            rect.SetParent(cell.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = Interop.V2(Padding, Padding);

            var image = tag.GetComponent<Image>();
            image.sprite = TagSprite();
            image.type = Image.Type.Sliced;
            image.color = DefaultBackground;
            image.raycastTarget = false;

            TextMeshProUGUI label = UnityEngine.Object.Instantiate(count, rect, false);
            label.name = "Price";
            label.gameObject.SetActive(true);
            label.enabled = true;
            label.alpha = 1f;
            label.maxVisibleCharacters = 99999;
            label.canvasRenderer.SetAlpha(1f);
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            label.enableAutoSizing = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSize = count.fontSize * TextScale;
            label.margin = Vector4.zero;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Interop.ToColor(TextColour);
            foreach (Component extra in label.GetComponents<Component>())
            {
                if (extra.TryCast<RectTransform>() == null && extra.TryCast<TextMeshProUGUI>() == null && extra.TryCast<CanvasRenderer>() == null)
                    UnityEngine.Object.Destroy(extra);
            }

            var text = label.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.pivot = Interop.V2(0f, 0.5f);

            Placement placement = Interop.Add<Placement>(tag);
            if (placement == null)
            {
                UnityEngine.Object.Destroy(tag);
                return null;
            }

            placement.Tag = image;
            placement.Label = label;
            placement.Cell = cell;
            placement.BaseStyle = label.fontStyle;
            placement.BaseSize = count.fontSize;
            placement.BaseFont = label.font;
            placement.BaseMaterial = label.fontSharedMaterial;
            TextMeshProUGUI name = cell.TryCast<GridItemView>()?.Caption;
            if (name != null)
            {
                placement.NameSize = name.fontSize;
                placement.NameFont = name.font;
                placement.NameMaterial = name.fontSharedMaterial;
            }
            Tags.Set(tag, placement);
            return placement;
        }

        private static readonly Color32 TextColour = Interop.Rgba(0xc5, 0xc3, 0xb2, 0xff);
        private static readonly Color32 TabText = Interop.Rgba(0xd4, 0xc7, 0x94, 0xff);
        private static readonly Color TabBackground = Interop.Colour(8f / 255f, 9f / 255f, 8f / 255f, 0.7f);
        private static readonly Color DefaultBackground = Interop.Colour(0f, 0f, 0f, 0.6f);
        private static readonly Color TintedTextBackground = Interop.Colour(0f, 0f, 0f, 0.82f);
        private static readonly Color32 LightText = Interop.Rgba(0xf2, 0xf0, 0xe4, 0xff);
        private static readonly Color32 LockedColour = Interop.Rgba(0xe0, 0x8a, 0x4a, 0xff);

        internal const int TagHeight = 32;
        private const int TagPoint = 12;
        private const int TagWidth = TagPoint + 24;
        internal const int TagLeft = TagPoint + 5;
        internal const float TextScale = 0.7f;
        private const float TabTextScale = 0.85f;
        internal const float TabPadding = 1f;
        internal const float TabSide = 0.35f;
        internal const float TabHeight = 1.31f;
        internal const float TagToText = 1.45f;
        internal const int HoleGap = 5;
        private static Sprite tagSprite;

        private static Sprite TagSprite()
        {
            if (tagSprite != null && Interop.Alive(tagSprite) && Interop.Alive(tagSprite.texture))
                return tagSprite;

            const int samples = 4;
            Color32s pixels = new Color32[TagWidth * TagHeight];
            for (int y = 0; y < TagHeight; y++)
            {
                for (int x = 0; x < TagWidth; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                    {
                        if (InTag(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples))
                            inside++;
                    }
                    pixels[y * TagWidth + x] = Interop.Rgba(255, 255, 255, (byte)(255 * inside / (samples * samples)));
                }
            }

            var texture = new Texture2D(TagWidth, TagHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;

            Rect area = default;
            area.x = 0;
            area.y = 0;
            area.width = TagWidth;
            area.height = TagHeight;
            Vector4 border = default;
            border.x = TagLeft;
            border.y = 8;
            border.z = 8;
            border.w = 8;
            tagSprite = Sprite.Create(texture, area, Interop.V2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            tagSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return tagSprite;
        }

        private static bool InTag(float x, float y)
        {
            const float corner = 6f;
            const float hole = 3f;
            float middle = TagHeight / 2f;

            if (x < TagPoint && Math.Abs(y - middle) > middle * x / TagPoint)
                return false;

            float cornerX = TagWidth - corner;
            if (x > cornerX && (y < corner || y > TagHeight - corner))
            {
                float cornerY = y < corner ? corner : TagHeight - corner;
                if ((x - cornerX) * (x - cornerX) + (y - cornerY) * (y - cornerY) > corner * corner)
                    return false;
            }

            return (x - TagPoint) * (x - TagPoint) + (y - middle) * (y - middle) > hole * hole;
        }

        public static void RedrawWaiting()
        {
            foreach (ItemView cell in Waiting.Values)
                Line(cell);
            Waiting.Clear();
        }

        public static void RedrawAll()
        {
            Prune(Drawn);
            Tints.Prune();
            Tags.Prune();
            foreach (ItemView cell in Drawn.Values)
            {
                if (cell.isActiveAndEnabled)
                    Line(cell);
            }
        }

        internal static void Prune<T>(Dictionary<Ref, T> table) where T : UnityEngine.Object
        {
            List<Ref> dead = null;
            foreach (var pair in table)
            {
                if (!Interop.Alive(pair.Value))
                    (dead ??= new List<Ref>()).Add(pair.Key);
            }

            if (dead == null)
                return;
            foreach (Ref key in dead)
                table.Remove(key);
        }

        public static void Update()
        {
            CheckHidden();
            if (Due.Count == 0)
                return;

            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (Due.Count > 0 && watch.Elapsed.TotalMilliseconds < FrameBudget)
            {
                ItemView cell = Due.Dequeue();
                InLine.Remove(Interop.Key(cell));
                if (Interop.Alive(cell) && cell.Item != null)
                    Draw(cell);
            }
        }

        private static void Line(ItemView cell)
        {
            if (cell != null && InLine.Add(Interop.Key(cell)))
                Due.Enqueue(cell);
        }
    }

    internal class CellTint : MonoBehaviour
    {
#if SPT5
        public CellTint(IntPtr pointer) : base(pointer)
        {
        }

#endif
        public ItemView View;
        public TextMeshProUGUI Caption;
        public Color32? Name;
        public Color32? Back;
        internal string ShownName;
        internal string GameName;
        internal Color32? ShownTint;
        internal bool BackApplied;

        private void LateUpdate()
        {
            Apply();
        }

        public void Apply()
        {
            Tinting.Apply(this);
        }
    }

    internal static class Tinting
    {
        private static bool Same(Color32? a, Color32? b)
        {
            if (a == null || b == null)
                return a == null && b == null;
            Color32 x = a.Value;
            Color32 y = b.Value;
            return x.r == y.r && x.g == y.g && x.b == y.b && x.a == y.a;
        }

        private static string Bare(string text)
        {
            const string open = "<color=#";
            const string close = "</color>";
            const int openLength = 15;
            if (text.Length >= openLength + close.Length && text.StartsWith(open, StringComparison.Ordinal)
                && text[openLength - 1] == '>' && text.EndsWith(close, StringComparison.Ordinal))
                return text.Substring(openLength, text.Length - openLength - close.Length);
            return text;
        }

        public static void Apply(CellTint tint)
        {
            if (tint.Caption != null)
            {
                string current = tint.Caption.text ?? string.Empty;
                if (current != tint.ShownName || !Same(tint.Name, tint.ShownTint))
                {
                    if (current != tint.ShownName)
                        tint.GameName = current;
                    string bare = Bare(current);
                    string wanted = tint.Name != null && bare.Length > 0
                        ? "<color=" + Tiers.Hexcode(tint.Name.Value) + ">" + bare + "</color>"
                        : tint.GameName ?? current;
                    if (current != wanted)
                        tint.Caption.text = wanted;
                    tint.ShownName = wanted;
                    tint.ShownTint = tint.Name;
                }
            }

            ItemView view = tint.View;
            if (view == null || view.ColorPanel == null)
                return;

            if (tint.Back != null)
            {
                tint.BackApplied = true;
                Color original = Interop.OriginalBackgroundOf(view);
                if (Interop.Highlighted(view) || !Interop.Equal(Interop.BackgroundOf(view), original))
                    return;

                Color wanted = Interop.ToColor(Tiers.Panel(tint.Back.Value));
                wanted.a = Math.Max(original.a, 0.85f);
                if (!Interop.Equal(view.ColorPanel.color, wanted))
                    view.ColorPanel.color = wanted;
            }
            else if (tint.BackApplied)
            {
                tint.BackApplied = false;
                view.UpdateColor();
            }
        }
    }

    internal class Placement : MonoBehaviour
    {
#if SPT5
        public Placement(IntPtr pointer) : base(pointer)
        {
        }

#endif
        public Image Tag;
        public TextMeshProUGUI Label;
        public ItemView Cell;
        public FontStyles BaseStyle;
        public float BaseSize;
        public float FontSize;
        public TMP_FontAsset BaseFont;
        public Material BaseMaterial;
        public float NameSize;
        public TMP_FontAsset NameFont;
        public Material NameMaterial;
        public bool Tab;

        private int framesLeft;

        private void LateUpdate()
        {
            TagLayout.Layout(this);
            if (--framesLeft <= 0)
                enabled = false;
        }

        public void SetStyle(bool tab, Sprite tagSprite)
        {
            tab = tab && NameSize > 0f;
            if (tab == Tab)
                return;

            Tab = tab;
            Tag.sprite = tab ? null : tagSprite;
            Tag.type = tab ? Image.Type.Simple : Image.Type.Sliced;
            Label.font = tab ? NameFont : BaseFont;
            Label.fontSharedMaterial = tab ? NameMaterial : BaseMaterial;
        }

        public void Follow()
        {
            framesLeft = TagLayout.SettleFrames;
            enabled = true;
            TagLayout.Layout(this);
        }
    }

    internal struct Box
    {
        public float XMin;
        public float YMin;
        public float XMax;
        public float YMax;

        public float Width => XMax - XMin;
        public float Height => YMax - YMin;
    }

    internal static class TagLayout
    {
        public const int SettleFrames = 5;
        private const float Gap = 2f;
        private const float RightPad = 3f;
        private static readonly Vector3s Corners = new Vector3[4];
        private static readonly List<Box> Obstacles = new List<Box>();
        private static readonly GameLists.List<Graphic> Graphics = new GameLists.List<Graphic>();

        public static void Layout(Placement placement)
        {
            Image tagImage = placement.Tag;
            TextMeshProUGUI label = placement.Label;
            ItemView cell = placement.Cell;
            if (tagImage == null || label == null || cell == null)
                return;

            float zoom = Plugin.TagSize.Value / 100f;
            bool tab = placement.Tab;
            float pad = tab ? IconPatches.TabPadding : IconPatches.Padding;
            float height = tab
                ? placement.FontSize * IconPatches.TabHeight
                : placement.BaseSize * IconPatches.TextScale * IconPatches.TagToText * zoom;
            float scale = IconPatches.TagHeight / height;
            float left = tab ? placement.FontSize * IconPatches.TabSide : (IconPatches.TagLeft + IconPatches.HoleGap) / scale;
            float right = tab ? left : RightPad * zoom;
            if (!tab)
                tagImage.pixelsPerUnitMultiplier = scale;
            label.rectTransform.offsetMin = Interop.V2(left, 0f);
            label.rectTransform.offsetMax = Interop.V2(-right, 0f);
            RectTransform rect = Interop.Rect(placement);

            RectTransform cellRect = Interop.Rect(cell);
            Rect cellArea = cellRect.rect;
            float cellWidth = cellArea.width;

            TextMeshProUGUI mastery = cell.TryCast<SlotItemView>()?._masteringLabel;
            if (Showing(mastery) && TextBox(mastery, cellRect, cellArea, out Box masteryBox))
            {
                float x = masteryBox.XMax + Gap * 3;
                Fit(placement, label, rect, cellWidth - x - pad, left, right, height);
                Place(rect, x, masteryBox.YMin);
                return;
            }

            float width = Fit(placement, label, rect, cellWidth - pad * 2, left, right, height);

            if (Plugin.IconPosition.Value == IconPosition.MiddleLeft)
            {
                Place(rect, pad, (cellArea.height - height) / 2f);
                return;
            }

            var obstacles = Obstacles;
            obstacles.Clear();
            ItemViewBottomPanel bottom = cell.BottomPanel;
            AddText(obstacles, bottom.ItemValue, cellRect, cellArea);
            AddText(obstacles, bottom.ItemInscription, cellRect, cellArea);
            AddBox(obstacles, bottom.InsuredIcon != null ? Interop.Rect(bottom.InsuredIcon.transform) : null, cellRect, cellArea);
            AddBox(obstacles, bottom.RepairBuffIcon != null ? bottom.RepairBuffIcon.rectTransform : null, cellRect, cellArea);
            AddQuestIcon(obstacles, bottom, cellRect, cellArea);
            DurabilitySlider durability = cell.TryCast<SlotItemView>()?._durabilitySlider;
            AddBox(obstacles, durability != null ? Interop.Rect(durability) : null, cellRect, cellArea);
            Transform marker = cell.transform.Find("BetterFleaMarker");
            AddBox(obstacles, marker != null ? marker.TryCast<RectTransform>() : null, cellRect, cellArea);
            AddGraphics(obstacles, bottom.ItemViewStats, cellRect, cellArea);

            float y = pad;
            for (bool moved = true; moved;)
            {
                moved = false;
                foreach (Box box in obstacles)
                {
                    if (box.XMin < pad + width && box.XMax > pad && box.YMin < y + height && box.YMax > y)
                    {
                        y = box.YMax + Gap;
                        moved = true;
                    }
                }
            }

            Place(rect, pad, y);
        }

        private static float Fit(Placement placement, TextMeshProUGUI label, RectTransform rect, float room, float left, float right, float height)
        {
            float wanted = placement.FontSize;
            if (wanted > 0 && Math.Abs(label.fontSize - wanted) > 0.001f)
                label.fontSize = wanted;

            float width = label.preferredWidth;
            float space = room - left - right;
            if (wanted > 0 && width > space && space > 0)
            {
                label.fontSize = wanted * space / width;
                width = space;
            }

            float total = left + width + right;
            rect.sizeDelta = Interop.V2(total, height);
            return total;
        }

        private static void Place(RectTransform rect, float x, float y)
        {
            rect.anchoredPosition = Interop.V2(x, y);
        }

        private static void AddGraphics(List<Box> obstacles, Component owner, RectTransform cellRect, Rect cellArea)
        {
            if (owner == null || !owner.gameObject.activeInHierarchy)
                return;

            Graphics.Clear();
            owner.GetComponentsInChildren(Graphics);
            for (int i = 0; i < Graphics.Count; i++)
            {
                Graphic graphic = Graphics[i];
                if (!graphic.enabled || graphic.color.a <= 0.01f)
                    continue;

                int before = obstacles.Count;
                TextMeshProUGUI label = graphic.TryCast<TextMeshProUGUI>();
                if (label != null)
                    AddText(obstacles, label, cellRect, cellArea);
                else
                    AddBox(obstacles, graphic.rectTransform, cellRect, cellArea);
                if (obstacles.Count > before)
                {
                    Box box = obstacles[before];
                    if (box.Width >= cellArea.width / 2 && box.Height >= cellArea.height / 2)
                        obstacles.RemoveAt(before);
                }
            }
            Graphics.Clear();
        }

        private static void AddQuestIcon(List<Box> obstacles, ItemViewBottomPanel bottom, RectTransform cellRect, Rect cellArea)
        {
            var panel = bottom.QuestsItemViewPanel;
            if (panel != null && panel.gameObject.activeInHierarchy && panel._questIconImage != null)
                AddBox(obstacles, panel._questIconImage.rectTransform, cellRect, cellArea);
        }

        private static void AddText(List<Box> obstacles, TextMeshProUGUI text, RectTransform cellRect, Rect cellArea)
        {
            if (Showing(text) && TextBox(text, cellRect, cellArea, out Box box))
                obstacles.Add(box);
        }

        private static void AddBox(List<Box> obstacles, RectTransform target, RectTransform cellRect, Rect cellArea)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
                return;

            target.GetWorldCorners(Corners);
            obstacles.Add(Between(cellRect, cellArea, Corners[0], Corners[2]));
        }

        private static bool Showing(TextMeshProUGUI text)
        {
            return text != null && text.gameObject.activeInHierarchy && !string.IsNullOrEmpty(text.text);
        }

        private static bool TextBox(TextMeshProUGUI text, RectTransform cellRect, Rect cellArea, out Box box)
        {
            Bounds bounds = text.textBounds;
            box = Between(cellRect, cellArea,
                text.rectTransform.TransformPoint(bounds.min),
                text.rectTransform.TransformPoint(bounds.max));
            return box.Width > 0 && box.Height > 0;
        }

        private static Box Between(RectTransform cellRect, Rect cellArea, Vector3 worldLow, Vector3 worldHigh)
        {
            float originX = cellArea.xMin;
            float originY = cellArea.yMin;
            Vector3 low = cellRect.InverseTransformPoint(worldLow);
            Vector3 high = cellRect.InverseTransformPoint(worldHigh);
            float lowX = low.x - originX;
            float lowY = low.y - originY;
            float highX = high.x - originX;
            float highY = high.y - originY;
            return new Box
            {
                XMin = Math.Min(lowX, highX),
                YMin = Math.Min(lowY, highY),
                XMax = Math.Max(lowX, highX),
                YMax = Math.Max(lowY, highY)
            };
        }
    }
}
