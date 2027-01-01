---
title: "🧩 VRC Eye Look Deprecated Compatibility"
sidebar_label: "VRC Eye Look Deprecated Compatibility"
sidebar_position: 7
---


Makes **VRC Eye Look** use the parameter names of the old **VAP Better Blink** and **VAP Eye Rotation** prefabs, so menus and animations made for them keep working.

## Configuration {#configuration}
| Setting | Description |
|-|-|
| VAP Better Blink | Uses the parameter names of the old **VAP Better Blink** prefab. On by default |
| VAP Eye Rotation | Uses the parameter names of the old **VAP Eye Rotation** prefab. On by default |

## Parameters {#parameters}

With **VAP Eye Rotation** on:

| Property | Type | Range | Values |
|-|-|-|-|
| `Derp` | Float | 0 to 1 | Expression parameter used instead of `EyeLook/Derp`. |
| `VAP/EyeLook/LeftEaseOut` | Float | 0 to 1 | Animator input used instead of `VAP/EyeLook/LeftFade`. Fades the left eye's `EyeLook*` blendshapes in all directions, 1 fades them fully. **Eye Look Fade** is turned off. |
| `VAP/EyeLook/RightEaseOut` | Float | 0 to 1 | Same for the right eye, instead of `VAP/EyeLook/RightFade`. |
| `VAP/EyeLook/LeftVerticalEaseOut` | Float | 0 to 1 | Animator input used instead of `VAP/EyeLook/LeftVerticalFade`. Fades only the up and down `EyeLook*` blendshapes of the left eye. |
| `VAP/EyeLook/RightVerticalEaseOut` | Float | 0 to 1 | Same for the right eye, instead of `VAP/EyeLook/RightVerticalFade`. |
| `VAP/FT/EyeLeftX`, `VAP/FT/EyeLeftY`, `VAP/FT/EyeRightX`, `VAP/FT/EyeRightY` | Float | -1 to 1 | Animator outputs with the same values as `VAP/EyeLeftX`, `VAP/EyeLeftY`, `VAP/EyeRightX` and `VAP/EyeRightY`. |

With **VAP Better Blink** on:

| Property | Type | Range | Values |
|-|-|-|-|
| `BlinkActive` | Bool | Off or On | Expression parameter used instead of `EyeLook/Blinking`. |
| `VAP/BlinkLeftOverride` | Float | 0 to 1 | Animator input. 1 shuts the left eyelid without eye tracking. **Blink Behavior** is turned off. |
| `VAP/BlinkRightOverride` | Float | 0 to 1 | Same for the right eyelid. |
| `VAP/BlinkLeft` | Float | 0 to 1 | Animator output. 0 is open, 1 is fully shut. |
| `VAP/BlinkRight` | Float | 0 to 1 | Same for the right eyelid. |
| `VAP/FT/EyeLidLeft`, `VAP/FT/EyeLidRight` | Float | 0 to 1 | Animator outputs with the same values as `VAP/EyeLidLeft` and `VAP/EyeLidRight`. |
