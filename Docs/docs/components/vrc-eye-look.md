---
title: "🧩 VRC Eye Look"
sidebar_label: "VRC Eye Look"
sidebar_position: 6
---


Handles the eye rotations and blinking, from both VRChat's simulated eye tracking and the user's own eye tracking. At build time it also sets up the avatar descriptor's **Eye Look** and **Face Tracking**, and creates 5 behavior parameters.

With **Dilation Range** on, the avatar's own animators can read each pupil's dilation after **Dilation Range** from the **Left Dilation** and **Right Dilation** outputs, from `0` (constricted) to `1` (dilated).

## Configuration {#configuration}

### Eye Rotations {#eye-rotations}

The range the eyes turn, using the humanoid eye muscles. Starts with the eye limits from the rig's **Muscles & Settings**.

| Setting | Description |
|-|-|
| Min & Max | Changing one changes the rig's eye limits to match at build time. Without a humanoid rig, values that weren't changed show `0` |
| Preview | Shows a **VAP Eye Look** panel in the Scene view to aim the eyes |

### Blendshapes {#blendshapes}

The eyes also move these blendshapes on every mesh of the avatar that has them. A field left empty uses the default name.

| Setting | Description |
|-|-|
| Eye Look Blendshapes | Shape the face around the eyes as they look around, like the eyelids following the eyes. Defaults to `EyeLookUpLeft`, `EyeLookDownLeft`, `EyeLookInLeft`, `EyeLookOutLeft` and the same for Right. These are what **Eye Look Fade** fades |
| Eye Rotate Blendshapes | Turn the eyes themselves, for eyes that are rotated by blendshapes instead of bones. Defaults to `EyeRotateUpLeft`, `EyeRotateDownLeft`, `EyeRotateInLeft`, `EyeRotateOutLeft` and the same for Right |

### Eye Look Fade {#eye-look-fade}

Some eye blendshapes look wrong combined with the `EyeLook*` blendshapes. At build time, every animation that moves one listed here also fades the `EyeLook*` blendshapes, following how far it is moved.

| Setting | Description |
|-|-|
| Slider | How much to fade |
| Left Eye, Right Eye or Both Eyes | Which eyes it fades |
| Up & Down or Whole | **Up & Down** (the default) fades only the up and down `EyeLook*` blendshapes, **Whole** fades all of them |
| Eye button | Shown while **Preview** is on. Sets the blendshape to full and applies its fade. One **Left Eye** and one **Right Eye** entry can be previewed together |

### Blinking {#blinking}

Each setting has a lock. Locked uses the recommended value, unlocked allows a custom one.

| Setting | Description |
|-|-|
| Duration | Seconds a whole blink takes, picked at random in between, `0.05` to `1` |
| Phases | Share of the duration spent in **Close**, **Hold** and **Open** |
| Repeat Chance | Chance a blink repeats, rolled again after each repeat |
| Max Repeats | Most times a blink can repeat in a row, `0` to `2` |
| Repeat Interval | Seconds before a repeat, picked at random in between, `0` to `1` |

### Blink Behavior {#blink-behavior}

Shuts the eyelids from parameters for VRC simulated eye tracking, using blend trees. Each eye has its own entries: **Entry Left** and **Entry Right**, and every **Ease** and **Direct** entry is for one eye. **Edit Blend Tree** opens the graph, where nodes are edited in place and extra options are in the right-click menu. Without a tree, only eyelid tracking and the automatic blink move that eyelid.

| Setting | Description |
|-|-|
| Tree Type | **1D** blends between thresholds of one parameter, **2D Cartesian** between positions of two parameters, **Direct** adds up all of its children |
| Parameter | Typed on the node, two for **2D Cartesian**. The search button lists the outputs of every VAP Contact Smoothing, VAP PhysBone Smoothing, VRC Contact Receiver & VRC Physbone on the avatar |
| Threshold or Position | Typed on each row of a **1D** or **2D Cartesian** node |
| Blink | From `-1` to `1`. `0` is open, `1` is shut and below `0` opens wider |

**Ease** entries (pink) hold their own tree, eased against the **Entry** of their eye like the **Ease** entries in **Pupil Behavior**. Positive values fade out near fully shut and negative values near normally open. The range comes from the tree's lowest and highest values. Each **Ease** entry eases against **Entry** only.

**Direct** entries (yellow) hold their own tree. Their values are added straight on top after **Entry** and every **Ease** entry of their eye.

Old lists convert on their own: each eye gets a tree from the entries that use it. The first edit saves the trees.

### Dilation Range {#dilation-range}

