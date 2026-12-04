#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Callbacks;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace VAP.Editor {
    internal static class OpenSubAssets {
        [OnOpenAsset(0)]
        static bool Open(int instanceId, int line) {
            var asset = EditorUtility.InstanceIDToObject(instanceId);
            if (!(asset is VRCExpressionParameters || asset is VRCExpressionsMenu) || AssetDatabase.IsMainAsset(asset)) {
                return false;
            }

            Selection.activeObject = asset;
            return true;
        }
    }
}
#endif
