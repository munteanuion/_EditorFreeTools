#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

namespace NextnityStudio.FreeAnimatorLOD.Tests
{
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    public sealed class FreeAnimatorLODPlayModeTests
    {
        private const string TestFolderName = "__FreeAnimatorLODTestTemp";
        private const string TestFolder = "Assets/" + TestFolderName;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private Camera _camera;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameObject cameraObject = new GameObject("TestCamera");
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.position = Vector3.zero;
            _objects.Add(cameraObject);

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null)
                {
                    Object.Destroy(_objects[i]);
                }
            }

            _objects.Clear();

            FreeAnimatorLODManager manager = FreeAnimatorLODManager.Instance;
            if (manager != null)
            {
                Object.Destroy(manager.gameObject);
            }

            if (AssetDatabase.IsValidFolder(TestFolder))
            {
                AssetDatabase.DeleteAsset(TestFolder);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator ThrottledAnimator_KeepsProgressing()
        {
            RuntimeAnimatorController controller = CreateController();
            GameObject actor = CreateActor(controller, new Vector3(0f, 0f, 100f), 1f, out Animator animator, out _);

            FreeAnimatorLODManager manager = FreeAnimatorLODManager.Instance;
            Assert.IsNotNull(manager);
            manager.SetCamera(_camera.transform);

            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            // 100 m falls into the 80 m band of the default profile: one evaluation every 10 frames.
            Assert.AreEqual(10f, animator.speed, 0.01f);

            float before = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            float waitUntil = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < waitUntil)
            {
                yield return null;
            }

            float after = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Assert.Greater(after, before, "The animation must keep advancing while the animator is throttled.");
            Assert.Greater(after, 0.1f, "The animation must not restart every time the animator wakes up.");

            // Moving close switches back to every-frame updates at base speed.
            actor.transform.position = Vector3.zero;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            Assert.AreEqual(1f, animator.speed, 0.01f);
            Assert.IsTrue(animator.enabled);
        }

        [UnityTest]
        public IEnumerator DisableSystem_RestoresTheAnimator()
        {
            RuntimeAnimatorController controller = CreateController();
            CreateActor(controller, new Vector3(0f, 0f, 200f), 0.25f, out Animator animator, out _);

            FreeAnimatorLODManager manager = FreeAnimatorLODManager.Instance;
            Assert.IsNotNull(manager);
            manager.SetCamera(_camera.transform);

            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            // 200 m falls into the hide band of the default profile.
            Assert.IsFalse(animator.enabled);

            manager.DisableSystem();
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual(0.25f, animator.speed, 0.001f);
        }

        [UnityTest]
        public IEnumerator ManualManager_ReplacesTheAutoManager()
        {
            RuntimeAnimatorController controller = CreateController();
            CreateActor(controller, Vector3.zero, 1f, out _, out _);
            yield return null;

            FreeAnimatorLODManager autoManager = FreeAnimatorLODManager.Instance;
            Assert.IsNotNull(autoManager);

            GameObject managerObject = new GameObject("Manager");
            _objects.Add(managerObject);
            FreeAnimatorLODManager manualManager = managerObject.AddComponent<FreeAnimatorLODManager>();
            yield return null;

            Assert.AreSame(manualManager, FreeAnimatorLODManager.Instance);
            Assert.AreEqual(1, manualManager.RegisteredCount);
            Assert.IsTrue(autoManager == null);
        }

        private GameObject CreateActor(
            RuntimeAnimatorController controller,
            Vector3 position,
            float baseSpeed,
            out Animator animator,
            out GameObject arm)
        {
            GameObject actor = new GameObject("Actor");
            _objects.Add(actor);
            actor.transform.position = position;

            arm = new GameObject("Arm");
            arm.transform.SetParent(actor.transform, false);

            animator = actor.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.speed = baseSpeed;

            actor.AddComponent<FreeAnimatorLODObject>();
            return actor;
        }

        private static RuntimeAnimatorController CreateController()
        {
            if (!AssetDatabase.IsValidFolder(TestFolder))
            {
                AssetDatabase.CreateFolder("Assets", TestFolderName);
            }

            AnimationClip clip = new AnimationClip { name = "Move", legacy = false };
            clip.SetCurve("Arm", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 3f, 3f));
            AssetDatabase.CreateAsset(clip, TestFolder + "/Move.anim");

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(TestFolder + "/Move.controller");
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.AddState("Move");
            state.motion = clip;
            stateMachine.defaultState = state;

            return controller;
        }
    }
}
#endif
