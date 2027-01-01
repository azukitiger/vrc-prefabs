---
title: "📦 Face Tracking Prefab"
sidebar_label: "Face Tracking Prefab"
sidebar_position: 2
---

:::note
Uses 13 synced bits.
:::

:::info
Requires **VRC Eye Look** component on the avatar.
:::


VRChat drives and smooths the **Unified Expressions** blendshapes through the descriptor's **Blendshapes Sets**, so this prefab only handles the rest.

## Features {#features}
- **Eye Tracking** toggle.
- **Lip Tracking** toggle.
- **Disable Gestures** toggle to turn off gesture expressions while tracking.
- **Brow & Squint Emulation** for headsets without brow or squint tracking.
- **Eyelids** follow the tracked eyelids with eye tracking on, or the blinking from **VRC Eye Look** with it off.
- Pupil Dilation uses tracked dilation when **Dilation Tracking** is on. **Pupil Dilation Emulation** (on by default) emulates it from expressions and the **Pupil Focus System Prefab** if installed. Both can be combined.
- **Visemes Sensitivity** scales the `Visemes` Blendshapes Set. **Expressive** is full, **Lively** is 2/3 (default), **Subtle** is 1/3 and **Still** is 0.
- **Eye Sensitivity** scales eye look from **1×** to **2×** (default `0.6`) while the user's own eye tracking is active. Used by **VRC Eye Look**.
- **Mouth Corrections** for the `FaceTracking` Blendshapes Set.
- **Corrective Blendshape** behaviors are generated automatically for any blendshape named after two main Body blendshapes followed by `Corrective`.

## Instructions {#instructions}
1. Drag and drop the prefab into the avatar's hierarchy.
2. Name the face blendshapes exactly as VRChat's [tracking keys](https://vrc-beta-docs.netlify.app/avatars/face-tracking/osc) (ex. `JawOpen`, `EyeClosedLeft`).
3. On the **VRC Avatar Descriptor**, set:
   - **LipSync** > **Mode** to `Viseme Blend Shape Face Tracking`
   - **Eye Look** is set by **VRC Eye Look** at build time
   - **Face Tracking** enabled, with **Use All Tracking Keys** on, the face mesh in **Face Tracking Mesh**, and (recommended) **Viseme Dampen** set to `Dampen Visemes` with **Dampen Amount** `1`
4. Create the **Blendshapes Sets** (under **Face Tracking**):
   - `FaceTracking`: only the mouth-related blendshapes (jaw, mouth, lips, cheeks, tongue).
   - `EyeTracking`: the eye & brow blendshapes. With **VRC Eye Look**, leave out the `EyeLook*` blendshapes, since it drives them itself.
   - `Visemes`: the viseme blendshapes. **Visemes Sensitivity** controls its weight.
5. The prefab doesn't enable or disable these Blendshapes Sets, so do it from the toggles:
   - Turn the `EyeTracking` Blendshapes Set on and off with the **Eye Tracking** toggle (the `EyeTrackingActive` parameter).
   - Turn the `FaceTracking` Blendshapes Set on and off with the **Lip Tracking** toggle (the `LipTrackingActive` parameter).

## Optional Instructions {#optional-instructions}
1. Add corrective blendshapes named `[Blendshape][Blendshape]Corrective` (ex. `MouthClosed` + `LipPucker` → `MouthClosedLipPuckerCorrective`). The **Blendshape** tab of the prefab's **VRC Face Tracking Parameter Behaviors** lists them under **Generate Correctives Based on Tracking Keys** where any can be unchecked.
2. Use the **Output Animator Parameters** to drive other animations (ex. ears) from a separate FX controller.

## Included Expression Parameters {#included-expression-parameters}

