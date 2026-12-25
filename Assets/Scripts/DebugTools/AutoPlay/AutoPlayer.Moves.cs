#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.Moves.cs
// Summary	: どのボスにも使う動き
//
// Notes	:
// - 散ったアメを狙いの列へ寄せる → 奥へ回る → 手前の端まで押し切って落とします。
// ------------------------------------------------------------
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer
    {
        private const float Back = 13f;   // 押し始める奥の位置（z）

        // 左右に散ったアメを、手を広げて列 to へ横向きに寄せる。budget は使ってよい秒数
        private IEnumerator Gather(float budget, float to = 0, Func<bool> stop = null)
        {
            var drops = Drops();
            var p = Player.transform.position;
            float best = 0;
            float z = 5;
            float side = 1;
            float reach = 12;
            foreach (float s in new[] { -1f, 1f })
            {
                for (float zz = 1.5f; zz <= 12f; zz += 1.5f)
                {
                    var row = drops
                        .Where(o => (o.x - to) * s > 4f && Mathf.Abs(o.z - zz) < 2.2f)
                        .Select(o => (o.x - to) * s)
                        .OrderBy(x => x)
                        .ToList();
                    if (row.Count == 0)
                    {
                        continue;
                    }

                    float far = Mathf.Min(row[Mathf.Min(row.Count - 1, (int)(row.Count * .85f))] + 2f, 18.5f - to * s);
                    float cost = (Flat(new Vector3(to + far * s, 0, zz) - p).magnitude / 10f) + far / 6f;
                    float v = Mathf.Min(row.Count, 60) / (cost + .6f) + R(0, 2f);
                    if (cost < budget && v > best)
                    {
                        best = v;
                        z = zz;
                        side = s;
                        reach = far;
                    }
                }
            }

            if (best <= 0)
            {
                _pad.Neutral();
                yield return Sec(.3f);
                yield break;
            }

            Log("gather to=" + to.ToString("F0") + " side=" + side + " z=" + z
                + " from=" + reach.ToString("F0") + " center=" + Bands(drops));
            // かたまりを踏み散らさないよう、奥を回って外側へ出る
            if ((p.x - to) * side < reach - 3f && Mathf.Abs(p.z - z) < 4f)
            {
                yield return GoTo(to + side * (reach - 4f), Mathf.Min(z + 5f, 14f), 2.5f, 2.5f, stop);
            }

            yield return GoTo(to + side * reach, z + R(-.4f, .4f), 1.2f, 2.5f, stop);
            if (!Battle || !Player || (stop != null && stop()))
            {
                yield break;
            }

            _pad.Spread = true;
            _stuckFor = 0;
            float until = Now + 3.6f;
            float near = R(1.5f, 3f);
            if (Chance(.4f))
            {
                Photo("bosspush1", 22);
            }

            while (Now < until && Battle && Player && (Player.transform.position.x - to) * side > near && !(stop != null && stop()))
            {
                var q = Player.transform.position;
                _pad.Goal = ToStick(new Vector3(-side, 0, Mathf.Clamp((z + .5f - q.z) * .3f, -.4f, .5f)));
                if (Stuck(q, .5f))
                {
                    break;
                }

                yield return null;
            }

            _pad.Goal = Vector2.zero;
            yield return Sec(R(.05f, .2f));
            _pad.Spread = false;
        }

        // 列 x の奥へ回る
        private IEnumerator ToBack(float x, float timeout, Func<bool> stop = null)
        {
            var p = Player.transform.position;
            float back = Back;
            if (p.z < back - 3f && Mathf.Abs(p.x - x) < 6f)   // 山を踏まないように横へ出てから奥へ
            {
                yield return GoTo(x + (p.x < x ? -6f : 6f), Mathf.Min(p.z + 6f, back), 2f, 1.2f, stop);
            }

            yield return GoTo(x, back, 1f, timeout, stop);
            _pad.Neutral();
        }

        // 列 x を奥から手前の端まで押し切る。落とし先を列からずらすときは aim を渡す
        private IEnumerator Pour(float x, Func<bool> stop, float? to = null, int style = 0)
        {
            Log("pour x=" + x.ToString("F1") + " from=" + Player.transform.position.ToString("F1") + " center=" + Bands(Drops()));
            _pad.Spread = style == 0;
            _stuckFor = 0;
            float until = Now + 3.6f;
            float aim = (to ?? x) + R(-.4f, .4f);
            float shot = Now + .3f;
            while (Now < until
                && Battle
                && Player
                && Player.transform.position.z > (style == 2 ? -1f : -2.6f)
                && !(stop != null && stop()))
            {
                if (Now > shot)
                {
                    shot = Now + .9f;
                    Photo("bite", 18);
                }

                _pad.Goal = ToStick(new Vector3((aim - Player.transform.position.x) * (to == null ? .15f : .3f), 0, -1f));
                if (Stuck(Player.transform.position, .3f))
                {
                    break;
                }

                yield return null;
            }

            if (style == 2 && Battle && Player)
            {
                _pad.Goal = Vector2.zero;
                _pad.Tap(Pad.X);
                yield return Sec(.7f);
            }

            _pad.Goal = Vector2.zero;
            yield return Sec(R(.05f, .12f));
            _pad.Spread = false;
        }
    }
}
#endif
