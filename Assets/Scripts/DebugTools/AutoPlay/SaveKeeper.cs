#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: SaveKeeper.cs
// Summary	: 本人のセーブデータの退避と復元
//
// Notes	:
// - 自動プレイの間だけ本人のセーブデータを別名で取っておき、終わったら戻します。
// - 控えがある間は印のファイルを開いたままにし、別に起動したゲームが控えに触れないようにします。
//   落ちたときは OS が印を離すので、次の起動で戻せます。
// ------------------------------------------------------------
using System;
using System.IO;
using UnityEngine;

namespace Game.DebugTools.AutoPlay
{
    internal static class SaveKeeper
    {
        // SaveManager の保存先と同じ場所（ファイル名は SaveManager の外へ公開されていない）
        private static string Save => Path.Combine(Application.persistentDataPath, "savedata.json");
        private static string Kept => Save + ".before-autoplay";

        private static FileStream _lock;

        /// <summary>控えを取る。別の自動プレイが同じ保存先を使っているときは false。</summary>
        public static bool Keep()
        {
            if (!TryLock())
            {
                return false;
            }

            try
            {
                RestoreAfterCrash();
                // 途中で落ちても半端な控えが残らないよう、書き終えてから名前を付ける。空の控えは「セーブなし」を表す
                string temp = Kept + ".tmp";
                if (File.Exists(Save))
                {
                    File.Copy(Save, temp, true);
                }
                else
                {
                    File.WriteAllText(temp, "");
                }

                File.Move(temp, Kept);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Unlock();
                return false;
            }
        }

        /// <summary>自動プレイが終わったので、始める前のセーブに戻す。</summary>
        public static void Restore()
        {
            if (_lock == null)
            {
                return;
            }

            try
            {
                PutBack();
            }
            finally
            {
                Unlock();
            }
        }

        /// <summary>前回の自動プレイが途中で落ちて控えが残っていたら戻す。なければ何もしない。</summary>
        public static void RestoreLeftover()
        {
            if (!File.Exists(Kept) || !TryLock())
            {
                return;
            }

            try
            {
                RestoreAfterCrash();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Unlock();
            }
        }

        // 落ちたあとに本人が遊んで進めているかもしれないので、いまのセーブは消さずに別名で残す
        private static void RestoreAfterCrash()
        {
            if (!File.Exists(Kept))
            {
                return;
            }

            if (File.Exists(Save))
            {
                string aside = Save + ".replaced-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                File.Copy(Save, aside);
                Debug.LogWarning("AUTOPLAY 前回の自動プレイが途中で終わっていました。いまのセーブは " + aside + " に残します");
            }

            PutBack();
        }

        private static void PutBack()
        {
            if (!File.Exists(Kept))
            {
                return;
            }

            if (new FileInfo(Kept).Length > 0)
            {
                File.Copy(Kept, Save, true);
            }
            else if (File.Exists(Save))
            {
                File.Delete(Save);
            }

            File.Delete(Kept);
            Debug.Log("AUTOPLAY セーブデータを自動プレイの前の状態に戻しました");
        }

        private static bool TryLock()
        {
            if (_lock != null)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                _lock = new FileStream(Save + ".autoplay-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None, 1, FileOptions.DeleteOnClose);
                return true;
            }
            catch (IOException)
            {
                Debug.LogWarning("AUTOPLAY 別の自動プレイが動いているので、セーブデータには触れません");
                return false;
            }
        }

        private static void Unlock()
        {
            _lock?.Dispose();
            _lock = null;
        }
    }
}
#endif
