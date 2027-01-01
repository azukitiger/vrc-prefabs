---
title: "🧩 VRC PhysBone Collider Link"
sidebar_label: "VRC PhysBone Collider Link"
sidebar_position: 11
---


Links colliders to the **VRC PhysBones** on the same game object at build time. Existing entries are kept, and ones already in a list are skipped. With several **VRC PhysBones** on the game object, all of them are linked.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Add Collisions | Adds the colliders each row finds to the **Colliders** |
| Ignore Global Collision | Adds the **VRC PhysBones** to the ignored PhysBones of the global colliders each row finds |
| By Bone | Finds the **VRC PhysBone Colliders** whose **Root Transform** is the humanoid bone |
| By Bone Name | Finds the **VRC PhysBone Colliders** whose **Root Transform** is the first object in the armature with that name |
| By Name | Finds the **VRC PhysBone Colliders** on the first object of the avatar with that name |
