---
title: "🔧 UV Bake Tool"
sidebar_label: "UV Bake Tool"
sidebar_position: 3
---


Rebakes a texture from one UV map of a model to another, using [Blender](https://www.blender.org) in the background. Works on Windows, macOS and Linux.

## Instructions {#instructions}
1. Open **Tools** > **VAP** > **UV Bake Tool**.
2. Set **Blender** to the Blender executable, or click **Find** to look for it.
3. Pick the FBX **Model**. Its materials and UV maps are read from the file; click **Refresh** after re-exporting it.
4. Pick the **Material**, the **From UV** the texture is laid out on, the **To UV** to bake it onto, and the **Texture**.
5. Click **Bake**.

The result is saved next to the texture as `<texture>_<model>_<To UV>`, with the same size, file format and import settings.

## Settings {#settings}
| Setting | Description |
|-|-|
| Margin (px) | How far the baked color extends past each UV island. Raise it if islands get dark edges |
| Bake Device | `Auto` uses the GPU when Blender finds one. Use `CPU` if the result comes out patchy or purple |
