#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.Tests
{
    public sealed class FreeAnimatorLODManagerTests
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
        public void EnableSystem_BindsObjects_DisableSystemRestoresThem()
        {
            FreeAnimatorLODManager manager = CreateManager();
            FreeAnimatorLODObject lodObject = CreateLodObject(out Animator animator);
            lodObject.transform.position = new Vector3(0f, 0f, 12f);
            manager.AddObject(lodObject);

            Assert.AreEqual(1, manager.RegisteredCount);

            manager.EnableSystem();
            Assert.IsTrue(manager.IsRunning);
            Assert.IsTrue(lodObject.IsControlled);

            manager.ProcessObjects(Vector3.zero);
            Assert.AreEqual(2f, animator.speed, 0.001f);

            manager.DisableSystem();
            Assert.IsFalse(manager.IsRunning);
            Assert.IsFalse(lodObject.IsControlled);
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(1f, animator.speed, 0.001f);
        }

        [Test]
        public void AddObject_IsIdempotent()
        {
            FreeAnimatorLODManager manager = CreateManager();
            FreeAnimatorLODObject lodObject = CreateLodObject(out _);

            manager.AddObject(lodObject);
            manager.AddObject(lodObject);

            Assert.AreEqual(1, manager.RegisteredCount);

            manager.RemoveObject(lodObject);
            Assert.AreEqual(0, manager.RegisteredCount);
        }

        [Test]
        public void ProcessObjects_RemovesDestroyedObjects()
        {
            FreeAnimatorLODManager manager = CreateManager();
            FreeAnimatorLODObject lodObject = CreateLodObject(out _);
            manager.AddObject(lodObject);

            Object.DestroyImmediate(lodObject.gameObject);
            manager.ProcessObjects(Vector3.zero);

            Assert.AreEqual(0, manager.RegisteredCount);
        }

        [Test]
        public void SetCamera_UsesTheAssignedTransform()
        {
            FreeAnimatorLODManager manager = CreateManager();
            GameObject cameraObject = new GameObject("Camera");
            _objects.Add(cameraObject);

            manager.SetCamera(cameraObject.transform);

            Assert.AreSame(cameraObject.transform, manager.CameraTransform);
        }

        private FreeAnimatorLODManager CreateManager()
        {
            GameObject managerObject = new GameObject("Manager");
            _objects.Add(managerObject);
            return managerObject.AddComponent<FreeAnimatorLODManager>();
        }

        private FreeAnimatorLODObject CreateLodObject(out Animator animator)
        {
            GameObject root = new GameObject("Actor");
            _objects.Add(root);
            animator = root.AddComponent<Animator>();
            FreeAnimatorLODObject lodObject = root.AddComponent<FreeAnimatorLODObject>();
            lodObject.AutoResolveReferences();
            return lodObject;
        }
    }
}
#endif
