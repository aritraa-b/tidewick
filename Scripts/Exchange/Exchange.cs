using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// Every item in the world and the satchel, and the rules for trading with the sea.
    /// The sea changes left items once, when high water begins.
    /// </summary>
    public class Exchange
    {
        public const int MaxLeftOut = 6;
        public const int SatchelSize = 3;
        /// <summary>The sea joins two items that lie no further apart than this.</summary>
        public const float JoinDistance = 3f;

        readonly Catalogue _catalogue;
        readonly int _seed;
        readonly List<ItemInstance> _lying = new List<ItemInstance>();
        readonly List<ItemInstance> _carried = new List<ItemInstance>();

        public Exchange(Catalogue catalogue, int seed)
        {
            _catalogue = catalogue;
            _seed = seed;
        }

        /// <summary>Raised after items move, change, or enter or leave the satchel.</summary>
        public event Action Updated;

        public IReadOnlyList<ItemInstance> Lying => _lying;
        public IReadOnlyList<ItemInstance> Carried => _carried;
        public int LeftOutCount => _lying.Count(item => item.LeftOut);
        /// <summary>A number that no item has.</summary>
        public int NextId => _lying.Concat(_carried).Concat(Cargo != null ? new[] { Cargo } : Array.Empty<ItemInstance>()).Select(item => item.Id + 1).DefaultIfEmpty(0).Max();

        /// <summary>The one heavy thing that the boat can hold.</summary>
        public ItemInstance Cargo { get; private set; }

        public bool SatchelFull => _carried.Count >= SatchelSize;

        /// <summary>The carried item that Leave will use.</summary>
        public int SelectedIndex { get; private set; }

        public ItemInstance Selected => _carried.Count == 0 ? null : _carried[SelectedIndex];

        public void AddLying(ItemInstance item)
        {
            _lying.Add(item);
            Updated?.Invoke();
        }

        public void AddCarried(ItemInstance item)
        {
            _carried.Add(item);
            Updated?.Invoke();
        }

        public bool PickUp(ItemInstance item)
        {
            if (item.Item.IsHeavy || SatchelFull || !_lying.Remove(item)) return false;
            item.LeftOut = item.AwaitingSea = item.IsThanks = false;
            _carried.Add(item);
            SelectedIndex = _carried.Count - 1;
            Updated?.Invoke();
            return true;
        }

        /// <summary>Marks a heavy item, so that the boat can find it at high water.</summary>
        public bool TieFloat(ItemInstance item)
        {
            if (!item.Item.IsHeavy || item.HasFloat || !_lying.Contains(item)) return false;
            item.HasFloat = true;
            Updated?.Invoke();
            return true;
        }

        /// <summary>Winches a marked item up into the boat.</summary>
        public bool Haul(ItemInstance item)
        {
            if (Cargo != null || !item.HasFloat || !_lying.Remove(item)) return false;
            item.LeftOut = item.AwaitingSea = item.HasFloat = false;
            Cargo = item;
            Updated?.Invoke();
            return true;
        }

        /// <summary>The marked item that lies under a boat, or null.</summary>
        public ItemInstance Under(Vector2 boat, float reach) => _lying
            .Where(item => item.HasFloat && Vector2.Distance(new Vector2(item.Position.x, item.Position.z), boat) < reach)
            .OrderBy(item => Vector2.Distance(new Vector2(item.Position.x, item.Position.z), boat)).FirstOrDefault();

        /// <summary>Puts a saved item back in the boat.</summary>
        public void Load(ItemInstance item) => Cargo = item;

        /// <summary>Takes an item from the satchel or the boat out of the world for good, because it has become part of something.</summary>
        public bool Use(ItemInstance item)
        {
            if (Cargo != null && item == Cargo) Cargo = null;
            else if (!_carried.Remove(item)) return false;
            SelectedIndex = Mathf.Clamp(SelectedIndex, 0, Mathf.Max(0, _carried.Count - 1));
            Updated?.Invoke();
            return true;
        }

        public void SelectNext(int step)
        {
            if (_carried.Count == 0) return;
            SelectedIndex = ((SelectedIndex + step) % _carried.Count + _carried.Count) % _carried.Count;
            Updated?.Invoke();
        }

        /// <summary>Dry land never counts towards the limit, and neither does food, because the sea eats it at once.</summary>
        public bool CanLeaveAt(Vector3 position) =>
            _carried.Count > 0 && (position.y >= 0f || LeftOutCount < MaxLeftOut || Selected.Item.LongerLowWater > 0f);

        /// <summary>Puts the selected item down. Below high water, it is left for the sea.</summary>
        public ItemInstance Leave(Vector3 position)
        {
            if (!CanLeaveAt(position)) return null;
            ItemInstance item = Selected;
            PutDown(item, position);
            Updated?.Invoke();
            return item;
        }

        /// <summary>Changes every waiting item. The same save, tide and item always give the same result.</summary>
        public void Resolve(int tide, float nextEbbDepth, ISeabed seabed)
        {
            // Whatever the sea eats leaves nothing to change.
            _lying.RemoveAll(item => item.AwaitingSea && item.Item.LongerLowWater > 0f);
            foreach (ItemInstance item in _lying.Where(item => item.AwaitingSea).ToList())
            {
                if (!item.AwaitingSea) continue;    // Already joined to another.
                SeaZone zone = SeaZones.At(item.Position);
                ItemInstance partner = PartnerFor(item, zone);
                ExchangeRule rule = _catalogue.Rule(item.Item, zone, partner?.Item);
                if (partner != null)
                {
                    partner.AwaitingSea = false;
                    _lying.Remove(partner);
                    // Where neither lay alone.
                    item.Position = Vector3.Lerp(item.Position, partner.Position, 0.5f);
                }

                item.UnseenOrigin = rule != null ? rule.Item : item.Item;
                item.UnseenPartner = rule != null ? rule.Partner : null;
                item.UnseenZone = zone;
                item.Changed = true;
                item.Barnacled = rule == null;
                if (rule != null) item.Item = rule.Result;

                item.Position = SeaDrift.Pick(item.Position, nextEbbDepth, seabed,
                    new SeededRandom(_seed, tide, item.Id));
                item.AwaitingSea = false;
            }

            Updated?.Invoke();
        }

        /// <summary>Food that the sea has taken at once.</summary>
        public void Feed(ItemInstance item)
        {
            if (_lying.Remove(item)) Updated?.Invoke();
        }

        /// <summary>What the next high water makes of an item, as things lie now. Null when it only grows barnacles, or does not wait.</summary>
        public ItemDefinition WillBecome(ItemInstance item)
        {
            if (!item.AwaitingSea) return null;
            SeaZone zone = SeaZones.At(item.Position);
            ExchangeRule rule = _catalogue.Rule(item.Item, zone, PartnerFor(item, zone)?.Item);
            return rule != null ? rule.Result : null;
        }

        /// <summary>The nearest waiting item that this one would join with, or null.</summary>
        ItemInstance PartnerFor(ItemInstance item, SeaZone zone) => _lying
            .Where(other => other != item && other.AwaitingSea && SeaZones.At(other.Position) == zone
                && Vector3.Distance(other.Position, item.Position) <= JoinDistance && _catalogue.Rule(item.Item, zone, other.Item) != null)
            .OrderBy(other => Vector3.Distance(other.Position, item.Position)).FirstOrDefault();

        void PutDown(ItemInstance item, Vector3 position)
        {
            _carried.Remove(item);
            SelectedIndex = Mathf.Clamp(SelectedIndex, 0, Mathf.Max(0, _carried.Count - 1));
            item.Position = position;
            item.LeftOut = item.AwaitingSea = position.y < 0f;
            _lying.Add(item);
        }
    }
}
