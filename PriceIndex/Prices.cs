using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI.Ragfair;
using UnityEngine;
#if SPT5
using SPTushonka.Common.Http;
#else
using SPT.Common.Http;
#endif

namespace PriceIndex
{
    internal struct TraderOffer
    {
        public Trader Trader;
        public int Amount;
        public string Currency;
        public double Roubles;
    }

    internal static class Currency
    {
        public const string Rouble = "5449016a4bdc2d6f028b456f";
        public const string Dollar = "5696686a4bdc2da3298b456a";
        public const string Euro = "569668774bdc2da2298b4568";

        private static readonly Dictionary<string, bool> Known = new Dictionary<string, bool>();

        public static bool IsMoney(Item item)
        {
            string tpl = item.StringTemplateId;
            if (tpl == null)
                return false;
            if (!Known.TryGetValue(tpl, out bool money))
            {
                money = Interop.IsCurrency(item);
                Known[tpl] = money;
            }

            return money;
        }
    }

    internal enum FleaState
    {
        Loading,
        Ready,
        Refreshing,
        Unavailable
    }

    internal static class Prices
    {
        private const string FenceId = "579dc571d53a0658a154fbec";
        private const string ModsRoute = "/launcher/v2/mods";
        private const string BetterFleaGuid = "com.fums.betterflea";
        private const string FleaRoute = "/betterflea/item-price";
        private const string BatchRoute = "/betterflea/item-prices";
        private const string ClientDataRoute = "/betterflea/client-data";
        private const string MarketRoute = "/client/ragfair/itemMarketPrice";
        private const string MarketKey = "market:";
        private const float NoPriceKeepSeconds = 1800f;
        private const float TraderCheckSeconds = 1f;
        private const float RaidCheckSeconds = 0.25f;
        private const int MarketTimeout = 30000;
        private const float SaveEvery = 10f;
        private const string CacheName = "PriceIndex-flea-averages.json";
        private const int MostCached = 4000;
        private const int MostPerBatch = 250;
        private const double PreloadBudget = 2d;
        private const int MostInFlight = 4;
        private const int MostPerSecond = 20;
        private const int WarmInFlight = 1;
        private const int WarmPerSecond = 3;
        private const int FailuresBeforePause = 3;
        private const float FirstPause = 10f;
        private const float LongestPause = 60f;

        internal enum Priority
        {
            Urgent,
            Normal,
            Warm
        }

        private struct Job
        {
            public string Key;
            public Entry Entry;
            public Priority Tier;
        }

        private enum BetterFlea
        {
            Unknown,
            Checking,
            Yes,
            No
        }

        private static BetterFlea _betterFlea = BetterFlea.Unknown;
        private static bool _batch;
        private static Action _checked;

        internal class Entry
        {
            public string Key;
            public int Version;
            public double Price;
            public bool Known;
            public float FetchedAt = float.NegativeInfinity;
            public bool Pending;
            public bool Waiting;
            public Action Done;
            public LinkedListNode<string> Used;
            public Priority Tier;
            public bool Market;

            private float Keep => !Market ? Plugin.RefreshSeconds.Value : Known ? Plugin.AverageMinutes.Value * 60f : NoPriceKeepSeconds;

            public bool Stale => !Pending && Time.realtimeSinceStartup - FetchedAt > Keep;

            public FleaState Read(Action onReady, out double price)
            {
                if (Pending && onReady != null)
                {
                    Done -= onReady;
                    Done += onReady;
                }

                price = Known ? Price : 0;
                if (Known)
                    return Pending ? FleaState.Refreshing : FleaState.Ready;
                return Pending ? FleaState.Loading : FleaState.Unavailable;
            }

            public void Finish(bool failed = false)
            {
                Pending = false;
                FetchedAt = Time.realtimeSinceStartup;
                if (failed)
                {
                    FetchedAt -= Math.Max(0, Keep - Redraw.RetrySeconds);
                    Redraw.SweepIn(Redraw.RetrySeconds);
                }
                else
                {
                    Redraw.SweepIn(Keep);
                }

                var done = Done;
                Done = null;
                Invoke(done);
            }
        }

        private static readonly Dictionary<string, Entry> Flea = new Dictionary<string, Entry>();
        private static readonly LinkedList<string> FleaOrder = new LinkedList<string>();
        private static readonly HashSet<string> SupplyRequested = new HashSet<string>();
        private static readonly Dictionary<string, float> SupplyRetryAt = new Dictionary<string, float>();
        private static readonly Queue<Job>[] Jobs = { new Queue<Job>(), new Queue<Job>(), new Queue<Job>() };
        private static readonly Queue<float> Sent = new Queue<float>();
        private static readonly Queue<float> WarmSent = new Queue<float>();
        private static int _inFlight;
        private static int _warmInFlight;
        private static int _failures;
        private static float _pausedUntil = float.NegativeInfinity;
        private static float _nextPause = FirstPause;
        private static HashSet<string> _bannedList;
        private static bool _bannedFetching;
        private static readonly List<Item> PreloadItems = new List<Item>();
        private static int _preloadNext;
        private static bool _preloaded;
        private static bool _wasInRaid;
        private static bool _inRaid;
        private static float _raidCheckAt;
        private static float _tradersCheckAt;
        private static bool _cacheLoaded;
        private static bool _cacheDirty;
        private static float _saveAt;
        private static int _fillNext;
        private static List<Entry> _tracking;
        private static int _worldFrame = -1;
        private static int _world;

        public static int Generation;

        internal sealed class Stamp
        {
            public Entry[] Entries;
            public int[] Versions;
            public int Generation;
            public int World;
        }

        public static void Track()
        {
            _tracking = new List<Entry>();
        }

        public static Stamp Tracked()
        {
            List<Entry> used = _tracking ?? new List<Entry>();
            _tracking = null;
            var stamp = new Stamp
            {
                Entries = used.ToArray(),
                Versions = new int[used.Count],
                Generation = Generation,
                World = World
            };
            for (int i = 0; i < used.Count; i++)
                stamp.Versions[i] = used[i].Version;
            return stamp;
        }

        public static bool Fresh(Stamp stamp, bool warm)
        {
            if (stamp.Generation != Generation || stamp.World != World)
                return false;

            for (int i = 0; i < stamp.Entries.Length; i++)
            {
                Entry entry = stamp.Entries[i];
                if (entry.Version != stamp.Versions[i] || !Flea.TryGetValue(entry.Key, out Entry now) || now != entry)
                    return false;
            }

            foreach (Entry entry in stamp.Entries)
            {
                FleaOrder.Remove(entry.Used);
                FleaOrder.AddLast(entry.Used);
                if (entry.Stale)
                    Ask(entry.Key, entry, warm ? Priority.Warm : Priority.Normal);
            }

            return true;
        }

