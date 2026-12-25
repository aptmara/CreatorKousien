// ------------------------------------------------------------
// File		: AutoPlayWindow.cs
// Summary	: エディタから自動プレイを始める画面
//
// Notes	:
// - どのシーンを開いていても、タイトルから再生します。止めると元のシーンに戻ります。
// ------------------------------------------------------------
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.DebugTools.AutoPlay.Editor
{
    public class AutoPlayWindow : EditorWindow
    {
        private const string PreviousSceneKey = "AutoPlay.PreviousStartScene";
        private const string NoScene = "-";

        [SerializeField] private int _lastStage = 1;
        [SerializeField] private bool _continue;
        [SerializeField] private bool _stopWhenDone;
        [SerializeField] private bool _fixSeed;
        [SerializeField] private int _seed = 1;

        [MenuItem("Tools/CreatorKousien/自動プレイ")]
        private static void Open()
        {
            GetWindow<AutoPlayWindow>("自動プレイ").minSize = new Vector2(300, 210);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                _lastStage = EditorGUILayout.IntPopup("終わりにするステージ", _lastStage,
                    new[] { "ステージ1", "ステージ2", "ステージ3" }, new[] { 1, 2, 3 });
                _continue = EditorGUILayout.Toggle("つづきから始める", _continue);
                _stopWhenDone = EditorGUILayout.Toggle("終わったら再生を止める", _stopWhenDone);
                _fixSeed = EditorGUILayout.Toggle("手つきを固定する", _fixSeed);
                using (new EditorGUI.DisabledScope(!_fixSeed))
                {
                    _seed = EditorGUILayout.IntField("手つきの番号", _seed);
                }
            }

            EditorGUILayout.Space();
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed))
                {
                    if (GUILayout.Button("自動プレイを始める", GUILayout.Height(32)))
                    {
                        Play(_fixSeed ? _seed : System.Environment.TickCount, _lastStage, _continue, _stopWhenDone);
                    }
                }

                EditorGUILayout.HelpBox(_lastStage > 1
                    ? "ステージ2・3のボスは、まだ倒せません。ボス戦が続いたら手で止めてください。"
                    : "セーブデータは、再生を止めたときに始める前の状態へ戻ります。",
                    _lastStage > 1 ? MessageType.Warning : MessageType.Info);
                return;
            }

            if (GUILayout.Button("止める", GUILayout.Height(32)))
            {
                EditorApplication.isPlaying = false;
            }

            var play = AutoPlayer.Running;
            EditorGUILayout.LabelField(play
                ? $"ステージ{play.StageNo}　{(int)play.Now / 60}分{(int)play.Now % 60:00}秒　{(play.IsDone ? "終わりました" : "自動プレイ中")}"
                : "自動プレイは動いていません");
        }

        private void OnInspectorUpdate()
        {
            Repaint();
        }

        /// <summary>タイトルから再生し、自動プレイを始める。</summary>
        public static void Play(int seed, int lastStage, bool fromSave, bool stopWhenDone)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            // ビルド設定の先頭がタイトル
            var first = EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled);
            var title = first != null ? AssetDatabase.LoadAssetAtPath<SceneAsset>(first.path) : null;
            if (!title)
            {
                Debug.LogError("AUTOPLAY ビルド設定に最初のシーンがないので、始められません");
                return;
            }

            var previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString(PreviousSceneKey, previous ? AssetDatabase.GetAssetPath(previous) : NoScene);
            EditorSceneManager.playModeStartScene = title;
            AutoPlayer.RequestOnPlay(seed, lastStage, fromSave, stopWhenDone);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode)
                {
                    return;
                }

                // 次にふつうに再生したときへ持ち越さない
                AutoPlayer.CancelRequest();
                string path = SessionState.GetString(PreviousSceneKey, "");
                if (path == "")
                {
                    return;
                }

                SessionState.EraseString(PreviousSceneKey);
                EditorSceneManager.playModeStartScene =
                    path == NoScene ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            };
        }
    }
}
