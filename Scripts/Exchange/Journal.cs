using System;
using System.Collections.Generic;
using System.Linq;

namespace Tidewick
{
    /// <summary>What the keeper has seen the sea do. It records results, never the rule behind them.</summary>
    public class Journal
    {
        readonly List<JournalEntry> _entries = new List<JournalEntry>();

        readonly List<FishCount> _fish = new List<FishCount>();

        public IReadOnlyList<FishCount> Fish => _fish;
        public IReadOnlyList<JournalEntry> Entries => _entries;

        /// <summary>Call when an item is picked up. Returns a new entry the first time a result is seen.</summary>
        public JournalEntry RecordPickUp(ItemInstance item)
        {
            if (item.UnseenOrigin == null) return null;
            var entry = new JournalEntry(item.UnseenOrigin.Id, item.UnseenZone,
                item.Barnacled ? null : item.Item.Id, item.UnseenPartner != null ? item.UnseenPartner.Id : "");
            item.UnseenOrigin = item.UnseenPartner = null;

            if (_entries.Any(entry.IsSameTrade)) return null;
            _entries.Add(entry);
            return entry;
        }

        /// <summary>Counts a catch. True the first time this kind is caught.</summary>
        public bool RecordFish(FishDefinition fish)
        {
            FishCount known = _fish.FirstOrDefault(count => count.FishId == fish.Id);
            if (known == null) _fish.Add(known = new FishCount { FishId = fish.Id });
            return ++known.Caught == 1;
        }

        public void Restore(IEnumerable<JournalEntry> entries, IEnumerable<FishCount> fish)
        {
            _entries.AddRange(entries);
            _fish.AddRange(fish);
        }
    }

    [Serializable]
    public class FishCount
    {
        public string FishId;
        public int Caught;
    }

    [Serializable]
    public class JournalEntry
    {
        public string ItemId;
        public SeaZone Zone;

        /// <summary>Empty when the item only grew barnacles.</summary>
        public string ResultId;

        /// <summary>Since save version 7: what was joined to it. Empty when it was left alone.</summary>
        public string PartnerId;

        public JournalEntry(string itemId, SeaZone zone, string resultId, string partnerId = "")
        {
            PartnerId = partnerId;
            ItemId = itemId;
            Zone = zone;
            ResultId = resultId;
        }

        public bool IsBarnacles => string.IsNullOrEmpty(ResultId);
        public bool IsJoined => !string.IsNullOrEmpty(PartnerId);

        /// <summary>Two joined items may have been left in either order.</summary>
        public bool IsSameTrade(JournalEntry other) => Zone == other.Zone && IsJoined == other.IsJoined
            && (ItemId == other.ItemId && (!IsJoined || PartnerId == other.PartnerId) || IsJoined && ItemId == other.PartnerId && PartnerId == other.ItemId);
    }
}
