// つむぎ撮影: 撮影用オブジェクト（カメラ・ライト）を作る、変える、片づける。
// 専用の親オブジェクトの下だけを使い、シーンにもとからあるものは変えない。
// 背景やライトの今の状態は、撮影用オブジェクト自身が持つ。そのため Ctrl+Z やシーンの読み直しのあとも、画面とずれない。
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[assembly: InternalsVisibleTo("TsumugiPhoto.Tests")]

namespace TsumugiPhoto
{
    internal sealed class TsumugiPhotoStudio
    {
        public const string RootName = "TsumugiPhoto_Studio";
        public const string CameraName = "TsumugiPhoto_Camera";
        public const string LightName = "TsumugiPhoto_Light";
        public const string AmbientName = "TsumugiPhoto_Ambient";
        public const string BackdropShaderName = "Hidden/TsumugiPhoto/Background";

        internal static readonly int TopColorId = Shader.PropertyToID("_TopColor");
        internal static readonly int BottomColorId = Shader.PropertyToID("_BottomColor");

        public readonly Transform Root;
        public readonly Camera Camera;
        /// <summary>撮影のときだけ点けるライト。ふだんは消してあり、Sceneビューの見え方に影響しない。</summary>
        public readonly Light Light;
        /// <summary>まわりの光の色と明るさを入れておく場所。点けることはなく、撮影のときに環境光として使う。</summary>
        public readonly Light Ambient;

        TsumugiPhotoStudio(Transform root, Camera camera, Light light, Light ambient)
        {
            Root = root;
            Camera = camera;
            Light = light;
            Ambient = ambient;
        }

        public bool IsAlive => Root != null && Camera != null && Light != null && Ambient != null;

        // ---- 探す ----

        /// <summary>開いているシーンにある撮影スタジオの親オブジェクト。消えかけのものも含む。</summary>
        public static List<Transform> FindRoots() =>
            Object.FindObjectsOfType<Transform>(true).Where(t => t.name == RootName).ToList();

        /// <summary>使える撮影スタジオ。ない、または部品が欠けているときは null。</summary>
        public static TsumugiPhotoStudio Find() => FindRoots().Select(FromRoot).FirstOrDefault(s => s != null);

        public static TsumugiPhotoStudio FromRoot(Transform root)
        {
            if (root == null || root.name != RootName) return null;
            var camera = Part<Camera>(root, CameraName);
            var light = Part<Light>(root, LightName);
            var ambient = Part<Light>(root, AmbientName);
            return camera != null && light != null && ambient != null ? new TsumugiPhotoStudio(root, camera, light, ambient) : null;
        }

        static T Part<T>(Transform root, string name) where T : Component
        {
            var t = root.Find(name);
            return t != null ? t.GetComponent<T>() : null;
        }

        // ---- 作る・片づける ----

        /// <summary>撮影スタジオを作る。もうあるときは、それを返す。</summary>
        public static TsumugiPhotoStudio Create()
        {
            var existing = Find();
            if (existing != null) return existing;
            if (Shader.Find(BackdropShaderName) == null)
            {
                Debug.LogError(TsumugiPhotoFiles.LogPrefix + "背景のシェーダーが見つかりません。Assets/TsumugiPhoto を消して、入れ直してください。");
                return null;
            }

            const string undoName = "撮影スタジオを作る";
            // EditorOnly: シーンに残したままでも、アップロードやビルドには入らない
            var root = new GameObject(RootName) { tag = "EditorOnly" };

            var camera = Child(root, CameraName).AddComponent<Camera>();
            camera.depth = 100; // シーンのほかのカメラより手前に出し、Gameビューで写りを確認できるようにする
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 100;
            camera.allowHDR = false;
            var backdrop = NewBackdrop();
            camera.gameObject.AddComponent<Skybox>().material = backdrop;

            var light = Child(root, LightName).AddComponent<Light>();
            light.type = LightType.Directional;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.Soft;
            light.enabled = false;

            var ambient = Child(root, AmbientName).AddComponent<Light>();
            ambient.type = LightType.Directional;
            ambient.lightmapBakeType = LightmapBakeType.Realtime;
            ambient.enabled = false;

            Undo.RegisterCreatedObjectUndo(root, undoName);
            Undo.RegisterCreatedObjectUndo(backdrop, undoName);

            var studio = new TsumugiPhotoStudio(root.transform, camera, light, ambient);
            studio.SetBackdrop(TsumugiPhotoBackdropPreset.White);
            studio.SetLight(TsumugiPhotoLightPreset.Front);
            TsumugiPhotoCameraSlots.Load().Recall(studio, TsumugiPhotoCameraSlots.FullBody);
            Undo.SetCurrentGroupName(undoName);
            return studio;
        }

        static GameObject Child(GameObject root, string name)
        {
            var g = new GameObject(name) { tag = "EditorOnly" };
            g.transform.SetParent(root.transform, false);
            return g;
        }

        static Material NewBackdrop() => new Material(Shader.Find(BackdropShaderName)) { name = "TsumugiPhoto_Background" };

