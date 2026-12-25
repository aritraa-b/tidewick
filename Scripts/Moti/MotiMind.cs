using System.Collections.Generic;
using UnityEngine;

namespace Tidewick
{
    /// <summary>What Moti does when there is nowhere to go. The order is that of the states in MotiBuilder.</summary>
    public enum MotiMood
    {
        Stand,
        Sit,
        Lie,
        Sleep,
        Sniff,
        Invite,
        Petted
    }

    /// <summary>Something on the ground that the keeper may not have seen.</summary>
    public readonly struct MotiFind
    {
        public readonly int Id;
        public readonly Vector3 At;

        public MotiFind(int id, Vector3 at)
        {
            Id = id;
            At = at;
        }
    }

    /// <summary>What Moti knows at one moment.</summary>
    public struct MotiSenses
    {
        public Vector3 Here;
        /// <summary>Metres that Moti really came along since the last moment. A rock may be in the way.</summary>
        public float Moved;
        public Vector3 Keeper;
        public Vector3 KeeperWay;
        public float KeeperSpeed;
        public PlayerMode KeeperMode;
        public bool KeeperSleeps;
        /// <summary>A wall, a rock or a drop is on that side of the keeper, so nobody can walk there.</summary>
        public bool LeftIsBlocked, RightIsBlocked;
        /// <summary>The basket beside the keeper's bed, when they are at home.</summary>
        public Vector3? Basket;
        /// <summary>The nearest find that Moti has not shown yet.</summary>
        public MotiFind? Find;
        /// <summary>Somebody has taken the find that Moti is showing.</summary>
        public bool Gone;
        /// <summary>Where the ball is, while it is in play.</summary>
        public Vector3? Ball;
    }

    /// <summary>
    /// Decides where Moti goes, how fast, and what they do there. They walk beside the keeper, take the keeper's own
    /// path when there is something in between, rest when the keeper rests, and now and then show them a find. When they
    /// are asked, they lead the way to a place, and when a ball flies, they bring it back.
    /// </summary>
    public class MotiMind
    {
        public const float Fastest = 6.6f;

        public const float Aside = 1.15f, Ahead = 0.75f;

        const float Near = 2.2f, Far = 3.1f, Arrived = 0.35f, CloseBehind = 1.5f;
        const float CrumbStep = 0.7f, CrumbReach = 0.8f;
        const int LongestTrail = 160;
        const float StandSeconds = 3.5f, SitSeconds = 13f, RestSeconds = 1.6f;
        const float GivesUpAfter = 1.8f, TriesAgainAfter = 4f, LostFrom = 32f;
        /// <summary>When Moti has fallen this far behind, they gallop.</summary>
        const float FarBehind = 6f, Gallop = 9.5f;
        const float ShowEvery = 24f, ShowSeconds = 13f, ShowPace = 4.6f, LongestRun = 9f, ShowMost = 24f, SniffSeconds = 2.4f, InviteSeconds = 3.2f, GoesOn = 6f;

        const float LeadsAhead = 9f, LeadsOn = 5f, LeadPace = 2.4f, LeadReach = 0.9f, AtTheEnd = 3.5f, StaysAtTheEnd = 2.5f, LeadLost = 30f;
        /// <summary>For a keeper who stands still, Moti waits nearer. After a while they come back, and sit down too.</summary>
        const float WaitsNear = 4.5f, SitsWithThem = 12f, GoesTheirWay = 16f;
        const float BallReach = 0.45f, HandsOver = 1.5f, BallSeconds = 25f;

        readonly List<Vector3> _trail = new List<Vector3>();
        readonly List<Vector3> _way = new List<Vector3>();
        readonly HashSet<int> _shown = new HashSet<int>();
        bool _follows, _petted, _open = true;
        float _still, _stuck, _waits, _sinceShown = ShowEvery * 0.5f, _showing, _atFind, _nearest;
        float _side = 1f, _waited, _atEnd, _chased, _idle;
        int _next;
        bool _leads, _goesFurther, _asked;

