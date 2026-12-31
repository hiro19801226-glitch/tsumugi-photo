// つむぎ撮影: 改変した姿を、Unity の中で綺麗に撮るための画面。
// エディタ専用。アバターには何も付けない。
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TsumugiPhoto
{
    public class TsumugiPhotoWindow : EditorWindow
    {
        const float MarkerRadius = 0.3f;
        static readonly Color MarkerColor = new Color(0.95f, 0.45f, 0.6f);

        [SerializeField] bool _transparent;
        [SerializeField] string _lastPhoto;
        [SerializeField] Vector2 _scroll;
        TsumugiPhotoStudio _studio;
        bool _broken;
        TsumugiPhotoCameraSlots _slots;

        [MenuItem("Tools/つむぎ撮影/撮影スタジオ", false, 0)]
        public static void Open()
        {
            var w = GetWindow<TsumugiPhotoWindow>("つむぎ撮影");
            w.minSize = new Vector2(340, 420);
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += DrawMarker;
            EditorApplication.hierarchyChanged += Refresh;
            EditorApplication.projectChanged += ReloadSlots;
            Undo.undoRedoPerformed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawMarker;
            EditorApplication.hierarchyChanged -= Refresh;
            EditorApplication.projectChanged -= ReloadSlots;
            Undo.undoRedoPerformed -= Refresh;
        }

        void Refresh()
        {
            _studio = TsumugiPhotoStudio.Find();
            _broken = _studio == null && TsumugiPhotoStudio.FindRoots().Count > 0;
            Repaint();
        }

        void ReloadSlots()
        {
            _slots = null;
            Repaint();
        }

        /// <summary>この画面で何かを変えたあと、GameビューとSceneビューにすぐ出す。</summary>
        static void ShowChange() => UnityEditorInternal.InternalEditorUtility.RepaintAllViews();

        void OnGUI()
        {
            if (_studio != null && !_studio.IsAlive) Refresh();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_studio == null) DrawStart();
            else
            {
                DrawPlace();
                DrawBackdrop();
                DrawLight();
                DrawCamera();
                DrawShoot();
                DrawCleanUp();
            }
            EditorGUILayout.EndScrollView();
        }

        static void Heading(string text)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        void DrawStart()
        {
            EditorGUILayout.Space(8);
            if (_broken)
            {
                EditorGUILayout.HelpBox("撮影スタジオの部品が欠けています。作り直してください。", MessageType.Warning);
                if (GUILayout.Button("撮影スタジオを作り直す", GUILayout.Height(32)))
                {
                    TsumugiPhotoStudio.RemoveAll();
                    CreateStudio();
                }
                return;
            }
            EditorGUILayout.HelpBox("今開いているシーンに、撮影用のカメラとライトを置きます。シーンにもとからあるものは変えません。使い終わったら、まとめて消せます。", MessageType.Info);
            if (GUILayout.Button("撮影スタジオを作る", GUILayout.Height(32))) CreateStudio();
        }

        void CreateStudio()
        {
            TsumugiPhotoStudio.Create();
            Refresh();
            ShowChange();
            GUIUtility.ExitGUI();
        }

        void DrawPlace()
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox("アバターを、Sceneビューのピンクの丸の上に、矢印の向きを正面にして置いてください。写りはGameビューで確認できます。", MessageType.Info);
        }

        // ---- 背景 ----

        void DrawBackdrop()
        {
            Heading("1. 背景");
            var basics = TsumugiPhotoBackdropPreset.Basics;
            using (new EditorGUILayout.HorizontalScope())
                foreach (var p in basics) BackdropButton(p);
            EditorGUILayout.LabelField("パステル", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
                foreach (var p in TsumugiPhotoBackdropPreset.Pastels) BackdropButton(p);

            EditorGUI.BeginChangeCheck();
            if (_studio.IsGradient)
            {
                var top = EditorGUILayout.ColorField(new GUIContent("上の色"), _studio.TopColor, true, false, false);
                var bottom = EditorGUILayout.ColorField(new GUIContent("下の色"), _studio.BottomColor, true, false, false);
                if (EditorGUI.EndChangeCheck()) { _studio.SetGradient(top, bottom); ShowChange(); }
            }
            else
            {
                var color = EditorGUILayout.ColorField(new GUIContent("背景の色"), _studio.TopColor, true, false, false);
                if (EditorGUI.EndChangeCheck()) { _studio.SetSolid(color); ShowChange(); }
            }
        }

        void BackdropButton(TsumugiPhotoBackdropPreset p)
        {
            if (!PresetButton(p.Label, _studio.Matches(p))) return;
            _studio.SetBackdrop(p);
            ShowChange();
        }

        /// <summary>選ばれているものが、へこんで見えるボタン。押された瞬間だけ true。</summary>
        static bool PresetButton(string label, bool selected) =>
            GUILayout.Toggle(selected, label, EditorStyles.miniButton, GUILayout.MinWidth(20), GUILayout.Height(22)) != selected;

        // ---- ライト ----

        void DrawLight()
        {
            Heading("2. ライト");
            using (new EditorGUILayout.HorizontalScope())
                foreach (var p in TsumugiPhotoLightPreset.All)
                {
                    if (!PresetButton(p.Label, _studio.Matches(p))) continue;
                    _studio.SetLight(p);
                    ShowChange();
                }
            EditorGUILayout.LabelField("写真には、このライトだけが当たります（シーンのライトは写真に影響しません）。", EditorStyles.wordWrappedMiniLabel);
        }

        // ---- カメラ ----

        void DrawCamera()
        {
            Heading("3. カメラ");
            if (_slots == null) _slots = TsumugiPhotoCameraSlots.Load();
            foreach (var (id, label) in TsumugiPhotoCameraSlots.All)
            {
                bool saved = _slots.IsSaved(id);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!_slots.CanRecall(id)))
                        if (GUILayout.Button(label, GUILayout.Width(110)))
                        {
                            _slots.Recall(_studio, id);
                            ShowChange();
                        }
                    EditorGUILayout.LabelField(saved ? "保存した位置" : _slots.CanRecall(id) ? "身長に合わせる" : "空き", EditorStyles.miniLabel, GUILayout.MinWidth(40));
                    if (GUILayout.Button("今の位置を保存", GUILayout.Width(110))) StoreSlot(id, label, saved);
                }
            }

            EditorGUILayout.LabelField("「身長に合わせる」は、目印の上のアバターに合わせた位置です。", EditorStyles.wordWrappedMiniLabel);
            var view = SceneView.lastActiveSceneView;
            using (new EditorGUI.DisabledScope(view == null))
                if (GUILayout.Button("カメラをSceneビューの視点に合わせる"))
                {
                    _studio.MatchSceneView(view);
                    ShowChange();
                }
        }

        void StoreSlot(string id, string label, bool saved)
        {
            if (saved && !EditorUtility.DisplayDialog("つむぎ撮影", $"「{label}」に保存した位置を、今の位置に替えますか？", "替える", "やめる")) return;
            try
            {
                _slots.Store(_studio, id);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Fail("カメラの位置を保存できませんでした。", e);
            }
            GUIUtility.ExitGUI();
        }

        // ---- 撮影 ----

        void DrawShoot()
        {
            Heading("4. 撮影");
            var size = TsumugiPhotoCapture.GameViewSize();
            EditorGUILayout.LabelField("写真の大きさ", $"{size.x} × {size.y}");
            EditorGUILayout.LabelField("Gameビューと同じ大きさです。Gameビューの左上のメニューで変えられます。", EditorStyles.wordWrappedMiniLabel);
            _transparent = EditorGUILayout.ToggleLeft("背景を透過する", _transparent);
            if (GUILayout.Button("撮影する（PNG）", GUILayout.Height(36))) Shoot(size);
            if (!string.IsNullOrEmpty(_lastPhoto)) EditorGUILayout.LabelField("保存しました: " + _lastPhoto, EditorStyles.wordWrappedMiniLabel);
        }

        void Shoot(Vector2Int size)
        {
            try
            {
                _lastPhoto = TsumugiPhotoCapture.Shoot(_studio, size, _transparent);
                Debug.Log(TsumugiPhotoFiles.LogPrefix + "写真を保存しました: " + _lastPhoto);
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(_lastPhoto));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Fail("写真を保存できませんでした。", e);
            }
            GUIUtility.ExitGUI();
        }

        static void Fail(string message, Exception e)
        {
            Debug.LogError(TsumugiPhotoFiles.LogPrefix + message + e.Message);
            EditorUtility.DisplayDialog("つむぎ撮影", message + "ディスクの空きや、フォルダに書き込めるかを確かめてください。", "OK");
        }

        // ---- 片づけ ----

        void DrawCleanUp()
        {
            Heading("5. 片づけ");
            if (GUILayout.Button("撮影用オブジェクトをまとめて削除"))
            {
                TsumugiPhotoStudio.RemoveAll();
                Refresh();
                ShowChange();
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.LabelField("撮った写真と、保存したカメラ位置は消えません。", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(8);
        }

        // ---- 目印 ----

        /// <summary>アバターを置く位置の目印。Sceneビューだけに描くので、写真には写らない。</summary>
        void DrawMarker(SceneView view)
        {
            if (_studio == null || !_studio.IsAlive || Event.current.type != EventType.Repaint) return;
            var previous = Handles.color;
            Handles.color = MarkerColor;
            var center = _studio.Root.position;
            var up = _studio.Root.up;
            var front = _studio.Root.forward;
            Handles.DrawWireDisc(center, up, MarkerRadius, 3);
            Handles.DrawLine(center - _studio.Root.right * 0.05f, center + _studio.Root.right * 0.05f, 2);
            Handles.ArrowHandleCap(0, center, Quaternion.LookRotation(front, up), MarkerRadius * 1.8f, EventType.Repaint);
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = MarkerColor } };
            Handles.Label(center + front * MarkerRadius * 2.2f, "アバターの位置（矢印が正面）", style);
            Handles.color = previous;
        }
    }
}
