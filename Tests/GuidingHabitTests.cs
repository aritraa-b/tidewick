using NUnit.Framework;
using UnityEngine;

namespace Tidewick.Tests
{
    public class GuidingHabitTests
    {
        const float Step = 0.1f;

        GuidingHabit _habit;
        Vector3 _keeper;
        bool _leads;

        [SetUp]
        public void SetUp()
        {
            _habit = new GuidingHabit();
            _keeper = Vector3.zero;
            _leads = false;
        }

        /// <summary>How long it takes until Moti sets out, or null.</summary>
        float? Waits(float seconds, string step = "find:bottle", bool isFree = false, float away = 50f, bool canLead = true, float speed = 0f)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                _keeper += Vector3.forward * (speed * Step);
                if (_habit.Update(Step, step, isFree, away, canLead, _leads, _keeper)) return t;
            }
            return null;
        }

        /// <summary>Moti leads for a moment, and comes back.</summary>
        void ComesBack(string step = "find:bottle")
        {
            _leads = true;
            Waits(1f, step);
            _leads = false;
        }

        [Test]
        public void SetsOutByThemself_SoonAfterEveryNewStep()
        {
            Assert.Less(Waits(10f).Value, 3f);
            ComesBack();
            Assert.Less(Waits(10f, "leave:bottle").Value, 3f, "though the keeper has not moved");
        }

        [Test]
        public void NeverPullsAtSomebodyWhoHasStopped()
        {
            Assert.IsNotNull(Waits(10f));
            ComesBack();
            Assert.IsNull(Waits(300f), "The keeper sits and looks at the sea.");
            Assert.IsNotNull(Waits(20f, speed: 3f), "They walk on, and so does Moti.");
        }

        [Test]
        public void LeavesTimeToSitAbout_WhenTheDayIsFree()
        {
            Assert.IsNull(Waits(30f, "rest:home", true));
            Assert.IsNotNull(Waits(30f, "rest:home", true));
        }

        [Test]
        public void StaysWhenAskedTo_UntilTheNextStepOrUntilTheKeeperAsks()
        {
            Waits(0.1f);
            _habit.Stay();
            Assert.IsNull(Waits(200f, speed: 3f));
            _habit.Asked();
            Assert.IsNotNull(Waits(10f, speed: 3f));
            _habit.Stay();
            Assert.IsNotNull(Waits(10f, "leave:bottle"));
        }

        [Test]
        public void OnlyLeadsWhenItIsFar_AndWhenTheyCan()
        {
            Assert.IsNull(Waits(60f, away: 5f));
            Assert.IsNull(Waits(60f, canLead: false));
            Assert.IsNotNull(Waits(5f));
        }

        [Test]
        public void WhereNoWayIsFound_TriesAgainFromSomewhereElse()
        {
            Assert.IsNotNull(Waits(10f));
            Assert.IsNull(Waits(60f));
            Assert.IsNotNull(Waits(20f, speed: 3f));
        }
    }
}
