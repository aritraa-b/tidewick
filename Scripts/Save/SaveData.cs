using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tidewick
{
    /// <summary>Everything a save file holds. Raise CurrentVersion whenever its meaning changes.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 8;

        public int Version = CurrentVersion;
        public int Seed;
        public double TideTime;     // Until version 3: seconds since the first tide began, all of the usual length.
        public float EbbDepth;
        public float TargetEbbDepth;
        public List<SavedItem> Lying = new List<SavedItem>();
        public List<SavedItem> Carried = new List<SavedItem>();
        public List<JournalEntry> Journal = new List<JournalEntry>();

        // Since version 2. Older saves have no fish, and their boat is at its mooring.
        public List<FishCount> Fish = new List<FishCount>();
        public bool BoatIsOut;
        public Vector2 BoatPosition;
        public float BoatHeading;

        // Since version 4. The place in the phase means the same in every tide mode.
        public int TideCycle;
        public TidePhase Phase;
        public double SecondsInPhase;
        public TideMode TideMode;
        public SavedStory Story = new SavedStory();

        // Since version 7. The boat holds one heavy thing at most.
        public List<SavedItem> Cargo = new List<SavedItem>();
        public double LongerLow, LongerSince;

        // Since version 8. Older saves have empty flower beds.
        public SavedHomestead Homestead = new SavedHomestead();

        public void Store(TideClock clock, Exchange exchange, Journal journal, Boat boat, Story story, Homestead homestead)
        {
            TideCycle = clock.Cycle;
            Phase = clock.Phase;
            SecondsInPhase = clock.SecondsInPhase;
            TideMode = clock.Mode;
            LongerLow = clock.LongerLow;
            LongerSince = clock.LongerSince;
            Cargo = new[] { exchange.Cargo }.Where(item => item != null).Select(item => new SavedItem(item)).ToList();
            Story = story.Store();
            Homestead = homestead.Store();
            EbbDepth = clock.EbbDepth;
            TargetEbbDepth = clock.TargetEbbDepth;
            Lying = exchange.Lying.Select(item => new SavedItem(item)).ToList();
            Carried = exchange.Carried.Select(item => new SavedItem(item)).ToList();
            Journal = journal.Entries.ToList();
            Fish = journal.Fish.ToList();

            // Loading wakes the keeper at the lighthouse, so a boat they sat in goes home with them.
            BoatIsOut = !boat.Aboard;
            BoatPosition = boat.Position;
            BoatHeading = boat.Heading;
        }

        /// <summary>Until version 3 the island was a smaller test island, so old heights and boat positions are wrong.</summary>
        public bool IsFromTheTestIsland => Version < 3;

        public TideClock RestoreClock(TideConfig config) => Version < 4
            ? new TideClock(config, EbbDepth, TargetEbbDepth, TideTime)
            : new TideClock(config, TideMode, EbbDepth, TargetEbbDepth, TideCycle, Phase, SecondsInPhase, LongerLow, LongerSince);

        /// <summary>Before version 4 the sea always fell 16 m and the boat was free, so that game goes on from the first repair.</summary>
        public Story RestoreStory(Catalogue catalogue, Journal journal) => Tidewick.Story.Restore(
            Version < 4 ? new SavedStory { LampStage = 2, HasBoat = true, PageFound = true } : Story, catalogue, journal);

        public Homestead RestoreHomestead(Catalogue catalogue) => Tidewick.Homestead.Restore(Homestead, catalogue);

        public void RestoreBoat(Boat boat)
        {
            if (BoatIsOut && !IsFromTheTestIsland) boat.Place(BoatPosition, BoatHeading);
        }

        /// <summary>Rebuilds the items. Kinds that no longer exist in the game are skipped.</summary>
        public Exchange RestoreExchange(Catalogue catalogue)
        {
            var exchange = new Exchange(catalogue, Seed);
            foreach (SavedItem saved in Lying)
                if (saved.TryRestore(catalogue, out ItemInstance item)) exchange.AddLying(item);
            foreach (SavedItem saved in Carried)
                if (saved.TryRestore(catalogue, out ItemInstance item)) exchange.AddCarried(item);
            foreach (SavedItem saved in Cargo)
                if (saved.TryRestore(catalogue, out ItemInstance item)) exchange.Load(item);
            return exchange;
        }
    }

    [Serializable]
    public class SavedItem
    {
        public int Id;
        public string ItemId;
        public Vector3 Position;
        public bool LeftOut;
        public bool AwaitingSea;
        public bool Changed;
        public bool Barnacled;
        public string UnseenOriginId;
        public string UnseenPartnerId = "";     // Since version 7.
        public bool HasFloat;                   // Since version 7.
        public SeaZone UnseenZone;
        public bool IsThanks;                   // Later in version 8. Missing means no.

        public SavedItem(ItemInstance item)
        {
            Id = item.Id;
            ItemId = item.Item.Id;
            Position = item.Position;
            LeftOut = item.LeftOut;
            AwaitingSea = item.AwaitingSea;
            Changed = item.Changed;
            Barnacled = item.Barnacled;
            UnseenOriginId = item.UnseenOrigin != null ? item.UnseenOrigin.Id : "";
            UnseenPartnerId = item.UnseenPartner != null ? item.UnseenPartner.Id : "";
            UnseenZone = item.UnseenZone;
            HasFloat = item.HasFloat;
            IsThanks = item.IsThanks;
        }

        public bool TryRestore(Catalogue catalogue, out ItemInstance item)
        {
            ItemDefinition definition = catalogue.Item(ItemId);
            item = definition == null ? null : new ItemInstance(Id, definition, Position)
            {
                LeftOut = LeftOut,
                AwaitingSea = AwaitingSea,
                Changed = Changed,
                Barnacled = Barnacled,
                UnseenOrigin = catalogue.Item(UnseenOriginId),
                UnseenPartner = catalogue.Item(UnseenPartnerId),
                UnseenZone = UnseenZone,
                HasFloat = HasFloat,
                IsThanks = IsThanks
            };
            return item != null;
        }
    }
}
