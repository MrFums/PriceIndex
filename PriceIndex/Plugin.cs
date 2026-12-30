using System;
using System.Globalization;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
#if SPT5
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using Il2CppInterop.Runtime.Injection;
#endif

namespace PriceIndex
{
    public enum InspectStyle
    {
        Off,
        StatsGrid,
        LineUnderStats,
        LineAboveStats
    }

    public enum IconPrice
    {
        Off,
        Flea,
        Trader,
        Most
    }

    public enum IconPosition
    {
        MiddleLeft,
        BottomLeft
    }

    public enum TagStyle
    {
        PriceTag,
        Tab
    }

    public enum StackPrice
    {
        SingleAndStack,
        Single,
        Stack
    }

    public enum DisplayCurrency
    {
        Roubles,
        Dollars,
        Euros
    }

    [Flags]
    public enum ShowIn
    {
        None = 0,
        Stash = 1,
        Raid = 2
    }

    public enum ColourBy
    {
        Most,
        Flea,
        Trader
    }

    public enum PriceColour
    {
        Off,
        Text,
        TagBackground,
        TagBackgroundAndText
    }

    [Flags]
    public enum ColourCategory
    {
        None = 0,
        Weapons = 1,
        WeaponParts = 2,
        Ammo = 4,
        Gear = 8,
        Containers = 16,
        Keys = 32,
        Meds = 64,
        Food = 128,
        Barter = 256,
        Info = 512,
        Money = 1024,
        Other = 2048
    }

    public enum NameColour
    {
        Off,
        OnItems,
        OnHover,
        Both
    }

    public enum Preset
    {
        Minimal,
        Default,
        Colours,
        ColoursNoTags
    }

    internal sealed class ColourSetting
    {
        public readonly ConfigEntry<string> Entry;
        private readonly Color32 _fallback;
        private readonly string _key;

        public Color32 Value { get; private set; }

        public ColourSetting(ConfigEntry<string> entry, string fallback)
        {
            Entry = entry;
            _key = entry.Definition.Key;
            Hex.TryParse(fallback, out _fallback);
            Read();
            entry.SettingChanged += (_, __) => Read();
        }

        private void Read()
        {
            if (Hex.TryParse(Entry.Value, out Color32 colour))
            {
                Value = colour;
                return;
            }

            Plugin.Log.LogWarning($"\"{Entry.Value}\" isn't a colour for {_key}, using the default. Use a hex code such as #4da3ff.");
            Value = _fallback;
        }
    }

    internal static class Hex
    {
        public static bool TryParse(string text, out Color32 colour)
        {
            colour = default;
            string hex = (text ?? string.Empty).Trim().TrimStart('#');
            if (hex.Length != 6 && hex.Length != 8 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
                return false;
            if (hex.Length == 8)
                value >>= 8;
            colour = Interop.Rgba((byte)(value >> 16), (byte)(value >> 8), (byte)value, 0xff);
            return true;
        }

        public static string Of(Color32 colour)
        {
            return "#" + colour.r.ToString("X2") + colour.g.ToString("X2") + colour.b.ToString("X2");
        }
    }

#if SPT5
    internal class Runner : MonoBehaviour
    {
        public Runner(IntPtr pointer) : base(pointer)
        {
        }

