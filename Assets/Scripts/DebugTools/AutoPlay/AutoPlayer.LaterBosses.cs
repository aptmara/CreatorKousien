#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.LaterBosses.cs
// Summary	: ステージ2（天秤）とステージ3（ボッチャ）のボスとの戦い方
//
// Notes	:
// - AutoPlayer の一部です。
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
        private BossBattleFlowController _flow;
        private BalanceShellGameDirector _shell;
        private BocchaFeverBody _boccha;

        private BossBattleFlowController Flow
        {
            get
            {
                if (!_flow)
                {
                    _flow = FindFirstObjectByType<BossBattleFlowController>();
                }

                return _flow;
            }
        }

        // 狙いの x に届く範囲で、いちばん多く残っている列
        private float BestColumn(List<Vector3> drops, float target, float span, float free = 0)
        {
            float px = Player.transform.position.x;
            return Enumerable.Range(-3, 7)
                .Select(i => Mathf.Clamp(target + i * span / 3f, -18f, 18f))
                .OrderByDescending(c => drops.Count(o => Mathf.Abs(o.x - c) < 3f && o.z < 13f)
                    - Mathf.Max(0, Mathf.Abs(c - target) - free) * 2.5f
                    - Mathf.Abs(c - px) * .8f)
                .First();
        }

        // 狙いの x へ、近くの列を選びながら押し流す
        private IEnumerator Shower(Func<float> target, float span, Func<bool> stop, float free = 0, int style = 0)
        {
            float x = BestColumn(Drops(), target(), span, free);
            var p = Player.transform.position;
            if (p.z < Back - 2f || Mathf.Abs(p.x - x) > 2.5f)
            {
                yield return ToBack(x, 2.4f, stop);
            }

            if (!stop())
            {
                yield return Pour(x, stop, target(), style);
            }
        }

        // 列 x のまわりに残っている数
        private int Stock(List<Vector3> drops, float x)
        {
            return drops.Count(o => Mathf.Abs(o.x - x) < 3.5f);
        }

        private static IEnumerable<float> Covers()
        {
            return FindObjectsByType<BalanceShellCover>(FindObjectsSortMode.None).Select(c => c.transform.position.x);
        }

        // 天秤: 殻の中の「目」だけに大きく効く。殻に入るところと入れ替えを目で追い、目の入った殻の側へアメを寄せておき、
        // 開けられるようになったらその殻だけを割って、出ている間ずっと当て続ける
        // （もう片方の殻が割れるまで、目は最長で約40秒出たままになる）
        private IEnumerator FightBalance()
        {
            if (!_shell)
            {
                _shell = FindFirstObjectByType<BalanceShellGameDirector>();
            }

            var eye = FindFirstObjectByType<BalanceTrayContent_Weakness>();
            Func<bool> open = () =>
                eye && _shell && (_shell.Phase == BalanceShellPhase.Reveal || _shell.Phase == BalanceShellPhase.Result);
            Func<float> x = () => eye ? eye.transform.position.x : 0;
            if (open())
            {
                if (Stock(Drops(), x()) < 8 && Drops().Count > 40)
                {
                    yield return Gather(5f, x(), () => !open());
                }
                else
                {
                    yield return Shower(x, 3f, () => !open(), 0, 2);
                }
            }
            else if (eye)
            {
                yield return Gather(5f, x(), open);
            }
            else if (_shell && _shell.Phase == BalanceShellPhase.Reveal && Covers().Any())   // 目のない回は、殻を両方さっさと割って次へ進める
            {
                float c = Covers().OrderBy(v => Mathf.Abs(v - Player.transform.position.x)).First();
                yield return Shower(() => c, 3f, () => !Covers().Any(v => Mathf.Abs(v - c) < 3f));
            }
            else if (Foes().Any(f => !f.Boss && f.Pos.y > -9f))
            {
                yield return FightFoes();
            }
            else
            {
                yield return Gather(6f, Chance(.5f) ? 6f : -6f, () => FindFirstObjectByType<BalanceTrayContent_Weakness>());
            }
        }

        // ボッチャ: 60個ほど当てると両端（と中央）へ分身し、12秒の間に本物を倒しきるとダウンする。5回ダウンさせれば勝ち。
        // 12秒では集め直す暇がないので、ふだんは中央寄りのアメだけを当て、両端には先に山を作っておく
        private const float Wing = 14f;
        private BocchaCapacityGauge _gauge;

        private IEnumerator FightBoccha()
        {
            if (!_gauge)
            {
                _gauge = FindFirstObjectByType<BocchaCapacityGauge>();
            }

            Func<bool> fever = () => _boccha && _boccha.IsFeverActive;
            Func<bool> soon = () => fever() || (_gauge && _gauge.IsOverflowing);
            Func<float> x = () => _boccha ? _boccha.transform.position.x : 0;
            var drops = Drops();
            if (fever())
            {
                yield return Shower(() => Mathf.Clamp(x(), -Wing, Wing), 4f, () => !fever(), 2f);
                yield break;
            }

            if (soon())
            {
                yield return ToBack(R(-1f, 1f), 1.5f, fever);
                yield break;
            }

            float left = Stock(drops, -Wing);
            float right = Stock(drops, Wing);
            float low = Mathf.Min(left, right);
            if (Mathf.Abs(x()) > 9f || low < 60 && Chance(.8f))
            {
                yield return Gather(6f, left < right ? -Wing : Wing, soon);
            }
            else
            {
                yield return Shower(x, 4f, soon);
            }
        }
    }
}
#endif