        private static int World
        {
            get
            {
                if (Plugin.Frame != _worldFrame)
                {
                    _worldFrame = Plugin.Frame;
                    _world = WorldNow();
                }

                return _world;
            }
        }

        private static int WorldNow()
        {
            unchecked
            {
                var session = Session;
                ProfileInfo player = session?.Profile?.Info;
                int hash = 17;
                hash = hash * 31 + (player?.Level ?? -1);
                hash = hash * 31 + (player?.GetBan(EBanType.RagFair) != null ? 1 : 0);
                hash = hash * 31 + Interop.Hash(RagFair.Settings);
                hash = hash * 31 + (InRaid ? 1 : 0);
                if (session?.Traders != null)
                {
                    foreach (Trader trader in Interop.Items(session.Traders))
                    {
                        hash = hash * 31 + Interop.Hash(trader?._supplyData);
                        hash = hash * 31 + (trader?.Info != null && trader.Info.Available ? 1 : 0);
                        hash = hash * 31 + (trader?.Info?.LoyaltyLevel ?? 0);
                    }
                }

                return hash;
            }
        }

        private static void Invoke(Action action)
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }

        public static IEftSession Session
        {
            get
            {
                var app = Singleton<ClientApplication<IEftSession>>.Instance;
                return app?.GetClientBackEndSession();
            }
        }

