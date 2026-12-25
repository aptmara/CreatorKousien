#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.cs
// Summary	: ドロップロップの自動プレイ
//
// Notes	:
// - 仮想ゲームパッドの入力だけで、タイトルからステージクリアまで遊びます。
// - ゲームの値（敵・ダメージ・アメの量・セーブ）は読むだけで、書き換えません。
// ------------------------------------------------------------
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Game.Core.DefenceLine;
using Game.Core.Management;
using Game.Core.Save;
using Game.Gameplay.Player;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer : MonoBehaviour
    {
        // ---------------- 外とのつなぎ目（録画・写真などの道具が使う。使わなくても動く） ----------------
        /// <summary>この番号のステージのリザルトまで進んだら終える。1 から数える。</summary>
        public int LastStage = 3;
        /// <summary>タイトルで「つづきから」を選ぶ。false なら「はじめから」。</summary>
        public bool Continue;
        /// <summary>いま遊んでいるステージの番号。</summary>
        public int StageNo { get; private set; } = 1;
        /// <summary>出来事の記録（ウェーブ開始、購入、ボスの段階など）。</summary>
        public event Action<string> Marked;
        /// <summary>写真に向く場面。引数は場面名と、その場面でほしい枚数の目安。</summary>
        public event Action<string, int> Moment;
        /// <summary>最後まで遊び終えた。</summary>
        public event Action Finished;
        /// <summary>true を返す間、メニュー操作を待つ。</summary>
        public Func<bool> Hold = () => false;

        // ---------------- 時計と乱数 ----------------
        private System.Random _rng = new System.Random(1);
        /// <summary>始めてからの秒数。録画でコマ時間を固定しているときは、その時間で数える。</summary>
        public float Now { get; private set; }
        private static float Dt => Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Mathf.Min(Time.unscaledDeltaTime, .1f);

        private float R(float a, float b)
        {
            return a + (float)_rng.NextDouble() * (b - a);
        }

        private bool Chance(float p)
        {
            return _rng.NextDouble() < p;
        }

        private IEnumerator Sec(float t)
        {
            float end = Now + t;
            while (Now < end)
            {
                yield return null;
            }
        }

        private IEnumerator Held()
        {
            while (Hold())
            {
                yield return null;
            }
        }

        private void Log(string m)
        {
            Debug.Log("AUTOPLAY t=" + Now.ToString("F1", CultureInfo.InvariantCulture) + " " + m);
        }

        private void Mark(string m)
        {
            Log(m);
            Marked?.Invoke(m);
        }

        private void Photo(string scene, int max)
        {
            Moment?.Invoke(scene, max);
        }

        // ---------------- 進行 ----------------
        private VirtualPad _pad;
        private bool _done;

        private void Update()
        {
            Now += Dt;
            _pad?.Tick(Dt);
        }

        // ゲームはカーソルを窓に固定するが、手で操作していない間は返しておく
        private void LateUpdate()
        {
            if (!_done && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Close;
#endif
            Close();
        }

        // 遊び終えたら、本物の入力機器をすぐ返す
        private void ReleaseInput()
        {
            _done = true;
            var pad = _pad;
            _pad = null;
            pad?.Dispose();
        }

        // ゲームを閉じるときの後始末。セーブはここまで戻さない（遊び終えたあとの画面でもゲームが保存しうるため）
        private void Close()
        {
            try
            {
                ReleaseInput();
            }
            finally
            {
                if (_protectSave)
                {
                    _protectSave = false;
                    SaveKeeper.Restore();
                }
            }
        }

        private IEnumerator Start()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Close;
#endif
            if (Continue && SaveManager.Load() is { } save)
            {
                StageNo = save.stageIndex + 1;
            }

            yield return null;
            _pad = new VirtualPad();
            StartCoroutine(Watch());
            yield return Guarded(Play());
            ReleaseInput();
            Mark("end");
            Finished?.Invoke();
            if (_quitWhenDone)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        // 途中で例外が出ても、画面が進まなくなっても、必ず後始末へ進む
        private IEnumerator Guarded(IEnumerator routine)
        {
            const float StallLimit = 180f;
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            string seen = "";
            float seenAt = Now;
            float nextCheck = 0;
            while (stack.Count > 0)
            {
                bool more;
                try
                {
                    more = stack.Peek().MoveNext();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Mark("stopped by error");
                    yield break;
                }

                if (!more)
                {
                    stack.Pop();
                    continue;
                }

                if (stack.Peek().Current is IEnumerator inner)
                {
                    stack.Push(inner);
                    continue;
                }

                if (Now > nextCheck)
                {
                    nextCheck = Now + 1f;
                    var pm = GameProgressionManagerBase.Instance;
                    string at = SceneList() + (pm != null ? pm.CurrentState.ToString() : "");
                    // 戦っている間は、長引いていても止めない
                    if (at != seen || Battle)
                    {
                        seen = at;
                        seenAt = Now;
                    }
                    else if (Now - seenAt > StallLimit)
                    {
                        Mark("stopped by stall " + at);
                        yield break;
                    }
                }

                yield return null;
            }
        }

        private static bool Loaded(string n)
        {
            var s = SceneManager.GetSceneByName(n);
            return s.IsValid() && s.isLoaded;
        }

        private static string SceneList()
        {
            return string.Join("+", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name));
        }

        private IEnumerator Play()
        {
            string scenes = "";
            string stateName = "";
            int wave = -1;
            float titleAt = -1;
            float openingNext = -1;
            bool started = false;
            while (true)
            {
                var list = SceneList();
                if (list != scenes)
                {
                    scenes = list;
                    Mark("scenes " + list);
                }

                var pm = GameProgressionManagerBase.Instance;
                var state = pm != null ? pm.CurrentState.ToString() : "-";
                if (state != stateName)
                {
                    stateName = state;
                    Mark("state " + state + (pm != null ? " wave=" + pm.CurrentWaveIndex : ""));
                }

                if (Loaded("Title"))
                {
                    // ゲームオーバーやクリアのあとにタイトルへ戻ってきたら、そこで終わる
                    if (started)
                    {
                        yield return Sec(5f);
                        Photo("title", 2);
                        yield return Sec(2f);
                        yield break;
                    }

                    if (titleAt < 0)
                    {
                        titleAt = Now + R(8.3f, 9f);
                    }

                    if (Now > titleAt - 2f)
                    {
                        Photo("title", 6);
                    }

                    if (Now > titleAt)
                    {
                        titleAt = Now + 4f;
                        yield return ChooseTitle();
                    }
                }
                else if (Loaded("Opening"))
                {
                    started = true;
                    if (openingNext < 0)
                    {
                        openingNext = Now + 4f;
                    }

                    if (Now > openingNext)
                    {
                        Photo("opening", 8);
                        yield return Held();
                        _pad.Tap(Pad.A);
                        openingNext = Now + R(2.6f, 3.2f);
                    }
                }
                else if (Loaded("Result"))
                {
                    started = true;
                    yield return ResultFlow();
                    if (StageNo >= LastStage)
                    {
                        yield break;   // 最後は結果の画面のまま終える（「つぎへ」は押さない）
                    }

                    StageNo++;
                    wave = -1;
                }
                else if (state == "Roguelike" && Loaded("Roguelike"))
                {
                    yield return Shop();
                }
                else if (state == "Battle" && !Loaded("Loading"))
                {
                    started = true;
                    if (pm.CurrentWaveIndex != wave)
                    {
                        wave = pm.CurrentWaveIndex;
                        Mark("wave " + StageNo + "-" + wave);
                        _pad.Neutral();
                        yield return Sec(R(.7f, 1.2f));
                        Photo("start" + StageNo, 2);
                    }

                    yield return Fight();
                }
                else
                {
                    _pad.Neutral();
                    if (state == "Setup" && !Loaded("Loading"))
                    {
                        Photo("between" + StageNo, 12);
                    }

                    if (state == "ResultCinematic")
                    {
                        Photo("cinematic" + StageNo, 4);
                    }

                    if (Loaded("Loading"))
                    {
                        Photo("loading", 3);
                    }
                }

                yield return null;
            }
        }

        private IEnumerator ChooseTitle()
        {
            // タイトルは「はじめから」が選ばれた状態で始まる。「つづきから」はスティックで選ぶ
            if (Continue)
            {
                for (int i = 0; i < 6 && !SelectedName().Contains("Continue"); i++)
                {
                    yield return Nudge(i < 3 ? Vector2.down : Vector2.up);
                }
            }

            _pad.Tap(Pad.A);
            Mark("title " + SelectedName());
        }

        private static string SelectedName()
        {
            var s = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return s ? s.name : "";
        }

        private IEnumerator Nudge(Vector2 dir)
        {
            _pad.Goal = dir;
            yield return Sec(.14f);
            _pad.Goal = Vector2.zero;
            yield return Sec(R(.3f, .65f));
        }

        private IEnumerator ResultFlow()
        {
            _pad.Neutral();
            var gauge = FindFirstObjectByType<DefenseLineGauge>();
            Mark("result " + (gauge && gauge.CurrentHP > 0 ? "clear" : "gameover") + " stage=" + StageNo
                + " hp=" + (gauge ? gauge.CurrentHP.ToString("F0") : "-"));
            yield return Sec(2.5f);
            Photo("result", 3);
            for (int i = 0; i < 5; i++)
            {
                yield return Sec(1.3f);
                Photo("result", 3);
            }

            // ボタンが押せるようになってから、ひと呼吸おいて1回押す
            float wait = Now + 40f;
            while (Now < wait
                && !(EventSystem.current
                    && EventSystem.current.currentSelectedGameObject
                    && EventSystem.current.currentSelectedGameObject.GetComponent<Button>() is Button b
                    && b.interactable))
            {
                yield return null;
            }

            Photo("result", 3);
            yield return Sec(R(2.5f, 3.5f));
            if (StageNo >= LastStage)
            {
                yield break;
            }

            for (int i = 0; i < 3 && Loaded("Result"); i++)
            {
                Mark("result confirm " + SelectedName());
                _pad.Tap(Pad.A);
                float until = Now + 9f;
                while (Now < until && Loaded("Result"))
                {
                    yield return null;
                }
            }

            yield return Sec(1f);
        }

        // ---------------- 記録 ----------------
        private IEnumerator Watch()
        {
            float next = 0;
            while (!_done)
            {
                WatchBoss();
                if (Now > next)
                {
                    next = Now + 5f;
                    var p = Player;
                    var def = FindFirstObjectByType<DefenseLineGauge>();
                    var drops = Drops();
                    Log("dump " + SceneList()
                        + " player=" + (p ? p.transform.position.ToString("F1") : "-")
                        + " hp=" + (def ? def.CurrentHP.ToString("F0") : "-")
                        + " foes=" + string.Join(",", Foes().Take(6).Select(e => e.Name + e.Pos.ToString("F0")))
                        + " drops=" + drops.Count + " center=" + Bands(drops)
                        + " real=" + Time.realtimeSinceStartup.ToString("F0"));
                }

                yield return null;
            }
        }
    }
}
#endif