        /// <summary>Where to go. Only means something while Pace is above 0.</summary>
        public Vector3 Goal { get; private set; }

        /// <summary>Metres per second, or 0 to stay.</summary>
        public float Pace { get; private set; }

        public MotiMood Mood { get; private set; }

        /// <summary>What Moti turns to while staying. Nothing when they lie comfortably.</summary>
        public Vector3? LooksAt { get; private set; }

        /// <summary>There is no way to the keeper. The body looks for another one, and then calls Arrive or Wait.</summary>
        public bool Lost { get; private set; }

        public MotiFind? Showing { get; private set; }

        public bool HasShown(int find) => _shown.Contains(find);

        /// <summary>Moti goes ahead of the keeper, to a place.</summary>
        public bool Leads => _leads;

        /// <summary>The keeper has asked for it. Otherwise Moti goes by themself, quietly, and stops for finds.</summary>
        public bool WasAsked => _leads && _asked;

        /// <summary>Metres that are left of the way that Moti knows.</summary>
        public float WayLeft { get; private set; }

        /// <summary>Moti stands still and looks back at the keeper, who has fallen behind.</summary>
        public bool WaitsForKeeper { get; private set; }

        /// <summary>Moti has the ball in their mouth.</summary>
        public bool HasBall { get; private set; }

        /// <summary>Moti is after a ball, or on the way back with it.</summary>
        public bool Fetches { get; private set; }

        /// <summary>Shows the keeper a way.</summary>
        /// <param name="goesFurther">This is only the first part of it. More comes with LeadFurther.</param>
        public void Lead(IEnumerable<Vector3> way, bool goesFurther, bool asked = true)
        {
            StopShowing();
            _asked = asked;
            _way.Clear();
            _way.AddRange(way);
            _next = 0;
            _goesFurther = goesFurther;
            _leads = _way.Count > 0;
            _waited = _atEnd = _stuck = _idle = 0f;
            WaitsForKeeper = false;
            WayLeft = Length();
        }

        public void LeadFurther(IEnumerable<Vector3> way, bool goesFurther)
        {
            if (!_leads) return;
            _way.RemoveRange(0, Mathf.Min(_next, _way.Count));
            _next = 0;
            _way.AddRange(way);
            _goesFurther = goesFurther;
            WayLeft = Length();
        }

        public void StopLeading()
        {
            if (!_leads) return;
            _leads = WaitsForKeeper = false;
            _way.Clear();
            _sinceShown = Mathf.Min(_sinceShown, ShowEvery * 0.5f);
        }

        /// <summary>The keeper has thrown the ball.</summary>
        public void Fetch()
        {
            StopShowing();
            StopLeading();
            Fetches = true;
            HasBall = false;
            _chased = _stuck = 0f;
        }

        public void StopFetching() => Fetches = HasBall = false;

        /// <summary>The keeper kneels beside Moti, until Enough.</summary>
        public void Pet() => _petted = true;
        public void Enough() => _petted = false;

        /// <summary>Moti stands somewhere new, near the keeper.</summary>
        public void Arrive()
        {
            _trail.Clear();
            Lost = _follows = false;
            _open = true;
            _stuck = _waits = _still = 0f;
            StopShowing();
            StopLeading();
            StopFetching();
        }

        /// <summary>There is no other way either. Moti waits here for a while.</summary>
        public void Wait()
        {
            Lost = false;
            _stuck = 0f;
            _waits = TriesAgainAfter;
        }

