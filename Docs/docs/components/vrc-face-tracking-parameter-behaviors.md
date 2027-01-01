---
title: "🧩 VRC Face Tracking Parameter Behaviors"
sidebar_label: "VRC Face Tracking Parameter Behaviors"
sidebar_position: 10
---


Adds **Parameter Behaviors** to the avatar descriptor's **Face Tracking** at build time.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Blendshapes Set | Used by every behavior, unless **Per Behavior** is on |
| Animator, Blend Set and Blendshape | Tabs that hold normal Parameter Behaviors |
| Tracking Key | Tab that limits, by Max or Min, every blendshape a Blendshapes Set uses for a tracking key or a group of keys (ex. `LipFunnel`) |
| Generate Correctives Based on Tracking Keys | Under the **Blendshape** tab, on by default. Adds behaviors for blendshapes on the face tracking meshes named after two of the set's blendshapes followed by `Corrective` or `Morph` (ex. `MouthClosedLipPuckerCorrective`), driven by both. Uncheck any to leave it out |
| Copy All and Paste | Copy behaviors between components |
