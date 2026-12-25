using UnityEngine;

namespace Tidewick
{
    /// <summary>Tells the tide clock whether somebody is still out on the seabed.</summary>
    public class SeaPatience : MonoBehaviour
    {
        const float Beach = -2.5f, OnTop = 3f, Beside = 3.5f, LooksEvery = 0.5f;

        [SerializeField] TideDriver _tide;
        [SerializeField] PlayerController _keeper;
        [SerializeField, Tooltip("Whoever stands on top of one is safe, and may watch the sea come in.")] Transform[] _towers = { };

        /// <summary>
        /// The beach is not far out, though high water covers its foot. The boats lie there, and whoever sits down beside one
        /// waits for the sea. The sea must not wait for them.
        /// </summary>
        public static bool IsBeach(float ground) => ground > Beach;

        readonly WorldShape _world = new WorldShape();
        float _sinceLook = LooksEvery;

        void Update()
        {
            _sinceLook += Time.deltaTime;
            if (_sinceLook < LooksEvery) return;
            _sinceLook = 0f;
            _tide.Clock.KeeperIsOut = IsOut();
        }

        bool IsOut()
        {
            Vector3 at = _keeper.transform.position;
            // A boat floats, and a room is dry.
            if (_keeper.Mode == PlayerMode.Aboard || CottageRoom.KeeperIsIn || IsBeach(_world.HeightAt(new Vector2(at.x, at.z)))) return false;
            foreach (Transform tower in _towers)
                if (Mathf.Abs(tower.position.y - at.y) < OnTop && new Vector2(tower.position.x - at.x, tower.position.z - at.z).magnitude < Beside) return false;
            return true;
        }
    }
}
