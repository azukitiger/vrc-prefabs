---
title: "🔧 VRC Gizmos"
sidebar_label: "VRC Gizmos"
sidebar_position: 4
---


Shows the VRChat SDK's gizmos of **VRC PhysBone**, **VRC PhysBone Collider**, **VRC Contact Sender** and **VRC Contact Receiver** components in the Scene view without selecting them, and can draw the avatar descriptor's colliders. Disabled components are skipped.

## Instructions {#instructions}
1. If the **VRC Gizmos** panel isn't shown, hover the Scene view and press the `` ` `` key (or click the Scene tab's **⋮** > **Overlay Menu**) and turn it on.
2. Turn on the needed toggles: cursor, pin and avatar.
3. Select a bone, or the object a component is on, then click the arrow next to the pin. It lists the PhysBones, colliders and contacts that target it or sit on it, to pin or unpin.

## Settings {#settings}
| Setting | Description |
|-|-|
| Cursor | On: only draws what is selected (PhysBones whose root transform or any bone under it is selected, colliders and contacts whose root transform is selected, and components on the selected object). Off: draws every PhysBone, collider and contact |
| Pin | Draws pinned PhysBones, colliders and contacts while the cursor is on. Its arrow opens the list of selected and pinned ones |
| Avatar | Also draws the colliders set on every avatar descriptor (head, torso, hands, feet and fingers) |
| Clear Pins | Under the pin list, unpins everything |

PhysBones, colliders and contacts also get a pin icon in their component header. Pins are saved per project on this computer.
