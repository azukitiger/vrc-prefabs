---
title: "📦 Pupil Focus System Prefab"
sidebar_label: "Pupil Focus System Prefab"
sidebar_position: 5
---

Adds a **Face Proximity contact receiver** that constricts the pupils when something nears the face.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Place the contact receiver in front of the face, between the eyes.
3. Use the **Output Animator Parameters** to drive animations.

## Output Animator Parameters {#output-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/Touch/PupilFocus` | Float | Smoothed face proximity |
| `Touch/PupilFocus` | Float | Raw face proximity |
