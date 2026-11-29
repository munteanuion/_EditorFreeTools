using UnityEditor;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.EditorTools
{
    public static class FreeAnimatorLODMenu
    {
        private const string ProfileName = "FreeAnimatorLODProfile";
        private const string DefaultProfileFolder = "Assets";

        [MenuItem("Tools/Free Animator LOD/Create Profile")]
        private static void CreateProfile()
        {
            FreeAnimatorLODProfile profile = ScriptableObject.CreateInstance<FreeAnimatorLODProfile>();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{DefaultProfileFolder}/{ProfileName}.asset");
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        [MenuItem("Tools/Free Animator LOD/Add To Selected")]
        private static void AddToSelected()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogWarning("[FreeAnimatorLOD] Select at least one character root first.");
                return;
            }

            int added = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                GameObject selectedObject = selected[i];
                if (selectedObject == null || selectedObject.GetComponent<FreeAnimatorLODObject>() != null)
                {
                    continue;
                }

                if (selectedObject.GetComponentInChildren<Animator>(true) == null)
                {
                    continue;
                }

                Undo.AddComponent<FreeAnimatorLODObject>(selectedObject);
                added++;
            }

            if (added == 0)
            {
                Debug.LogWarning("[FreeAnimatorLOD] Nothing was added. Select roots that contain an Animator and do not already have FreeAnimatorLODObject.");
            }
        }
    }
}
