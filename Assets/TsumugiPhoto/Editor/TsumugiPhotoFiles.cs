// つむぎ撮影: 作ったものの置き場所。
using System;
using System.IO;
using UnityEditor;

namespace TsumugiPhoto
{
    internal static class TsumugiPhotoFiles
    {
        public const string LogPrefix = "[tsumugi-tool Photo] ";
        public const string DefaultFolder = "Assets/TsumugiPhoto_Generated";

        /// <summary>写真とカメラ位置の保存先。テストのときだけ、別の場所に替える。</summary>
        public static string Folder = DefaultFolder;

        public static void EnsureFolder()
        {
            if (AssetDatabase.IsValidFolder(Folder)) return;
            Directory.CreateDirectory(Folder);
            AssetDatabase.ImportAsset(Folder);
        }

        /// <summary>まだ使われていない写真のファイル名。前に撮った写真は上書きしない。</summary>
        public static string NewPhotoPath(DateTime now)
        {
            string stem = $"{Folder}/TsumugiPhoto_{now:yyyyMMdd_HHmmss}";
            string path = stem + ".png";
            for (int i = 2; File.Exists(path); i++) path = $"{stem}_{i}.png";
            return path;
        }
    }
}
