using System.Collections.Generic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;

namespace PriceIndex
{
    internal static partial class IconPatches
    {
        private const float PendingCheckSeconds = 0.25f;

        private static readonly Dictionary<Ref, ItemView> Pending = new Dictionary<Ref, ItemView>();
        private static float _pendingCheckAt;

        private static void ApplySearched(Harmony harmony)
        {
        }

        private static void WatchHidden(ItemView cell)
        {
            if (!cell.IsSearched || !cell.Examined)
                Pending[cell.Pointer] = cell;
        }

        private static void CheckHidden()
        {
            if (Pending.Count == 0 || Time.unscaledTime < _pendingCheckAt)
                return;
            _pendingCheckAt = Time.unscaledTime + PendingCheckSeconds;

            List<Ref> done = null;
            foreach (var pair in Pending)
            {
                ItemView cell = pair.Value;
                if (!Interop.Alive(cell))
                {
                    (done ??= new List<Ref>()).Add(pair.Key);
                    continue;
                }

                if (cell.IsSearched && cell.Examined)
                {
                    (done ??= new List<Ref>()).Add(pair.Key);
                    Line(cell);
                }
            }

            if (done == null)
                return;
            foreach (Ref key in done)
                Pending.Remove(key);
        }
    }
}
