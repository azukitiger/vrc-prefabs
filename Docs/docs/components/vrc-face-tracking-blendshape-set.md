---
title: "🧩 VRC Face Tracking BlendShape Set"
sidebar_label: "VRC Face Tracking BlendShape Set"
sidebar_position: 8
---


Adds a **Blendshapes Set** to the avatar descriptor's **Face Tracking** at build time, so prefabs can bring their own. It has the same settings as the descriptor's Blendshapes Sets. Its name can't be used by another set on the avatar.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Auto-Fill Format | Fills the set from blendshapes named after the tracking keys. `*` is the key name, so `*Debug` maps `JawOpen` to `JawOpenDebug`. Left empty, auto-fill is off |
