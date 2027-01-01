using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrcfury-full-controller")]
    [AddComponentMenu("VAP/VRCFury Full Controller (VAP)")]
    [Icon(IconPath)]
    public class VAPFullController : VAPExpressions, IVRCFuryWrapper {
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP Full Controller Icon.png";

        [NotKeyable]
        [HideInInspector] public Component wrapped;
        [NotKeyable]
        public string menuPath = "";

        [NonSerialized] public List<VRCExpressionsMenu> menus = new List<VRCExpressionsMenu>();
        [NonSerialized] public List<string> menuPrefixes = new List<string>();
        [NonSerialized] public List<VRCExpressionParameters> parameterFiles = new List<VRCExpressionParameters>();

        public Component Wrapped {
            get => wrapped;
            set => wrapped = value;
        }

        public override List<VRCExpressionsMenu> RootMenus() => menus.Where(menu => menu != null).Distinct().ToList();

        public override List<VRCExpressionParameters> ParameterAssets() => parameterFiles.Where(parameters => parameters != null).Distinct().ToList();

        public override string RootPath(VRCExpressionsMenu root) {
            int index = menus.IndexOf(root);
            string prefix = index >= 0 && index < menuPrefixes.Count ? menuPrefixes[index] : null;
            if (string.IsNullOrWhiteSpace(prefix)) {
                return null;
            }

            return MenuPaths.Apply(MenuPaths.Clean(prefix), DefaultMenuPath, menuPath);
        }

        public string DefaultMenuPath => MenuPaths.Common(menuPrefixes);
    }
}
