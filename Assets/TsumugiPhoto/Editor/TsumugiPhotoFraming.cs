// つむぎ撮影: 全身・バストアップ・顔アップの初期値を、目印の上にいるアバターの身長に合わせる。
// アバターの頭の骨と、頭のてっぺんの高さを読むだけで、アバターは変えない。
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TsumugiPhoto
{
    /// <summary>構図を決めるための、アバターの寸法。位置はすべて、目印からの相対。</summary>
    internal readonly struct TsumugiPhotoBody
    {
        /// <summary>目印からこの距離（m）より離れているアバターは、撮る相手とみなさない。</summary>
        const float MaxDistance = 1;

        public readonly Vector3 Feet;
        /// <summary>頭の骨の位置。あごの高さに近い。</summary>
        public readonly Vector3 Head;
        /// <summary>頭のてっぺんの高さ。帽子や髪も含む。</summary>
        public readonly float Top;

        public TsumugiPhotoBody(Vector3 feet, Vector3 head, float top)
        {
            Feet = feet;
            Head = head;
            // 頭の上に浮いた輪や長い耳があっても、引きすぎない。頭のメッシュが見つからなくても、寄りすぎない
            float neck = head.y - feet.y;
            Top = head.y + Mathf.Clamp(top - head.y, neck * 0.12f, neck * 0.42f);
        }

        /// <summary>アバターが見つからないときに使う、身長 1.4m くらいの体。</summary>
        public static readonly TsumugiPhotoBody Default = new TsumugiPhotoBody(Vector3.zero, new Vector3(0, 1.17f, 0), 1.42f);

        /// <summary>目印に一番近い、人型のアバターの寸法。いないときは Default。</summary>
        public static TsumugiPhotoBody Measure(TsumugiPhotoStudio studio)
        {
            var toStudio = Quaternion.Inverse(studio.Root.rotation);
            var origin = studio.Root.position;
            Vector3 Local(Vector3 world) => toStudio * (world - origin);

            var avatar = Object.FindObjectsOfType<Animator>()
                .Where(a => IsAvatar(a) && !IsInsideAvatar(a))
                .Select(a => (animator: a, place: Local(a.transform.position)))
                .Where(a => new Vector2(a.place.x, a.place.z).magnitude <= MaxDistance)
                .OrderBy(a => new Vector2(a.place.x, a.place.z).sqrMagnitude)
                .FirstOrDefault();
            if (avatar.animator == null) return Default;

            var head = Local(avatar.animator.GetBoneTransform(HumanBodyBones.Head).position);
            if (head.y - avatar.place.y < 0.05f) return Default; // 寝ているなど、立っていないとき
            return new TsumugiPhotoBody(avatar.place, head, TopOf(avatar.animator, head, Local));
        }

        static bool IsAvatar(Animator a) => a.isHuman && a.GetBoneTransform(HumanBodyBones.Head) != null;

        /// <summary>アバターに着せた衣装も Animator を持っていることがあるので、外側の本体だけを選ぶ。</summary>
        static bool IsInsideAvatar(Animator a) =>
            a.transform.parent != null && a.transform.parent.GetComponentsInParent<Animator>().Any(IsAvatar);

        /// <summary>頭の真上にあるメッシュの、一番高い所。上げた手や翼を拾わないように、頭の中心の近くだけを見る。</summary>
        static float TopOf(Animator avatar, Vector3 head, System.Func<Vector3, Vector3> local)
        {
            float top = head.y;
            float radius = (head.y - local(avatar.transform.position).y) * 0.12f;
            bool Near(Vector3 p) => new Vector2(p.x - head.x, p.z - head.z).magnitude <= radius;

            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                foreach (var renderer in avatar.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    if (renderer is SkinnedMeshRenderer skinned)
                    {
                        if (skinned.sharedMesh == null) continue;
                        // Renderer の bounds は実際の形より大きいことが多いので、今の形の頂点を見る
                        skinned.BakeMesh(baked, true);
                        baked.GetVertices(vertices);
                        var toWorld = skinned.transform.localToWorldMatrix;
                        foreach (var v in vertices)
                        {
                            var p = local(toWorld.MultiplyPoint3x4(v));
                            if (p.y > top && Near(p)) top = p.y;
                        }
                    }
                    else if (renderer is MeshRenderer)
                    {
                        var center = local(renderer.bounds.center);
                        if (Near(center)) top = Mathf.Max(top, center.y + renderer.bounds.extents.y);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
            return top;
        }

        // ---- 構図 ----

        /// <summary>枠の初期値。自由枠には初期値がないので null。</summary>
        public TsumugiPhotoCameraSlot Frame(string id)
        {
            float headSize = Top - Head.y;
            float height = Top - Feet.y;
            switch (id)
            {
                case TsumugiPhotoCameraSlots.FullBody:
                    return FromFront(id, Feet, Feet.y - height * 0.1f, Top + height * 0.1f);
                case TsumugiPhotoCameraSlots.BustUp:
                    return FromFront(id, FaceSurface(headSize), Head.y - (Head.y - Feet.y) * 0.24f, Top + headSize * 0.25f);
                case TsumugiPhotoCameraSlots.Face:
                    return FromFront(id, FaceSurface(headSize), Head.y - headSize * 0.25f, Top + headSize * 0.1f);
                default:
                    return null;
            }
        }

        /// <summary>顔の表面のあたり。近くから撮るときは、頭の中心ではなく顔までの距離で合わせないと、はみ出す。</summary>
        Vector3 FaceSurface(float headSize) => Head + Vector3.forward * (headSize * 0.4f);

        /// <summary>正面から、bottom から top までの高さが画面の縦にちょうど収まる位置。</summary>
        static TsumugiPhotoCameraSlot FromFront(string id, Vector3 target, float bottom, float top)
        {
            const float fov = TsumugiPhotoCameraSlots.DefaultFieldOfView;
            float distance = (top - bottom) * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return new TsumugiPhotoCameraSlot
            {
                id = id,
                position = new Vector3(target.x, (top + bottom) * 0.5f, target.z + distance),
                rotation = Quaternion.Euler(0, 180, 0),
                fieldOfView = fov,
            };
        }
    }
}