        public void Update(float seconds, in MotiSenses s)
        {
            Remember(s);
            _sinceShown += seconds;
            _waits = Mathf.Max(0f, _waits - seconds);
            Pace = 0f;
            Mood = MotiMood.Stand;
            LooksAt = s.Keeper;

            if (_petted)
            {
                Mood = MotiMood.Petted;
                _still = 0f;
                return;
            }
            if (s.KeeperSleeps && s.Basket != null && !IsAt(s.Here, s.Basket.Value))
            {
                Go(seconds, s, s.Basket.Value, 1.5f);
                return;
            }

            float away = Vector3.Distance(s.Here, s.Keeper);
            if (away > LostFrom) Lost = true;
            if (Lost) return;
            if (Bring(seconds, s, away)) return;
            // On a walk that nobody asked for there is time for whatever lies beside the way.
            bool looksRound = _leads && !_asked && (Showing != null || _sinceShown > ShowEvery && s.Find != null);
            if (!looksRound && LeadOn(seconds, s, away)) return;
            if (Show(seconds, s, away) || looksRound && LeadOn(seconds, s, away)) return;

            if (away > Far || s.KeeperSpeed > 0.5f && away > Near) _follows = true;
            // The keeper hangs on a rope. Moti stays at its foot and looks up.
            if (_follows && _waits <= 0f && !(s.KeeperMode == PlayerMode.Climbing && _trail.Count == 0))
            {
                Follow(seconds, s, away);
                if (Pace > 0f || Lost) return;
            }
            Rest(seconds, s);
        }

        // --- Going along -----------------------------------------------------------------------

        void Remember(in MotiSenses s)
        {
            bool leavesTracks = s.KeeperMode == PlayerMode.OnFoot || s.KeeperMode == PlayerMode.Swimming || s.KeeperMode == PlayerMode.Drifting;
            if (leavesTracks && (_trail.Count == 0 || Vector3.Distance(_trail[_trail.Count - 1], s.Keeper) > CrumbStep))
            {
                _trail.Add(s.Keeper);
                if (_trail.Count > LongestTrail) _trail.RemoveAt(0);
            }
            // Whatever Moti has reached is behind them, and so is everything before it.
            for (int i = _trail.Count - 1; i >= 0; i--)
                if (Vector3.Distance(_trail[i], s.Here) < CrumbReach)
                {
                    _trail.RemoveRange(0, i + 1);
                    break;
                }
        }

        void Follow(float seconds, in MotiSenses s, float away)
        {
            // On open ground the keeper's tracks are hardly longer than the straight way. A choice once made holds for a while.
            float along = AlongTrail(s.Here, s.Keeper, out int nearest);
            _open = along < (_open ? away * 1.4f + 1.5f : away * 1.1f + 0.5f);
            // On a stair or a ledge there is no room for two, so Moti comes after.
            bool narrow = s.LeftIsBlocked && s.RightIsBlocked && s.KeeperMode == PlayerMode.OnFoot;
            if (_open) _trail.RemoveRange(0, nearest);
            if (narrow) _open = false;
            Vector3 goal = !_open && _trail.Count > 0 ? _trail[0] : narrow ? s.Keeper : Beside(s);
            float left = Flat(goal - s.Here).magnitude;
            bool still = s.KeeperSpeed < 0.3f;
            if (still && (_open && left < Arrived || away < Near * 0.8f))
            {
                _follows = false;
                return;
            }
            float pace = _open ? left * 1.7f + s.KeeperSpeed * 0.8f : Mathf.Max(3.2f, s.KeeperSpeed) + away * 0.35f;
            if (narrow && away < Far) pace = s.KeeperSpeed + (away - CloseBehind) * 1.7f;
            Go(seconds, s, goal, Mathf.Clamp(pace, narrow ? 0.4f : 1.2f, Mathf.Lerp(Fastest, Gallop, (away - FarBehind) / FarBehind)));
        }

