---
title: "🧩 Skinned Mesh Renderer"
sidebar_label: "Skinned Mesh Renderer"
sidebar_position: 3
---


A **Skinned Mesh Renderer** is the component that shows a mesh that bends with bones and blendshapes. This replaces its inspector with only the settings worth changing for VRChat, and locks the rest to the recommended values.

Right-click a **Skinned Mesh Renderer** and pick **Wrap with VAP**, or add **VAP** > **Skinned Mesh Renderer (VAP)**. Use **Unwrap** from the component menu, or remove the component, to show the normal **Skinned Mesh Renderer** again.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Enabled | Turns the renderer on or off |
| Mesh, Root Bone, Bounds, Materials | Same as the **Skinned Mesh Renderer** |
| BlendShapes | Every blendshape of the mesh, with a search field. Empty blendshapes that move nothing and whose name starts with a symbol like `-`, `=` or `_` become folding group headers for the blendshapes below them. Right-click a header to expand or collapse the groups. **Show Active** lists only the blendshapes above 0 |
| Calculate Blendshape Normals | Only shown when the model's import settings have **Blend Shape Normals** set to `None`. Recalculates the normals and tangents of the listed blendshapes at build time, the way Blender shades them. **Copy** and **Paste** move the list as text, one blendshape per line |
| Cast Shadows | Whether the mesh casts shadows in worlds with realtime lights |
| Anchor Override | Where probes are sampled. Use the same transform on every mesh of the avatar so they are lit the same |
| Quality, Update When Offscreen, Skinned Motion Vectors, Receive Shadows, Light Probes, Reflection Probes, Dynamic Occlusion | Same as the **Skinned Mesh Renderer**. Each has a lock. Locked uses the recommended value, unlocked allows a custom one. Applied when wrapping and at build time. Recommended: **Receive Shadows** on, **Light Probes** and **Reflection Probes** `Blend Probes`, **Quality** `Auto`, **Update When Offscreen** off, **Skinned Motion Vectors** off, **Dynamic Occlusion** on |
