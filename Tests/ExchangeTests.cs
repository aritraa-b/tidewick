using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tidewick.Tests
{
    /// <summary>A small catalogue and the grey-box slope, without any scene.</summary>
    class ExchangeFixture : ISeabed
    {
        public const float Ebb = 16f;

        public static Vector3 InChurn => At(100f);
        public static Vector3 InKelp => At(170f);
        public static Vector3 OnLand => new Vector3(0f, 2f, 0f);


        public readonly Catalogue Catalogue = ScriptableObject.CreateInstance<Catalogue>();
        public readonly ItemDefinition Bottle = Item("bottle"), Lens = Item("lens"), Boot = Item("boot");

        public ExchangeFixture()
        {
            var rule = ScriptableObject.CreateInstance<ExchangeRule>();
            rule.Item = Bottle;
            rule.Zone = SeaZone.Churn;
            rule.Result = Lens;
            Catalogue.Items = new[] { Bottle, Lens, Boot };
            Catalogue.Rules = new[] { rule };
        }

        public static Vector3 At(float radius) => new Vector3(radius, TestSlope.HeightAt(radius, 0f), 0f);

        public Exchange WithCarried(params ItemDefinition[] items)
        {
            var exchange = new Exchange(Catalogue, 42);
            for (int i = 0; i < items.Length; i++) exchange.AddCarried(new ItemInstance(i, items[i], Vector3.zero));
            return exchange;
        }

        public bool TryGetOpenGround(float x, float z, out float height)
        {
            height = TestSlope.HeightAt(x, z);
            return TestSlope.OnMap(x, z);
        }

        static ItemDefinition Item(string id)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Id = item.DisplayName = id;
            return item;
        }
    }

    public class ExchangeTests
    {
        readonly ExchangeFixture _sea = new ExchangeFixture();

        [TestCase(0f, SeaZone.Land)]
        [TestCase(-0.1f, SeaZone.Churn)]
        [TestCase(-7.9f, SeaZone.Churn)]
        [TestCase(-8f, SeaZone.KelpTerraces)]
        [TestCase(-16f, SeaZone.DrownedVillage)]
        [TestCase(-24f, SeaZone.WreckField)]
        [TestCase(-32f, SeaZone.DeepStair)]
        [TestCase(-50f, SeaZone.DeepStair)]
        public void Zone_ComesFromDepth(float height, SeaZone zone) => Assert.AreEqual(zone, SeaZones.At(height));

        [Test]
        public void MatchingItem_BecomesTheResult()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            ItemInstance item = exchange.Leave(ExchangeFixture.InChurn);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Lens, item.Item);
            Assert.IsTrue(item.Changed);
            Assert.IsFalse(item.Barnacled);
        }

        [Test]
        public void UnmatchedItem_KeepsItsKindAndGrowsBarnacles()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            ItemInstance item = exchange.Leave(ExchangeFixture.InKelp);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Bottle, item.Item);
            Assert.IsTrue(item.Barnacled);
        }

        [Test]
        public void BarnacledItem_CanStillBeExchanged_AndLosesItsBarnacles()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            ItemInstance item = exchange.Leave(ExchangeFixture.InKelp);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            exchange.PickUp(item);
            exchange.Leave(ExchangeFixture.InChurn);
            exchange.Resolve(1, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Lens, item.Item);
            Assert.IsFalse(item.Barnacled);
        }

        [Test]
        public void SecondTide_HasNoExtraEffect()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            ItemInstance item = exchange.Leave(ExchangeFixture.InChurn);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            Vector3 position = item.Position;
            exchange.Resolve(1, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Lens, item.Item);
            Assert.AreEqual(position, item.Position);
            Assert.IsFalse(item.Barnacled);
        }

        [Test]
        public void ItemsNobodyLeft_AreNotChanged()
        {
            var exchange = new Exchange(_sea.Catalogue, 42);
            var find = new ItemInstance(0, _sea.Bottle, ExchangeFixture.InChurn);
            exchange.AddLying(find);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Bottle, find.Item);
            Assert.AreEqual(ExchangeFixture.InChurn, find.Position);
        }

        [Test]
        public void ItemsOnLand_StayAsTheyAreAndDoNotCount()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            ItemInstance item = exchange.Leave(ExchangeFixture.OnLand);
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);
            Assert.AreEqual(_sea.Bottle, item.Item);
            Assert.AreEqual(0, exchange.LeftOutCount);
        }

        [Test]
        public void AtMostSixItems_CanBeLeftForTheSea()
        {
            Exchange exchange = _sea.WithCarried(Enumerable.Repeat(_sea.Bottle, 7).ToArray());
            for (int i = 0; i < 6; i++) Assert.NotNull(exchange.Leave(ExchangeFixture.InChurn));
            Assert.IsNull(exchange.Leave(ExchangeFixture.InChurn));
            Assert.AreEqual(1, exchange.Carried.Count);

            Assert.NotNull(exchange.Leave(ExchangeFixture.OnLand), "Dry land is always allowed.");
            exchange.PickUp(exchange.Lying[0]);
            Assert.NotNull(exchange.Leave(ExchangeFixture.InChurn), "Picking one up makes room.");
        }

        [Test]
        public void FullSatchel_CannotPickUpMore()
        {
            Exchange exchange = _sea.WithCarried(_sea.Boot, _sea.Boot, _sea.Boot);
            var find = new ItemInstance(9, _sea.Bottle, ExchangeFixture.InChurn);
            exchange.AddLying(find);
            Assert.IsFalse(exchange.PickUp(find));
            Assert.Contains(find, exchange.Lying.ToList());
        }

        [Test]
        public void Selection_WrapsAndStaysValid()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle, _sea.Boot);
            exchange.SelectNext(-1);
            Assert.AreEqual(_sea.Boot, exchange.Selected.Item);
            exchange.Leave(ExchangeFixture.OnLand);
            Assert.AreEqual(_sea.Bottle, exchange.Selected.Item);
            exchange.Leave(ExchangeFixture.OnLand);
            Assert.IsNull(exchange.Selected);
        }

        // The last start is past the low waterline, where a caught keeper can drop things.
        [TestCase(62f, SeaDrift.MaxDistance)]
        [TestCase(140f, SeaDrift.MaxDistance)]
        [TestCase(216f, SeaDrift.MaxDistance)]
        [TestCase(245f, 60f)]
        public void Drift_AlwaysEndsWhereTheKeeperCanWalk(float radius, float maxDistance)
        {
            Vector3 start = ExchangeFixture.At(radius);
            for (int id = 0; id < 300; id++)
            {
                Vector3 end = SeaDrift.Pick(start, ExchangeFixture.Ebb, _sea, new SeededRandom(1, 2, id));
                Assert.That(end.y, Is.InRange(-ExchangeFixture.Ebb, 0f));
                Vector3 flat = end - start;
                flat.y = 0f;
                Assert.LessOrEqual(flat.magnitude, maxDistance + 0.01f);
            }
        }

        /// <summary>The keeper sleeps at home, so the Kelp Terraces are not loaded when the sea comes for what was left there.</summary>
        [Test]
        public void Drift_WhereTheGroundIsNotLoaded_StaysWhereItWasLeft()
        {
            Vector3 left = ExchangeFixture.InKelp;
            Assert.AreEqual(left, SeaDrift.Pick(left, ExchangeFixture.Ebb, new NothingLoaded(), new SeededRandom(1, 2, 3)));
        }

        class NothingLoaded : ISeabed
        {
            public bool TryGetOpenGround(float x, float z, out float height)
            {
                height = 0f;
                return false;
            }
        }

        [Test]
        public void NextId_IsNeverTaken()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle, _sea.Boot);
            exchange.AddLying(new ItemInstance(7, _sea.Lens, Vector3.zero));
            Assert.AreEqual(8, exchange.NextId);
        }

        [Test]
        public void Journal_RecordsAResultOnce_WhenTheKeeperPicksItUp()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle, _sea.Bottle, _sea.Boot);
            for (int i = 0; i < 3; i++) exchange.Leave(ExchangeFixture.InChurn);
            var journal = new Journal();
            exchange.Resolve(0, ExchangeFixture.Ebb, _sea);

            var entries = new List<JournalEntry>();
            foreach (ItemInstance item in exchange.Lying.ToList())
            {
                exchange.PickUp(item);
                entries.Add(journal.RecordPickUp(item));
                Assert.IsNull(journal.RecordPickUp(item));
            }
            Assert.AreEqual(2, journal.Entries.Count);
            Assert.AreEqual(1, entries.Count(entry => entry == null));
            Assert.AreEqual(1, journal.Entries.Count(entry => entry.IsBarnacles));
        }
    }

    public class SaveTests
    {
        readonly ExchangeFixture _sea = new ExchangeFixture();
        string _folder;
        SaveService _service;

        string SavePath => Path.Combine(_folder, "save.json");

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "TidewickTests-" + System.Guid.NewGuid());
            _service = new SaveService(SavePath);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void NoFile_LoadsNothing()
        {
            Assert.IsNull(_service.Load());
            Assert.IsNull(_service.Problem);
        }

        [Test]
        public void ReloadingBeforeHighWater_GivesIdenticalResults()
        {
            Exchange first = _sea.WithCarried(_sea.Bottle, _sea.Bottle, _sea.Boot);
            first.Leave(ExchangeFixture.InChurn);
            first.Leave(ExchangeFixture.InKelp);
            first.SelectNext(1);
            var clock = new TideClock(new TideConfig(), 16f);
            clock.Advance(1200 * 3 + 700);
            clock.SetEbbDepth(12f);

            Exchange second = Reload(first, clock, new Journal(), out SaveData data);
            TideClock resumed = data.RestoreClock(new TideConfig());

            foreach (TideClock c in new[] { clock, resumed }) c.SkipTo(TidePhase.HighWater);
            first.Resolve(clock.Cycle, clock.EbbDepth, _sea);
            second.Resolve(resumed.Cycle, resumed.EbbDepth, _sea);

            Assert.AreEqual(clock.Time, resumed.Time, 1e-6);
            Assert.AreEqual(12f, resumed.EbbDepth);
            Assert.AreEqual(1, second.Carried.Count);
            Assert.AreEqual(Describe(first), Describe(second));
        }

        [Test]
        public void SavingAfterHighWater_DoesNotChangeItemsTwice()
        {
            Exchange exchange = _sea.WithCarried(_sea.Bottle);
            exchange.Leave(ExchangeFixture.InChurn);
            exchange.Resolve(0, 16f, _sea);
            Exchange reloaded = Reload(exchange, new TideClock(new TideConfig(), 16f), new Journal(), out _);
            string before = Describe(reloaded);
            reloaded.Resolve(1, 16f, _sea);
            Assert.AreEqual(before, Describe(reloaded));

            var journal = new Journal();
            ItemInstance item = reloaded.Lying[0];
            reloaded.PickUp(item);
            Assert.NotNull(journal.RecordPickUp(item), "The result must still be news after loading.");
        }

        [Test]
        public void Journal_SurvivesReloading()
        {
            var journal = new Journal();
            journal.Restore(new[] { new JournalEntry("bottle", SeaZone.Churn, "lens"),
                new JournalEntry("boot", SeaZone.Churn, null) },
                new[] { new FishCount { FishId = "cod", Caught = 3 } });
            Reload(_sea.WithCarried(), new TideClock(new TideConfig(), 16f), journal, out SaveData data);
            Assert.AreEqual(2, data.Journal.Count);
            Assert.AreEqual("lens", data.Journal[0].ResultId);
            Assert.IsTrue(data.Journal[1].IsBarnacles);
            Assert.AreEqual(3, data.Fish.Single().Caught);
        }

        [TestCase(false, 80f)]
        [TestCase(true, 66f)]
        public void Boat_IsWhereItWasLeft_OrHomeWithTheKeeper(bool aboard, float expected)
        {
            var mooring = new Vector2(0f, 66f);
            var boat = new Boat(new SlopeWaters(), mooring, 0f);
            boat.Place(new Vector2(0f, 80f), 45f);
            if (aboard) boat.Board();
            var data = new SaveData();
            data.Store(new TideClock(new TideConfig(), 16f), _sea.WithCarried(), new Journal(), boat, new Story(_sea.Catalogue, new Journal()), new Homestead(_sea.Catalogue));
            _service.Save(data);

            var loaded = new Boat(new SlopeWaters(), mooring, 0f);
            _service.Load().RestoreBoat(loaded);
            Assert.AreEqual(expected, loaded.Position.y);
        }

        [Test]
        public void VersionOneSave_LoadsWithTheBoatAtItsMooring()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(SavePath, "{\"Version\":1,\"Seed\":7,\"TideTime\":130.0,\"EbbDepth\":16.0}");
            SaveData data = _service.Load();
            Assert.AreEqual(7, data.Seed);
            Assert.IsEmpty(data.Fish);
            var boat = new Boat(new SlopeWaters(), new Vector2(0f, 66f), 0f);
            data.RestoreBoat(boat);
            Assert.AreEqual(66f, boat.Position.y);
        }

        [Test]
        public void ItemsRemovedFromTheGame_AreSkipped()
        {
            var data = new SaveData();
            data.Lying.Add(new SavedItem(new ItemInstance(0, _sea.Boot, Vector3.zero)) { ItemId = "gone" });
            Assert.AreEqual(0, data.RestoreExchange(_sea.Catalogue).Lying.Count);
        }

        [TestCase("not json at all")]
        [TestCase("{\"Version\":0}")]
        [TestCase("{\"Version\":999}")]
        public void UnusableFile_IsSetAsideNotDeleted(string content)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(SavePath, content);
            Assert.IsNull(_service.Load());
            Assert.NotNull(_service.Problem);
            string aside = Directory.GetFiles(_folder).Single();
            Assert.AreNotEqual(SavePath, aside);
            Assert.AreEqual(content, File.ReadAllText(aside));
        }

        [Test]
        public void ADamagedSave_GivesBackTheOneBefore()
        {
            _service.Save(new SaveData { Seed = 1 });
            _service.Save(new SaveData { Seed = 2 });
            File.WriteAllText(SavePath, "{ \"Version\": 8, \"Se");
            Assert.AreEqual(1, _service.Load().Seed);
            Assert.NotNull(_service.Problem, "The player must hear of it.");
            // It stays the save, even when the player leaves again at once.
            Assert.AreEqual(1, _service.Load().Seed);
            Assert.IsNull(_service.Problem);
        }

        [Test]
        public void ANewGame_NeverBringsBackTheOldOne()
        {
            _service.Save(new SaveData { Seed = 1 });
            _service.Save(new SaveData { Seed = 2 });
            Assert.IsTrue(_service.SetAside());
            Assert.IsNull(_service.Load());
            Assert.IsNull(_service.Problem);
            _service.Save(new SaveData { Seed = 3 });
            File.WriteAllText(SavePath, "gone");
            Assert.IsNull(_service.Load());
        }

        [Test]
        public void WhenNothingCanBeWritten_TheGameGoesOn()
        {
            // A file stands where the folder should be.
            File.WriteAllText(_folder, "");
            try
            {
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not be saved"));
                Assert.IsFalse(_service.Save(new SaveData()));
            }
            finally
            {
                File.Delete(_folder);
            }
        }

        [TestCase(0)]
        [TestCase(120)]
        [TestCase(839.99)]
        [TestCase(840)]
        [TestCase(1200)]
        [TestCase(5000)]
        public void ResumedClock_MatchesOneThatRanTheWholeWay(double time)
        {
            var ran = new TideClock(new TideConfig(), 16f);
            ran.Advance(time);
            var resumed = new TideClock(new TideConfig(), 16f, 16f, time);
            Assert.AreEqual(ran.Phase, resumed.Phase);
            Assert.AreEqual(ran.Cycle, resumed.Cycle);
            Assert.AreEqual(ran.SeaHeight, resumed.SeaHeight);
            Assert.AreEqual(ran.SecondsLeftInPhase, resumed.SecondsLeftInPhase, 1e-6);
        }

        Exchange Reload(Exchange exchange, TideClock clock, Journal journal, out SaveData data)
        {
            var saved = new SaveData { Seed = 42 };
            saved.Store(clock, exchange, journal, new Boat(new SlopeWaters(), Vector2.zero, 0f), new Story(_sea.Catalogue, journal), new Homestead(_sea.Catalogue));
            _service.Save(saved);
            _service.Save(saved);
            data = _service.Load();
            Assert.AreEqual(SaveData.CurrentVersion, data.Version);
            return data.RestoreExchange(_sea.Catalogue);
        }

        static string Describe(Exchange exchange) => string.Join("\n", exchange.Lying.Select(item =>
            $"{item.Id} {item.Item.Id} {item.Position.ToString("R")} {item.Barnacled} {item.LeftOut} {item.AwaitingSea}"));
    }
}
