---
title: "🧩 VRC Face Tracking BlendShape Set Hook"
sidebar_label: "VRC Face Tracking BlendShape Set Hook"
sidebar_position: 9
---


Renames blendshapes named after tracking keys in a format (ex. `JawOpenHook`) to the blendshape a Blendshapes Set uses for that key, so they move with it. Keys the set leaves empty only lose the format (ex. `MouthClosedHook` becomes `MouthClosed`).

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Target Blendshapes Set | The set whose blendshapes are used |
| Face Tracking Meshes | The meshes whose blendshapes are renamed |