Turns the pupil dilation on and limits how far the pupils can constrict or dilate, depending on the user's dilation setting. The dilation adds up the input, **Blink Dilation** and **Pupil Behavior**, kept between `0` and `1`. The setting moves where neutral lands while `0` and `1` stay in place, so at `0.75` a dilation of `0.75` becomes `0.875`.

Fully constricted lands on **Min**, fully dilated on **Max**, and neutral lands on the setting itself, kept between the two. For example, with the setting at `1` and the default `0.25` to `1`, a dilation of `0` gives `0.25` and `0.5` gives `1`. No parameter is added for it.

| Row | Description |
|-|-|
| Enabled | Turns pupil dilation on. Off on newly added components. While off, the ranges, **Blink Dilation** and **Pupil Behavior** are greyed out and nothing is added for the pupils |
| Constricted Range | The values when the setting is at `0`. Defaults to `0` and `0.75` |
| Neutral Range | The values when the setting is at the **Neutral Value**. Defaults to `0` and `1`, which changes nothing |
| Dilated Range | The values when the setting is at `1`. Defaults to `0.25` and `1` |
| Neutral Value | The neutral point everywhere: the setting where **Neutral Range** applies and its default, the **Entry** value that changes nothing, and the output at rest. Defaults to `0.5` |

Settings in between blend between the rows.

### Blink Dilation {#blink-dilation}

Blendshapes that close the eyes. At build time, every animation that moves one of them also dilates that eye's pupil. Past `0.9`, the pupil dilates by **Amount**. This builds as an **Ease** tree on top of **Pupil Behavior**, with **Amount** as its range. It is smoothed in two passes with the `Touch` [Frame Time](/components/vrc-contact-smoothing--vrc-physbone-smoothing#frame-time) factor.

| Setting | Description |
|-|-|
| Amount | How much the pupils dilate, `0` to `1`. Default `0.25` |
| Use Eyelid Tracking | Off by default. Also dilates when `VAP/EyeLidLeft` or `VAP/EyeLidRight` is shut past the same point, whichever of the two is more shut |
| Left Eye, Right Eye or Both Eyes | Which pupils it dilates |

### Pupil Behavior {#pupil-behavior}

Moves the pupils from parameters with the same graph as **Blink Behavior**, edited in the **Pupil Behavior** window. Each eye has its own entries: **Entry Left** and **Entry Right**, and every **Ease** and **Direct** entry is for one eye. Each **Dilation** node has one value: from `0` to `1` in **Entry** trees, and from `-1` (constricts) to `1` (dilates) in **Ease** and **Direct** trees. Moving a node between them converts its value. Parameters should already be smoothed.

| Entry | Description |
|-|-|
| Entry (green) | Sets the dilation from its tree, on the same scale as the parameters: `0` constricts fully, the **Neutral Value** changes nothing and `1` dilates fully. Without a tree it stays at the **Neutral Value** |
| Ease (pink) | Fades out within its own largest value of fully constricted or fully dilated. For example, a `-0.25` value takes `0.5` to `0.25` and `0.25` to `0`. Halfway along its parameter it takes `0.125` from `0.5` but only `0.0625` from `0.125`. The range comes from the tree's lowest and highest values |
| Direct (yellow) | Added on top after every **Ease** entry of its eye and **Blink Dilation**, kept within **Dilation Range** |

Old lists convert on their own. **Eased Additive** entries become **Ease** entries and **Linear Additive** entries become **Direct** entries, each with a Left and a Right **1D** tree on its parameter. One-eye entries leave the other eye at `0`. **Linear Additive** amounts now add after easing instead of before. The first edit saves the trees.

The parameter names below are the defaults. The **Eye Look Parameters** section of a [VRC Avatar Descriptor Enhancements](/components/vrc-avatar-descriptor-enhancements) or [VRCFury Full Controller](/components/vrcfury-full-controller) can use other names for all of them except `VAP/Pupil/LeftBlink`, `VAP/Pupil/RightBlink`, `VAP/EyeLook/BlinkTotalLeft`, `VAP/EyeLook/BlinkTotalRight`, `VAP/Pupil/LeftTotal` and `VAP/Pupil/RightTotal`.

<details>
<summary><b>Expression Parameters Inputs</b></summary>

| Property | Type | Range | Values |
|-|-|-|-|
| `UserEyeTrackingSensitivity` | Float | 0 to 1 | 0 moves the eyes as far as the tracking says, 1 doubles how far they move. Only used while the user's own eye tracking is on. |
| `EyeLook/Derp` | Float | 0 to 1 | 0 is normal, 1 makes the eyes point apart, the left eye out to the left and the right eye out to the right. |
| `EyeLook/Blinking` | Bool | Off or On | On blinks whenever VRChat's simulated eye tracking blinks, Off keeps the eyelids open. On by default. Not used while the user's own eye tracking is on. |
| `EyeLook/LeftDilation` | Float | 0 to 1 | The user's dilation of the left eye: where neutral lands, with `0` and `1` staying in place. Defaults to the **Neutral Value** (`0.5`), which changes nothing. Saved and synced. Added at build time when it doesn't exist. |
| `EyeLook/RightDilation` | Float | 0 to 1 | Same for the right eye. When it is `None`, the right eye uses the left one. |

