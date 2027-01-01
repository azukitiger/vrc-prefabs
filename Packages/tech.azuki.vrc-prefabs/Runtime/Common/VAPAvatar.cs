using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace VAP {
    public static class VAPAvatar {
        public const string Docs = "https://azukitiger.github.io/vrc-prefabs/docs/";

        public static VRCAvatarDescriptor Descriptor(Component component) =>
            component == null ? null : component.GetComponentInParent<VRCAvatarDescriptor>(true);

        public static VRCAvatarDescriptor RootDescriptor(GameObject avatarRoot, string log) {
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null) {
                Debug.LogWarning(log + "No VRC Avatar Descriptor on the avatar root; skipped.", avatarRoot);
            }
            return descriptor;
        }

        public static Animator Humanoid(GameObject avatarRoot) {
            var animator = avatarRoot.GetComponent<Animator>();
            return animator != null && animator.avatar != null && animator.avatar.isHuman ? animator : null;
        }

        public static int Depth(Transform transform) {
            int depth = 0;
            for (; transform.parent != null; transform = transform.parent) {
                depth++;
            }

            return depth;
        }

        public static IEnumerable<T> RootFirst<T>(IEnumerable<T> components) where T : Component =>
            components.Select((item, index) => (item, index)).OrderBy(entry => Depth(entry.item.transform)).ThenBy(entry => entry.index).Select(entry => entry.item);

        public static T First<T>(Component inAvatar, bool includeInactive = true) where T : Component {
            var descriptor = Descriptor(inAvatar);
            return descriptor == null ? null : RootFirst(descriptor.GetComponentsInChildren<T>(includeInactive)).FirstOrDefault();
        }

        public static T Other<T>(T item, bool includeInactive = true) where T : Component {
            var first = First<T>(item, includeInactive);
            return first == item ? null : first;
        }
    }
}
