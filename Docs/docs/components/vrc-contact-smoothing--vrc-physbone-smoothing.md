---
title: "🧩 VRC Contact Smoothing & VRC PhysBone Smoothing"
sidebar_label: "VRC Contact Smoothing & VRC PhysBone Smoothing"
sidebar_position: 5
---


Smooths one parameter of a **VRC Contact Receiver** or a **VRC PhysBone** on the same game object, and writes it to an output parameter. All smoothings are built into one generated **VAP Smoothing** layer that also holds the [Frame Time](/components/vrc-contact-smoothing--vrc-physbone-smoothing#frame-time).

## Configuration {#configuration}
| Setting | Description |
|-|-|
| Contact Parameter or PhysBone Parameter | The parameter to smooth. For a PhysBone, `_IsGrabbed`, `_IsPosed`, `_Angle`, `_Stretch` or `_Squish` |
| Smoothing Factor | `Touch` (8), `Gesture` (20) or `Custom`; higher follows faster |
| Rise Factor & Drop Factor | Shown instead of **Smoothing Factor** after clicking its chain icon. **Rise Factor** is used while the input goes up and **Drop Factor** while it goes down, so an output can, for example, snap on and fade out. Each also offers `None`, which follows the input directly in that direction; setting both to `None` stops the build |
| Passes | `Double` smooths through an extra hidden step for a softer curve, `Single` moves straight toward the input |
| Output Parameter | Receives the smoothed value. Left empty, the input followed by `_Smooth` is used |
| Timer | Counts, in seconds, how long the input is above **Start Above Value** (`0` by default), in the **Timer Parameter** (input followed by `_Timer` if empty), and resets when it is at or below it. Click the chain icon to set a separate **Reset Below Value**, which can be equal or lower; in between, a timer that has started keeps counting and one that hasn't stays at `0` |

Each input can only be smoothed once, and an output or timer name used by two smoothings stops the build.

When a VRCFury Full Controller above the Contact Receiver or PhysBone uses its parameter without making it global, the parameter and the **Output Parameter** are renamed at build time to `VAP_<hash>_<parameter>` in that Full Controller and made global there, so VRCFury doesn't break the smoothing.

## Frame Time {#frame-time}

Added when any smoothing exists, when a [VRC Eye Look](/components/vrc-eye-look) builds pupil dilation, or when **Frame Time** is turned on in a [VRC Avatar Descriptor Enhancements](/components/vrc-avatar-descriptor-enhancements) or [VRCFury Full Controller](/components/vrcfury-full-controller). Animators can use these parameters, and each Full Controller gets the ones its animators use as globals.

| Property | Animator Type | Description |
|-|-|-|
| `VAP/Smooth/Touch` | Float | Smoothing factor for touch, speed `8` |
| `VAP/Smooth/Gesture` | Float | Smoothing factor for gestures, speed `20` |
| `VAP/Time/FrameTime` | Float | Seconds the last frame took |
| `VAP/Smooth/StepSizeOne` | Float | Seconds since the last frame, for counting time |

Custom factors can be added in the **Frame Time** section, named after the parameter the animators use. They don't need to be global. At build time, matching parameters in that component's animators are renamed to `VAP/Smooth/Speed<value>` for **Smoothing** or `VAP/Smooth/Linear<value>` for **Linear**, and made global.
