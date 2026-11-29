using UnityEditor;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.EditorTools
{
    [CustomEditor(typeof(FreeAnimatorLODManager))]
    public sealed class FreeAnimatorLODManagerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            FreeAnimatorLODManager manager = (FreeAnimatorLODManager)target;

            EditorGUILayout.Space();

            if (manager.CameraTransform == null)
            {
                EditorGUILayout.HelpBox("No camera found. Assign Camera Transform or make sure a Camera with the MainCamera tag exists.", MessageType.Warning);
            }

            EditorGUILayout.HelpBox(
                "Keep Current leaves each Animator's own culling mode untouched.\n" +
                "Cull Update Transforms skips offscreen retargeting and transform writes.\n" +
                "Cull Completely stops offscreen animation entirely.\n" +
                "Both culling options also stop offscreen root motion (Unity behaviour).",
                MessageType.None);

            if (!Application.isPlaying)
            {
                return;
            }

            EditorGUILayout.LabelField("Running", manager.IsRunning ? "Yes" : "No");
            EditorGUILayout.LabelField("Registered Objects", manager.RegisteredCount.ToString());

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Enable System"))
            {
                manager.EnableSystem();
            }

            if (GUILayout.Button("Disable System"))
            {
                manager.DisableSystem();
            }

            if (GUILayout.Button("Refresh Settings"))
            {
                manager.RefreshSettings();
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