        /// <summary>Beside the keeper and a little ahead, where they can see each other. When the keeper stands, wherever Moti is, but near.</summary>
        Vector3 Beside(in MotiSenses s)
        {
            Vector3 way = Flat(s.KeeperWay).normalized, right = new Vector3(way.z, 0f, -way.x), from = Flat(s.Here - s.Keeper);
            if (s.KeeperSpeed < 0.3f) return s.Keeper + (from.sqrMagnitude > 0.01f ? from.normalized : right * _side) * Near * 0.7f;
            float side = Vector3.Dot(from, right);
            if (Mathf.Abs(side) > 0.5f) _side = Mathf.Sign(side);
            if (_side > 0f ? s.RightIsBlocked && !s.LeftIsBlocked : s.LeftIsBlocked && !s.RightIsBlocked) _side = -_side;
            return s.Keeper + right * (_side * Aside) + way * Ahead;
        }

        /// <summary>Metres to the nearest of the keeper's tracks, and from there along them to the keeper.</summary>
        float AlongTrail(Vector3 here, Vector3 keeper, out int nearest)
        {
            nearest = _trail.Count;
            float least = Vector3.Distance(here, keeper), along = 0f, best = least;
            Vector3 next = keeper;
            for (int i = _trail.Count - 1; i >= 0; i--)
            {
                along += Vector3.Distance(_trail[i], next);
                next = _trail[i];
                float away = Vector3.Distance(here, next);
                if (away >= least) continue;
                least = away;
                best = away + along;
                nearest = i;
            }
            return best;
        }

        void Go(float seconds, in MotiSenses s, Vector3 goal, float pace)
        {
            Goal = goal;
            Pace = pace;
            LooksAt = null;
            _still = 0f;
            _stuck = s.Moved < 0.2f * pace * seconds ? _stuck + seconds : Mathf.Max(0f, _stuck - 2f * seconds);
            if (_stuck < GivesUpAfter) return;
            _stuck = 0f;
            if (Fetches) StopFetching();
            else if (_leads) StopLeading();
            else if (Showing != null) StopShowing();
            else if (Vector3.Distance(s.Here, s.Keeper) > Far) Lost = true;
            else _waits = TriesAgainAfter;
        }

        // --- Resting ---------------------------------------------------------------------------

        void Rest(float seconds, in MotiSenses s)
        {
            _still += seconds;
            _stuck = 0f;
            bool settled = s.KeeperMode == PlayerMode.Resting;
            Mood = s.KeeperSleeps && _still > RestSeconds ? MotiMood.Sleep
                : settled ? _still > RestSeconds ? MotiMood.Lie : MotiMood.Stand
                : _still < StandSeconds ? MotiMood.Stand
                : _still < SitSeconds ? MotiMood.Sit : MotiMood.Lie;
            if (Mood is MotiMood.Lie or MotiMood.Sleep) LooksAt = null;
        }

        // --- Leading the way -------------------------------------------------------------------

        bool LeadOn(float seconds, in MotiSenses s, float away)
        {
            if (!_leads) return false;
            bool walks = s.KeeperMode is PlayerMode.OnFoot or PlayerMode.Swimming, still = s.KeeperSpeed < 0.5f;
            _idle = still ? _idle + seconds : 0f;
            if (!walks || away > LeadLost || _idle > SitsWithThem || _waited > GoesTheirWay && !still || _atEnd > StaysAtTheEnd)
            {
                StopLeading();
                return false;
            }
            while (_next < _way.Count && Flat(_way[_next] - s.Here).magnitude < LeadReach) _next++;
            WayLeft = _next < _way.Count ? Flat(_way[_next] - s.Here).magnitude + Length() : 0f;

            bool isThere = _next >= _way.Count;
            // Whoever is nearer to the end than Moti does not have to be waited for.
            bool isBehind = !isThere && Flat(_way[_way.Count - 1] - s.Keeper).magnitude > Flat(_way[_way.Count - 1] - s.Here).magnitude;
            WaitsForKeeper = isBehind && away > (WaitsForKeeper ? LeadsOn : still ? WaitsNear : LeadsAhead) || isThere && (_goesFurther || away > AtTheEnd);
            _still = 0f;
            if (!WaitsForKeeper && !isThere)
            {
                _waited = 0f;
                // A few steps ahead, at the keeper's own pace. Whoever overtakes Moti is soon overtaken again.
                float ahead = isBehind ? away : -away;
                Go(seconds, s, _way[_next], Mathf.Clamp(Mathf.Max(LeadPace, s.KeeperSpeed) + 0.6f * (LeadsOn - ahead), 1.5f, Fastest));
                return _leads;
            }
            _waited += seconds;
            if (isThere && !WaitsForKeeper) _atEnd += seconds;
            Mood = isThere && !_goesFurther ? MotiMood.Sit : _waited % 5f < 2f ? MotiMood.Invite : MotiMood.Stand;
            return true;
        }

