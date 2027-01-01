---
title: "📦 Raycast Floor Physbone Collider Prefab"
sidebar_label: "Raycast Floor Physbone Collider Prefab"
sidebar_position: 6
---

:::note
Uses 1 synced bit.
:::

Sets the floor PhysBone collider with a raycast. PhysBones are the bones that move on their own, like hair, ears and tails.

## Features {#features}
- Synced, saved `bool` toggle for the floor collider. On by default.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Add **Floor Physbone Collider** to the **Colliders** of any PhysBones that should hit the floor.

## Included Expression Parameters {#included-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `FloorCollider` | Bool | ✔ | Floor collider toggle |