        private static void LoadTraders()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _tradersCheckAt)
                return;
            _tradersCheckAt = now + TraderCheckSeconds;

            var session = Session;
            if (session?.Traders == null)
                return;
            foreach (Trader trader in Interop.Items(session.Traders))
            {
                if (trader?.Info != null && trader.Info.Available && trader._supplyData == null)
                    LoadSupplyData(session, trader, Redraw.OnPrice);
            }
        }

        public static FleaState TryGetFlea(Item item, out double price, out bool exact, Action onReady, bool urgent, bool warm = false)
        {
            Priority tier = urgent ? Priority.Urgent : warm ? Priority.Warm : Priority.Normal;
            price = 0;
            exact = false;
            if (FleaOff)
                return FleaState.Unavailable;

            switch (CheckBetterFlea(onReady))
            {
                case BetterFlea.Unknown:
                case BetterFlea.Checking:
                    return FleaState.Loading;
                case BetterFlea.Yes:
                    FleaState state = TryGetBetterFlea(item, out price, onReady, tier);
                    exact = state != FleaState.Unavailable;
                    if (exact)
                        return state;
                    break;
            }

            return TryGetAverage(item, out price, onReady, tier);
        }

        public static void Update()
        {
            if (_betterFlea == BetterFlea.Unknown)
                CheckBetterFlea(null);
            LoadCache();
            Preload();
            SendQueued();
            SaveCache();
        }

        public static bool InRaid
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                if (now >= _raidCheckAt)
                {
                    _raidCheckAt = now + RaidCheckSeconds;
                    _inRaid = InRaidNow();
                }

                return _inRaid;
            }
        }

        private static bool InRaidNow()
        {
            if (!Singleton<GameWorld>.Instantiated)
                return false;
            GameWorld world = Singleton<GameWorld>.Instance;
            if (world == null || world.TryCast<HideoutGameWorld>() != null || world.TryCast<NarrateGameWorld>() != null)
                return false;

            TarkovApplication app = Singleton<ClientApplication<IEftSession>>.Instance?.TryCast<TarkovApplication>();
            return !Interop.IsMenuWorld(world, app);
        }

        private static void Preload()
        {
            bool inRaid = InRaid;
            if (!inRaid)
                LoadTraders();
            if (inRaid != _wasInRaid)
            {
                _wasInRaid = inRaid;
                _preloaded = false;
                Redraw.Changed();
                PreloadItems.Clear();
            }

            if (inRaid || FleaOff || _betterFlea == BetterFlea.Unknown || _betterFlea == BetterFlea.Checking)
                return;

            if (!_preloaded)
            {
                if (_betterFlea == BetterFlea.Yes)
                    FetchBans();
                var inventory = Session?.Profile?.Inventory;
                if (inventory == null)
                    return;

                _preloaded = true;
                _preloadNext = 0;
                _fillNext = 0;
                PreloadItems.Clear();
                Item equipment = inventory.Equipment;
                foreach (Item root in new Item[] { inventory.Stash, equipment })
                {
                    if (root == null)
                        continue;
                    foreach (Item item in AllItems(root))
                    {
                        if (InGrid(item) || Interop.Same(item.CurrentAddress?.Container?.ParentItem, equipment))
                            PreloadItems.Add(item);
                    }
                }
            }

            bool exact = _betterFlea == BetterFlea.Yes;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (exact && _preloadNext < PreloadItems.Count && watch.Elapsed.TotalMilliseconds < PreloadBudget)
            {
                Item item = PreloadItems[_preloadNext++];
                if (item.TryCast<Money>() != null || item.QuestItem || Unsellable(item))
                    continue;
                TryGetFlea(item, out _, out _, null, false, true);
                Magazine mag = item.TryCast<Magazine>();
                Item round = mag?.FirstRealAmmo();
                if (round != null)
                    TryGetFlea(round, out _, out _, null, false, true);
            }

            while ((!exact || _preloadNext >= PreloadItems.Count) && _fillNext < PreloadItems.Count && _inFlight == 0 && NextJob() == null
                   && watch.Elapsed.TotalMilliseconds < PreloadBudget)
            {
                Item item = PreloadItems[_fillNext++];
                if (item.TryCast<Money>() != null || item.QuestItem || item.Owner == null)
                    continue;
                if (!exact && !AllItems(item).All(HasAverage))
                    continue;
                PriceInfo.ForIcon(item, IconPatches.FleaWanted, false);
            }
        }

        private static bool HasAverage(Item item)
        {
            return Currency.IsMoney(item) || Flea.TryGetValue(MarketKey + item.StringTemplateId, out Entry entry) && !entry.Pending && !entry.Stale;
        }

        private static bool FleaOff => !Plugin.ShowFlea.Value || RagFair.Settings != null && !RagFair.Settings.enabled;

        public static bool FleaShown => !FleaOff;

        private static bool CanSend(bool warm)
        {
            float now = Time.realtimeSinceStartup;
            if (now < _pausedUntil)
                return false;

            while (Sent.Count > 0 && now - Sent.Peek() >= 1f)
                Sent.Dequeue();
            while (WarmSent.Count > 0 && now - WarmSent.Peek() >= 1f)
                WarmSent.Dequeue();

            if (_inFlight >= MostInFlight || Sent.Count >= MostPerSecond)
                return false;
            return !warm || _warmInFlight < WarmInFlight && WarmSent.Count < WarmPerSecond;
        }

        private static void SendQueued()
        {
            while (true)
            {
                Job? first = NextJob();
                if (first == null || !CanSend(first.Value.Tier == Priority.Warm))
                    return;

                if (!_batch || first.Value.Entry.Market)
                {
                    Jobs[(int)first.Value.Tier].Dequeue();
                    Send(first.Value);
                    continue;
                }

                var batch = new List<Job>();
                bool warm = true;
                foreach (Queue<Job> jobs in Jobs)
                {
                    while (jobs.Count > 0 && batch.Count < MostPerBatch && !jobs.Peek().Entry.Market)
                    {
                        Job job = jobs.Dequeue();
                        if (!Valid(job))
                            continue;
                        job.Entry.Waiting = false;
                        batch.Add(job);
                        if (job.Tier != Priority.Warm)
                            warm = false;
                    }
                }

                SendBatch(batch, warm);
            }
        }

        private static bool Valid(Job job)
        {
            return job.Entry.Waiting && job.Entry.Tier == job.Tier;
        }

        private static Job? NextJob()
        {
            foreach (Queue<Job> jobs in Jobs)
            {
                while (jobs.Count > 0)
                {
                    if (Valid(jobs.Peek()))
                        return jobs.Peek();
                    jobs.Dequeue();
                }
            }

            return null;
        }

        private static void Ask(string key, Entry entry, Priority tier)
        {
            if (!entry.Pending)
            {
                entry.Pending = true;
                entry.Waiting = true;
                entry.Tier = tier;
            }
            else if (entry.Waiting && tier < entry.Tier)
            {
                entry.Tier = tier;
            }
            else
            {
                return;
            }

            Jobs[(int)tier].Enqueue(new Job { Key = key, Entry = entry, Tier = tier });
            if (!_batch)
                SendQueued();
        }

        private static void Started(bool warm)
        {
            float now = Time.realtimeSinceStartup;
            _inFlight++;
            Sent.Enqueue(now);
            if (!warm)
                return;
            _warmInFlight++;
            WarmSent.Enqueue(now);
        }

        private static void Ended(bool warm, bool failed)
        {
            _inFlight--;
            if (warm)
                _warmInFlight--;
            if (failed)
                Failed();
            else
                Succeeded();
        }

        private static async void Send(Job job)
        {
            job.Entry.Waiting = false;
            bool warm = job.Tier == Priority.Warm;
            Started(warm);
            bool failed = false;
            try
            {
                Store(job.Entry, job.Entry.Market ? await MarketAverage(job.Key.Substring(MarketKey.Length)) : await Post(job.Key));
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogWarning(job.Entry.Market ? $"Could not get a flea price: {e.Message}" : $"Could not get a Better Flea price: {e.Message}");
            }

            Ended(warm, failed);
            job.Entry.Finish(failed);
            SendQueued();
        }

        private static async void SendBatch(List<Job> batch, bool warm)
        {
            Started(warm);
            bool failed = false;
            List<double> prices = null;
            try
            {
                prices = await PostBatch(batch.Select(job => job.Key));
                if (prices.Count != batch.Count)
                    throw new Exception($"the server sent {prices.Count} prices for {batch.Count} items");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogWarning($"Could not get Better Flea prices: {e.Message}");
            }

            Ended(warm, failed);
            for (int i = 0; i < batch.Count; i++)
            {
                if (!failed)
                    Store(batch[i].Entry, prices[i]);
                batch[i].Entry.Finish(failed);
            }

            SendQueued();
        }

        private static void Store(Entry entry, double price)
        {
            bool known = price > 0;
            if (known != entry.Known || known && price != entry.Price)
            {
                entry.Version++;
                if (entry.Known || !float.IsNegativeInfinity(entry.FetchedAt))
                    Redraw.Changed();
            }
            entry.Price = price;
            entry.Known = known;
            if (entry.Market)
                _cacheDirty = true;
        }

        private sealed class SavedPrices
        {
            public string Server { get; set; }
            public Dictionary<string, double[]> Prices { get; set; }
        }

        private static double UnixNow()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private static string CachePath => Path.Combine(BepInEx.Paths.CachePath, CacheName);

        private static void LoadCache()
        {
            if (_cacheLoaded)
                return;
            _cacheLoaded = true;
            try
            {
                if (!File.Exists(CachePath))
                    return;
                var saved = Interop.ReadJson<SavedPrices>(File.ReadAllText(CachePath));
                if (saved?.Prices == null || saved.Server != RequestHandler.Host)
                    return;
                double now = UnixNow();
                foreach (var pair in saved.Prices)
                {
                    if (pair.Value == null || pair.Value.Length != 2 || pair.Value[0] <= 0)
                        continue;
                    Entry entry = Cached(MarketKey + pair.Key, true);
                    entry.Price = pair.Value[0];
                    entry.Known = true;
                    double age = now - pair.Value[1];
                    if (age >= 0)
                        entry.FetchedAt = Time.realtimeSinceStartup - (float)age;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Could not read the saved flea prices: {e.Message}");
            }
        }

        private static void SaveCache()
        {
            float now = Time.realtimeSinceStartup;
            if (!_cacheDirty || now < _saveAt)
                return;
            _cacheDirty = false;
            _saveAt = now + SaveEvery;
            try
            {
                var saved = new SavedPrices { Server = RequestHandler.Host, Prices = new Dictionary<string, double[]>() };
                double unixNow = UnixNow();
                foreach (var pair in Flea)
                {
                    if (!pair.Value.Market || !pair.Value.Known)
                        continue;
                    double at = float.IsNegativeInfinity(pair.Value.FetchedAt) ? 0 : Math.Floor(unixNow - (now - pair.Value.FetchedAt));
                    saved.Prices[pair.Key.Substring(MarketKey.Length)] = new[] { pair.Value.Price, at };
                }
                Directory.CreateDirectory(BepInEx.Paths.CachePath);
                File.WriteAllText(CachePath, Interop.WriteJson(saved));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Could not save the flea prices: {e.Message}");
            }
        }

        private static void Failed()
        {
            if (++_failures < FailuresBeforePause)
                return;

            _failures = 0;
            _pausedUntil = Time.realtimeSinceStartup + _nextPause;
            Plugin.Log.LogWarning($"{FailuresBeforePause} price requests failed in a row. Pausing price requests for {_nextPause:0} seconds.");
            Redraw.SweepIn(_nextPause);
            _nextPause = Math.Min(LongestPause, _nextPause * 2f);
        }

        private static void Succeeded()
        {
            _failures = 0;
            _nextPause = FirstPause;
        }

        private static BetterFlea CheckBetterFlea(Action onDone)
        {
            if (_betterFlea == BetterFlea.Checking && onDone != null)
            {
                _checked -= onDone;
                _checked += onDone;
            }

            if (_betterFlea != BetterFlea.Unknown || Session == null)
                return _betterFlea;

            _betterFlea = BetterFlea.Checking;
            _checked += onDone;
            Check();
            return _betterFlea;

            async void Check()
            {
                try
                {
                    if (await BetterFleaNotListed())
                        throw new Exception("it isn't in the server's mod list");

                    await Post("[]");
                    try
                    {
                        await PostBatch(Array.Empty<string>());
                        _batch = true;
                    }
                    catch (Exception)
                    {
                        _batch = false;
                    }

                    _betterFlea = BetterFlea.Yes;
                    Plugin.Log.LogDebug(_batch
                        ? "Better Flea found on the server, flea prices are its own and are asked for many at a time."
                        : "Better Flea found on the server, flea prices are its own. Update Better Flea to ask for many at a time.");
                }
                catch (Exception e)
                {
                    _betterFlea = BetterFlea.No;
                    Plugin.Log.LogDebug($"No Better Flea prices on this server ({e.Message}). Using the flea prices the game already has.");
                }

                Generation++;
                var done = _checked;
                _checked = null;
                Invoke(done);
            }
        }

        private sealed class ModsAnswer
        {
            public Dictionary<string, ModEntry> Response { get; set; }
        }

        private sealed class ModEntry
        {
            public string ModGuid { get; set; }
        }

        private static async Task<bool> BetterFleaNotListed()
        {
            try
            {
                var answer = Interop.ReadJson<ModsAnswer>(await Wire.Get(ModsRoute));
                if (answer?.Response == null)
                    return false;

                foreach (ModEntry mod in answer.Response.Values)
                {
                    if (string.IsNullOrEmpty(mod?.ModGuid) || string.Equals(mod.ModGuid, BetterFleaGuid, StringComparison.OrdinalIgnoreCase))
                        return false;
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static async Task<double> Post(string body)
        {
            var answer = Interop.ReadJson<FleaAnswer>(await Wire.PostToMod(FleaRoute, body))
                         ?? throw new Exception("the server sent nothing back");
            return answer.Price;
        }

        private static async Task<double> MarketAverage(string tpl)
        {
            string json = Interop.WriteJson(new { templateId = tpl });
            var answer = Interop.ReadJson<MarketAnswer>(await Wire.PostToGame(MarketRoute, json, MarketTimeout));
            if (answer == null || answer.Err != 0 || answer.Data == null)
                throw new Exception("the server sent no price back");
            return answer.Data.Avg ?? 0;
        }

        private static async Task<List<double>> PostBatch(IEnumerable<string> bodies)
        {
            var answer = Interop.ReadJson<BatchAnswer>(await Wire.PostToMod(BatchRoute, "[" + string.Join(",", bodies) + "]"));
            return answer?.Prices ?? throw new Exception("the server sent no prices back");
        }

        public static bool IsFleaBanned(Item item)
        {
            if (item?.Template == null)
                return false;
            if (_bannedList != null)
                return _bannedList.Contains(item.StringTemplateId);
            return !item.Template.CanSellOnRagfair;
        }

        private static readonly Dictionary<string, bool> UnsellableItems = new Dictionary<string, bool>();
        private static int _unsellableWorld;
        private static int _unsellableGeneration = -1;

        public static bool Unsellable(Item item)
        {
            if (item?.Template == null || item.Template.CanSellOnRagfair && !IsFleaBanned(item))
                return false;

            if (_unsellableWorld != World || _unsellableGeneration != Generation)
            {
                UnsellableItems.Clear();
                _unsellableWorld = World;
                _unsellableGeneration = Generation;
            }

            string tpl = item.StringTemplateId;
            if (!UnsellableItems.TryGetValue(tpl, out bool unsellable))
                UnsellableItems[tpl] = unsellable = !AnyTraderBuys(item);
            return unsellable;
        }

        private static bool AnyTraderBuys(Item item)
        {
            var traders = Session?.Traders;
            if (traders == null)
                return true;

            bool asked = false;
            foreach (Trader trader in Interop.Items(traders))
            {
                if (trader?.Info?.Settings == null)
                    continue;
                try
                {
                    if (trader.Info.CanBuyItem(item.Template))
                        return true;
                    asked = true;
                }
                catch (Exception)
                {
                    continue;
                }
            }

            return !asked;
        }

        private static async void FetchBans()
        {
            if (_bannedFetching)
                return;
            _bannedFetching = true;
            try
            {
                var answer = Interop.ReadJson<BanAnswer>(await Wire.Get(ClientDataRoute));
                if (answer?.FleaBanned != null)
                {
                    var list = new HashSet<string>(answer.FleaBanned);
                    if (_bannedList == null || !_bannedList.SetEquals(list))
                    {
                        Generation++;
                        Redraw.Changed();
                    }
                    _bannedList = list;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Could not get Better Flea's banned items: {e.Message}");
            }
            finally
            {
                _bannedFetching = false;
            }
        }

        private static FleaState TryGetBetterFlea(Item item, out double price, Action onReady, Priority tier)
        {
            string body = Serialize(item);
            Entry entry = Cached(body, false);
            if (entry.Stale || entry.Waiting)
                Ask(body, entry, tier);
            return entry.Read(onReady, out price);
        }

        private static Entry Cached(string key, bool market)
        {
            if (!Flea.TryGetValue(key, out var entry))
            {
                while (Flea.Count >= MostCached && FleaOrder.First != null)
                {
                    Flea.Remove(FleaOrder.First.Value);
                    FleaOrder.RemoveFirst();
                }
                Flea[key] = entry = new Entry { Key = key, Market = market };
                entry.Used = FleaOrder.AddLast(key);
            }
            else
            {
                FleaOrder.Remove(entry.Used);
                FleaOrder.AddLast(entry.Used);
            }

            _tracking?.Add(entry);
            return entry;
        }

        private static FleaState TryGetMarket(string tpl, out double price, Action onReady, Priority tier)
        {
            string key = MarketKey + tpl;
            Entry entry = Cached(key, true);
            if (entry.Stale || entry.Waiting)
                Ask(key, entry, tier);
            return entry.Read(onReady, out price);
        }

        private static FleaState TryGetAverage(Item item, out double price, Action onReady, Priority tier)
        {
            FleaState state = TryGetMarket(item.StringTemplateId, out double average, onReady, tier);
            price = 0;
            if (state == FleaState.Loading)
                return state;
            if (average <= 0)
                return FleaState.Unavailable;

            price = average * Quality(item);
            return price > 0 ? state : FleaState.Unavailable;
        }

        private static double Quality(Item item)
        {
            if (item.TryCast<Weapon>() != null)
                return Math.Round(PartQuality(item), 5);

            double sum = 0;
            int count = 0;
            foreach (Item part in AllItems(item))
            {
                if (!Interop.Same(part, item) && !Attached(part, item))
                    continue;
                if (part.TryGetItemComponent(out ArmorComponent armor) && armor.Repairable.TemplateDurability <= 0)
                    continue;

                sum += PartQuality(part);
                count++;
            }

            return count == 0 ? 1 : Math.Min(Math.Round(sum / count, 5), 1);
        }

        private static double PartQuality(Item item)
        {
            double quality = 1;
            if (item.TryGetItemComponent(out MedKitComponent medKit) && medKit.MaxHpResource > 0)
                quality = medKit.HpResource / medKit.MaxHpResource;
            else if (item.TryGetItemComponent(out RepairableComponent repairable))
                quality = repairable.TemplateDurability > 0 ? Math.Sqrt(repairable.Durability / repairable.TemplateDurability) : 1;
            else if (item.TryGetItemComponent(out FoodDrinkComponent food) && food.MaxResource > 0)
                quality = food.HpPercent / food.MaxResource;
            else if (item.TryGetItemComponent(out KeyComponent key) && key.NumberOfUsages > 0 && key.Template.MaximumNumberOfUsage > 0)
                quality = (key.Template.MaximumNumberOfUsage - key.NumberOfUsages) / (double)key.Template.MaximumNumberOfUsage;
            else if (item.TryGetItemComponent(out ResourceComponent resource) && resource.MaxResource > 0 && resource.Value < resource.MaxResource)
                quality = resource.Value / resource.MaxResource;
            else if (item.TryCast<RepairKit>() is RepairKit repairKit && repairKit.MaxRepairResource > 0)
                quality = repairKit.Resource / repairKit.MaxRepairResource;

            return quality <= 0 ? 0.01 : quality;
        }

        private class FleaAnswer
        {
            public double Price { get; set; }
        }

        private class BatchAnswer
        {
            public List<double> Prices { get; set; }
        }

        private class BanAnswer
        {
            public List<string> FleaBanned { get; set; }
        }

        private class MarketAnswer
        {
            [JsonName("err")]
            public int Err { get; set; }

            [JsonName("data")]
            public MarketPrices Data { get; set; }
        }

        private class MarketPrices
        {
            [JsonName("avg")]
            public double? Avg { get; set; }
        }

        private static string Serialize(Item root)
        {
            var ids = new Dictionary<Ref, string>();
            var order = new List<Item>();
            foreach (Item item in AllItems(root))
            {
                if (Interop.Same(item, root) || Attached(item, root))
                {
                    ids[Interop.Key(item)] = (ids.Count + 1).ToString("x24");
                    order.Add(item);
                }
            }

            var parts = new List<object>();
            foreach (Item item in order)
            {
                bool isRoot = Interop.Same(item, root);
                ItemAddress address = item.CurrentAddress;
                var upd = Upd(item, !isRoot);
                parts.Add(new Dictionary<string, object>
                {
                    ["_id"] = ids[Interop.Key(item)],
                    ["_tpl"] = item.StringTemplateId,
                    ["parentId"] = isRoot ? null : ids[Interop.Key(address.Container.ParentItem)],
                    ["slotId"] = isRoot ? null : address.Container.ID,
                    ["upd"] = upd.Count > 0 ? upd : null
                });
            }

            return Interop.WriteJson(parts, nulls: false);
        }

        public static IEnumerable<Item> AllItems(Item root)
        {
            return Interop.Items(root.GetAllItems());
        }

        public static bool InGrid(Item item)
        {
            return item?.CurrentAddress?.TryCast<GridItemAddress>() != null;
        }

        public static bool Attached(Item item, Item root)
        {
            while (!Interop.Same(item, root))
            {
                ItemAddress address = item.CurrentAddress;
                if (address == null || address.TryCast<GridItemAddress>() != null)
                    return false;
                item = address.Container.ParentItem;
                if (item == null)
                    return false;
            }

            return true;
        }

        private static Dictionary<string, object> Upd(Item item, bool withStack)
        {
            var upd = new Dictionary<string, object>();
            if (withStack && item.StackObjectsCount > 1)
                upd["StackObjectsCount"] = item.StackObjectsCount;

            if (item.TryGetItemComponent(out RepairableComponent repairable))
                upd["Repairable"] = new { Durability = Round(repairable.Durability), MaxDurability = Round(repairable.MaxDurability) };
            if (item.TryGetItemComponent(out MedKitComponent medKit))
                upd["MedKit"] = new { HpResource = Round(medKit.HpResource) };
            if (item.TryGetItemComponent(out FoodDrinkComponent food))
                upd["FoodDrink"] = new { HpPercent = Round(food.HpPercent) };
            if (item.TryGetItemComponent(out KeyComponent key) && key.NumberOfUsages > 0)
                upd["Key"] = new { key.NumberOfUsages };
            if (item.TryGetItemComponent(out ResourceComponent resource) && resource.Value < resource.MaxResource)
                upd["Resource"] = new { Value = Round(resource.Value), UnitsConsumed = Round(resource.MaxResource - resource.Value) };
            if (item.TryGetItemComponent(out RepairKitComponent repairKit))
                upd["RepairKit"] = new { Resource = Round(repairKit.Resource) };
            return upd;
        }

        private static double Round(float value)
        {
            return Math.Round(value, 2);
        }

        public static string FleaBlock(Item item)
        {
            RagfairSettings settings = RagFair.Settings;
            ProfileInfo player = Session?.Profile?.Info;
            if (settings != null && !settings.enabled)
                return "The Flea Market is turned off.";
            if (settings != null && player != null && player.Level < settings.minUserLevel)
                return $"The Flea Market opens at level {settings.minUserLevel}.";
            if (player?.GetBan(EBanType.RagFair) != null)
                return "You're banned from the Flea Market for now.";

            if (!item.Template.CanSellOnRagfair)
            {
                string reason = null;
                try
                {
                    ItemController controller = item.Owner?.TryCast<ItemController>();
                    if (controller != null)
                        Interop.WhyNotOnFlea(Session?.RagFair, item, controller, out reason);
                }
                catch (Exception)
                {
                    reason = null;
                }

                return string.IsNullOrEmpty(reason) || reason.IndexOf("non-empty", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "This item can't be listed on the Flea Market."
                    : reason + ".";
            }

            if (settings != null && settings.isOnlyFoundInRaidAllowed && !item.CanSellOnRagfairRaidRelated)
                return "Only found in raid items can be listed on the Flea Market.";
            return null;
        }

        public static double? FleaFee(Item item, double pricePerItem)
        {
            try
            {
                int count = Math.Max(1, item.StackObjectsCount);
                return Math.Ceiling(PriceCalculator.CalculateTaxPrice(item, count, pricePerItem, false));
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool TryGetBestTrader(Item item, out TraderOffer best, out bool loading, Action onLoaded)
        {
            best = default;
            loading = false;

            var session = Session;
            if (session?.Traders == null)
                return false;

            foreach (Trader trader in Interop.Items(session.Traders))
            {
                if (trader?.Info == null || !trader.Info.Available)
                    continue;
                if (trader.Id == FenceId && !Plugin.IncludeFence.Value)
                    continue;

                if (trader._supplyData == null)
                {
                    loading = true;
                    LoadSupplyData(session, trader, onLoaded);
                    continue;
                }

                if (!Interop.TryGetOffer(trader, item, out int amount, out string currency))
                    continue;

                double roubles = amount * Rate(trader, currency);
                if (roubles > best.Roubles)
                {
                    best = new TraderOffer
                    {
                        Trader = trader,
                        Amount = amount,
                        Currency = currency,
                        Roubles = roubles
                    };
                }
            }

            return best.Trader != null;
        }

        public static double? MoneyColourRoubles(Item item)
        {
            double? roubles = MoneyRoubles(item);
            if (roubles == null || !Plugin.ColourFullMoney.Value || item.StackMaxSize <= 1)
                return roubles;
            return roubles / Math.Max(1, item.StackObjectsCount) * item.StackMaxSize;
        }

        public static double? MoneyRoubles(Item item)
        {
            double rate = RoublesPer(item.StringTemplateId);
            return rate > 0 ? Math.Max(1, item.StackObjectsCount) * rate : (double?)null;
        }

        public static double RoublesPer(string currency)
        {
            if (currency == Currency.Rouble)
                return 1d;

            var traders = Session?.Traders;
            if (currency == null || traders == null)
                return 0d;
            foreach (Trader trader in Interop.Items(traders))
            {
                double rate = 0;
                if (trader?._supplyData?.CurrencyCourses != null && trader._supplyData.CurrencyCourses.TryGetValue(currency, out rate) && rate > 0)
                    return rate;
            }

            return 0d;
        }

        public static string Shown
        {
            get
            {
                string wanted;
                switch (Plugin.Currency.Value)
                {
                    case DisplayCurrency.Dollars:
                        wanted = Currency.Dollar;
                        break;
                    case DisplayCurrency.Euros:
                        wanted = Currency.Euro;
                        break;
                    default:
                        return Currency.Rouble;
                }

                return RoublesPer(wanted) > 0 ? wanted : Currency.Rouble;
            }
        }

        public static double FromRoubles(double roubles, string currency)
        {
            double rate = RoublesPer(currency);
            return rate > 0 ? roubles / rate : roubles;
        }

        public static string Tag(double amount, string currency)
        {
            bool roubles = currency == Currency.Rouble;
            if (!roubles)
            {
                string sign = currency == Currency.Dollar ? "$" : "€";
                double whole = Math.Round(amount);
                if (amount < 1)
                    return "<" + sign + "1";
                if (Plugin.ExactTags.Value || whole < 1000)
                    return sign + Money(whole);
                return sign + Short(amount);
            }

            string text;
            if (Plugin.ExactTags.Value)
                text = Money(amount);
            else if (amount < 1000)
                text = "<1k";
            else
                text = Short(amount);
            return Plugin.RoubleSign.Value ? text + " ₽" : text;
        }

        private static string Short(double amount)
        {
            if (amount < 10000)
                return (amount / 1000).ToString("0.#", CultureInfo.InvariantCulture) + "k";
            if (amount < 1000000)
                return Math.Round(amount / 1000).ToString("0") + "k";
            return (amount / 1000000).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        }

        private static double Rate(Trader trader, string currency)
        {
            double rate = 0;
            return trader.CurrencyCourses.TryGetValue(currency, out rate) ? rate : 1d;
        }

        private static async void LoadSupplyData(IEftSession session, Trader trader, Action onLoaded)
        {
            if (SupplyRetryAt.TryGetValue(trader.Id, out float retryAt) && Time.realtimeSinceStartup < retryAt)
                return;
            if (!SupplyRequested.Add(trader.Id))
                return;

            try
            {
                var result = await Interop.Await(session.GetSupplyData(trader.Id));
                if (result.Succeed && trader._supplyData == null)
                {
                    trader._supplyData = result.Value;
                    Generation++;
                }
                onLoaded?.Invoke();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Could not load prices for trader {trader.Id}: {e.Message}");
            }
            finally
            {
                SupplyRequested.Remove(trader.Id);
                if (trader._supplyData == null)
                    SupplyRetryAt[trader.Id] = Time.realtimeSinceStartup + Redraw.RetrySeconds;
            }
        }

        public static string Money(double amount)
        {
            return Math.Round(amount).FormatSeparate();
        }

        public static string Money(double amount, string currency)
        {
            string number = Money(amount);
            if (currency == Currency.Dollar)
                return "$" + number;
            if (currency == Currency.Euro)
                return "€" + number;
            return number + " ₽";
        }
    }

    internal static class Redraw
    {
        public const float RetrySeconds = 10f;
        private const float SweepGap = 0.25f;

        public static readonly Action OnPrice = () => _due = true;
        private static bool _due;
        private static bool _changed;
        private static float _sweepAt = float.PositiveInfinity;
        private static float _lastSweep = float.NegativeInfinity;

        public static void Changed()
        {
            _changed = true;
        }

        public static void SweepIn(float seconds)
        {
            _sweepAt = Math.Min(_sweepAt, Time.realtimeSinceStartup + seconds);
        }

        public static bool SweepDue()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastSweep < SweepGap || !_changed && now < _sweepAt)
                return false;

            _lastSweep = now;
            _changed = false;
            _sweepAt = float.PositiveInfinity;
            return true;
        }

        public static bool Due()
        {
            if (!_due)
                return false;
            _due = false;
            return true;
        }
    }

    internal sealed class PriceInfo
    {
        public bool Loading;
        public bool FleaLoading;
        public bool TraderLoading;
        public bool Refreshing;
        public bool FleaLocked;
        public bool FleaBanned;
        public bool Unsellable;
        public int Count = 1;

        public string FleaName = "Flea market";
        public string FleaValue;
        public string FleaText;
        public string FleaTip;
        public double? FleaEach;
        public double? FleaTotal;
        public double FleaKeep;
        public string FleaCurrency = Currency.Rouble;

        public string TraderName = "Traders";
        public string TraderValue;
        public string TraderText;
        public string TraderTip;
        public string TraderCurrency = Currency.Rouble;
        public double? TraderRoubles;
        public string TraderPays = Currency.Rouble;
        public double? TraderAmount;
        public double? ColourFlea;
        public bool IsAmmo;
        public double? ColourTrader;
        public int Slots = 1;
        public ColourCategory Kind = ColourCategory.Other;

        public static bool Shows(Item item, ShowIn where)
        {
            if (item == null || Currency.IsMoney(item))
                return false;
            return ShowsHere(item, where);
        }

        public static bool ShowsMoney(Item item, ShowIn where)
        {
            return item != null && Currency.IsMoney(item) && ShowsHere(item, where);
        }

        private static bool ShowsHere(Item item, ShowIn where)
        {
            if (where == ShowIn.None || item.QuestItem)
                return false;

            return (where & (Prices.InRaid ? ShowIn.Raid : ShowIn.Stash)) != 0;
        }

        private sealed class Memo
        {
            public PriceInfo Info;
            public bool Flea;
            public long Signature;
            public Prices.Stamp Stamp;
        }

        private static readonly ItemTable<Memo> Memos = new ItemTable<Memo>();

        public static void Forget()
        {
            Prices.Generation++;
        }

        public static PriceInfo ForIcon(Item item, bool flea, bool warm)
        {
            long signature = Signature(item);
            if (Memos.TryGetValue(item, out Memo memo) && memo.Flea == flea && memo.Signature == signature && Prices.Fresh(memo.Stamp, warm))
                return memo.Info;

            PriceInfo info;
            Prices.Stamp stamp;
            Prices.Track();
            try
            {
                info = For(item, Redraw.OnPrice, false, flea, warm);
            }
            finally
            {
                stamp = Prices.Tracked();
            }

            Memos.Remove(item);
            if (!info.Loading)
                Memos.Add(item, new Memo { Info = info, Flea = flea, Signature = signature, Stamp = stamp });
            return info;
        }

        private static long Signature(Item root)
        {
            unchecked
            {
                long hash = (long)14695981039346656037UL;
                bool contents = false;
                hash = Mix(hash, root.StackObjectsCount);
                hash = Mix(hash, (int?)root.Owner?.OwnerType ?? -1);
                hash = Mix(hash, root.SpawnedInSession ? 1 : 0);
                if (Plugin.TagPerSlot.Value || Plugin.ColourPerSlot.Value)
                {
                    IntVec2 size = root.CalculateCellSize();
                    hash = Mix(hash, size.X * size.Y);
                }

                foreach (Item part in Prices.AllItems(root))
                {
                    if (!Interop.Same(part, root))
                    {
                        if (Prices.InGrid(part))
                        {
                            contents = true;
                            continue;
                        }

                        if (!Prices.Attached(part, root))
                            continue;
                        hash = Mix(hash, part.StringTemplateId.GetHashCode());
                        hash = Mix(hash, part.StackObjectsCount);
                        hash = Mix(hash, part.CurrentAddress?.Container?.ID?.GetHashCode() ?? 0);
                    }

                    if (part.TryGetItemComponent(out RepairableComponent repairable))
                    {
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(repairable.Durability));
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(repairable.MaxDurability));
                    }
                    if (part.TryGetItemComponent(out MedKitComponent medKit))
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(medKit.HpResource));
                    if (part.TryGetItemComponent(out FoodDrinkComponent food))
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(food.HpPercent));
                    if (part.TryGetItemComponent(out KeyComponent key))
                        hash = Mix(hash, key.NumberOfUsages);
                    if (part.TryGetItemComponent(out ResourceComponent resource))
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(resource.Value));
                    if (part.TryGetItemComponent(out RepairKitComponent repairKit))
                        hash = Mix(hash, BitConverter.SingleToInt32Bits(repairKit.Resource));
                }

                return Mix(hash, contents ? 1 : 0);
            }
        }

        private static long Mix(long hash, int value)
        {
            unchecked
            {
                return (hash ^ value) * 1099511628211L;
            }
        }

        public static PriceInfo For(Item item, Action onReady, bool urgent, bool flea = true, bool warm = false)
        {
            int stack = Math.Max(1, item.StackObjectsCount);
            int count = ShopStock(item) ? 1 : stack;
            IntVec2 size = item.CalculateCellSize();
            var info = new PriceInfo { Count = count, Slots = Math.Max(1, size.X * size.Y) };
            bool hasContents = Prices.AllItems(item).Any(part => !Interop.Same(part, item) && Prices.InGrid(part));

            info.Unsellable = Prices.Unsellable(item);
            string shown = Prices.Shown;
            var fleaTip = new StringBuilder();
            string block = Prices.FleaBlock(item);
            double each = 0;
            bool exact = false;
            FleaState state = flea && !info.Unsellable ? Prices.TryGetFlea(item, out each, out exact, onReady, urgent, warm) : FleaState.Unavailable;
            info.Refreshing = state == FleaState.Refreshing;
            switch (state)
            {
                case FleaState.Ready:
                case FleaState.Refreshing:
                    double total = each * count;
                    info.FleaEach = each;
                    info.FleaTotal = total;
                    info.FleaLocked = block != null;
                    info.FleaBanned = block != null;
                    if (info.FleaLocked)
                        info.FleaName = "Flea market (locked)";
                    double shownEach = Prices.FromRoubles(each, shown);
                    double shownTotal = Prices.FromRoubles(total, shown);
                    info.FleaCurrency = shown;
                    info.FleaValue = Amount(shownEach, shownTotal, count, null) + info.PerSlot(shownTotal, null);
                    info.FleaText = Amount(shownEach, shownTotal, count, shown) + info.PerSlot(shownTotal, shown);
                    fleaTip.Append("Sells for about ").Append(Prices.Money(shownTotal, shown));
                    if (count > 1)
                        fleaTip.Append(" (").Append(Prices.Money(shownEach, shown)).Append(" each)");
                    fleaTip.Append(exact ? ".\nPrice from Better Flea." : ".\nPrice from the base game.");

                    if (info.FleaLocked)
                    {
                        fleaTip.Append('\n').Append(block).Append("\nUntil you can list it, only traders will buy it.");
                    }
                    else
                    {
                        double? fee = Prices.FleaFee(item, each);
                        info.FleaKeep = total - (fee ?? 0) * count / stack;
                        if (hasContents)
                            fleaTip.Append("\nEmpty it before listing it.");
                        else if (!item.CanSellOnRagfair)
                            fleaTip.Append("\nTake the banned parts off before listing it.");
                    }
                    break;
                case FleaState.Loading:
                    info.FleaValue = info.FleaText = "...";
                    info.Loading = info.FleaLoading = true;
                    break;
                default:
                    if (block != null)
                    {
                        info.FleaBanned = true;
                        info.FleaValue = info.FleaText = "Can't be listed";
                        fleaTip.Append(block);
                    }
                    else
                    {
                        info.FleaValue = info.FleaText = "N/A";
                        fleaTip.Append("The flea has no price for this item right now.");
                    }
                    break;
            }

            info.FleaTip = fleaTip.ToString();

            var traderTip = new StringBuilder();
            if (Prices.TryGetBestTrader(item, out TraderOffer best, out bool loading, onReady))
            {
                double traderEach = (double)best.Amount / stack;
                double traderTotal = traderEach * count;
                double roubles = best.Roubles / stack * count;
                info.TraderPays = best.Currency;
                info.TraderAmount = traderTotal;
                string traderShown = shown == Currency.Rouble ? best.Currency : shown;
                if (traderShown != best.Currency)
                {
                    traderTotal = Prices.FromRoubles(roubles, traderShown);
                    traderEach = traderTotal / count;
                }

                info.TraderName = best.Trader.LocalizedName;
                info.TraderCurrency = traderShown;
                info.TraderRoubles = roubles;
                info.TraderValue = Amount(traderEach, traderTotal, count, null) + info.PerSlot(traderTotal, null);
                info.TraderText = Amount(traderEach, traderTotal, count, traderShown) + info.PerSlot(traderTotal, traderShown);
                traderTip.Append(best.Trader.LocalizedName).Append(" pays the most: ").Append(Prices.Money(traderTotal, traderShown));
                if (shown == Currency.Rouble && best.Currency != Currency.Rouble)
                    traderTip.Append(" (").Append(Prices.Money(roubles, Currency.Rouble)).Append(')');
                if (count > 1)
                    traderTip.Append(", ").Append(Prices.Money(traderEach, traderShown)).Append(" each");
                traderTip.Append('.');

                if (info.FleaKeep > 0)
                {
                    double gap = Math.Abs(info.FleaKeep - roubles);
                    string more = Prices.Money(Prices.FromRoubles(gap, shown), shown);
                    traderTip.Append('\n').Append(info.FleaKeep > roubles
                        ? "The Flea Market gets you " + more + " more after its fee."
                        : best.Trader.LocalizedName + " gets you " + more + " more than the Flea Market after its fee.");
                }
            }
            else if (loading)
            {
                info.TraderValue = info.TraderText = "...";
                info.Loading = info.TraderLoading = true;
            }
            else if (hasContents)
            {
                info.TraderValue = info.TraderText = "Empty it first";
                traderTip.Append("Traders only buy containers that are empty.");
            }
            else
            {
                info.TraderValue = info.TraderText = "Won't buy";
                traderTip.Append("No trader you can trade with buys this item.");
            }

            info.TraderTip = traderTip.ToString();
            ColourValues(info, item, count, flea, onReady);
            return info;
        }

        private const int AmmoRounds = 100;

        private static void ColourValues(PriceInfo info, Item item, int count, bool flea, Action onReady)
        {
            info.ColourFlea = info.FleaTotal;
            info.ColourTrader = info.TraderRoubles;
            info.IsAmmo = item.TryCast<Ammo>() != null;
            info.Kind = Tiers.KindOf(item);
            if (Plugin.ColourFullStacks.Value && item.StackMaxSize > 1)
            {
                double scale = (info.IsAmmo ? AmmoRounds : item.StackMaxSize) / (double)count;
                info.ColourFlea *= scale;
                info.ColourTrader *= scale;
            }

            if (!Plugin.ColourFullMags.Value)
                return;

            foreach (Item part in Prices.AllItems(item))
            {
                Magazine mag = part.TryCast<Magazine>();
                if (mag == null || !Interop.Same(mag, item) && !Prices.Attached(mag, item))
                    continue;
                int missing = mag.MaxCount - mag.Count;
                Item round = mag.FirstRealAmmo();
                if (missing <= 0 || round == null)
                    continue;

                if (flea && info.ColourFlea != null)
                {
                    FleaState state = Prices.TryGetFlea(round, out double each, out _, onReady, false);
                    if (state == FleaState.Loading)
                        info.Loading = info.FleaLoading = true;
                    else if (state != FleaState.Unavailable)
                        info.ColourFlea += each * missing;
                }

                if (info.ColourTrader != null)
                {
                    if (Prices.TryGetBestTrader(round, out TraderOffer offer, out bool loading, onReady))
                        info.ColourTrader += offer.Roubles / Math.Max(1, round.StackObjectsCount) * missing;
                    else if (loading)
                        info.Loading = info.TraderLoading = true;
                }
            }
        }

        private static bool ShopStock(Item item)
        {
            EOwnerType? owner = item.Owner?.OwnerType;
            return owner == EOwnerType.Trader || owner == EOwnerType.RagFair || item.StackObjectsCount > item.StackMaxSize;
        }

        private string PerSlot(double total, string currency)
        {
            if (!Plugin.PerSlot.Value || Slots <= 1)
                return string.Empty;
            double each = total / Slots;
            return "  ·  " + (currency == null ? Prices.Money(each) : Prices.Money(each, currency)) + "/slot";
        }

        private static string Amount(double each, double total, int count, string currency)
        {
            string Money(double amount) => currency == null ? Prices.Money(amount) : Prices.Money(amount, currency);

            if (count <= 1)
                return Money(total);

            switch (Plugin.Stacks.Value)
            {
                case StackPrice.Single:
                    return Money(each);
                case StackPrice.Stack:
                    return Money(total);
                default:
                    return Money(each) + " (" + Money(total) + ")";
            }
        }
    }
}
