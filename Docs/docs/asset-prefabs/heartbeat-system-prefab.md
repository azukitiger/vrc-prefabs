---
title: "📦 Heartbeat System Prefab"
sidebar_label: "Heartbeat System Prefab"
sidebar_position: 2
---

:::note
Uses 9 synced bits.
:::

Adds a **heartbeat sound and visual display**.

## Features {#features}
- Heart rate from OSC heart rate apps, or set with the **Speed** radial in the menu.
- Heart rate counter toggle.
- **Listen** radial.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Place **Heartbeat Sound** at the chest.
3. Place **Heartbeat Counter** over the **left hand**, or remove its **VRCFury Armature Link** to attach it elsewhere.

## Included Expression Parameters {#included-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `Heartbeat/HR` | Int 8 | ✔ | Heart rate from 0 to 255 that everyone hears and sees. Set from OSC or from the **Speed** radial |
| `Heartbeat/Counter` | Bool | ✔ | Heart rate counter toggle |
| `HR` | Int 8 | ✖ | OSC input for heart rate apps, copied into `Heartbeat/HR` locally |
| `Heartbeat/Speed` | Float 8 | ✖ | **Speed** radial |
| `Heartbeat/Adjust` | Bool | ✖ | Used by the **Speed** menu item |
| `Heartbeat/Listen` | Float 8 | ✖ | **Listen** radial |
