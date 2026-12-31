// つむぎ撮影: 撮影用カメラの写りを PNG にする。
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TsumugiPhoto
{
    internal static class TsumugiPhotoCapture
    {
        /// <summary>Gameビューの解像度。Gameビューの左上のメニューで選んだ大きさになる。</summary>
        public static Vector2Int GameViewSize()
        {
            var size = Handles.GetMainGameViewSize();
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(size.x)), Mathf.Max(1, Mathf.RoundToInt(size.y)));
        }

        /// <summary>撮って保存し、できたファイルの場所（Assets/ から始まる）を返す。</summary>
        public static string Shoot(TsumugiPhotoStudio studio, Vector2Int size, bool transparent)
        {
            var photo = Render(studio.Camera, size.x, size.y, transparent);
            try
            {
                TsumugiPhotoFiles.EnsureFolder();
                string path = TsumugiPhotoFiles.NewPhotoPath(DateTime.Now);
                File.WriteAllBytes(path, photo.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(photo);
            }
        }

        /// <summary>カメラの写りを画像にする。使い終わったら呼んだ側で破棄する。</summary>
        public static Texture2D Render(Camera camera, int width, int height, bool transparent)
        {
            if (!transparent)
            {
                var photo = new Texture2D(width, height, TextureFormat.RGB24, false);
                Draw(camera, photo);
                return photo;
            }

            // 透過は、シェーダーが書き込むアルファに頼らない。髪やレースなどの半透明で値がそろわないため。
            // 同じ写りを黒と白の背景で1枚ずつ描き、背景がどれだけ透けたかの差から不透明度を求める。
            var flags = camera.clearFlags;
            var background = camera.backgroundColor;
            var onBlack = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var onWhite = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                Draw(camera, onBlack);
                camera.backgroundColor = Color.white;
                Draw(camera, onWhite);

                var black = onBlack.GetPixels32();
                var white = onWhite.GetPixels32();
                for (int i = 0; i < black.Length; i++) black[i] = Unmix(black[i], white[i]);
                onBlack.SetPixels32(black);
                onBlack.Apply(false);
                return onBlack;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(onBlack);
                throw;
            }
            finally
            {
                camera.clearFlags = flags;
                camera.backgroundColor = background;
                UnityEngine.Object.DestroyImmediate(onWhite);
            }
        }

        /// <summary>
        /// 黒の上と白の上での色から、もとの色と不透明度を求める。
        /// Linear のプロジェクトでは、半透明の所の透け方が赤・緑・青で違って見え、1つの不透明度では表しきれない。
        /// そこで、黒の上と白の上のずれが、合わせて一番小さくなる値を選ぶ。
        /// </summary>
        internal static Color32 Unmix(Color32 onBlack, Color32 onWhite)
        {
            int through = (onWhite.r - onBlack.r + onWhite.g - onBlack.g + onWhite.b - onBlack.b + 1) / 3;
            through = Mathf.Clamp(through, 0, 255);
            int alpha = 255 - through;
            if (alpha == 0) return new Color32(0, 0, 0, 0);
            byte Restore(byte black, byte white)
            {
                float premultiplied = Mathf.Clamp((black + white - through) * 0.5f, 0, alpha);
                return (byte)Mathf.RoundToInt(premultiplied * 255 / alpha);
            }
            return new Color32(Restore(onBlack.r, onWhite.r), Restore(onBlack.g, onWhite.g), Restore(onBlack.b, onWhite.b), (byte)alpha);
        }

        static void Draw(Camera camera, Texture2D into)
        {
            // とても大きな写真ではメモリを使いすぎるので、ふちをなめらかにする処理を少し軽くする
            int samples = (long)into.width * into.height > 3840L * 2160 ? 4 : 8;
            var rt = RenderTexture.GetTemporary(into.width, into.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, samples);
            var previousActive = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                into.ReadPixels(new Rect(0, 0, into.width, into.height), 0, 0);
                into.Apply(false);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
