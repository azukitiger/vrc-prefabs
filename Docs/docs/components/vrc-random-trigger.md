---
title: "🧩 VRC Random Trigger"
sidebar_label: "VRC Random Trigger"
sidebar_position: 12
---


Sets one of its output parameters at random intervals. Built into its own FX layer at build time.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Outputs | Animator parameters set during a trigger, each with its value (`1` by default). They are `0` otherwise. Each trigger picks one at random, with equal chance |
| Interval | Seconds between triggers. Unlinked, picked at random between the shortest and longest. Default `5`, linked |
| Duration | Seconds a trigger lasts. Unlinked, picked at random between the shortest and longest. Default `0.15`, linked |
| Phase Transition | How the output rises and falls. **Linear** moves in straight lines. **Logarithmic** speeds up as it rises and slows down as it falls, like a blink. Default **Logarithmic** |
| Phases | Share of the duration spent in **Rise**, **Hold** and **Fall**. A phase at `0%` jumps instantly, so `0%`, `100%`, `0%` holds the value for the whole duration. Default `50%`, `0%` and `50%` |
| Max Repeats | Most times a trigger can repeat in a row. `0` turns repeating off. Default `0` |
| Repeat Chance | Chance a trigger repeats, rolled again after each repeat. Default `0.25` |
| Repeat Shortest Interval & Longest Interval | Seconds before a repeat, picked at random in between. Default `0` and `1` |
| Active Parameter | Optional Bool parameter; nothing triggers while it is off. Empty is always on |
| Remote Synced Triggers | Remote players see the same triggers as the wearer. Adds one synced Bool per output, named after the output followed by `/Sync`. Off by default |