The dilation parameters are only used when the pupil dilation is built.

</details>

<details>
<summary><b>Animator Parameter Inputs</b></summary>

For advanced setups. Animations can set these directly instead of using **Eye Look Fade** and **Blink Behavior**.

| Property | Type | Range | Values |
|-|-|-|-|
| `VAP/EyeLook/ShutLidLeft` | Float | 0 to 1 | 1 shuts the left eyelid without eye tracking. Only used when **Blink Behavior** has no **Entry Left** tree. |
| `VAP/EyeLook/ShutLidRight` | Float | 0 to 1 | Same for the right eyelid. |
| `VAP/EyeLook/LeftFade` | Float | 0 to 1 | Fades the left eye's `EyeLook*` blendshapes in all directions, 1 fades them fully. **Eye Look Fade** sets it in animations at build time. |
| `VAP/EyeLook/RightFade` | Float | 0 to 1 | Same for the right eye. |
| `VAP/EyeLook/LeftVerticalFade` | Float | 0 to 1 | Fades only the up and down `EyeLook*` blendshapes of the left eye. **Eye Look Fade** sets it in animations at build time. |
| `VAP/EyeLook/RightVerticalFade` | Float | 0 to 1 | Same for the right eye. |
| `VAP/Pupil/LeftBlink` | Float | 0 to 1 | How closed the left eye is for **Blink Dilation**. Past `0.9`, the left pupil gets its blink dilation. **Blink Dilation** sets it at build time in every animation that moves one of its blendshapes. With **Use Eyelid Tracking**, `VAP/EyeLidLeft` shut past the same point also counts. |
| `VAP/Pupil/RightBlink` | Float | 0 to 1 | Same for the right eye. |

</details>

<details>
<summary><b>Animator Parameter Outputs</b></summary>

| Property | Type | Range | Values |
|-|-|-|-|
| `VAP/EyeLeftX` | Float | -1 to 1 | -1 looks fully left, 0 looks straight ahead, 1 looks fully right. Left and right are from the avatar's point of view. |
| `VAP/EyeLeftY` | Float | -1 to 1 | -1 looks fully down, 0 looks straight ahead, 1 looks fully up. |
| `VAP/EyeRightX` | Float | -1 to 1 | -1 looks fully left, 0 looks straight ahead, 1 looks fully right. Left and right are from the avatar's point of view. |
| `VAP/EyeRightY` | Float | -1 to 1 | -1 looks fully down, 0 looks straight ahead, 1 looks fully up. |
| `VAP/EyeLidLeft` | Float | 0 to 1 | 0 is fully shut, 0.75 is normally open, 1 is wide open. It follows the user's tracked left eyelid, or the blinking and **Blink Behavior** without eye tracking. **Blink Behavior** trees can push it below 0, so it is best read through 1D or 2D blend trees or transitions, which treat anything below 0 as 0. |
| `VAP/EyeLidRight` | Float | 0 to 1 | 0 is fully shut, 0.75 is normally open, 1 is wide open. It follows the user's tracked right eyelid, or the blinking and **Blink Behavior** without eye tracking. **Blink Behavior** trees can push it below 0, so it is best read through 1D or 2D blend trees or transitions, which treat anything below 0 as 0. |
| `VAP/EyeLook/BlinkTotalLeft` | Float | -1 to 1 | How shut **Blink Behavior**'s **Entry Left** has the left eyelid. Only added when an **Ease Left** entry has a tree. |
| `VAP/EyeLook/BlinkTotalRight` | Float | -1 to 1 | Same for the right eyelid. |
| `VAP/Pupil/LeftDilation` | Float | 0 to 1 | The left pupil's dilation after **Dilation Range**. 0 is constricted, 1 is dilated. At rest it is the user's dilation setting, kept within the range. |
| `VAP/Pupil/RightDilation` | Float | 0 to 1 | Same for the right pupil. |
| `VAP/Pupil/LeftTotal` | Float | -1 to 2 | The left pupil's dilation with **Direct Left** entries, before **Dilation Range**. Only added when a **Direct Left** entry has a tree. |
| `VAP/Pupil/RightTotal` | Float | -1 to 2 | Same for the right pupil. |

After Eye Sensitivity, each eye's X and Y are limited together to a round range, so looking straight left, right, up or down still reaches `1`, but a full diagonal comes out at about `0.71` on both.

</details>
