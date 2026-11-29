using UnityEditor;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.EditorTools
{
    [CustomEditor(typeof(FreeAnimatorLODProfile))]
    public sealed class FreeAnimatorLODProfileEditor : Editor
    {
        private const float NewBandDistanceStep = 10f;

        private SerializedProperty _tiers;
        private SerializedProperty _hysteresis;

        private void OnEnable()
        {
            _tiers = serializedObject.FindProperty("_tiers");
            _hysteresis = serializedObject.FindProperty("_hysteresis");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Each band starts at its Start Distance and continues until the next band. " +
                "Update Interval is how many frames pass between animator evaluations (1 = every frame). " +
                "Hide Renderers on the last band stops skinning and rendering beyond that distance.",
                MessageType.Info);

            EditorGUILayout.PropertyField(_hysteresis, new GUIContent("Hysteresis", "Margin at band borders, as a fraction of the distance. Prevents band flicker."));
            EditorGUILayout.Space();

            for (int i = 0; i < _tiers.arraySize; i++)
            {
                DrawTier(i);
            }

            if (GUILayout.Button("Add Band"))
            {
                AddBand();
            }

            EditorGUILayout.Space();
            DrawActionButtons();

            serializedObject.ApplyModifiedProperties();
            DrawValidation();
        }

        private void DrawTier(int index)
        {
            SerializedProperty tier = _tiers.GetArrayElementAtIndex(index);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Band {index + 1}", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Remove", GUILayout.Width(64f)))
            {
                _tiers.DeleteArrayElementAtIndex(index);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(tier.FindPropertyRelative("startDistance"), new GUIContent("Start Distance"));
            EditorGUILayout.PropertyField(tier.FindPropertyRelative("updateInterval"), new GUIContent("Update Interval"));
            EditorGUILayout.PropertyField(tier.FindPropertyRelative("skinQuality"), new GUIContent("Skin Quality"));
            EditorGUILayout.PropertyField(tier.FindPropertyRelative("hideRenderers"), new GUIContent("Hide Renderers"));

            EditorGUILayout.EndVertical();
        }

        private void AddBand()
        {
            int index = _tiers.arraySize;
            _tiers.InsertArrayElementAtIndex(index);
            SerializedProperty added = _tiers.GetArrayElementAtIndex(index);

            float previousStart = 0f;
            if (index > 0)
            {
                previousStart = _tiers.GetArrayElementAtIndex(index - 1).FindPropertyRelative("startDistance").floatValue;
            }

            added.FindPropertyRelative("startDistance").floatValue = previousStart + NewBandDistanceStep;
            added.FindPropertyRelative("updateInterval").intValue = 1;
            added.FindPropertyRelative("skinQuality").enumValueIndex = (int)SkinQuality.Auto;
            added.FindPropertyRelative("hideRenderers").boolValue = false;
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Sort By Distance"))
            {
                serializedObject.ApplyModifiedProperties();
                FreeAnimatorLODProfile profile = (FreeAnimatorLODProfile)target;
                Undo.RecordObject(profile, "Sort FreeAnimatorLOD Bands");
                profile.SortTiers();
                EditorUtility.SetDirty(profile);
                serializedObject.Update();
            }

            if (GUILayout.Button("Reset To Defaults"))
            {
                serializedObject.ApplyModifiedProperties();
                FreeAnimatorLODProfile profile = (FreeAnimatorLODProfile)target;
                Undo.RecordObject(profile, "Reset FreeAnimatorLOD Bands");
                profile.ResetToDefaults();
                EditorUtility.SetDirty(profile);
                serializedObject.Update();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawValidation()
        {
            FreeAnimatorLODProfile profile = (FreeAnimatorLODProfile)target;
            FreeAnimatorLODTier[] tiers = profile.Tiers;

            if (tiers == null || tiers.Length == 0)
            {
                EditorGUILayout.HelpBox("No bands: the system leaves every animator untouched.", MessageType.Info);
                return;
            }

            bool unsorted = false;
            bool duplicates = false;

            for (int i = 1; i < tiers.Length; i++)
            {
                if (tiers[i].startDistance < tiers[i - 1].startDistance)
                {
                    unsorted = true;
                }

                if (Mathf.Approximately(tiers[i].startDistance, tiers[i - 1].startDistance))
                {
                    duplicates = true;
                }
            }

            if (unsorted)
            {
                EditorGUILayout.HelpBox("Bands are not sorted by Start Distance. The system sorts them at runtime; use Sort By Distance to tidy the asset.", MessageType.Warning);
            }

            if (duplicates)
            {
                EditorGUILayout.HelpBox("Two bands share the same Start Distance. Keep the distances unique.", MessageType.Warning);
            }

            if (!tiers[tiers.Length - 1].hideRenderers)
            {
                EditorGUILayout.HelpBox("Tip: enable Hide Renderers on the last band to stop skinning and rendering beyond that distance.", MessageType.None);
            }
        }
    }
}
