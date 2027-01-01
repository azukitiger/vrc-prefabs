---
title: "📦 Raycast Wall Physbone Collider Prefab"
sidebar_label: "Raycast Wall Physbone Collider Prefab"
sidebar_position: 7
---

:::note
Uses 1 synced bit.
:::

Sets the wall PhysBone collider with 2 raycasts aiming left and right.

## Features {#features}
- Synced `bool` toggle for the wall collider. Off by default for performance.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Add **Wall Physbone Collider** to the **Colliders** of any PhysBones that should hit walls.

## Included Expression Parameters {#included-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `WallCollider` | Bool | ✔ | Wall collider toggle |
