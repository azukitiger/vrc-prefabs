---
title: "📦 Logarithmic Gestures Prefab"
sidebar_label: "Logarithmic Gestures Prefab"
sidebar_position: 4
---

:::note
Uses 1 synced bit with the **Quest Controllers** toggle, and 6 more with the optional override parameters.
:::

Adds **smoothed gesture values** for blend trees.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Use the **Output Animator Parameters** to drive animations.

## Optional Instructions {#optional-instructions}
1. Add gesture overrides to the expression menu with `VAP Logarithmic Gestures Override Parameters`, `VAP Logarithmic Gestures Override Left Menu` and `VAP Logarithmic Gestures Override Right Menu`.

## Included Expression Parameters {#included-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `QuestControllers` | Boolean  | ✔ | Add with VRCFury to disable victory gestures & trigger weights

## Optional Expression Parameters {#optional-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `GestureLeftOverride` | Integer 3 | ✔ | Overrides the left gesture from the included menu |
| `GestureRightOverride` | Integer 3 | ✔ | Overrides the right gesture from the included menu |

## Output Animator Parameters {#output-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/GestureLeft` | Float | Current left gesture |
| `VAP/GestureRight` | Float | Current right gesture |
| `VAP/GestureLeft/Weight` | Float | Smoothed left gesture weight |
| `VAP/GestureRight/Weight` | Float | Smoothed right gesture weight |
| `VAP/GestureLeft/[Gesture]` | Float | Smoothed value per left gesture: `Idle`, `Fist`, `Open`, `Point`, `Victory`, `Rock&Roll`, `Gun` and `ThumbsUp` |
| `VAP/GestureRight/[Gesture]` | Float | Smoothed value per right gesture: `Fist`, `Open`, `Point`, `Victory`, `Rock&Roll`, `Gun` and `ThumbsUp` |
