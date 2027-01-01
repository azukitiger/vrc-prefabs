---
title: "📦 Ear Twitch Prefab"
sidebar_label: "Ear Twitch Prefab"
sidebar_position: 1
---

:::note
Uses 2 synced bits.
:::

Adds **ear twitches** at random intervals. Built on a [🧩 VRC Random Trigger](/components/vrc-random-trigger) component.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Use the **Output Animator Parameters** to drive animations.

## Optional Instructions {#optional-instructions}
1. Add an expression parameter and toggle for `EarTwitchActive` to disable twitches.

## Added Expression Parameters {#added-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `VAP/Ear/Left_Twitch/Sync` | Bool | ✔ | Syncs the left ear twitch |
| `VAP/Ear/Right_Twitch/Sync` | Bool | ✔ | Syncs the right ear twitch |

## Optional Expression Parameters {#optional-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `EarTwitchActive` | Bool | ✖ | Ear twitch toggle, on by default |

## Output Animator Parameters {#output-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/Ear/Left_Twitch` | Float | Left ear twitch |
| `VAP/Ear/Right_Twitch` | Float | Right ear twitch |

:::note
Each output rises to `5` during a twitch.
:::
