---
title: "🧩 Animation Combiner"
sidebar_label: "Animation Combiner"
sidebar_position: 1
---


Combines animations at build time. The animation files are never changed.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Source Animations Root | The object the source animations were recorded from. Left empty, the avatar root is used. Their paths are fixed at build time to work from the avatar root, so moving or renaming the object doesn't break them |
| Target Animation | The animation to change. It can't be one that only changes AAPs, or a placeholder whose only property starts with `_` |
| Mode | **Combine** adds the curves of the source to the target, and where both change the same property, the source is used. **Replace** uses only the curves of the source |
| With Source Animation | The animation combined into the target. It can't change AAPs |

At build time, a new animation is made with the settings and length of the target, and a longer source is compressed to fit. It replaces the target in every animator controller used on the avatar, like the avatar descriptor's controllers and **VRCFury Full Controllers**.
