using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tidewick
{
    /// <summary>
    /// Loads and unloads the world's regions in the background, one at a time, as the keeper moves.
    /// Where a region is not loaded, its light distant model stands in for it.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class RegionLoader : MonoBehaviour
    {
        [SerializeField] Transform _keeper;
        [SerializeField] List<WorldRegion> _regions = new List<WorldRegion>();
        [SerializeField, Tooltip("In the order of the regions. Empty where nothing stands in.")] GameObject[] _distant;

        StreamingPlan _plan;
        bool[] _loaded;

        /// <summary>Raised with a region's name and the seconds it took.</summary>
        public event Action<string, float> Loaded;

        void Awake()
        {
            _plan = new StreamingPlan(_regions);
            _loaded = new bool[_regions.Count];
            Application.backgroundLoadingPriority = ThreadPriority.Low;
        }

        IEnumerator Start()
        {
            while (true)
            {
                _plan.Update(Flat(_keeper.position));
                int next = Next();
                if (next < 0) yield return null;
                else yield return _loaded[next] ? Unload(next) : Load(next);
            }
        }

        /// <summary>True when the keeper can stand here: everything close by has loaded.</summary>
        public bool IsReady(Vector3 position)
        {
            for (int i = 0; i < _regions.Count; i++)
                if (!_loaded[i] && _regions[i].DistanceTo(Flat(position)) < 1f) return false;
            return true;
        }

        /// <summary>The nearest region that is wanted but missing, or else one that is no longer wanted.</summary>
        int Next()
        {
            int next = -1;
            float least = float.PositiveInfinity;
            for (int i = 0; i < _regions.Count; i++)
            {
                if (_plan.Wants(i) == _loaded[i]) continue;
                float distance = _regions[i].DistanceTo(Flat(_keeper.position)) + (_loaded[i] ? 1e5f : 0f);
                if (distance >= least) continue;
                next = i;
                least = distance;
            }
            return next;
        }

        IEnumerator Load(int region)
        {
            float began = Time.realtimeSinceStartup;
            yield return SceneManager.LoadSceneAsync(_regions[region].Scene, LoadSceneMode.Additive);
            _loaded[region] = true;
            ShowDistant(region, false);
            Loaded?.Invoke(_regions[region].Scene, Time.realtimeSinceStartup - began);
        }

        IEnumerator Unload(int region)
        {
            ShowDistant(region, true);
            _loaded[region] = false;
            yield return SceneManager.UnloadSceneAsync(_regions[region].Scene);
        }

        void ShowDistant(int region, bool show)
        {
            if (_distant[region] != null) _distant[region].SetActive(show);
        }

        static Vector2 Flat(Vector3 position) => new Vector2(position.x, position.z);
    }
}
