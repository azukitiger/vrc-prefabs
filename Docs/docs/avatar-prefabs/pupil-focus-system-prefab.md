---
title: "📦 Pupil Focus System Prefab"
sidebar_label: "Pupil Focus System Prefab"
sidebar_position: 5
---

Adds a **Face Proximity contact receiver** for when something nears the face.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Place the contact receiver in front of the face, between the eyes.
3. Add `VAP/Touch/PupilFocus` to the **Pupil Behavior** of a [VRC Eye Look](/components/vrc-eye-look#pupil-behavior) to constrict the pupils.

## Output Animator Parameters {#output-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/Touch/PupilFocus` | Float | Smoothed face proximity |
| `Touch/PupilFocus` | Float | Raw face proximity |
