// つむぎ撮影の自動テスト: 全身・バストアップ・顔アップを、アバターの身長に合わせる計算。
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TsumugiPhoto.Tests
{
    public class TsumugiPhotoFramingTests
    {
        const string Temp = "Assets/TsumugiPhoto_TestTemp";
        const string Full = TsumugiPhotoCameraSlots.FullBody, Bust = TsumugiPhotoCameraSlots.BustUp, Face = TsumugiPhotoCameraSlots.Face;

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

        /// <summary>骨だけの人型アバター（T ポーズ）。neck は頭の骨の高さ。</summary>
        static Animator Human(float neck, string name = "avatar")
        {
            var root = new GameObject(name);
            var bones = new Dictionary<string, Transform>();
            void Bone(HumanBodyBones id, string parent, float x, float y)
            {
                var t = new GameObject(id.ToString()).transform;
                t.SetParent(parent == null ? root.transform : bones[parent], false);
                t.position = new Vector3(x, y, 0) * neck;
                bones[id.ToString()] = t;
            }
            Bone(HumanBodyBones.Hips, null, 0, 0.62f);
            Bone(HumanBodyBones.Spine, "Hips", 0, 0.7f);
            Bone(HumanBodyBones.Head, "Spine", 0, 1);
            foreach (var (side, s) in new[] { ("Left", -1f), ("Right", 1f) })
            {
                HumanBodyBones Id(string part) => (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), side + part);
                Bone(Id("UpperArm"), "Spine", s * 0.12f, 0.92f);
                Bone(Id("LowerArm"), side + "UpperArm", s * 0.32f, 0.92f);
                Bone(Id("Hand"), side + "LowerArm", s * 0.5f, 0.92f);
                Bone(Id("UpperLeg"), "Hips", s * 0.07f, 0.6f);
                Bone(Id("LowerLeg"), side + "UpperLeg", s * 0.07f, 0.32f);
                Bone(Id("Foot"), side + "LowerLeg", s * 0.07f, 0.05f);
            }
            var description = new HumanDescription
            {
                human = bones.Keys.Select(k => new HumanBone { boneName = k, humanName = k, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = root.GetComponentsInChildren<Transform>().Select(t => new SkeletonBone
                    { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            Assert.IsTrue(avatar.isValid && avatar.isHuman, "テスト用の人型アバターが作れない");
            var animator = root.AddComponent<Animator>();
            animator.avatar = avatar;
            return animator;
        }

        /// <summary>頭の骨の上に、高さ size の頭（骨に付いたメッシュ）を足す。</summary>
        static SkinnedMeshRenderer AddHead(Animator a, float size)
        {
            var bone = a.GetBoneTransform(HumanBodyBones.Head);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var source = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(cube);
            var mesh = new Mesh
            {
                vertices = source.vertices.Select(v => new Vector3(v.x * size * 0.05f, (v.y + 0.5f) * size, v.z * size * 0.05f)).ToArray(),
                triangles = source.triangles,
                boneWeights = source.vertices.Select(_ => new BoneWeight { boneIndex0 = 0, weight0 = 1 }).ToArray(),
                bindposes = new[] { Matrix4x4.identity },
            };
            mesh.RecalculateBounds();
            var g = new GameObject("head mesh");
            g.transform.SetParent(a.transform, false);
            var r = g.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = new[] { bone };
            r.rootBone = bone;
            r.sharedMaterial = new Material(Shader.Find("Standard"));
            return r;
        }

        /// <summary>枠を使ったあと、その点が画面のどこに写るか（下が 0、上が 1）。</summary>
        static Vector3 View(TsumugiPhotoStudio s, string id, Vector3 world)
        {
            Assert.IsTrue(new TsumugiPhotoCameraSlots().Recall(s, id));
            s.Camera.aspect = 0.75f;
            return s.Camera.WorldToViewportPoint(world);
        }

        static Vector3 HeadOf(Animator a) => a.GetBoneTransform(HumanBodyBones.Head).position;

        // ---- テスト ----

        // 小柄で頭の大きいアバターから、背の高いアバターまで
        [TestCase(0.6f, 0.25f)]
        [TestCase(1.0f, 0.35f)]
        [TestCase(1.25f, 0.23f)]
        [TestCase(1.7f, 0.25f)]
        public void 身長が違っても3つの枠にきちんと収まる(float neck, float headSize)
        {
            var a = Human(neck);
            AddHead(a, headSize);
            var studio = TsumugiPhotoStudio.Create();
            var top = new Vector3(0, neck + headSize, 0);

            Assert.That(View(studio, Full, Vector3.zero).y, Is.InRange(0.04f, 0.15f), "全身: 足元");
            Assert.That(View(studio, Full, top).y, Is.InRange(0.85f, 0.96f), "全身: 頭のてっぺん");
            Assert.That(View(studio, Bust, top).y, Is.InRange(0.8f, 0.98f), "バストアップ: 頭のてっぺん");
            Assert.That(View(studio, Bust, new Vector3(0, neck * 0.8f, 0)).y, Is.InRange(0.02f, 0.25f), "バストアップ: 胸");
            Assert.That(View(studio, Face, top).y, Is.InRange(0.85f, 1f), "顔アップ: 頭のてっぺん");
            Assert.That(View(studio, Face, new Vector3(0, neck, 0)).y, Is.InRange(0.1f, 0.3f), "顔アップ: あご");
        }

        [Test]
        public void アバターの大きさを変えても合う()
        {
            var a = Human(1);
            AddHead(a, 0.3f);
            a.transform.localScale = Vector3.one * 1.5f;
            var studio = TsumugiPhotoStudio.Create();
            Assert.AreEqual(1.95f, TsumugiPhotoBody.Measure(studio).Top, 0.01f);
            Assert.That(View(studio, Face, new Vector3(0, 1.95f, 0)).y, Is.InRange(0.85f, 1f));
        }

        [Test]
        public void 目印を動かして回しても合う()
        {
            var a = Human(1);
            AddHead(a, 0.3f);
            var studio = TsumugiPhotoStudio.Create();
            var before = View(studio, Face, HeadOf(a));
            foreach (var t in new[] { a.transform, studio.Root }) t.SetPositionAndRotation(new Vector3(3, 0.5f, -4), Quaternion.Euler(0, 70, 0));
            var after = View(studio, Face, HeadOf(a));
            Assert.Less(Vector3.Distance(before, after), 0.001f);
            Assert.Greater(Vector3.Dot(studio.Camera.transform.position - HeadOf(a), a.transform.forward), 0, "アバターの正面側");
        }

        [Test]
        public void 目印から少しずれたアバターは真ん中に写る()
        {
            var a = Human(1);
            AddHead(a, 0.3f);
            a.transform.position = new Vector3(0.4f, 0, 0.3f);
            var studio = TsumugiPhotoStudio.Create();
            foreach (var id in new[] { Full, Bust, Face }) Assert.AreEqual(0.5f, View(studio, id, HeadOf(a)).x, 0.001f, id);
        }

        [Test]
        public void アバターがいないときや離れているときは決まった位置を使う()
        {
            var studio = TsumugiPhotoStudio.Create();
            Assert.AreEqual(TsumugiPhotoBody.Default, TsumugiPhotoBody.Measure(studio));
            var far = Human(0.6f);
            far.transform.position = new Vector3(3, 0, 0);
            Assert.AreEqual(TsumugiPhotoBody.Default, TsumugiPhotoBody.Measure(studio));
            var hidden = Human(0.6f);
            hidden.gameObject.SetActive(false);
            Assert.AreEqual(TsumugiPhotoBody.Default, TsumugiPhotoBody.Measure(studio));
            new GameObject("not human").AddComponent<Animator>();
            Assert.AreEqual(TsumugiPhotoBody.Default, TsumugiPhotoBody.Measure(studio));
        }

        [Test]
        public void 目印に一番近いアバターに合わせる()
        {
            Human(1.6f, "side").transform.position = new Vector3(0.8f, 0, 0);
            Human(0.8f, "center");
            Assert.AreEqual(0.8f, TsumugiPhotoBody.Measure(TsumugiPhotoStudio.Create()).Head.y, 0.001f);
        }

        [Test]
        public void 着せた衣装のAnimatorではなく本体に合わせる()
        {
            var body = Human(1);
            body.transform.position = new Vector3(0.2f, 0, 0);
            var outfit = Human(0.5f, "outfit");
            outfit.transform.SetParent(body.transform, true);
            Assert.AreEqual(1, TsumugiPhotoBody.Measure(TsumugiPhotoStudio.Create()).Head.y, 0.001f);
        }

        [Test]
        public void 頭の上に浮いた物や消してある物があっても引きすぎない()
        {
            var a = Human(1);
            AddHead(a, 0.25f);
            var hidden = AddHead(a, 0.4f);
            hidden.enabled = false;
            var studio = TsumugiPhotoStudio.Create();
            Assert.AreEqual(1.25f, TsumugiPhotoBody.Measure(studio).Top, 0.01f, "表示していない物は数えない");
            var halo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            halo.transform.localScale = Vector3.one * 0.05f;
            halo.transform.position = new Vector3(0, 2.5f, 0);
            halo.transform.SetParent(a.transform, true);
            Assert.AreEqual(1.42f, TsumugiPhotoBody.Measure(studio).Top, 0.01f);
        }

        [Test]
        public void 保存した位置は身長より優先する()
        {
            Human(0.6f);
            var studio = TsumugiPhotoStudio.Create();
            var slots = new TsumugiPhotoCameraSlots();
            var mine = new Vector3(0.1f, 1.5f, 2);
            studio.SetCamera(mine, Quaternion.Euler(0, 180, 0), 40);
            slots.Store(studio, Face);
            TsumugiPhotoCameraSlots.Load().Recall(studio, Full);
            Assert.Greater(Vector3.Distance(mine, studio.Camera.transform.position), 0.5f);
            TsumugiPhotoCameraSlots.Load().Recall(studio, Face);
            Assert.Less(Vector3.Distance(mine, studio.Camera.transform.position), 0.001f);
            Assert.AreEqual(40, studio.Camera.fieldOfView, 0.001f);
        }

        [Test]
        public void アバターは変えない()
        {
            var a = Human(1);
            var head = AddHead(a, 0.3f);
            var studio = TsumugiPhotoStudio.Create();
            string Dump() => string.Join("\n", a.GetComponentsInChildren<Component>(true).Select(c => EditorJsonUtility.ToJson(c)));
            string before = Dump();
            var mesh = head.sharedMesh;
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            foreach (var id in new[] { Full, Bust, Face }) View(studio, id, Vector3.zero);
            Assert.AreEqual(before, Dump());
            Assert.AreEqual(mesh, head.sharedMesh);
            Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "計算用のメッシュを残さない");
        }
    }
}
