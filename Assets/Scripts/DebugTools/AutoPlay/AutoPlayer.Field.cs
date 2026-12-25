#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.Field.cs
// Summary	: 盤面の見方と、歩き方
//
// Notes	:
// - AutoPlayer の一部です。
// ------------------------------------------------------------
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Core.Enemy;
using Game.Core.Management;
using Game.Gameplay.Collectibles;
using Game.Data.Collectibles;
using Game.Gameplay.Enemy.Boss;
using Game.Gameplay.Player;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer
    {
        public struct Foe
        {
            public string Name;
            public Vector3 Pos;
            public bool Boss;
            public Transform Tr;
        }

        private static bool Battle =>
            GameProgressionManagerBase.Instance != null && GameProgressionManagerBase.Instance.CurrentState.ToString() == "Battle";

        private PlayerController _player;

        private PlayerController Player
        {
            get
            {
                if (!_player)
                {
                    _player = FindFirstObjectByType<PlayerController>();
                }

                return _player;
            }
        }

        /// <summary>いま狙える敵とボスの部位。</summary>
        public List<Foe> Foes()
        {
            var list = new List<Foe>();
            foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                if (e.CurrentState.ToString() == "Defeated" || e.IsBoss)
                {
                    continue;
                }

                var col = e.GetComponentsInChildren<Collider>().FirstOrDefault(c => c.enabled);
                list.Add(new Foe
                {
                    Name = e.name.Replace("(Clone)", ""),
                    Pos = col ? col.bounds.center : e.transform.position,
                    Tr = e.transform
                });
            }

            var parts = new List<MonoBehaviour>();
            parts.AddRange(FindObjectsByType<BossThornHitReceiver>(FindObjectsSortMode.None));
            parts.AddRange(FindObjectsByType<BossHitReceiver>(FindObjectsSortMode.None));
            parts.AddRange(FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(m => m is IBossHittable h && h.IsHittable));
            foreach (var m in parts.Distinct())
            {
                if (!m.isActiveAndEnabled)
                {
                    continue;
                }

                var col = m.GetComponentsInChildren<Collider>().FirstOrDefault(c => c.enabled) ?? m.GetComponentInParent<Collider>();
                if (col && col.enabled && col.bounds.center.y > -20f)
                {
                    list.Add(new Foe { Name = m.GetType().Name, Pos = col.bounds.center, Boss = true, Tr = col.transform });
                }
            }

            return list;
        }

        /// <summary>足場の上に残っているドロップの位置。手前の端から落ちたものは数えない。</summary>
        private static List<Vector3> Drops()
        {
            return FindObjectsByType<CollectibleObject>(FindObjectsSortMode.None)
                .Select(c => c.transform.position)
                .Where(v => v.y > 0f && v.z > -4.5f)
                .ToList();
        }

        private static List<Transform> Crystals()
        {
            var l = FindObjectsByType<CrystalWalk>(FindObjectsSortMode.None)
                .Where(c => !c.IsInitialTraversing)
                .Select(c => c.transform)
                .ToList();
            l.AddRange(FindObjectsByType<CrystalOneBreakforScale>(FindObjectsSortMode.None).Select(c => c.transform));
            return l;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v;
        }

        private static Vector2 ToStick(Vector3 world)
        {
            var cam = Camera.main;
            if (!cam)
            {
                return Vector2.zero;
            }

            var f = Flat(cam.transform.forward).normalized;
            var r = Flat(cam.transform.right).normalized;
            var d = Flat(world).normalized;
            return new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, f));
        }

        private float _stuckFor;
        private Vector3 _lastPos;

        private bool Stuck(Vector3 p, float limit)
        {
            if ((p - _lastPos).magnitude < 1.8f * Dt && _pad.Pushing)
            {
                _stuckFor += Dt;
            }
            else
            {
                _stuckFor = 0;
            }

            _lastPos = p;
            return _stuckFor > limit;
        }

        /// <summary>goal の near 以内に入るか、時間切れか、stop が true になるまで歩く。</summary>
        private IEnumerator GoTo(Func<Vector3> goal, float near, float timeout, Func<bool> stop = null)
        {
            float until = Now + timeout;
            _stuckFor = 0;
            while (Now < until && Battle && Player && !(stop != null && stop()))
            {
                var to = Flat(goal() - Player.transform.position);
                if (to.magnitude < near)
                {
                    break;
                }

                _pad.Goal = ToStick(to);
                if (Stuck(Player.transform.position, .5f))
                {
                    _pad.Goal = ToStick(Vector3.Cross(Vector3.up, to.normalized) * (Chance(.5f) ? 1 : -1));
                    yield return Sec(R(.3f, .5f));
                    break;
                }

                yield return null;
            }
        }

        private IEnumerator GoTo(float x, float z, float near, float timeout, Func<bool> stop = null)
        {
            return GoTo(() => new Vector3(x, 0, z), near, timeout, stop);
        }
    }
}
#endif
