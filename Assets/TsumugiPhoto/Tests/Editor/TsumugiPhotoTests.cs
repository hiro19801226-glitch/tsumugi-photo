// つむぎ撮影の自動テスト。Window > General > Test Runner の EditMode タブで動く。
// 保存先は一時フォルダに替えるので、自分で撮った写真や保存したカメラ位置には触らない。
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace TsumugiPhoto.Tests
{
    public class TsumugiPhotoTests
    {
        const string Temp = "Assets/TsumugiPhoto_TestTemp";
        const int W = 96, H = 128;

        [SetUp]
        public void SetUp()
        {
            TsumugiPhotoFiles.Folder = Temp;
            AssetDatabase.DeleteAsset(Temp);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            AssetDatabase.DeleteAsset(Temp);
            TsumugiPhotoFiles.Folder = TsumugiPhotoFiles.DefaultFolder;
        }

        // ---- 道具 ----

        static Color32[] Shot(TsumugiPhotoStudio s, bool transparent = false)
        {
            var t = TsumugiPhotoCapture.Render(s.Camera, W, H, transparent);
            var p = t.GetPixels32();
            Object.DestroyImmediate(t);
            return p;
        }

        static Color32 At(Color32[] p, int x, int y) => p[y * W + x];
        static Color32 Center(Color32[] p) => At(p, W / 2, H / 2);
        static Color32 Corner(Color32[] p) => At(p, 1, H - 2);

        static int Diff(Color32 a, Color32 b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

        static int MaxDiff(Color32[] a, Color32[] b) => a.Select((c, i) => Diff(c, b[i])).Max();

        static void AssertColor(Color expected, Color32 actual, int tolerance = 1) =>
            Assert.LessOrEqual(Diff(expected, actual), tolerance, $"期待 {(Color32)expected}、実際 {actual}");

        /// <summary>目印の上に置いた、アバター代わりの球。全身のカメラの真ん中に写る。</summary>
        static GameObject Ball(Color? color = null, bool fade = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.transform.position = new Vector3(0, 0.72f, 0);
            var m = new Material(Shader.Find("Standard")) { color = color ?? new Color(0.7f, 0.7f, 0.7f) };
            if (fade)
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
            }
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static Light Sun(Color color)
        {
            var l = new GameObject("scene sun").AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.transform.rotation = Quaternion.Euler(50, 150, 0);
            return l;
        }

        static void NextUndoStep() => Undo.IncrementCurrentGroup();

        // ---- 作る・片づける ----

        [Test]
        public void メニューから画面を開ける()
        {
            var item = typeof(TsumugiPhotoWindow).GetMethod("Open").GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>().Single();
            Assert.AreEqual("Tools/つむぎ撮影/撮影スタジオ", item.menuItem);
        }

        [Test]
        public void 作るものは専用の親の下だけに入る()
        {
            var ball = Ball();
            var studio = TsumugiPhotoStudio.Create();
            var roots = ball.scene.GetRootGameObjects();
            CollectionAssert.AreEquivalent(new[] { ball, studio.Root.gameObject }, roots);
            foreach (var t in studio.Root.GetComponentsInChildren<Transform>(true)) Assert.AreEqual("EditorOnly", t.tag, t.name);
            Assert.AreEqual(0, studio.Root.GetComponentsInChildren<MonoBehaviour>(true).Length, "スクリプトの部品は付けない");
        }

        [Test]
        public void 二度作っても増えない()
        {
            var first = TsumugiPhotoStudio.Create();
            var second = TsumugiPhotoStudio.Create();
            Assert.AreEqual(first.Root, second.Root);
            Assert.AreEqual(1, TsumugiPhotoStudio.FindRoots().Count);
        }

        [Test]
        public void まとめて削除すると撮影用のものだけが消える()
        {
            var ball = Ball();
            var sun = Sun(Color.red);
            TsumugiPhotoStudio.Create();
            Assert.AreEqual(1, TsumugiPhotoStudio.RemoveAll());
            CollectionAssert.AreEquivalent(new[] { ball, sun.gameObject }, ball.scene.GetRootGameObjects());
            Assert.IsTrue(sun.enabled);
            Assert.AreEqual(0, TsumugiPhotoStudio.RemoveAll());
        }

        [Test]
        public void スタジオの下に入れたアバターは削除で消えない()
        {
            var studio = TsumugiPhotoStudio.Create();
            var direct = Ball();
            direct.transform.SetParent(studio.Root, true);
            var onCamera = Ball();
            onCamera.transform.SetParent(studio.Camera.transform, true);
            var place = onCamera.transform.position;
            TsumugiPhotoStudio.RemoveAll();
            Assert.IsTrue(direct != null && onCamera != null);
            Assert.IsNull(direct.transform.parent);
            Assert.IsNull(onCamera.transform.parent);
            Assert.Less(Vector3.Distance(place, onCamera.transform.position), 0.001f);
            Assert.AreEqual(0, TsumugiPhotoStudio.FindRoots().Count);
        }

        [Test]
        public void 削除は取り消せて背景も戻る()
        {
            var studio = TsumugiPhotoStudio.Create();
            NextUndoStep();
            studio.SetGradient(Color.red, Color.blue);
            NextUndoStep();
            TsumugiPhotoStudio.RemoveAll();
            Undo.PerformUndo();
            studio = TsumugiPhotoStudio.Find();
            Assert.IsNotNull(studio);
            Assert.IsTrue(studio.IsGradient);
            AssertColor(Color.red, studio.TopColor);
            AssertColor(Color.blue, studio.BottomColor);
        }

        [Test]
        public void 作るのも一回の取り消しで元に戻る()
        {
            var ball = Ball();
            NextUndoStep();
            TsumugiPhotoStudio.Create();
            Undo.PerformUndo();
            Assert.AreEqual(0, TsumugiPhotoStudio.FindRoots().Count);
            Assert.IsTrue(ball != null);
        }

        [Test]
        public void 部品が欠けたスタジオも消して作り直せる()
        {
            var studio = TsumugiPhotoStudio.Create();
            Object.DestroyImmediate(studio.Light.gameObject);
            Assert.IsNull(TsumugiPhotoStudio.Find());
            Assert.AreEqual(1, TsumugiPhotoStudio.RemoveAll());
            Assert.IsNotNull(TsumugiPhotoStudio.Create());
            Assert.AreEqual(1, TsumugiPhotoStudio.FindRoots().Count);
        }

        // ---- 背景 ----

        [Test]
        public void 単色の背景が選んだ色で写る()
        {
            var studio = TsumugiPhotoStudio.Create();
            foreach (var p in TsumugiPhotoBackdropPreset.Basics.Concat(TsumugiPhotoBackdropPreset.Pastels).Where(p => !p.Gradient))
            {
                studio.SetBackdrop(p);
                Assert.IsTrue(studio.Matches(p), p.Label);
                var shot = Shot(studio);
                AssertColor(p.Top, Corner(shot));
                AssertColor(p.Top, Center(shot));
            }
        }

        [Test]
        public void グラデーションは上下の色が合い途中がなめらか()
        {
            var studio = TsumugiPhotoStudio.Create();
            var p = TsumugiPhotoBackdropPreset.TwoColors;
            studio.SetBackdrop(p);
            Assert.IsTrue(studio.Matches(p));
            foreach (float pitch in new[] { 0f, 35f }) // カメラを傾けても、画面の上下に沿う
            {
                studio.Camera.transform.localRotation = Quaternion.Euler(pitch, 180, 0);
                var shot = Shot(studio);
                AssertColor(p.Top, At(shot, W / 2, H - 1), 2);
                AssertColor(p.Bottom, At(shot, W / 2, 0), 2);
                AssertColor(Color.Lerp(p.Bottom, p.Top, 0.5f), Center(shot), 2);
                AssertColor((Color)At(shot, 0, H / 4), At(shot, W - 1, H / 4));
            }
        }

        [Test]
        public void 背景の変更を取り消してやり直せる()
        {
            var studio = TsumugiPhotoStudio.Create();
            NextUndoStep();
            studio.SetBackdrop(TsumugiPhotoBackdropPreset.TwoColors);
            NextUndoStep();
            studio.SetGradient(Color.green, Color.black);
            NextUndoStep();
            studio.SetBackdrop(TsumugiPhotoBackdropPreset.Black);
            NextUndoStep();

            Undo.PerformUndo();
            Assert.IsTrue(studio.IsGradient);
            AssertColor(Color.green, studio.TopColor);
            Undo.PerformUndo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoBackdropPreset.TwoColors));
            Undo.PerformUndo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoBackdropPreset.White));
            Undo.PerformRedo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoBackdropPreset.TwoColors));
        }

        [Test]
        public void シーンを保存して開き直しても背景とライトが残る()
        {
            var studio = TsumugiPhotoStudio.Create();
            studio.SetGradient(Color.red, Color.blue);
            studio.SetLight(TsumugiPhotoLightPreset.Back);
            var before = Shot(studio);
            TsumugiPhotoFiles.EnsureFolder();
            string path = Temp + "/scene.unity";
            Assert.IsTrue(EditorSceneManager.SaveScene(studio.Root.gameObject.scene, path));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorSceneManager.OpenScene(path);
            studio = TsumugiPhotoStudio.Find();
            Assert.IsNotNull(studio);
            Assert.IsTrue(studio.Matches(TsumugiPhotoLightPreset.Back));
            Assert.LessOrEqual(MaxDiff(before, Shot(studio)), 1);
        }

        // ---- ライト ----

        [Test]
        public void ライトの4種類がそれぞれ違う写りになる()
        {
            Ball();
            var studio = TsumugiPhotoStudio.Create();
            var shots = TsumugiPhotoLightPreset.All.Select(p =>
            {
                studio.SetLight(p);
                Assert.IsTrue(studio.Matches(p), p.Label);
                Assert.AreEqual(1, TsumugiPhotoLightPreset.All.Count(studio.Matches));
                return Shot(studio);
            }).ToList();
            for (int i = 0; i < shots.Count; i++)
                for (int j = i + 1; j < shots.Count; j++)
                    Assert.Greater(MaxDiff(shots[i], shots[j]), 20, $"{i} と {j}");
            // 正面は、逆光より真ん中が明るい
            Assert.Greater(Center(shots[0]).g, Center(shots[2]).g + 20);
        }

        [Test]
        public void ライトの変更を取り消してやり直せる()
        {
            var studio = TsumugiPhotoStudio.Create();
            NextUndoStep();
            studio.SetLight(TsumugiPhotoLightPreset.Back);
            NextUndoStep();
            studio.SetLight(TsumugiPhotoLightPreset.SoftShadow);
            NextUndoStep();
            Undo.PerformUndo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoLightPreset.Back));
            Undo.PerformUndo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoLightPreset.Front));
            Undo.PerformRedo();
            Assert.IsTrue(studio.Matches(TsumugiPhotoLightPreset.Back));
        }

        [Test]
        public void シーンのライトと環境光とフォグは写真に影響せず元の設定も変わらない()
        {
            Ball();
            var studio = TsumugiPhotoStudio.Create();
            var plain = Shot(studio);

            var sun = Sun(Color.red);
            var off = Sun(Color.green);
            off.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.red;
            RenderSettings.ambientEquatorColor = Color.green;
            RenderSettings.ambientGroundColor = Color.blue;
            RenderSettings.ambientIntensity = 0.7f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.magenta;
            RenderSettings.fogDensity = 0.5f;
            var probe = RenderSettings.ambientProbe;

            Assert.LessOrEqual(MaxDiff(plain, Shot(studio)), 1);
            Shot(studio, true);

            Assert.IsTrue(sun.enabled);
            Assert.IsFalse(off.enabled);
            Assert.IsFalse(studio.Light.enabled);
            Assert.IsFalse(studio.Ambient.enabled);
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Assert.AreEqual(Color.red, RenderSettings.ambientSkyColor);
            Assert.AreEqual(Color.green, RenderSettings.ambientEquatorColor);
            Assert.AreEqual(Color.blue, RenderSettings.ambientGroundColor);
            Assert.AreEqual(0.7f, RenderSettings.ambientIntensity);
            Assert.AreEqual(probe, RenderSettings.ambientProbe);
            Assert.IsTrue(RenderSettings.fog);
        }

        [Test]
        public void ライトと環境光を足した明るさはどの種類も白く飛ばない範囲()
        {
            // 光の向きを見ずに足すだけのシェーダー（Quest 用の Toon Lit など）での明るさ。Linear のプロジェクトでの値
            foreach (var p in TsumugiPhotoLightPreset.All)
                Assert.LessOrEqual(Mathf.GammaToLinearSpace(p.Intensity) + Mathf.GammaToLinearSpace(p.Ambient), 1.05f, p.Label);
        }

        [Test]
        public void ベイクしたライトプローブの色は写真に残らず元の設定も変わらない()
        {
            // 赤い光をベイクしたプローブ。目印のまわりを囲んでいる
            var probes = AssetDatabase.FindAssets("TsumugiPhotoTestProbes")
                .Select(g => AssetDatabase.LoadAssetAtPath<LightProbes>(AssetDatabase.GUIDToAssetPath(g))).First(p => p != null);
            Ball();
            var studio = TsumugiPhotoStudio.Create();
            var plain = Shot(studio);
            var other = new GameObject("other").AddComponent<Camera>();
            other.CopyFrom(studio.Camera);
            var before = LightmapSettings.lightProbes;
            try
            {
                LightmapSettings.lightProbes = probes;
                Assert.LessOrEqual(MaxDiff(plain, Shot(studio)), 1);
                Shot(studio, true);
                Assert.AreSame(probes, LightmapSettings.lightProbes);

                // このプローブが効くことの確認。撮影用ではないカメラでは、球が赤く写る
                var t = TsumugiPhotoCapture.Render(other, W, H, false);
                var c = Center(t.GetPixels32());
                Object.DestroyImmediate(t);
                Assert.Greater(c.r, c.g + 50);
            }
            finally
            {
                LightmapSettings.lightProbes = before;
            }
        }

        [Test]
        public void ほかのカメラの写りはスタジオがあっても変わらない()
        {
            Ball();
            Sun(Color.white);
            var other = new GameObject("other").AddComponent<Camera>();
            other.transform.SetPositionAndRotation(new Vector3(0, 0.72f, 3), Quaternion.Euler(0, 180, 0));
            other.clearFlags = CameraClearFlags.SolidColor;
            Color32[] Other()
            {
                var t = TsumugiPhotoCapture.Render(other, W, H, false);
                var p = t.GetPixels32();
                Object.DestroyImmediate(t);
                return p;
            }
            var before = Other();
            var studio = TsumugiPhotoStudio.Create();
            Assert.AreEqual(0, MaxDiff(before, Other()));
            Shot(studio);
            Assert.AreEqual(0, MaxDiff(before, Other()));
        }

        [Test]
        public void 撮ってもシーンは変更ありにならずファイルの中身も同じ()
        {
            Ball();
            Sun(Color.red);
            var studio = TsumugiPhotoStudio.Create();
            TsumugiPhotoFiles.EnsureFolder();
            string path = Temp + "/scene.unity";
            var scene = studio.Root.gameObject.scene;
            EditorSceneManager.SaveScene(scene, path);
            string before = File.ReadAllText(path);
            Shot(studio);
            Shot(studio, true);
            Assert.IsFalse(scene.isDirty);
            EditorSceneManager.SaveScene(scene, path);
            Assert.AreEqual(before, File.ReadAllText(path));
        }

        // ---- カメラ ----

        [Test]
        public void 最初の3枠は保存しなくても使え自由枠は空き()
        {
            var studio = TsumugiPhotoStudio.Create();
            var slots = TsumugiPhotoCameraSlots.Load();
            float last = float.MaxValue;
            foreach (var id in new[] { TsumugiPhotoCameraSlots.FullBody, TsumugiPhotoCameraSlots.BustUp, TsumugiPhotoCameraSlots.Face })
            {
                Assert.IsTrue(slots.Recall(studio, id));
                Assert.IsFalse(slots.IsSaved(id));
                Assert.Greater(studio.CameraPosition.z, 0, "アバターの正面側");
                Assert.Less(studio.CameraPosition.z, last, "だんだん近づく");
                last = studio.CameraPosition.z;
            }
            Assert.IsFalse(slots.Recall(studio, "free1"));
        }

        [Test]
        public void すべての枠でカメラの位置を保存して戻せる()
        {
            var studio = TsumugiPhotoStudio.Create();
            var slots = TsumugiPhotoCameraSlots.Load();
            var all = TsumugiPhotoCameraSlots.All;
            for (int i = 0; i < all.Length; i++)
            {
                studio.SetCamera(new Vector3(i, 1 + i * 0.1f, 2), Quaternion.Euler(i * 5, 170 + i, i), 20 + i);
                slots.Store(studio, all[i].id);
            }
            slots = TsumugiPhotoCameraSlots.Load(); // ファイルから読み直す
            for (int i = 0; i < all.Length; i++)
            {
                Assert.IsTrue(slots.IsSaved(all[i].id));
                Assert.IsTrue(slots.Recall(studio, all[i].id));
                Assert.Less(Vector3.Distance(new Vector3(i, 1 + i * 0.1f, 2), studio.Camera.transform.position), 0.001f);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(i * 5, 170 + i, i), studio.Camera.transform.rotation), 0.1f);
                Assert.AreEqual(20 + i, studio.Camera.fieldOfView, 0.001f);
            }
            Assert.IsTrue(TsumugiPhotoCameraSlots.FilePath.StartsWith(Temp));
        }

        [Test]
        public void 目印を動かすとカメラの位置もついてくる()
        {
            var studio = TsumugiPhotoStudio.Create();
            var slots = TsumugiPhotoCameraSlots.Load();
            studio.SetCamera(new Vector3(0, 1, 2), Quaternion.Euler(0, 180, 0), 30);
            slots.Store(studio, "free1");
            studio.Root.SetPositionAndRotation(new Vector3(5, 0, 5), Quaternion.Euler(0, 90, 0));
            slots.Recall(studio, "free1");
            Assert.Less(Vector3.Distance(new Vector3(7, 1, 5), studio.Camera.transform.position), 0.001f);
            Assert.Less(Vector3.Distance(Vector3.left, studio.Camera.transform.forward), 0.001f);
        }

        [Test]
        public void カメラの移動を取り消せる()
        {
            var studio = TsumugiPhotoStudio.Create();
            var before = studio.Camera.transform.position;
            NextUndoStep();
            TsumugiPhotoCameraSlots.Load().Recall(studio, TsumugiPhotoCameraSlots.Face);
            NextUndoStep();
            Undo.PerformUndo();
            Assert.Less(Vector3.Distance(before, studio.Camera.transform.position), 0.0001f);
        }

        [TestCase("{ こわれたファイル")]
        [TestCase("{\"version\":1,\"slots\":[{\"id\":\"full\"}]}")]
        public void 読めないカメラ位置のファイルはよけて初期値に戻す(string content)
        {
            TsumugiPhotoFiles.EnsureFolder();
            File.WriteAllText(TsumugiPhotoCameraSlots.FilePath, content);
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[tsumugi-tool Photo\] "));
            Assert.AreEqual(0, TsumugiPhotoCameraSlots.Load().slots.Count);
            Assert.AreEqual(content, File.ReadAllText(Temp + "/TsumugiPhoto_CameraSlots_broken.json"));
        }

        // ---- 書き出し ----

        [Test]
        public void PNGが指定の大きさで保存され前の写真を上書きしない()
        {
            Ball();
            var studio = TsumugiPhotoStudio.Create();
            var paths = Enumerable.Range(0, 3).Select(_ => TsumugiPhotoCapture.Shoot(studio, new Vector2Int(123, 77), false)).ToList();
            Assert.AreEqual(3, paths.Distinct().Count());
            foreach (var path in paths)
            {
                StringAssert.StartsWith(Temp + "/TsumugiPhoto_", path);
                var t = new Texture2D(1, 1);
                Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)));
                Assert.AreEqual(123, t.width);
                Assert.AreEqual(77, t.height);
                Assert.IsTrue(t.GetPixels32().All(c => c.a == 255), "透過しない写真に、透けた場所はない");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void 透過では背景だけが透けて物の色は変わらない()
        {
            Ball(new Color(0.8f, 0.3f, 0.4f));
            var studio = TsumugiPhotoStudio.Create();
            studio.SetBackdrop(TsumugiPhotoBackdropPreset.TwoColors);
            var opaque = Shot(studio);
            string path = TsumugiPhotoCapture.Shoot(studio, new Vector2Int(W, H), true);
            var t = new Texture2D(1, 1);
            t.LoadImage(File.ReadAllBytes(path));
            var clear = t.GetPixels32();
            Object.DestroyImmediate(t);

            Assert.AreEqual(0, Corner(clear).a);
            Assert.AreEqual(255, Center(clear).a);
            Assert.LessOrEqual(Diff(Center(opaque), Center(clear)), 1);
            Assert.IsTrue(clear.Any(c => c.a > 0 && c.a < 255), "ふちはなめらか");
            Assert.IsTrue(studio.Matches(TsumugiPhotoBackdropPreset.TwoColors), "背景の設定は元のまま");
        }

        [Test]
        public void 透過の写真を白と黒に重ねるとその背景で撮ったのと同じになる()
        {
            Ball(new Color(0.8f, 0.3f, 0.4f, 0.5f), true); // 半透明の物とふちの両方を確かめる
            var studio = TsumugiPhotoStudio.Create();
            var clear = Shot(studio, true);
            int a = Center(clear).a;
            Assert.That(a, Is.InRange(40, 235), "半透明の物は半透明のまま");
            foreach (var (preset, back) in new[] { (TsumugiPhotoBackdropPreset.Black, 0), (TsumugiPhotoBackdropPreset.White, 255) })
            {
                studio.SetBackdrop(preset);
                var real = Shot(studio);
                byte Over(byte v, byte alpha) => (byte)Mathf.RoundToInt((v * alpha + back * (255 - alpha)) / 255f);
                var laid = clear.Select(c => new Color32(Over(c.r, c.a), Over(c.g, c.a), Over(c.b, c.a), 255)).ToArray();
                // Linear のプロジェクトでは、半透明の透け方が赤・緑・青で違って見えるため、少し差が残る（この色では計算上 19 くらい）
                int limit = QualitySettings.activeColorSpace == ColorSpace.Linear ? 22 : 2;
                Assert.LessOrEqual(MaxDiff(real, laid), limit, preset.Label);
            }
        }

        [Test]
        public void 透過の計算が端の値でも崩れない()
        {
            Assert.AreEqual(new Color32(0, 0, 0, 0), TsumugiPhotoCapture.Unmix(new Color32(0, 0, 0, 255), new Color32(255, 255, 255, 255)));
            Assert.AreEqual(new Color32(10, 200, 30, 255), TsumugiPhotoCapture.Unmix(new Color32(10, 200, 30, 0), new Color32(10, 200, 30, 0)));
            var half = TsumugiPhotoCapture.Unmix(new Color32(100, 50, 0, 0), new Color32(227, 177, 127, 0));
            Assert.AreEqual(128, half.a);
            Assert.LessOrEqual(Diff(new Color32(199, 100, 0, 0), half), 1);
        }

        [Test]
        public void Gameビューの解像度を読める()
        {
            var size = TsumugiPhotoCapture.GameViewSize();
            Assert.Greater(size.x, 0);
            Assert.Greater(size.y, 0);
        }
    }
}
