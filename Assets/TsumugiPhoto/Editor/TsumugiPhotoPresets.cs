// つむぎ撮影: 背景・ライト・カメラの決まった値。
using UnityEngine;

namespace TsumugiPhoto
{
    internal sealed class TsumugiPhotoBackdropPreset
    {
        public readonly string Label;
        public readonly bool Gradient;
        /// <summary>画面の上の色。単色のときは全体の色。</summary>
        public readonly Color Top;
        public readonly Color Bottom;

        TsumugiPhotoBackdropPreset(string label, bool gradient, Color top, Color bottom)
        {
            Label = label;
            Gradient = gradient;
            Top = top;
            Bottom = bottom;
        }

        static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static TsumugiPhotoBackdropPreset Flat(string label, Color c) => new TsumugiPhotoBackdropPreset(label, false, c, c);

        /// <summary>「単色」を押したときの最初の色。色は画面で変えられる。</summary>
        public static readonly TsumugiPhotoBackdropPreset Solid = Flat("単色", Rgb(128, 128, 128));
        public static readonly TsumugiPhotoBackdropPreset White = Flat("白", Rgb(255, 255, 255));
        public static readonly TsumugiPhotoBackdropPreset Black = Flat("黒", Rgb(0, 0, 0));
        /// <summary>「グラデーション」を押したときの最初の色。上下の色は画面で変えられる。</summary>
        public static readonly TsumugiPhotoBackdropPreset TwoColors =
            new TsumugiPhotoBackdropPreset("グラデーション", true, Rgb(191, 214, 246), Rgb(253, 226, 236));

        public static readonly TsumugiPhotoBackdropPreset[] Basics = { Solid, White, Black, TwoColors };

        public static readonly TsumugiPhotoBackdropPreset[] Pastels =
        {
            Flat("ピンク", Rgb(251, 218, 228)),
            Flat("イエロー", Rgb(253, 244, 208)),
            Flat("ミント", Rgb(211, 240, 226)),
            Flat("ブルー", Rgb(210, 229, 248)),
            Flat("ラベンダー", Rgb(226, 217, 245)),
        };
    }

    internal sealed class TsumugiPhotoLightPreset
    {
        public readonly string Label;
        /// <summary>光の向き。スタジオの正面（目印の矢印）を基準にした角度。</summary>
        public readonly Vector3 Angles;
        public readonly float Intensity;
        /// <summary>まわりから当たる光の明るさ（白）。影の中の明るさになる。</summary>
        public readonly float Ambient;
        public readonly float ShadowStrength;

        TsumugiPhotoLightPreset(string label, Vector3 angles, float intensity, float ambient, float shadowStrength)
        {
            Label = label;
            Angles = angles;
            Intensity = intensity;
            Ambient = ambient;
            ShadowStrength = shadowStrength;
        }

        // Y=180 が、アバターの正面から当たる光。明るさは、VRChat の標準の Linear のプロジェクトに合わせてある。
        // 光の向きを見ずにライトと環境光を足すだけのシェーダー（Quest 用の Toon Lit など）で白く飛ばないように、足した明るさは 1 くらいまでにする
        public static readonly TsumugiPhotoLightPreset Front =
            new TsumugiPhotoLightPreset("正面", new Vector3(15, 180, 0), 0.9f, 0.35f, 0.5f);
        public static readonly TsumugiPhotoLightPreset Diagonal =
            new TsumugiPhotoLightPreset("斜め", new Vector3(35, 135, 0), 0.95f, 0.35f, 0.8f);
        public static readonly TsumugiPhotoLightPreset Back =
            new TsumugiPhotoLightPreset("逆光", new Vector3(30, 20, 0), 0.85f, 0.6f, 0.8f);
        public static readonly TsumugiPhotoLightPreset SoftShadow =
            new TsumugiPhotoLightPreset("柔らかい影", new Vector3(45, 205, 0), 0.7f, 0.65f, 0.35f);

        public static readonly TsumugiPhotoLightPreset[] All = { Front, Diagonal, Back, SoftShadow };
    }
}
