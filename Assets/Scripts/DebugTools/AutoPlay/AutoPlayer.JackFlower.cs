#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.JackFlower.cs
// Summary	: ステージ1のボスとの戦い方
//
// Notes	:
// - とげ攻撃（約31秒）の間に中央へアメの山を寄せ、口が開くのに合わせて一気に落とします。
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
        private BossBattleController _jack;
        private BossMouthHealth _mouth;
        private string _jackSeen = "";
        private float _stepAt;

        private BossBattleController Jack
        {
            get
            {
                if (!_jack)
                {
                    _jack = FindFirstObjectByType<BossBattleController>();
                }

                return _jack;
            }
        }

        private bool MouthOpen()
        {
            if (!_mouth)
            {
                _mouth = FindFirstObjectByType<BossMouthHealth>();
            }

            return _mouth && _mouth.IsDamageable;
        }

        private void WatchBoss()
        {
            if (Flow)
            {
                var f = Flow.CurrentState
                    + (_boccha ? " fever=" + _boccha.IsFeverActive : _shell ? " shell=" + _shell.Phase : "");
                if (f == _jackSeen)
                {
                    return;
                }

                _jackSeen = f;
                Mark("boss " + f + (_boccha
                    ? " feverhp=" + _boccha.HpRatio.ToString("F2") + " x=" + _boccha.transform.position.x.ToString("F0")
                    : " bosshp=" + Flow.CurrentHP.ToString("F0")
                        + " eye=" + (FindFirstObjectByType<BalanceTrayContent_Weakness>() is { } w
                            ? w.transform.position.ToString("F0")
                            : "-")));
                return;
            }

            if (!Jack)
            {
                return;
            }

            var s = Jack.CurrentState + " phase=" + Jack.CurrentPhaseIndex + " step=" + Jack.CurrentThornAttackStepIndex;
            if (s == _jackSeen)
            {
                return;
            }

            _jackSeen = s;
            _stepAt = Now;
            Mark("boss " + s + " center=" + Bands(Drops()));
        }

        // 中央の列（口の真上）に、手前から4mごとに何個あるか
        private static string Bands(List<Vector3> d)
        {
            return string.Join("/", Enumerable.Range(0, 5)
                .Select(i => d.Count(o => Mathf.Abs(o.x) < 4.5f && o.z >= -4 + i * 4 && o.z < i * 4)));
        }

        // 段階ごとの、1〜3回目の体当たりの長さ（秒、実測）。見た目の演出の長さなので、ここから口が開くまでの残り時間が読める
        private static readonly float[][] StepSeconds =
        {
            new[] { 8.7f, 10.1f, 12.4f },
            new[] { 8.7f, 8.1f, 10.1f },
            new[] { 7.7f, 8.7f, 10.9f }
        };

        private float UntilOpen()
        {
            if (Jack.CurrentState != BossBattleState.ThornAttack)
            {
                return 99f;
            }

            return StepSeconds[Mathf.Clamp(Jack.CurrentPhaseIndex, 0, 2)]
                .Skip(Mathf.Max(0, Jack.CurrentThornAttackStepIndex))
                .Sum() - (Now - _stepAt);
        }

        private IEnumerator FightJackFlower()
        {
            if (MouthOpen())
            {
                yield return FeedMouth();
                yield break;
            }

            float left = UntilOpen();
            float lead = 1f;
            if (left < lead + 3f)
            {
                yield return ToBack(0, lead + 1f);
                while (Battle && Jack && UntilOpen() > lead && !MouthOpen())
                {
                    yield return null;
                }

                yield return Pour(0, null);
                yield break;
            }

            yield return Gather(left - lead - 2.5f, 0, MouthOpen);
        }

        private IEnumerator FeedMouth()
        {
            var mh = _mouth;
            float opened = Now;
            float last = mh.CurrentHp;
            float total = 0;
            var hits = new List<string>();
            int n = 0;
            Action<BossMouthHealth, float, float> on = (h, cur, max) =>
            {
                if (cur < last)
                {
                    n++;
                    total += last - cur;
                    if (n % 4 == 1)
                    {
                        hits.Add((Now - opened).ToString("F1") + ":" + (last - cur).ToString("F0"));
                    }
                }

                last = cur;
            };
            mh.HealthChanged += on;
            Log("bite begin player=" + Player.transform.position.ToString("F1") + " center=" + Bands(Drops()));
            while (Battle && Player && MouthOpen())
            {
                var drops = Drops();
                var p = Player.transform.position;
                // 口に届く範囲で、いちばん多く残っている列
                float x = Enumerable.Range(-2, 5)
                    .Select(i => i * 1.8f)
                    .OrderByDescending(c => drops.Count(o => Mathf.Abs(o.x - c) < 3f && o.z < 13f)
                        - Mathf.Abs(c) * 3f
                        - Mathf.Abs(c - p.x) * 1f)
                    .First();
                if (p.z < Back - 2f || Mathf.Abs(p.x - x) > 2.5f)
                {
                    yield return ToBack(x, 2f, () => !MouthOpen());
                }

                if (!MouthOpen())
                {
                    break;
                }

                yield return Pour(x, () => !MouthOpen(), x * .5f);
            }

            mh.HealthChanged -= on;
            Mark("bite end hits=" + n + " dmg=" + total.ToString("F0") + "/" + mh.MaxHp + " " + string.Join(" ", hits));
            _pad.Neutral();
        }
    }
}
#endif