        float Length()
        {
            float metres = 0f;
            for (int i = _next + 1; i < _way.Count; i++) metres += Vector3.Distance(_way[i - 1], _way[i]);
            return metres;
        }

        // --- The ball --------------------------------------------------------------------------

        /// <summary>After it, and back with it. The body puts it down when Moti is beside the keeper.</summary>
        bool Bring(float seconds, in MotiSenses s, float away)
        {
            if (!Fetches) return false;
            _chased += seconds;
            if (s.Ball == null || _chased > BallSeconds)
            {
                StopFetching();
                return false;
            }
            _still = 0f;
            if (!HasBall)
            {
                float left = Flat(s.Ball.Value - s.Here).magnitude;
                if (left < BallReach) HasBall = true;
                else Go(seconds, s, s.Ball.Value, Mathf.Clamp(left * 3f, 2.5f, Fastest));
                return Fetches;
            }
            if (away > HandsOver) Go(seconds, s, s.Keeper, Mathf.Clamp(away * 1.6f, 1.6f, 5f));
            return Fetches;
        }

        // --- Showing finds ---------------------------------------------------------------------

        bool Show(float seconds, in MotiSenses s, float away)
        {
            if (Showing == null)
            {
                bool free = _sinceShown > ShowEvery && s.KeeperMode == PlayerMode.OnFoot && away < LongestRun;
                if (!free || s.Find == null || HasShown(s.Find.Value.Id)) return false;
                // Nobody who hurries away from it would look.
                if (s.KeeperSpeed > 0.5f && Vector3.Dot(Flat(s.KeeperWay), Flat(s.Find.Value.At - s.Keeper)) < 0f) return false;
                Showing = s.Find;
                _shown.Add(s.Find.Value.Id);
                _showing = _atFind = 0f;
                _nearest = float.PositiveInfinity;
            }
            _showing += seconds;
            Vector3 find = Showing.Value.At, back = Flat(find - s.Keeper);
            _nearest = Mathf.Min(_nearest, back.magnitude);
            bool goesOn = back.magnitude > _nearest + GoesOn, over = s.Gone || _atFind > ShowSeconds || _showing > ShowMost || goesOn || s.KeeperMode != PlayerMode.OnFoot;
            if (over)
            {
                StopShowing();
                return false;
            }
            // Behind it, so that the find lies between the two of them.
            Vector3 spot = find + (back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward) * 0.62f;
            if (_atFind <= 0f && Flat(spot - s.Here).magnitude > Arrived)
            {
                Go(seconds, s, spot, ShowPace);
                return Showing != null;
            }
            _atFind += seconds;
            _still = 0f;
            LooksAt = find;
            Mood = _atFind % (SniffSeconds + InviteSeconds) < SniffSeconds ? MotiMood.Sniff : MotiMood.Invite;
            return true;
        }

        void StopShowing()
        {
            if (Showing == null) return;
            Showing = null;
            _sinceShown = 0f;
        }

        static bool IsAt(Vector3 here, Vector3 there) => Flat(there - here).magnitude < Arrived;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