        /// <summary>
        /// 開いているシーンの撮影用オブジェクトをすべて消す。Ctrl+Z で戻せる。
        /// 撮影スタジオの下にアバターなどを入れていた場合は、消さずに外へ出す。
        /// </summary>
        /// <returns>消した撮影スタジオの数。</returns>
        public static int RemoveAll()
        {
            const string undoName = "撮影用オブジェクトを削除";
            var roots = FindRoots();
            foreach (var root in roots)
            {
                if (root == null) continue; // 入れ子になっていて、もう消えている
                var ours = new HashSet<Transform> { root };
                foreach (var name in new[] { CameraName, LightName, AmbientName })
                {
                    var t = root.Find(name);
                    if (t != null) ours.Add(t);
                }
                var guests = ours.SelectMany(t => t.Cast<Transform>()).Where(t => !ours.Contains(t) && t.name != RootName).ToList();
                foreach (var guest in guests) Undo.SetTransformParent(guest, root.parent, undoName);

                var camera = Part<Camera>(root, CameraName);
                var skybox = camera != null ? camera.GetComponent<Skybox>() : null;
                var backdrop = skybox != null ? skybox.material : null;
                Undo.DestroyObjectImmediate(root.gameObject);
                // シーンの中だけにあるマテリアルなので、一緒に消す。ファイルになっているものには触らない
                if (backdrop != null && !EditorUtility.IsPersistent(backdrop)) Undo.DestroyObjectImmediate(backdrop);
            }
            Undo.SetCurrentGroupName(undoName);
            return roots.Count;
        }

        // ---- 背景 ----

        public bool IsGradient => Camera.clearFlags == CameraClearFlags.Skybox;

        Material Backdrop
        {
            get
            {
                var skybox = Camera.GetComponent<Skybox>();
                return skybox != null ? skybox.material : null;
            }
        }

        /// <summary>画面の上の色。単色のときは全体の色。</summary>
        public Color TopColor => IsGradient && Backdrop != null ? Backdrop.GetColor(TopColorId) : Camera.backgroundColor;
        public Color BottomColor => IsGradient && Backdrop != null ? Backdrop.GetColor(BottomColorId) : Camera.backgroundColor;

        public void SetBackdrop(TsumugiPhotoBackdropPreset p)
        {
            if (p.Gradient) SetGradient(p.Top, p.Bottom);
            else SetSolid(p.Top);
        }

        public bool Matches(TsumugiPhotoBackdropPreset p) =>
            IsGradient == p.Gradient && Same(TopColor, p.Top) && Same(BottomColor, p.Bottom);

        public void SetSolid(Color c)
        {
            Undo.RecordObject(Camera, "背景を変える");
            c.a = 1;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = c;
            Changed(Camera);
        }

        public void SetGradient(Color top, Color bottom)
        {
            const string undoName = "背景を変える";
            var skybox = Camera.GetComponent<Skybox>();
            if (skybox == null) skybox = Undo.AddComponent<Skybox>(Camera.gameObject);
            var material = skybox.material;
            if (material == null)
            {
                material = NewBackdrop();
                Undo.RegisterCreatedObjectUndo(material, undoName);
                Undo.RecordObject(skybox, undoName);
                skybox.material = material;
            }
            Undo.RecordObjects(new Object[] { Camera, material }, undoName);
            top.a = bottom.a = 1;
            Camera.clearFlags = CameraClearFlags.Skybox;
            material.SetColor(TopColorId, top);
            material.SetColor(BottomColorId, bottom);
            Changed(Camera);
        }

        static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;

        // ---- ライト ----

        public void SetLight(TsumugiPhotoLightPreset p)
        {
            Undo.RecordObjects(new Object[] { Light, Light.transform, Ambient }, "ライトを変える");
            Light.transform.localRotation = Quaternion.Euler(p.Angles);
            Light.color = Color.white;
            Light.intensity = p.Intensity;
            Light.shadowStrength = p.ShadowStrength;
            Ambient.color = Color.white;
            Ambient.intensity = p.Ambient;
            Changed(Light);
        }

        public bool Matches(TsumugiPhotoLightPreset p) =>
            Quaternion.Angle(Light.transform.localRotation, Quaternion.Euler(p.Angles)) < 0.1f
            && Mathf.Approximately(Light.intensity, p.Intensity)
            && Mathf.Approximately(Light.shadowStrength, p.ShadowStrength)
            && Mathf.Approximately(Ambient.intensity, p.Ambient)
            && Same(Light.color, Color.white) && Same(Ambient.color, Color.white);

        // ---- カメラ ----

        /// <summary>カメラの位置を、目印からの位置で入れる。</summary>
        public void SetCamera(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            Undo.RecordObjects(new Object[] { Camera, Camera.transform }, "カメラの位置を変える");
            Camera.transform.SetPositionAndRotation(Root.position + Root.rotation * position, Root.rotation * rotation);
            Camera.fieldOfView = fieldOfView;
            Changed(Camera);
        }

        public Vector3 CameraPosition => Quaternion.Inverse(Root.rotation) * (Camera.transform.position - Root.position);
        public Quaternion CameraRotation => Quaternion.Inverse(Root.rotation) * Camera.transform.rotation;

        /// <summary>カメラを、Sceneビューで今見ている視点に合わせる。</summary>
        public void MatchSceneView(SceneView view)
        {
            var eye = view.camera.transform;
            var position = eye.position;
            float fov = view.camera.fieldOfView;
            if (view.camera.orthographic)
            {
                // 遠近のない表示では目の位置に意味がないので、同じ大きさに見える距離まで下げる
                fov = TsumugiPhotoCameraSlots.DefaultFieldOfView;
                position = view.pivot - eye.forward * (view.camera.orthographicSize / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
            }
            var inverse = Quaternion.Inverse(Root.rotation);
            SetCamera(inverse * (position - Root.position), inverse * eye.rotation, fov);
        }

        static void Changed(Component c)
        {
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        }
    }
}
