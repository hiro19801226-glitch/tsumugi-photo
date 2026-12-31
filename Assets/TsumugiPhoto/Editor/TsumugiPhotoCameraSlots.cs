// つむぎ撮影: カメラ位置の保存と復元。
// 位置は目印（撮影スタジオの親オブジェクト）からの相対で持つので、ほかのシーンでも、目印を動かしても使える。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TsumugiPhoto
{
    [Serializable]
    internal sealed class TsumugiPhotoCameraSlot
    {
        public string id;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public float fieldOfView;

        public bool IsValid => !string.IsNullOrEmpty(id) && fieldOfView > 0.1f && fieldOfView < 179
            && Quaternion.Dot(rotation, rotation) > 0.5f;
    }

    [Serializable]
    internal sealed class TsumugiPhotoCameraSlots
    {
        public const string FullBody = "full", BustUp = "bust", Face = "face";
        public const float DefaultFieldOfView = 30;

        /// <summary>画面に並べる順。最初の3つは、保存していなくても初期値で使える。</summary>
        public static readonly (string id, string label)[] All =
        {
            (FullBody, "全身"), (BustUp, "バストアップ"), (Face, "顔アップ"),
            ("free1", "自由枠 1"), ("free2", "自由枠 2"), ("free3", "自由枠 3"),
        };

        public int version = 1;
        public List<TsumugiPhotoCameraSlot> slots = new List<TsumugiPhotoCameraSlot>();

        public static string FilePath => TsumugiPhotoFiles.Folder + "/TsumugiPhoto_CameraSlots.json";

        // 初期値。身長 1.4m くらいのアバターを、目印の上に置いたときに合わせてある
        static TsumugiPhotoCameraSlot Initial(string id)
        {
            switch (id)
            {
                case FullBody: return FromFront(id, 0.72f, 3.3f);
                case BustUp: return FromFront(id, 1.13f, 1.4f);
                case Face: return FromFront(id, 1.23f, 0.85f);
                default: return null;
            }
        }

        static TsumugiPhotoCameraSlot FromFront(string id, float height, float distance) => new TsumugiPhotoCameraSlot
        {
            id = id,
            position = new Vector3(0, height, distance),
            rotation = Quaternion.Euler(0, 180, 0),
            fieldOfView = DefaultFieldOfView,
        };

        public bool IsSaved(string id) => slots.Any(s => s.id == id);

        public TsumugiPhotoCameraSlot Get(string id) => slots.FirstOrDefault(s => s.id == id) ?? Initial(id);

        /// <summary>保存した位置（なければ初期値）にカメラを戻す。どちらもないときは false。</summary>
        public bool Recall(TsumugiPhotoStudio studio, string id)
        {
            var slot = Get(id);
            if (slot == null) return false;
            studio.SetCamera(slot.position, slot.rotation, slot.fieldOfView);
            return true;
        }

        /// <summary>今のカメラ位置を枠に入れて、ファイルに書く。</summary>
        public void Store(TsumugiPhotoStudio studio, string id)
        {
            slots.RemoveAll(s => s.id == id);
            slots.Add(new TsumugiPhotoCameraSlot
            {
                id = id,
                position = studio.CameraPosition,
                rotation = studio.CameraRotation,
                fieldOfView = studio.Camera.fieldOfView,
            });
            TsumugiPhotoFiles.EnsureFolder();
            File.WriteAllText(FilePath, JsonUtility.ToJson(this, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(FilePath);
        }

        public static TsumugiPhotoCameraSlots Load()
        {
            if (!File.Exists(FilePath)) return new TsumugiPhotoCameraSlots();
            try
            {
                var loaded = JsonUtility.FromJson<TsumugiPhotoCameraSlots>(File.ReadAllText(FilePath));
                if (loaded?.slots != null && loaded.slots.All(s => s != null && s.IsValid)) return loaded;
            }
            catch (ArgumentException) { }
            // 読めないファイルを次の保存で上書きしないように、よけておく
            string aside = AssetDatabase.GenerateUniqueAssetPath(TsumugiPhotoFiles.Folder + "/TsumugiPhoto_CameraSlots_broken.json");
            AssetDatabase.ImportAsset(FilePath);
            string error = AssetDatabase.MoveAsset(FilePath, aside);
            Debug.LogWarning(TsumugiPhotoFiles.LogPrefix + "カメラ位置のファイルを読めなかったので、初期値に戻しました。"
                + (string.IsNullOrEmpty(error) ? "読めなかったファイル: " + aside : error));
            return new TsumugiPhotoCameraSlots();
        }
    }
}
