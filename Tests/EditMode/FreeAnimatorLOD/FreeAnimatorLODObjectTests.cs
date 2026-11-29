#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.Tests
{
    public sealed class FreeAnimatorLODObjectTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null)
                {
                    Object.DestroyImmediate(_objects[i]);
                }
            }

            _objects.Clear();
        }

        [Test]
        public void Tick_AppliesIntervalAndCompensatedSpeed()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator, out _);
            lodObject.transform.position = new Vector3(0f, 0f, 12f);
            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.KeepCurrent, 0);

            lodObject.Tick(Vector3.zero);

            Assert.AreEqual(1, lodObject.CurrentTierIndex);
            Assert.AreEqual(3, lodObject.CurrentUpdateInterval);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(3f, animator.speed, 0.001f);

            lodObject.Tick(Vector3.zero);
            Assert.IsFalse(animator.enabled);

            lodObject.Tick(Vector3.zero);
            Assert.IsFalse(animator.enabled);

            lodObject.Tick(Vector3.zero);
            Assert.IsTrue(animator.enabled);
        }

        [Test]
        public void Tick_NearestBand_UpdatesEveryFrame()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator, out _);
            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.KeepCurrent, 0);

            lodObject.Tick(Vector3.zero);
            Assert.AreEqual(0, lodObject.CurrentTierIndex);
            Assert.AreEqual(1, lodObject.CurrentUpdateInterval);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(1f, animator.speed, 0.001f);

            lodObject.Tick(Vector3.zero);
            Assert.IsTrue(animator.enabled);

            lodObject.Tick(Vector3.zero);
            Assert.IsTrue(animator.enabled);
        }

        [Test]
        public void HideBand_DisablesRenderersAndAnimator_EndControlRestoresEverything()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator, out SkinnedMeshRenderer renderer);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            lodObject.transform.position = new Vector3(0f, 0f, 25f);

            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.CullCompletely, 0);
            lodObject.Tick(Vector3.zero);

            Assert.IsFalse(renderer.enabled);
            Assert.IsFalse(animator.enabled);
            Assert.AreEqual(SkinQuality.Bone2, renderer.quality);
            Assert.AreEqual(AnimatorCullingMode.CullCompletely, animator.cullingMode);

            lodObject.EndControl();

            Assert.IsTrue(renderer.enabled);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(SkinQuality.Bone4, renderer.quality);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);
            Assert.AreEqual(1f, animator.speed, 0.001f);
        }

        [Test]
        public void ExternalSpeedChange_IsAdoptedAsEffectiveSpeed()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator, out _);
            lodObject.transform.position = new Vector3(0f, 0f, 12f);
            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.KeepCurrent, 0);

            lodObject.Tick(Vector3.zero);
            Assert.AreEqual(3f, animator.speed, 0.001f);

            animator.speed = 0f;
            lodObject.Tick(Vector3.zero);
            lodObject.Tick(Vector3.zero);
            lodObject.Tick(Vector3.zero);

            Assert.AreEqual(0f, animator.speed, 0.001f);

            lodObject.EndControl();
            Assert.AreEqual(0f, animator.speed, 0.001f);
        }

        [Test]
        public void EndControl_WhenNotControlled_DoesNothing()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator, out _);
            animator.speed = 0.5f;

            lodObject.EndControl();

            Assert.IsFalse(lodObject.IsControlled);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(0.5f, animator.speed, 0.001f);
        }

        [Test]
        public void MissingAnimator_DoesNotThrow()
        {
            GameObject root = new GameObject("NoAnimator");
            _objects.Add(root);
            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();
            lodObject.AutoResolveReferences();

            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.KeepCurrent, 0);
            Assert.DoesNotThrow(() => lodObject.Tick(Vector3.zero));
            lodObject.EndControl();

            Assert.IsFalse(lodObject.IsControlled);
        }

        [Test]
        public void MissingRendererEntries_AreRemovedWithoutErrors()
        {
            FreeAnimatorLODObject lodObject = CreateLodObject(out _, out SkinnedMeshRenderer renderer);

            SerializedObject serializedObject = new SerializedObject(lodObject);
            SerializedProperty renderers = serializedObject.FindProperty("_renderers");
            renderers.arraySize = 3;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            renderers.GetArrayElementAtIndex(1).objectReferenceValue = null;
            renderers.GetArrayElementAtIndex(2).objectReferenceValue = null;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();

            lodObject.AutoResolveReferences();

            Assert.AreEqual(1, lodObject.TrackedRenderers.Length);
            Assert.AreSame(renderer, lodObject.TrackedRenderers[0]);

            lodObject.BeginControl(CreateTable(), 1, FreeAnimatorLODCullingMode.KeepCurrent, 0);
            Assert.DoesNotThrow(() => lodObject.Tick(Vector3.zero));
            lodObject.EndControl();
        }

        [Test]
        public void InactiveRendererEntries_AreRemovedWithoutErrors()
        {
            GameObject root = new GameObject("Actor");
            _objects.Add(root);
            root.AddComponent<Animator>();

            GameObject activeBody = new GameObject("ActiveBody");
            activeBody.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer activeRenderer = activeBody.AddComponent<SkinnedMeshRenderer>();

            GameObject inactiveBody = new GameObject("InactiveBody");
            inactiveBody.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer inactiveRenderer = inactiveBody.AddComponent<SkinnedMeshRenderer>();
            inactiveBody.SetActive(false);

            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();

            SerializedObject serializedObject = new SerializedObject(lodObject);
            SerializedProperty renderers = serializedObject.FindProperty("_renderers");
            renderers.arraySize = 2;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = activeRenderer;
            renderers.GetArrayElementAtIndex(1).objectReferenceValue = inactiveRenderer;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();

            lodObject.AutoResolveReferences();

            Assert.AreEqual(1, lodObject.TrackedRenderers.Length);
            Assert.AreSame(activeRenderer, lodObject.TrackedRenderers[0]);
            Assert.AreEqual(0, lodObject.InvalidRendererCount);
        }

        [Test]
        public void AutoResolveReferences_SkipsInactiveRenderers()
        {
            GameObject root = new GameObject("Actor");
            _objects.Add(root);
            root.AddComponent<Animator>();

            GameObject activeBody = new GameObject("ActiveBody");
            activeBody.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer activeRenderer = activeBody.AddComponent<SkinnedMeshRenderer>();

            GameObject inactiveBody = new GameObject("InactiveBody");
            inactiveBody.transform.SetParent(root.transform, false);
            inactiveBody.AddComponent<SkinnedMeshRenderer>();
            inactiveBody.SetActive(false);

            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();
            lodObject.AutoResolveReferences();

            Assert.AreEqual(1, lodObject.TrackedRenderers.Length);
            Assert.AreSame(activeRenderer, lodObject.TrackedRenderers[0]);
        }

        [Test]
        public void AutoResolveReferences_FindsChildAnimatorAndRenderers()
        {
            GameObject root = new GameObject("Root");
            _objects.Add(root);
            GameObject child = new GameObject("Child");
            child.transform.SetParent(root.transform, false);

            Animator animator = child.AddComponent<Animator>();
            SkinnedMeshRenderer renderer = child.AddComponent<SkinnedMeshRenderer>();

            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();
            lodObject.AutoResolveReferences();

            Assert.AreSame(animator, lodObject.TrackedAnimator);
            CollectionAssert.Contains(lodObject.TrackedRenderers, renderer);
        }

        private FreeAnimatorLODObject CreateLodObject(out Animator animator, out SkinnedMeshRenderer renderer)
        {
            GameObject root = new GameObject("Actor");
            _objects.Add(root);

            animator = root.AddComponent<Animator>();
            animator.speed = 1f;

            GameObject body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.quality = SkinQuality.Bone4;

            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();
            lodObject.AutoResolveReferences();
            return lodObject;
        }

        private static FreeAnimatorLODTable CreateTable()
        {
            return new FreeAnimatorLODTable(
                new[]
                {
                    new FreeAnimatorLODTier(0f, 1, SkinQuality.Auto, false),
                    new FreeAnimatorLODTier(10f, 3, SkinQuality.Bone1, false),
                    new FreeAnimatorLODTier(20f, 0, SkinQuality.Bone2, true)
                },
                0f);
        }
    }
}
#endif
