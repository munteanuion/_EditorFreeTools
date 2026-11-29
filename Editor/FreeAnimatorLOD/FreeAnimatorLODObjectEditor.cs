using UnityEditor;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.EditorTools
{
    [CustomEditor(typeof(FreeAnimatorLODObject))]
    public sealed class FreeAnimatorLODObjectEditor : Editor
    {
        private SerializedProperty _animator;
        private SerializedProperty _trackedTransform;
        private SerializedProperty _renderers;
        private SerializedProperty _profileOverride;
        private SerializedProperty _controlFrameRate;
        private SerializedProperty _controlSkinQuality;

        private void OnEnable()
        {
            _animator = serializedObject.FindProperty("_animator");
            _trackedTransform = serializedObject.FindProperty("_trackedTransform");
            _renderers = serializedObject.FindProperty("_renderers");
            _profileOverride = serializedObject.FindProperty("_profileOverride");
            _controlFrameRate = serializedObject.FindProperty("_controlFrameRate");
            _controlSkinQuality = serializedObject.FindProperty("_controlSkinQuality");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_animator);
            EditorGUILayout.PropertyField(_trackedTransform);
            EditorGUILayout.PropertyField(_renderers, true);
            EditorGUILayout.PropertyField(_profileOverride);
            EditorGUILayout.PropertyField(_controlFrameRate);
            EditorGUILayout.PropertyField(_controlSkinQuality);

            serializedObject.ApplyModifiedProperties();

            FreeAnimatorLODObject lodObject = (FreeAnimatorLODObject)target;

            if (GUILayout.Button("Auto-find References"))
            {
                Undo.RecordObject(lodObject, "Auto-find FreeAnimatorLOD References");
                lodObject.AutoResolveReferences();
                EditorUtility.SetDirty(lodObject);
                if (PrefabUtility.IsPartOfPrefabInstance(lodObject))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(lodObject);
                }

                serializedObject.Update();
            }

            DrawReferencesWarning(lodObject);
            DrawMissingRendererWarning(lodObject);
            DrawUpdateWhenOffscreenWarning(lodObject);
            DrawRuntimeReadout(lodObject);
        }

        private static void DrawReferencesWarning(FreeAnimatorLODObject lodObject)
        {
            if (lodObject.TrackedAnimator == null)
            {
                EditorGUILayout.HelpBox("No Animator found. Assign one, or use Auto-find References on a character root.", MessageType.Warning);
            }
        }

        private static void DrawMissingRendererWarning(FreeAnimatorLODObject lodObject)
        {
            SkinnedMeshRenderer[] renderers = lodObject.TrackedRenderers;
            if (renderers == null || renderers.Length == 0)
            {
                return;
            }

            int missingCount = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    missingCount++;
                }
            }

            if (missingCount == 0)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                $"{missingCount} missing renderer reference(s) in the list. They are skipped safely and removed automatically on Awake / when control starts; Auto-find References cleans them now.",
                MessageType.Info);
        }

        private static void DrawUpdateWhenOffscreenWarning(FreeAnimatorLODObject lodObject)
        {
            SkinnedMeshRenderer[] renderers = lodObject.TrackedRenderers;
            if (renderers == null || renderers.Length == 0)
            {
                return;
            }

            int updateWhenOffscreenCount = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = renderers[i];
                if (renderer != null && renderer.updateWhenOffscreen)
                {
                    updateWhenOffscreenCount++;
                }
            }

            if (updateWhenOffscreenCount == 0)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                $"{updateWhenOffscreenCount} tracked renderer(s) use Update When Offscreen, which forces skinning and bounds updates even when invisible. " +
                "Disable it unless their bounds are wrong.",
                MessageType.Warning);

            if (GUILayout.Button("Disable Update When Offscreen"))
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    SkinnedMeshRenderer renderer = renderers[i];
                    if (renderer == null || !renderer.updateWhenOffscreen)
                    {
                        continue;
                    }

                    Undo.RecordObject(renderer, "Disable Update When Offscreen");
                    renderer.updateWhenOffscreen = false;
                    EditorUtility.SetDirty(renderer);
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    }
                }
            }
        }

        private static void DrawRuntimeReadout(FreeAnimatorLODObject lodObject)
        {
            if (!Application.isPlaying || !lodObject.IsControlled)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Band", lodObject.CurrentTierIndex >= 0 ? (lodObject.CurrentTierIndex + 1).ToString() : "-");
            EditorGUILayout.LabelField("Update Interval", lodObject.CurrentUpdateInterval.ToString());
            EditorGUILayout.LabelField("Distance", lodObject.LastDistance.ToString("0.0") + " m");
        }
    }
}
