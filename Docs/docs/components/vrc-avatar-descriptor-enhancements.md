---
title: "🧩 VRC Avatar Descriptor Enhancements"
sidebar_label: "VRC Avatar Descriptor Enhancements"
sidebar_position: 4
---


Adds extra settings for the avatar's own **VRC Avatar Descriptor**. Add it to the avatar root, one per avatar.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Menu | Changes parameter defaults and removes menu items of the descriptor's **Expressions Menu** and **Expression Parameters**. The assets are never changed. Right-click a menu item to remove or restore it. A removed item keeps its default value, which can still be changed. Parameters used only by removed items are kept on the avatar but are no longer synced or saved, so everyone loads the default |
| Frame Time | Adds the [Frame Time](/components/vrc-contact-smoothing--vrc-physbone-smoothing#frame-time) parameters to the avatar |
| Play Audio Clips | Sets the clips of every **VRC Animator Play Audio** behaviour in the descriptor's playable layers, without changing the controllers |
| Eye Look Parameters | Needs a [VRC Eye Look](/components/vrc-eye-look) on the avatar. The parameter the animators use for each Eye Look parameter. At build time it is renamed to the Eye Look name in those animators, the menu and the expression parameters. The pupil dilation parameters are read directly instead: a left expression parameter left at `None` is added at build time, and a right one left at `None` uses the left one |

**Convert to Full Controller** in the component menu replaces this component with a **VAP VRCFury Full Controller** that has the same settings. The descriptor's playable layer controllers, Expressions Menu and Expression Parameters move to the Full Controller, and those fields of the descriptor are emptied.
