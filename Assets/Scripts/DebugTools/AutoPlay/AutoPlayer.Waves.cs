#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.Waves.cs
// Summary	: 道中の戦い方
//
// Notes	:
// - 敵を選び、ドロップのかたまりの後ろに回り、手を広げて手前へ押し落とします。足りなければクリスタルを殴ります。
// ------------------------------------------------------------
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Gameplay.Enemy.Boss;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer
    {
        private int _actions;
        private int _pushes;
        private float _punchReady;

        private IEnumerator Fight()
        {
            if (!Player)
            {
                yield break;
            }

            if (Jack && (Jack.CurrentState == BossBattleState.Intro
                || Jack.CurrentState == BossBattleState.Down
                || Jack.CurrentState == BossBattleState.ThornAttack
                || MouthOpen()))
            {
                yield return FightJackFlower();
                yield break;
            }

            if (Flow && Flow.IsBattleActive && Flow.CurrentState == BossBattleFlowState.InBattle)
            {
                if (!_boccha)
                {
                    _boccha = FindFirstObjectByType<BocchaFeverBody>();
                }

                yield return _boccha ? FightBoccha() : FightBalance();
                yield break;
            }

            yield return FightFoes();
        }

        private IEnumerator FightFoes()
        {
            var p = Player.transform.position;
            var foes = Foes();
            var drops = Drops();
            var crystals = Crystals();
            bool bossWave = foes.Any(f => f.Boss);
            if (_actions++ % 11 == 10)   // ひと呼吸おいて見回す
            {
                _pad.Neutral();
                yield return Sec(R(.4f, .8f));
            }

            Foe target = default;
            bool has = foes.Count > 0;
            if (has)
            {
                var pool = bossWave && StageNo != 1 && !Chance(.35f)
                    ? foes.Where(f => f.Boss).ToList()
                    : foes.Where(f => !bossWave || !f.Boss).ToList();
                if (pool.Count == 0)
                {
                    pool = foes;
                }

                // 上まで来ている敵ほど急ぐ
                target = pool.OrderBy(f => -f.Pos.y * 1.2f + Flat(f.Pos - p).magnitude * .15f + R(0, 2.5f)).First();
            }

            float tx = has ? target.Pos.x : p.x * .5f;

            Vector3 cluster = Vector3.zero;
            float best = -1e9f;
            int bestN = 0;
            foreach (var d in drops)
            {
                if (d.z < -2f)
                {
                    continue;
                }

                int n = drops.Count(o => Mathf.Abs(o.x - d.x) < 3f && o.z <= d.z + .5f);   // 押し切ったときに一緒に落ちる数
                float score = Mathf.Min(n, 30) * .45f
                    - Mathf.Abs(d.x - tx) * .8f
                    - Flat(d - p).magnitude * .12f
                    + Mathf.Min(d.z, 8f) * .1f;
                if (score > best)
                {
                    best = score;
                    cluster = d;
                    bestN = n;
                }
            }

            bool wantPunch = crystals.Count > 0
                && Now > _punchReady
                && (drops.Count < 60 || (drops.Count < 320 && (bestN < 6 || !has || Chance(.07f))) || Chance(.02f));
            if (wantPunch)
            {
                yield return Punch(crystals);
                yield break;
            }

            if (bestN == 0)
            {
                yield return GoTo(tx, 4f, 1.5f, 1f);
                _pad.Neutral();
                yield return Sec(R(.2f, .5f));
                yield break;
            }

            yield return Push(cluster, target, has, bossWave);
        }

        private IEnumerator Push(Vector3 cluster, Foe target, bool has, bool bossWave)
        {
            _pushes++;
            _pad.Spread = false;
            var tr = has ? target.Tr : null;
            var fixedX = has ? target.Pos.x : cluster.x;
            var offset = has && tr ? target.Pos - tr.position : Vector3.zero;
            Func<float> Tx = () => tr && tr.gameObject.activeInHierarchy ? (tr.position + offset).x : fixedX;
            var p = Player.transform.position;
            if (p.z < cluster.z + .5f)   // かたまりを散らさないように横から回り込む
            {
                yield return GoTo(cluster.x + (p.x < cluster.x ? -1 : 1) * R(3.8f, 5f), cluster.z + 1f, 1.4f, 1.4f);
            }

            yield return GoTo(
                cluster.x + Mathf.Clamp((cluster.x - Tx()) * .3f, -2f, 2f),
                Mathf.Min(cluster.z + R(2.2f, 3.2f), 14f),
                1.1f,
                2.4f);
            if (!Battle || !Player)
            {
                yield break;
            }

            // 狙いは毎回少しずれる。ときどき途中でやめたり、外してやり直したりする
            float err = R(-6f, 6f);
            bool early = _pushes % 12 == 7;
            if (_pushes % 14 == 9)
            {
                err = (Chance(.5f) ? 1 : -1) * R(22f, 30f);
            }

            Func<Vector3> Aim = () =>
            {
                var to = new Vector3(Tx() - Player.transform.position.x, 0, -7f - Player.transform.position.z);
                float a = Mathf.Clamp(Vector3.SignedAngle(Vector3.back, to, Vector3.up), -32f, 32f) + err;
                return Quaternion.AngleAxis(a, Vector3.up) * Vector3.back;
            };
            var aim = Aim();
            _pad.Goal = ToStick(aim);
            _pad.Spread = true;
            yield return Sec(R(.1f, .2f));
            if (_pushes % 2 == 1)
            {
                Photo((bossWave ? "bosspush" : "push") + StageNo, bossWave ? 26 : 40);
            }

            float began = Now;
            float until = Now + (early ? R(.4f, .7f) : R(2.4f, 3.2f));
            float nextAim = Now + .3f;
            _stuckFor = 0;
            bool shot = false;
            while (Now < until && Battle && Player && Player.transform.position.z > -2.4f && !MouthOpen())
            {
                if (Now > nextAim)
                {
                    nextAim = Now + R(.22f, .4f);
                    aim = Aim();
                }

                _pad.Goal = ToStick(aim);
                if (!shot && Now > began + .7f)
                {
                    shot = true;
                    if (_pushes % 2 == 0)
                    {
                        Photo((bossWave ? "bosshit" : "hit") + StageNo, bossWave ? 26 : 40);
                    }
                }

                if (Stuck(Player.transform.position, .45f))
                {
                    break;
                }

                yield return null;
            }

            _pad.Goal = Vector2.zero;
            yield return Sec(R(.08f, .35f));
            _pad.Spread = false;
            if (early)
            {
                yield return Sec(R(.2f, .4f));
            }
            else if (Player)
            {
                yield return GoTo(
                    Player.transform.position.x + R(-1.5f, 1.5f),
                    Player.transform.position.z + 2.5f,
                    .8f,
                    R(.25f, .5f));
            }

            _pad.Neutral();
        }

        private IEnumerator Punch(List<Transform> crystals)
        {
            _pad.Spread = false;
            var c = crystals
                .Where(t => t)
                .OrderBy(t => Flat(t.position - Player.transform.position).magnitude + R(0, 3f))
                .First();
            yield return GoTo(() => c ? c.position : Player.transform.position, 3.3f, 3f, MouthOpen);
            if (!Battle || !c || !Player)
            {
                yield break;
            }

            int n = Chance(.5f) ? 2 : 1;
            for (int i = 0; i < n && Battle && c && Player; i++)
            {
                _pad.Goal = ToStick(c.position - Player.transform.position) * .35f;
                yield return Sec(.12f);
                _pad.Goal = Vector2.zero;
                if (!c || Flat(c.position - Player.transform.position).magnitude > 5f)
                {
                    break;
                }

                _pad.Tap(Pad.X);
                Mark("punch");
                yield return Sec(.3f);
                Photo("punch" + StageNo, 20);
                yield return Sec(R(.8f, 1.05f));
            }

            _punchReady = Now + R(5f, 9f);
        }
    }
}
#endif
