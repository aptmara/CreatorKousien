#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: AutoPlayer.Boot.cs
// Summary	: 自動プレイの起動のしかた
//
// Notes	:
// - 何も指定しなければ動きません。
// ------------------------------------------------------------
using System;
using System.Linq;
using UnityEngine;

namespace Game.DebugTools.AutoPlay
{
    public partial class AutoPlayer
    {
        private static AutoPlayer _running;
        /// <summary>動いている自動プレイ。なければ null。</summary>
        public static AutoPlayer Running => _running;
        /// <summary>遊び終えたか、途中で打ち切った。</summary>
        public bool IsDone => _done;
        private bool _protectSave;
        private bool _quitWhenDone;

        // ビルドは起動引数 -autoplay、エディタは画面のボタンから再生したときだけ始める
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            SaveKeeper.RestoreLeftover();
            var args = Environment.GetCommandLineArgs();
#if UNITY_EDITOR
            args = UnityEditor.SessionState.GetString(RequestKey, "").Split(' ');
            CancelRequest();
#endif
            if (!args.Contains("-autoplay"))
            {
                return;
            }

            var play = Launch(Number(args, "-autoplay-seed", Environment.TickCount));
            if (!play)
            {
                return;
            }

            play.LastStage = Number(args, "-autoplay-stage", 3);
            play.Continue = args.Contains("-autoplay-continue");
            play._quitWhenDone = args.Contains("-autoplay-quit");
        }

        /// <summary>自動プレイを始める。タイトル画面が出る前か、出ている間に呼ぶ。seed を変えると手つきが変わる。</summary>
        /// <param name="keepSave">ゲームを閉じるときにセーブデータを始める前の状態へ戻す。</param>
        /// <returns>すでに動いているか、別に起動したゲームが自動プレイ中なら null。</returns>
        public static AutoPlayer Launch(int seed, bool keepSave = true)
        {
            if (_running || (keepSave && !SaveKeeper.Keep()))
            {
                Debug.LogWarning("AUTOPLAY 始められませんでした");
                return null;
            }

            var go = new GameObject("AutoPlayer");
            DontDestroyOnLoad(go);
            var play = go.AddComponent<AutoPlayer>();
            play._rng = new System.Random(seed);
            play._protectSave = keepSave;
            _running = play;
            return play;
        }

        private static int Number(string[] args, string key, int fallback)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int n) ? n : fallback;
        }

#if UNITY_EDITOR
        // エディタの画面からの頼みごと。次の再生で一度だけ使う
        private const string RequestKey = "AutoPlay.Request";

        /// <summary>次に再生したとき、自動プレイを始める（エディタの画面から使う）。</summary>
        public static void RequestOnPlay(int seed, int lastStage, bool fromSave, bool stopWhenDone)
        {
            UnityEditor.SessionState.SetString(RequestKey, "-autoplay -autoplay-seed " + seed
                + " -autoplay-stage " + lastStage + (fromSave ? " -autoplay-continue" : "")
                + (stopWhenDone ? " -autoplay-quit" : ""));
        }

        public static void CancelRequest()
        {
            UnityEditor.SessionState.EraseString(RequestKey);
        }
#endif
    }
}
#endif