        private void Update()
        {
            Plugin.Tick();
        }
    }

#endif
    [BepInPlugin(Guid, Name, Version)]
#if SPT5
    [BepInDependency("com.sptushonka.core", BepInDependency.DependencyFlags.HardDependency)]
    public class Plugin : BasePlugin
#else
    [BepInDependency("com.SPT.core", BepInDependency.DependencyFlags.HardDependency)]
    public class Plugin : BaseUnityPlugin
#endif
    {
        public const string Guid = "com.fums.priceindex";
        public const string Name = "Fums-PriceIndex";
        public const string Version = "1.5.0";

#if SPT5
        internal static new ManualLogSource Log;
        internal static int Frame;
#else
        internal static ManualLogSource Log;
        internal static int Frame => Time.frameCount;
#endif

        private const string DisplaySection = "1. Display";
        private const string ColoursSection = "4. Colours";

        private static Plugin _instance;
        private static bool _applying;

        internal static ConfigEntry<Preset> Presets;
        internal static ConfigEntry<InspectStyle> Inspect;
        internal static ConfigEntry<ShowIn> InspectIn;
        internal static ConfigEntry<ShowIn> HoverIn;
        internal static ConfigEntry<IconPrice> IconPrice;
        internal static ConfigEntry<ShowIn> IconIn;
        internal static ConfigEntry<StackPrice> Stacks;
        internal static ConfigEntry<int> TagSize;
        internal static ConfigEntry<IconPosition> IconPosition;
        internal static ConfigEntry<TagStyle> TagStyle;
        internal static ConfigEntry<bool> RoubleSign;
        internal static ConfigEntry<bool> ExactTags;
        internal static ConfigEntry<bool> TagPerSlot;
        internal static ConfigEntry<bool> OnModding;
        internal static ConfigEntry<bool> OnTraderStock;
        internal static ConfigEntry<KeyboardShortcut> TagsKey;
        internal static bool TagsHidden;
        internal static ConfigEntry<bool> IncludeFence;
        internal static ConfigEntry<DisplayCurrency> Currency;
        internal static ConfigEntry<bool> ShowFlea;
        internal static ConfigEntry<bool> PerSlot;
        internal static ConfigEntry<ShowIn> ColoursIn;
        internal static ConfigEntry<int> RefreshSeconds;
        internal static ConfigEntry<int> AverageMinutes;
        internal static ConfigEntry<ColourBy> ColourSource;
        internal static ColourSetting ColourBlocked;
        internal static ConfigEntry<bool> ColourEnabled;
        internal static ConfigEntry<NameColour> ColourNames;
        internal static ConfigEntry<PriceColour> ColourPrices;
        internal static ConfigEntry<bool> ColourItems;
        internal static ConfigEntry<int> ColourStrength;
        internal static ConfigEntry<bool> ColourFullStacks;
        internal static ConfigEntry<bool> ColourFullMags;
        internal static ConfigEntry<bool> ColourFullMoney;
        internal static ConfigEntry<bool> ColourBannedAmmo;
        internal static ConfigEntry<bool> HighlightBanned;
        internal static ColourSetting BannedColour;
        internal static ConfigEntry<bool> ColourPerSlot;
        internal static ConfigEntry<ColourCategory> ColourCategories;
        internal static readonly ConfigEntry<int>[] TierMin = new ConfigEntry<int>[Tiers.Count];
        internal static readonly ColourSetting[] TierColour = new ColourSetting[Tiers.Count];
        internal static readonly ConfigEntry<bool>[] TierOn = new ConfigEntry<bool>[Tiers.Count];

        private static readonly int[] TierMinDefaults = { 0, 20000, 50000, 100000, 250000, 500000, 1000000, 2000000 };
        private static readonly string[] TierColourDefaults =
        {
            "#B4BABD",
            "#6FBF73",
            "#4DA3FF",
            "#B07CFF",
            "#FFC233",
            "#FF8A3D",
            "#FF4F81",
            "#3DE0FF"
        };

        private const string WhereText = "Stash: out of raid (stash, traders, hideout). Raid: in a raid. "
                                         + "Tick both for everywhere, neither to turn it off.";

        private static bool _patched;

#if SPT5
        public override void Load()
        {
            Log = base.Log;
#else
        private void Awake()
        {
            Log = Logger;
#endif
            _instance = this;

            Presets = Config.Bind("0. Presets", "Preset", Preset.Default,
                new ConfigDescription("Click one to set up the Display and Colours settings in one go, then change anything you like. "
                                      + "Minimal: prices in the hover tooltip only. Default: the settings Price Index comes with. "
                                      + "Colours: the default prices, with items, names and price tags coloured from cheapest to dearest. "
                                      + "Colours, no tags: items and names coloured, with no price on items. "
                                      + "Both colour presets colour every item by the price it shows, not by a full stack or a full mag. "
                                      + "Each one first puts every Display and Colours setting back to its default, tier colours included, "
                                      + "apart from Colour categories. General and Advanced settings are left alone.",
                    null, new ConfigurationManagerAttributes { CustomDrawer = PresetButtons.Draw, HideDefaultButton = true }));

            Inspect = Config.Bind("1. Display", "Inspect window", InspectStyle.LineUnderStats,
                "Where the flea and trader prices go in the item's inspect window. "
                + "StatsGrid: in with the item's stats (where they land depends on how many stats it has). "
                + "LineUnderStats / LineAboveStats: a line of their own, always in the same place. "
                + "Takes effect the next time a window opens.");
            InspectIn = Config.Bind("1. Display", "Inspect window shows in", ShowIn.Stash | ShowIn.Raid,
                "Where the prices show in the inspect window. " + WhereText);
            HoverIn = Config.Bind("1. Display", "Hover tooltip shows in", ShowIn.Stash | ShowIn.Raid,
                "Where the prices show under the item's name when hovering it. "
                + "The tooltip then opens straight away instead of after the game's short delay. " + WhereText);
            IconPrice = Config.Bind("1. Display", "Price on items", PriceIndex.IconPrice.Most,
                "A short price in the corner of your own items in the stash and inventory. "
                + "Flea: the flea price. Trader: the best trader's. "
                + "Most: whichever pays more of the ones you can sell to, the flea or the best trader. "
                + "A flea price you can't get yet shows in orange: your flea level is too low, it isn't found in raid, "
                + "or with Better Flea it's banned, above your unlock level or bought from a trader. "
                + "Most skips it and shows the trader's price, unless no trader buys it.");
            IconIn = Config.Bind("1. Display", "Price on items shows in", ShowIn.Stash | ShowIn.Raid,
                "Where the price on items shows. " + WhereText);
            IconPosition = Config.Bind("1. Display", "Price position on items", PriceIndex.IconPosition.BottomLeft,
                "Where the price on items goes. MiddleLeft: halfway up the left edge, the same place on every item. "
                + "BottomLeft: the bottom left corner, with the game's own icons there moved up above it.");
            Stacks = Config.Bind("1. Display", "Stacks", StackPrice.SingleAndStack,
                "How a stack is priced. SingleAndStack: one item, then the whole stack in brackets. "
                + "Single: one item. Stack: the whole stack. Prices on items show one of the two "
                + "(the whole stack unless set to Single).");
            TagSize = Config.Bind("1. Display", "Price tag size on items", 100,
                new ConfigDescription("How big the price tag on items is, text and all, as a percentage of the normal size.",
                    new AcceptableValueRange<int>(80, 150)));
            TagSize.SettingChanged += (_, __) => RedrawItems();
            TagStyle = Config.Bind("1. Display", "Price tag style", PriceIndex.TagStyle.PriceTag,
                "What the price on items looks like. PriceTag: a small price tag. "
                + "Tab: a plain dark tab with bigger text, the same look as Stat Index.");
            TagStyle.SettingChanged += (_, __) => RedrawItems();
            RoubleSign = Config.Bind("1. Display", "Show ₽ on tags", false,
                "Put the ₽ sign after rouble prices on items, such as 12k ₽. Dollar and euro prices always show their sign in front.");
            RoubleSign.SettingChanged += (_, __) => RedrawItems();
            ExactTags = Config.Bind("1. Display", "Exact prices on tags", false,
                "Show the full price on items, such as 12 345, instead of a short one such as 12k. "
                + "A price too long for a small item gets smaller text so it still fits.");
            ExactTags.SettingChanged += (_, __) => RedrawItems();
            TagPerSlot = Config.Bind("1. Display", "Price per slot on tags", false,
                "The price on items is what they're worth per slot they take up, so an item worth 20k that takes 4 slots shows 5k. "
                + "Handy in a raid for picking what to keep. The hover tooltip and inspect window still show the full price. "
                + "To colour by it too, tick Colour by price per slot.");
            TagPerSlot.SettingChanged += (_, __) => RedrawItems();
            OnModding = Config.Bind("1. Display", "Show in weapon modding", true,
                "Show price tags and colours on the parts in the weapon modding and weapon build screens. "
                + "Untick if they get in the way there, such as with another mod that puts its own info on the parts. "
                + "The hover tooltip and inspect window still show prices.");
            OnModding.SettingChanged += (_, __) => RedrawItems();
            OnTraderStock = Config.Bind("1. Display", "Show on trader stock", true,
                "Show price tags and colours on the items a trader sells. Untick if opening a trader stutters. "
                + "Your own items on the trader screen still have them, and the hover tooltip and inspect window still show prices.");
            OnTraderStock.SettingChanged += (_, __) => RedrawItems();
            PerSlot = Config.Bind("1. Display", "Price per slot", false,
                "Add what the item is worth per slot it takes up, after its price in the hover tooltip and inspect window. "
                + "Only for items bigger than one slot: an item worth 20,000 that takes 4 slots also shows 5,000/slot. "
                + "Takes effect the next time a tooltip or window opens.");
            IncludeFence = Config.Bind("2. General", "Include Fence", true,
                "Count Fence when looking for the trader who pays the most.");
            Currency = Config.Bind("2. General", "Display currency", DisplayCurrency.Roubles,
                "The currency prices are shown in: on items, in the hover tooltip and in the inspect window. "
                + "Dollars and euros are worked out at the traders' exchange rate, and a trader who pays in that currency "
                + "shows exactly what they pay. Colours still use the price in roubles, so they don't change.");
            Currency.SettingChanged += (_, __) => RedrawItems();
            ShowFlea = Config.Bind("2. General", "Flea prices", true,
                "Show flea market prices. Untick to hide the flea market everywhere: no flea line in the hover tooltip "
                + "or inspect window, prices on items show the best trader's price, colours use the trader's price "
                + "and there's no flea-banned highlight. No flea prices are asked for. "
                + "The flea is also hidden when the server has the flea market turned off.");
            TagsKey = Config.Bind("2. General", "Toggle price tags", KeyboardShortcut.Empty,
                "Press this key to hide the prices on items, and again to show them. Not set by default. "
                + "Your other settings stay as they are, and the tags are back the next time you start the game.");
            RefreshSeconds = Config.Bind("3. Advanced", "Flea price refresh (seconds)", 120,
                new ConfigDescription("Only used with Better Flea. How long a flea price is kept before it is asked for again. "
                                      + "Better Flea's prices drift over time, so they're asked for again now and then.",
                    new AcceptableValueRange<int>(10, 1800)));
            AverageMinutes = Config.Bind("3. Advanced", "Flea price refresh without Better Flea (minutes)", 240,
                new ConfigDescription("Only used without Better Flea. How long a flea price is kept before it is asked for again, "
                                      + "also after restarting the game. These prices hardly change, and each kind of item is its own "
                                      + "request to the server, so a higher number means fewer lines in the server log.",
                    new AcceptableValueRange<int>(10, 1440)));

            const string colours = "4. Colours";
            ColourEnabled = Config.Bind(colours, "Colours", false,
                Describe("Colour things by how much the item is worth, using the tiers below. Untick to turn all colours off.", 101));
            ColoursIn = Config.Bind(colours, "Colours show in", ShowIn.Stash | ShowIn.Raid,
                Describe("Where item backgrounds and names on items are coloured. It doesn't depend on Price on items shows in, "
                         + "so you can have colours in a raid without the price tags. " + WhereText, 100));
            ColourSource = Config.Bind(colours, "Colours based on", ColourBy.Most,
                Describe("Which price picks the tier. Most: whichever pays more, the flea or the best trader. "
                         + "Flea: the flea price. Trader: the best trader's. With Flea prices unticked, colours always use the trader's price.", 99));
            ColourNames = Config.Bind(colours, "Colour item names", NameColour.Both,
                Describe("Colour the item's name. OnItems: on the item in the stash and inventory. OnHover: in the hover tooltip. "
                         + "Both: in both places. Money is coloured by how much the stack is worth.", 98));
            ColourPrices = Config.Bind(colours, "Colour prices", PriceColour.Off,
                Describe("How the price is coloured. Off: not at all. Text: the price text in the hover tooltip, the inspect window and on items. "
                         + "TagBackground: the price on items gets a coloured background (its text turns light to stay readable), "
                         + "while the tooltip and inspect window keep their normal colours. "
                         + "TagBackgroundAndText: the coloured background on items, and coloured price text in the tooltip and inspect window.", 97));
            ColourItems = Config.Bind(colours, "Colour item backgrounds", true,
                Describe("Colour the background of the item itself, in the stash and inventory. It works alongside the other colour settings.", 96));
            ColourStrength = Config.Bind(colours, "Item background strength", 25,
                Describe("How bright an item's background colour is, as a percentage of the tier colour. Lower is darker and softer.", 95,
                    new AcceptableValueRange<int>(10, 100)));
            ColourFullStacks = Config.Bind(colours, "Colour stacks by type", true,
                Describe("Colour ammo by what 100 rounds are worth, and other stacks by what a full stack is worth, "
                         + "so the colour stays the same as the stack gets used up and ammo spreads across the tiers. "
                         + "Untick to colour by the stack you have.", 94));
            ColourFullMags = Config.Bind(colours, "Colour mags as fully loaded", true,
                Describe("Colour mags, and guns with mags in them, as if the mags were full of the ammo already in them, "
                         + "so firing doesn't change the colour. An empty mag is coloured as an empty mag. Untick to colour by the rounds in it.", 93));
            ColourFullMoney = Config.Bind(colours, "Colour money as full stack", true,
                Describe("Colour roubles, dollars and euros by what a full stack is worth, so each currency always has the same colour. "
                         + "Untick to colour by how much the stack holds.", 92));
            ColourBannedAmmo = Config.Bind(colours, "Colour banned ammo by flea price", true,
                Describe("Colour ammo by its flea price even when the flea has banned or locked it, so the colour shows how good the ammo is. "
                         + "The price on the item still shows what you can sell it for. Untick to colour banned ammo like other banned items.", 91));
            ColourPerSlot = Config.Bind(colours, "Colour by price per slot", false,
                Describe("Pick the tier from what the item is worth per slot it takes up, so an item worth 20k that takes 2 slots "
                         + "is coloured as 10k. The price on the item doesn't change, that's Price per slot on tags.", 89));
            ColourCategories = Config.Bind(colours, "Colour categories", (ColourCategory)4095,
                Describe("Which kinds of item get colours. Untick a kind, such as Keys or Ammo, to leave it uncoloured: "
                         + "no background, name colour, price colour or flea-banned highlight.", 90));
            ColourCategories.SettingChanged += (_, __) => ColoursChanged();
            ColourPerSlot.SettingChanged += (_, __) => ColoursChanged();
            for (int i = 0; i < Tiers.Count; i++)
            {
                if (i >= Tiers.Always)
                {
                    TierOn[i] = Config.Bind(colours, $"Tier {i + 1}", false,
                        Describe($"Use tier {i + 1}. Off by default: tick it for an extra tier above the others.", 88 - i * 3));
                    TierOn[i].SettingChanged += (_, __) => ColoursChanged();
                }

                TierColour[i] = new ColourSetting(Config.Bind(colours, $"Tier {i + 1} colour", TierColourDefaults[i],
                    Describe("The colour for this tier. Click the colour to open its sliders, or type a hex code such as #4da3ff.",
                        87 - i * 3, drawer: ColourField.Draw)), TierColourDefaults[i]);
                TierMin[i] = Config.Bind(colours, $"Tier {i + 1} from (roubles)", TierMinDefaults[i],
                    Describe(i == 0
                            ? "Items worth at least this many roubles get tier 1's colour. Keep it at 0 so every item gets a colour. A stack counts as a whole."
                            : $"Items worth at least this many roubles get tier {i + 1}'s colour instead of tier {i}'s. A stack counts as a whole.",
                        86 - i * 3));
                TierMin[i].SettingChanged += (_, __) => ColoursChanged();
                TierColour[i].Entry.SettingChanged += (_, __) => ColoursChanged();
            }

            ColourBlocked = new ColourSetting(Config.Bind(colours, "Unsellable colour", "#B48787",
                Describe("The colour for an item that can't be sold. With Flea: the flea has banned it. With Trader: no trader buys it. "
                         + "With Most: the flea has banned it and no trader buys it either.", 60, drawer: ColourField.Draw)), "#B48787");
            ColourBlocked.Entry.SettingChanged += (_, __) => ColoursChanged();

            HighlightBanned = Config.Bind(colours, "Highlight flea-banned items", true,
                Describe("Give items the flea has banned a background of their own colour, instead of a colour from the trader's price. "
                         + "Needs Colours ticked. Only real bans count, not items locked by flea level or found in raid. "
                         + "With Colour item names on, the name uses this colour too. "
                         + "Banned ammo keeps its tier colour while Colour banned ammo by flea price is on.", 59));
            BannedColour = new ColourSetting(Config.Bind(colours, "Flea-banned colour", "#FF0000",
                Describe("The background colour for items the flea has banned.", 58, drawer: ColourField.Draw)), "#FF0000");
            HighlightBanned.SettingChanged += (_, __) => ColoursChanged();
            BannedColour.Entry.SettingChanged += (_, __) => ColoursChanged();

            ColourEnabled.SettingChanged += (_, __) => ColoursChanged();
            ColourNames.SettingChanged += (_, __) => ColoursChanged();
            ColourPrices.SettingChanged += (_, __) => ColoursChanged();
            ColourItems.SettingChanged += (_, __) => ColoursChanged();
            ColourStrength.SettingChanged += (_, __) => ColoursChanged();
            ColourFullStacks.SettingChanged += (_, __) => ColoursChanged();
            ColourFullMags.SettingChanged += (_, __) => ColoursChanged();
            ColourFullMoney.SettingChanged += (_, __) => ColoursChanged();
            ColourBannedAmmo.SettingChanged += (_, __) => ColoursChanged();
            ColourSource.SettingChanged += (_, __) => ColoursChanged();
            ColoursIn.SettingChanged += (_, __) => ColoursChanged();
            ShowFlea.SettingChanged += (_, __) => ColoursChanged();

            var harmony = new Harmony(Guid);
            try
            {
#if SPT5
                ClassInjector.RegisterTypeInIl2Cpp<Runner>();
                ClassInjector.RegisterTypeInIl2Cpp<CellTint>();
                ClassInjector.RegisterTypeInIl2Cpp<Placement>();
#endif
                InspectPatches.Apply(harmony);
                TooltipPatches.Apply(harmony);
                IconPatches.Apply(harmony);
                _patched = true;
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError($"{Name} {Version} could not patch the game, nothing will be shown: {e}");
                return;
            }

            IconPrice.SettingChanged += (_, __) => RedrawItems();
            Stacks.SettingChanged += (_, __) => RedrawItems();
            IconPosition.SettingChanged += (_, __) => RedrawItems();
            IconIn.SettingChanged += (_, __) => RedrawItems();
            Config.SettingChanged += (_, __) => PriceInfo.Forget();
#if SPT5
            AddComponent<Runner>();
#endif
            Log.LogInfo($"{Name} {Version} loaded.");
        }

        private static ConfigDescription Describe(string text, int order, AcceptableValueBase range = null, Action<ConfigEntryBase> drawer = null)
        {
            return new ConfigDescription(text, range, new ConfigurationManagerAttributes { Order = order, CustomDrawer = drawer });
        }

        private static void ColoursChanged()
        {
            Tiers.Invalidate();
            RedrawItems();
        }

        private static void RedrawItems()
        {
            if (_patched && !_applying)
                IconPatches.RedrawAll();
        }

        internal static void ApplyPreset(Preset preset)
        {
            ConfigFile config = _instance.Config;
            bool save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            _applying = true;
            try
            {
                foreach (var pair in config)
                {
                    ConfigEntryBase entry = pair.Value;
                    string section = entry.Definition.Section;
                    if ((section == DisplaySection || section == ColoursSection) && entry != ColourCategories)
                        entry.BoxedValue = entry.DefaultValue;
                }

                switch (preset)
                {
                    case Preset.Minimal:
                        Inspect.Value = InspectStyle.Off;
                        IconPrice.Value = PriceIndex.IconPrice.Off;
                        break;
                    case Preset.Colours:
                        ColourEnabled.Value = true;
                        ColourPrices.Value = PriceColour.TagBackground;
                        break;
                    case Preset.ColoursNoTags:
                        ColourEnabled.Value = true;
                        IconPrice.Value = PriceIndex.IconPrice.Off;
                        break;
                }

                if (preset == Preset.Colours || preset == Preset.ColoursNoTags)
                {
                    ColourFullStacks.Value = false;
                    ColourFullMags.Value = false;
                    ColourBannedAmmo.Value = false;
                }

                Presets.Value = preset;
            }
            finally
            {
                _applying = false;
                config.SaveOnConfigSet = save;
            }

            config.Save();
            ColoursChanged();
        }

#if SPT5
        internal static void Tick()
        {
            Frame++;
            MainThread.Pump();
#else
        private void Update()
        {
#endif
            if (!_patched)
                return;

            if (Keys.Pressed(TagsKey.Value))
            {
                TagsHidden = !TagsHidden;
                RedrawItems();
            }

            Prices.Update();
            InspectPatches.Update();
            if (Redraw.Due())
            {
                InspectPatches.RedrawWaiting();
                TooltipPatches.RedrawWaiting();
                IconPatches.RedrawWaiting();
            }

            if (Redraw.SweepDue())
            {
                IconPatches.RedrawAll();
                TooltipPatches.RedrawWaiting();
            }

            IconPatches.Update();
        }
    }
}
