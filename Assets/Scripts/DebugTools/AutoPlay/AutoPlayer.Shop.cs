#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.Shop.cs
// Summary	: 屋台での買い物
//
// Notes	:
// - AutoPlayer の一部です。
// ------------------------------------------------------------
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Game.Core.Management;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer
    {
        /// <summary>買う順番（強化のID）。同じIDは段数ぶん並べる。買えないものは飛ばす。</summary>
        public string[] BuyOrder =
            ("20,spawn-rate-gummy,20,1,spawn-rate-gummy,spawn-rate-toge,5,spawn-rate-gummy,spawn-rate-toge,1,"
            + "spawn-rate-gummy,5,spawn-rate-toge,spawn-rate-gummy,2,1,5,spawn-rate-gummy,spawn-rate-toge,1,5,"
            + "spawn-rate-gummy,spawn-rate-toge,1").Split(',');

        /// <summary>ステージ2から、BuyOrder を買い終えて余ったお金で足す分。ステージ1の動きは BuyOrder の段数に合わせてあるので足さない。</summary>
        public string[] SpareOrder =
            ("1,20,5,spawn-rate-toge,spawn-rate-gummy,2,1,20,5,spawn-rate-toge,spawn-rate-gummy,2,1,20,5,2,"
            + "spawn-rate-toge,spawn-rate-gummy,1,5").Split(',');

        private static T Private<T>(object o, string field)
        {
            return (T)o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);
        }

        private IEnumerator Shop()
        {
            _pad.Neutral();
            var menu = FindFirstObjectByType<S_ShopMenuUI>();
            if (menu == null || menu.SpawnedCards.Count == 0)
            {
                yield break;
            }

            // 財布と強化の段数は画面に出ている値だが、公開されていないので中から読む
            var money = Private<MoneyData>(menu, "_moneyData");
            var levels = Private<SO_UpgradeRuntimeState>(menu, "_upgradeRuntimeState");
            Mark("shop money=" + money.moneyOnHand + " cards=" + string.Join(",", menu.SpawnedCards
                .Where(c => c && c.CardData)
                .Select(c => c.CardData.Id + ":" + levels.GetLevel(c.CardData)
                    + "/" + c.CardData.GetCost(levels.GetLevel(c.CardData)))));
            yield return Sec(R(1.2f, 1.6f));
            Photo("shop", 14);
            yield return Held();
            for (int buy = 0; buy < 7 && Loaded("Roguelike"); buy++)
            {
                S_UpgradeCard want = null;
                var seen = new Dictionary<string, int>();
                foreach (var id in StageNo > 1 ? BuyOrder.Concat(SpareOrder) : BuyOrder)
                {
                    seen.TryGetValue(id, out int n);
                    seen[id] = n + 1;
                    var card = menu.SpawnedCards.FirstOrDefault(
                        c => c && c.gameObject.activeInHierarchy && c.CardData && c.CardData.Id == id);
                    if (!card)
                    {
                        continue;
                    }

                    int lv = levels.GetLevel(card.CardData);
                    if (lv > n || lv >= card.CardData.MaxLevel)   // この段はもう買ってある
                    {
                        continue;
                    }

                    if (money.moneyOnHand >= card.CardData.GetCost(lv))
                    {
                        want = card;
                        break;
                    }
                }

                if (!want)
                {
                    break;
                }

                yield return MoveTo(want.GetComponentInChildren<Selectable>());
                if (SelectedCard() != want)
                {
                    Log("card not reached " + want.CardData.Id);
                    break;
                }

                Photo("shop", 14);
                yield return Held();
                yield return Sec(R(.3f, .7f));
                _pad.Tap(Pad.A);
                Mark("buy " + want.CardData.Id);
                yield return Sec(R(.9f, 1.4f));
            }

            yield return Sec(R(.6f, 1f));
            var depart = Private<Button>(menu, "_departButton");
            yield return MoveTo(depart);
            Mark("depart selected=" + SelectedName());
            _pad.Tap(Pad.A);
            float until = Now + 20f;
            while (Now < until && !Battle)
            {
                yield return null;
            }
        }

        // 選択をスティックで want まで動かす。画面のボタンのつながりをたどって、次に倒す向きを決める
        private IEnumerator MoveTo(Selectable want)
        {
            for (int i = 0; i < 24 && want && Loaded("Roguelike"); i++)
            {
                var sel = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                var now = sel ? sel.GetComponent<Selectable>() : null;
                if (now == want)
                {
                    yield break;
                }

                yield return Nudge(now ? NextStep(now, want) : Vector2.down);
            }
        }

        private static Vector2 NextStep(Selectable from, Selectable want)
        {
            var first = new Dictionary<Selectable, Vector2> { [from] = Vector2.zero };
            var queue = new Queue<Selectable>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var s = queue.Dequeue();
                var neighbors = new[]
                {
                    (s.FindSelectableOnRight(), Vector2.right),
                    (s.FindSelectableOnLeft(), Vector2.left),
                    (s.FindSelectableOnDown(), Vector2.down),
                    (s.FindSelectableOnUp(), Vector2.up)
                };
                foreach (var (to, dir) in neighbors)
                {
                    if (!to || first.ContainsKey(to))
                    {
                        continue;
                    }

                    first[to] = s == from ? dir : first[s];
                    if (to == want)
                    {
                        return first[to];
                    }

                    queue.Enqueue(to);
                }
            }

            return Vector2.down;
        }

        private static S_UpgradeCard SelectedCard()
        {
            var sel = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return sel ? sel.GetComponentInParent<S_UpgradeCard>() : null;
        }
    }
}
#endif