| Property | Expression Type | Synced | Description |
|-|-|-|-|
| `EyeTrackingActive` | Boolean | ✔ | Eye tracking toggle |
| `LipTrackingActive` | Boolean | ✔ | Lip tracking toggle |
| `FT/EyeDilationEnabled` | Boolean | ✔ | Tracked pupil dilation toggle |
| `FT/FacialExpressionsDisabled` | Boolean | ✔ | Disable Gestures toggle |
| `FT/FaceTrackingEmulation` | Boolean | ✔ | Brow & squint emulation toggle; on by default |
| `FT/PupilDilationEmulation` | Boolean | ✔ | Pupil dilation emulation toggle; on by default |
| `UserEyeTrackingSensitivity` | Float 5 | ✔ | **Eye Sensitivity**; `0` is 1× and `1` is 2× |
| `VisemesSensitivity` | Int 2 | ✔ | **Visemes Sensitivity**; `0` is full, `1` is 2/3 (default), `2` is 1/3 and `3` is 0 |
| `FT/State/TrackingActive` | Boolean | ✖ | Whether tracking was on, so gestures only switch when tracking is toggled |

## Behavior Parameters {#behavior-parameters}

These are worked out from the tracking values with the formula shown.

| Property | Animator Type | Expression |
|-|-|-|
| `VAP/FT/EyeSquintLeftRaw` | Float | `EyeSquintLeft` |
| `VAP/FT/EyeSquintRightRaw` | Float | `EyeSquintRight` |
| `VAP/FT/BrowExpressionLeftRaw` | Float | `BrowInnerUpLeft - BrowLowererLeft` |
| `VAP/FT/BrowExpressionRightRaw` | Float | `BrowInnerUpRight - BrowLowererRight` |
| `VAP/FT/PupilDilationRaw` | Float | `(EyeDilationLeft + EyeDilationRight - EyeConstrictLeft - EyeConstrictRight) / 4 + 0.5` |

## Input Animated Animator Parameters {#input-animated-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/EyeLidLeft` | Float | From **VRC Eye Look** |
| `VAP/EyeLidRight` | Float | From **VRC Eye Look** |
| `Touch/PupilFocus` | Float | From the **Pupil Focus System Prefab** |

## Output Animator Parameters {#output-animator-parameters}

| Property | Animator Type | Description |
|-|-|-|
| `VAP/FT/EyeSquintLeft` | Float | Left squint, tracked or emulated |
| `VAP/FT/EyeSquintRight` | Float | Right squint, tracked or emulated |
| `VAP/FT/BrowExpressionLeft` | Float | Left brow, tracked or emulated; `1` is raised and `-1` is lowered |
| `VAP/FT/BrowExpressionRight` | Float | Right brow, tracked or emulated; `1` is raised and `-1` is lowered |
| `VAP/FT/PupilDilation` | Float | Pupil dilation, tracked or emulated |
| `VAP/FT/Smile` | Float | Combined smile; `1` is a smile and `-1` is a frown |
| `VAP/FT/Brow` | Float | Combined brows; `1` is raised and `-1` is lowered |
| `VAP/FT/Angry` | Float | Combined anger; `1` is a lowered brow with nose sneer |
| `VAP/FT/NoseSneer` | Float | `(NoseSneerLeft + NoseSneerRight) / 2` |
| `VAP/FT/SmileFrownLeft` | Float | `max(MouthCornerPullLeft, MouthCornerSlantLeft * 0.3) - MouthFrownLeft` |
| `VAP/FT/SmileFrownRight` | Float | `max(MouthCornerPullRight, MouthCornerSlantRight * 0.3) - MouthFrownRight` |
| `VAP/FT/MouthRaiserLower` | Float | `MouthRaiserLower` |
| `VAP/FT/MouthX` | Float | `(MouthUpperRight + MouthLowerRight - MouthUpperLeft - MouthLowerLeft) / 2` |
| `VAP/FT/JawX` | Float | `JawRight - JawLeft` |
| `VAP/FT/JawOpen` | Float | `JawOpen` |
| `VAP/FT/TongueOut` | Float | `TongueOut` |
| `VAP/FT/TongueX` | Float | `TongueRight - TongueLeft`, limited to `±(0.5 + TongueOut * 0.5)` |
| `VAP/FT/TongueY` | Float | `TongueUp - TongueDown`, limited by how far the tongue is out |
| `VAP/FT/TongueTwist` | Float | `TongueTwistRight - TongueTwistLeft` |
