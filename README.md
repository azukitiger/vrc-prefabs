<img src="./Website/banner.png"/>

# Table of Contents

- [Avatar Prefabs](#avatar-prefabs)
  - [📦 Ear Twitch Prefab](#-ear-twitch-prefab)
  - [📦 Face Tracking Prefab](#-face-tracking-prefab)
  - [📦 GoGo Loco Simplified Prefab](#-gogo-loco-simplified-prefab)
  - [📦 Logarithmic Gestures Prefab](#-logarithmic-gestures-prefab)
  - [📦 Pupil Focus System Prefab](#-pupil-focus-system-prefab)
  - [📦 Raycast Floor Physbone Collider Prefab](#-raycast-floor-physbone-collider-prefab)
  - [📦 Raycast Wall Physbone Collider Prefab](#-raycast-wall-physbone-collider-prefab)
- [Asset Prefabs](#asset-prefabs)
  - [📦 Bell Sound System Prefab](#-bell-sound-system-prefab)
  - [📦 Heartbeat System Prefab](#-heartbeat-system-prefab)
- [Components](#components)
  - [🧩 Animation Combiner](#-animation-combiner)
  - [🧩 Rig Floor Adjuster](#-rig-floor-adjuster)
  - [🧩 Skinned Mesh Renderer](#-skinned-mesh-renderer)
  - [🧩 VRC Avatar Descriptor Enhancements](#-vrc-avatar-descriptor-enhancements)
  - [🧩 VRC Contact Smoothing & VRC PhysBone Smoothing](#-vrc-contact-smoothing--vrc-physbone-smoothing)
  - [🧩 VRC Eye Look](#-vrc-eye-look)
  - [🧩 VRC Eye Look Deprecated Compatibility](#-vrc-eye-look-deprecated-compatibility)
  - [🧩 VRC Face Tracking BlendShape Set](#-vrc-face-tracking-blendshape-set)
  - [🧩 VRC Face Tracking BlendShape Set Hook](#-vrc-face-tracking-blendshape-set-hook)
  - [🧩 VRC Face Tracking Parameter Behaviors](#-vrc-face-tracking-parameter-behaviors)
  - [🧩 VRC PhysBone Collider Link](#-vrc-physbone-collider-link)
  - [🧩 VRC Random Trigger](#-vrc-random-trigger)
  - [🧩 VRC Remove Empty SubMenus](#-vrc-remove-empty-submenus)
  - [🧩 VRCFury Full Controller](#-vrcfury-full-controller)
  - [🧩 VRCFury Toggle](#-vrcfury-toggle)
- [Tools](#tools)
  - [🔧 Find Property Animations](#-find-property-animations)
  - [🔧 Simulate](#-simulate)
  - [🔧 UV Bake Tool](#-uv-bake-tool)
  - [🔧 VRC Gizmos](#-vrc-gizmos)
- [Development](#development)

# Avatar Prefabs
Prefabs and assets that add **advanced animations and interactive systems** to **VRChat avatars**.

A **prefab** is a ready-made object. To add one, drag it from the Project window onto the avatar in the **hierarchy**.

Terms:
- **Animator parameters** are used by the avatar's animations (its animator). **Expression parameters** are the ones VRChat saves and uses in the **Expression Menu**, the round menu opened in game.
- **Synced** means other players get the value too. ✔ means synced and ✖ means only the local user has it. Synced values use **bits** from the avatar's limited sync space.
- **Input** parameters are set by the avatar so the prefab can use them. **Output** parameters are set by the prefab, for use in the avatar's own animations.
- A **blendshape** (also called a shape key) is a saved shape of a mesh, like a smile or a closed eye.

---

## 📦 Ear Twitch Prefab

Adds **ear twitches** at random intervals. Built on a [🧩 VRC Random Trigger](#-vrc-random-trigger) component.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Use the **Output Animator Parameters** to drive animations.

### Optional Instructions
1. Add an expression parameter and toggle for `EarTwitchActive` to disable twitches.

### Added Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| VAP/Ear/Left_Twitch/Sync | Bool | Bool | ✔ | Syncs the left ear twitch |
| VAP/Ear/Right_Twitch/Sync | Bool | Bool | ✔ | Syncs the right ear twitch |

### Optional Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| EarTwitchActive | Bool | Bool | ✖ | Ear twitch toggle, on by default |

### Output Animator Parameters

| Property | Animator Type | Description |
|-|-|-|
| VAP/Ear/Left_Twitch | Float | Left ear twitch |
| VAP/Ear/Right_Twitch | Float | Right ear twitch |

> [!NOTE]
> Each output rises to `5` during a twitch.

---

## 📦 Face Tracking Prefab

> [!IMPORTANT]
> Requires **VRC Eye Look** component on the avatar.

VRChat drives and smooths the **Unified Expressions** blendshapes through the descriptor's **Blendshapes Sets**, so this prefab only handles the rest.

### Features
- Uses `13 synced bits`.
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

### Instructions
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

### Optional Instructions
1. Add corrective blendshapes named `[Blendshape][Blendshape]Corrective` (ex. `MouthClosed` + `LipPucker` → `MouthClosedLipPuckerCorrective`). The **Blendshape** tab of the prefab's **VRC Face Tracking Parameter Behaviors** lists them under **Generate Correctives Based on Tracking Keys** where any can be unchecked.
2. Use the **Output Animator Parameters** to drive other animations (ex. ears) from a separate FX controller.

### Included Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| EyeTrackingActive | Float | Boolean | ✔ | Eye tracking toggle |
| LipTrackingActive | Float | Boolean | ✔ | Lip tracking toggle |
| FT/EyeDilationEnabled | Float | Boolean | ✔ | Tracked pupil dilation toggle |
| FT/FacialExpressionsDisabled | Float | Boolean | ✔ | Disable Gestures toggle |
| FT/FaceTrackingEmulation | Float | Boolean | ✔ | Brow & squint emulation toggle; on by default |
| FT/PupilDilationEmulation | Float | Boolean | ✔ | Pupil dilation emulation toggle; on by default |
| UserEyeTrackingSensitivity | Float | Float | ✔ | **Eye Sensitivity**; `0` is 1× and `1` is 2× |
| VisemesSensitivity | Int | Int | ✔ | **Visemes Sensitivity**; `0` is full, `1` is 2/3 (default), `2` is 1/3 and `3` is 0 |
| FT/State/TrackingActive | Float | Boolean | ✖ | Whether tracking was on, so gestures only switch when tracking is toggled |

### Behavior Parameters

These are worked out from the tracking values with the formula shown.

| Property | Animator Type | Expression |
|-|-|-|
| VAP/FT/EyeSquintLeftRaw | Float | `EyeSquintLeft` |
| VAP/FT/EyeSquintRightRaw | Float | `EyeSquintRight` |
| VAP/FT/BrowExpressionLeftRaw | Float | `BrowInnerUpLeft - BrowLowererLeft` |
| VAP/FT/BrowExpressionRightRaw | Float | `BrowInnerUpRight - BrowLowererRight` |
| VAP/FT/PupilDilationRaw | Float | `(EyeDilationLeft + EyeDilationRight - EyeConstrictLeft - EyeConstrictRight) / 4 + 0.5` |

### Input Animated Animator Parameters

| Property | Animator Type | Description |
|-|-|-|
| VAP/EyeLidLeft | Float | From **VRC Eye Look** |
| VAP/EyeLidRight | Float | From **VRC Eye Look** |
| Touch/PupilFocus | Float | From the **Pupil Focus System Prefab** |

### Output Animator Parameters

| Property | Animator Type | Description |
|-|-|-|
| VAP/FT/EyeSquintLeft | Float | Left squint, tracked or emulated |
| VAP/FT/EyeSquintRight | Float | Right squint, tracked or emulated |
| VAP/FT/BrowExpressionLeft | Float | Left brow, tracked or emulated; `1` is raised and `-1` is lowered |
| VAP/FT/BrowExpressionRight | Float | Right brow, tracked or emulated; `1` is raised and `-1` is lowered |
| VAP/FT/PupilDilation | Float | Pupil dilation, tracked or emulated |
| VAP/FT/Smile | Float | Combined smile; `1` is a smile and `-1` is a frown |
| VAP/FT/Brow | Float | Combined brows; `1` is raised and `-1` is lowered |
| VAP/FT/Angry | Float | Combined anger; `1` is a lowered brow with nose sneer |
| VAP/FT/NoseSneer | Float | `(NoseSneerLeft + NoseSneerRight) / 2` |
| VAP/FT/SmileFrownLeft | Float | `max(MouthCornerPullLeft, MouthCornerSlantLeft * 0.3) - MouthFrownLeft` |
| VAP/FT/SmileFrownRight | Float | `max(MouthCornerPullRight, MouthCornerSlantRight * 0.3) - MouthFrownRight` |
| VAP/FT/MouthRaiserLower | Float | `MouthRaiserLower` |
| VAP/FT/MouthX | Float | `(MouthUpperRight + MouthLowerRight - MouthUpperLeft - MouthLowerLeft) / 2` |
| VAP/FT/JawX | Float | `JawRight - JawLeft` |
| VAP/FT/JawOpen | Float | `JawOpen` |
| VAP/FT/TongueOut | Float | `TongueOut` |
| VAP/FT/TongueX | Float | `TongueRight - TongueLeft`, limited to `±(0.5 + TongueOut * 0.5)` |
| VAP/FT/TongueY | Float | `TongueUp - TongueDown`, limited by how far the tongue is out |
| VAP/FT/TongueTwist | Float | `TongueTwistRight - TongueTwistLeft` |

---

## 📦 GoGo Loco Simplified Prefab

> [!IMPORTANT]
> Requires GoGo Loco `1.8.6` in the project

**GoGo Loco controllers and menus**, simplified and improved.

### Features
- Fixes the **Index controller finger tracking issue**
- Simplified **menu options**

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.

---

## 📦 Logarithmic Gestures Prefab

Adds **smoothed gesture values** for blend trees.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Use the **Output Animator Parameters** to drive animations.

### Optional Instructions
1. Add gesture overrides to the expression menu with `VAP Logarithmic Gestures Override Parameters`, `VAP Logarithmic Gestures Override Left Menu` and `VAP Logarithmic Gestures Override Right Menu`.

### Included Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| QuestControllers | Float | Boolean  | ✔ | Add with VRCFury to disable victory gestures & trigger weights

### Optional Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| GestureLeftOverride | Float | Integer | ✔ | Overrides the left gesture from the included menu |
| GestureRightOverride | Float | Integer | ✔ | Overrides the right gesture from the included menu |

### Output Animator Parameters

| Property | Animator Type | Description |
|-|-|-|
| VAP/GestureLeft | Float | Current left gesture |
| VAP/GestureRight | Float | Current right gesture |
| VAP/GestureLeft/Weight | Float | Smoothed left gesture weight |
| VAP/GestureRight/Weight | Float | Smoothed right gesture weight |
| VAP/GestureLeft/[Gesture] | Float | Smoothed value per left gesture: `Idle`, `Fist`, `Open`, `Point`, `Victory`, `Rock&Roll`, `Gun` and `ThumbsUp` |
| VAP/GestureRight/[Gesture] | Float | Smoothed value per right gesture: `Fist`, `Open`, `Point`, `Victory`, `Rock&Roll`, `Gun` and `ThumbsUp` |

---

## 📦 Pupil Focus System Prefab

Adds a **Face Proximity contact receiver** that constricts the pupils when something nears the face.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Place the contact receiver in front of the face, between the eyes.
3. Use the **Output Animator Parameters** to drive animations.

### Output Animator Parameters

| Property | Animator Type | Description |
|-|-|-|
| VAP/Touch/PupilFocus | Float | Smoothed face proximity |
| Touch/PupilFocus | Float | Raw face proximity |

---

## 📦 Raycast Floor Physbone Collider Prefab

Sets the floor PhysBone collider with a raycast. PhysBones are the bones that move on their own, like hair, ears and tails.

### Features
- Synced, saved `bool` toggle for the floor collider. On by default.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Add **Floor Physbone Collider** to the **Colliders** of any PhysBones that should hit the floor.

### Included Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| FloorCollider | Bool | Bool | ✔ | Floor collider toggle |

---

## 📦 Raycast Wall Physbone Collider Prefab

Sets the wall PhysBone collider with 2 raycasts aiming left and right.

### Features
- Synced `bool` toggle for the wall collider. Off by default for performance.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Add **Wall Physbone Collider** to the **Colliders** of any PhysBones that should hit walls.

### Included Expression Parameters

| Property | Animator Type | Expression Type | Synced | Description |
|-|-|-|-|-|
| WallCollider | Bool | Bool | ✔ | Wall collider toggle |

---

# Asset Prefabs

## 📦 Bell Sound System Prefab

Adds **movement-based bell sounds** to an asset.

### Instructions
1. Drag and drop the prefab into the asset's hierarchy.
2. Attach **Bell Sound** with a **VRCFury Armature Link**. It attaches at the root of the selected game object.
3. The included **PhysBone** is a sample and can be changed or replaced.
4. The included **Chest Collider** stops the bell clipping into the chest. Remove it if not needed.

---

## 📦 Heartbeat System Prefab

Adds a **heartbeat sound and visual display**.

### Features
- `Heartbeat/HR`: synced `int (8 bits)`, the heart rate from 0 to 255 that everyone hears and sees. Set from OSC or from the **Speed** radial in the menu.
- `HR`: local `int`, the OSC input for heart rate apps. Not synced; copied into `Heartbeat/HR` locally.
- `Heartbeat/Counter`: synced `bool (1 bit)`, toggles the heart rate counter.
- **Speed** and **Listen** radials are local only, so the prefab uses 9 synced bits in total.

### Instructions
1. Drag and drop the prefab into the avatar's hierarchy.
2. Place **Heartbeat Sound** at the chest.
3. Place **Heartbeat Counter** over the **left hand**, or remove its **VRCFury Armature Link** to attach it elsewhere.

---

# Components

These are added from **Add Component** > **VAP** in the **Inspector**. They are applied when the avatar is built and are removed from the uploaded avatar.

> [!IMPORTANT]
> Requires [NDMF](https://ndmf.nadena.dev) and [VRCFury](https://vrcfury.com) in the project. These are installed automatically.

When a component allows only one per avatar, the one closest to the avatar root is used.

## 🧩 Animation Combiner

Combines animations at build time. The animation files are never changed.

### Configuration
| Setting | Description |
|-|-|
| Source Animations Root | The object the source animations were recorded from. Left empty, the avatar root is used. Their paths are fixed at build time to work from the avatar root, so moving or renaming the object doesn't break them |
| Target Animation | The animation to change. It can't be one that only changes AAPs, or a placeholder whose only property starts with `_` |
| Mode | **Combine** adds the curves of the source to the target, and where both change the same property, the source is used. **Replace** uses only the curves of the source |
| With Source Animation | The animation combined into the target. It can't change AAPs |

At build time, a new animation is made with the settings and length of the target, and a longer source is compressed to fit. It replaces the target in every animator controller used on the avatar, like the avatar descriptor's controllers and **VRCFury Full Controllers**.

## 🧩 Rig Floor Adjuster

Moves the armature and the view position up or down at build time, and rebuilds the humanoid avatar to match. One per avatar.

### Configuration
| Setting | Description |
|-|-|
| Armature Height Offset | How far to move them, in meters |

## 🧩 Skinned Mesh Renderer

A **Skinned Mesh Renderer** is the component that shows a mesh that bends with bones and blendshapes. This replaces its inspector with only the settings worth changing for VRChat, and locks the rest to the recommended values.

Right-click a **Skinned Mesh Renderer** and pick **Wrap with VAP**, or add **VAP** > **Skinned Mesh Renderer (VAP)**. Use **Unwrap** from the component menu, or remove the component, to show the normal **Skinned Mesh Renderer** again.

### Configuration
| Setting | Description |
|-|-|
| Enabled | Turns the renderer on or off |
| Mesh, Root Bone, Bounds, Materials | Same as the **Skinned Mesh Renderer** |
| BlendShapes | Every blendshape of the mesh, with a search field. Empty blendshapes that move nothing and whose name starts with a symbol like `-`, `=` or `_` become folding group headers for the blendshapes below them. Right-click a header to expand or collapse the groups. **Show Active** lists only the blendshapes above 0 |
| Calculate Blendshape Normals | Only shown when the model's import settings have **Blend Shape Normals** set to `None`. Recalculates the normals and tangents of the listed blendshapes at build time, the way Blender shades them. **Copy** and **Paste** move the list as text, one blendshape per line |
| Cast Shadows | Whether the mesh casts shadows in worlds with realtime lights |
| Anchor Override | Where probes are sampled. Use the same transform on every mesh of the avatar so they are lit the same |
| Quality, Update When Offscreen, Skinned Motion Vectors, Receive Shadows, Light Probes, Reflection Probes, Dynamic Occlusion | Same as the **Skinned Mesh Renderer**. Each has a lock. Locked uses the recommended value, unlocked allows a custom one. Applied when wrapping and at build time. Recommended: **Receive Shadows** on, **Light Probes** and **Reflection Probes** `Blend Probes`, **Quality** `Auto`, **Update When Offscreen** off, **Skinned Motion Vectors** off, **Dynamic Occlusion** on |

## 🧩 VRC Avatar Descriptor Enhancements

Adds extra settings for the avatar's own **VRC Avatar Descriptor**. Add it to the avatar root, one per avatar.

### Configuration
| Setting | Description |
|-|-|
| Menu | Changes parameter defaults and removes menu items of the descriptor's **Expressions Menu** and **Expression Parameters**. The assets are never changed. Right-click a menu item to remove or restore it. A removed item keeps its default value, which can still be changed. Parameters used only by removed items are kept on the avatar but are no longer synced or saved, so everyone loads the default |
| Frame Time | Adds the [Frame Time](#frame-time) parameters to the avatar |
| Play Audio Clips | Sets the clips of every **VRC Animator Play Audio** behaviour in the descriptor's playable layers, without changing the controllers |
| Eye Look Parameters | Needs a [VRC Eye Look](#-vrc-eye-look) on the avatar. The parameter the animators use for each Eye Look parameter. At build time it is renamed to the Eye Look name in those animators, the menu and the expression parameters. The pupil dilation parameters are read directly instead: a left expression parameter left at `None` is added at build time, and a right one left at `None` uses the left one |

**Convert to Full Controller** in the component menu replaces this component with a **VAP VRCFury Full Controller** that has the same settings. The descriptor's playable layer controllers, Expressions Menu and Expression Parameters move to the Full Controller, and those fields of the descriptor are emptied.

## 🧩 VRC Contact Smoothing & VRC PhysBone Smoothing

Smooths one parameter of a **VRC Contact Receiver** or a **VRC PhysBone** on the same game object, and writes it to an output parameter. All smoothings are built into one generated **VAP Smoothing** layer that also holds the [Frame Time](#frame-time).

### Configuration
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

### Frame Time

Added when any smoothing exists, when a [VRC Eye Look](#-vrc-eye-look) builds pupil dilation, or when **Frame Time** is turned on in a [VRC Avatar Descriptor Enhancements](#-vrc-avatar-descriptor-enhancements) or [VRCFury Full Controller](#-vrcfury-full-controller). Animators can use these parameters, and each Full Controller gets the ones its animators use as globals.

| Property | Animator Type | Description |
|-|-|-|
| VAP/Smooth/Touch | Float | Smoothing factor for touch, speed `8` |
| VAP/Smooth/Gesture | Float | Smoothing factor for gestures, speed `20` |
| VAP/Time/FrameTime | Float | Seconds the last frame took |
| VAP/Smooth/StepSizeOne | Float | Seconds since the last frame, for counting time |

Custom factors can be added in the **Frame Time** section, named after the parameter the animators use. They don't need to be global. At build time, matching parameters in that component's animators are renamed to `VAP/Smooth/Speed<value>` for **Smoothing** or `VAP/Smooth/Linear<value>` for **Linear**, and made global.

## 🧩 VRC Eye Look

Handles the eye rotations and blinking, from both VRChat's simulated eye tracking and the user's own eye tracking. At build time it also sets up the avatar descriptor's **Eye Look** and **Face Tracking**, and creates 5 behavior parameters.

With **Dilation Range** on, the avatar's own animators can read each pupil's dilation after **Dilation Range** from the **Left Dilation** and **Right Dilation** outputs, from `0` (constricted) to `1` (dilated).

### Configuration

#### Eye Rotations

The range the eyes turn, using the humanoid eye muscles. Starts with the eye limits from the rig's **Muscles & Settings**.

| Setting | Description |
|-|-|
| Min & Max | Changing one changes the rig's eye limits to match at build time. Without a humanoid rig, values that weren't changed show `0` |
| Preview | Shows a **VAP Eye Look** panel in the Scene view to aim the eyes |

#### Blendshapes

The eyes also move these blendshapes on every mesh of the avatar that has them. A field left empty uses the default name.

| Setting | Description |
|-|-|
| Eye Look Blendshapes | Shape the face around the eyes as they look around, like the eyelids following the eyes. Defaults to `EyeLookUpLeft`, `EyeLookDownLeft`, `EyeLookInLeft`, `EyeLookOutLeft` and the same for Right. These are what **Eye Look Fade** fades |
| Eye Rotate Blendshapes | Turn the eyes themselves, for eyes that are rotated by blendshapes instead of bones. Defaults to `EyeRotateUpLeft`, `EyeRotateDownLeft`, `EyeRotateInLeft`, `EyeRotateOutLeft` and the same for Right |

#### Eye Look Fade

Some eye blendshapes look wrong combined with the `EyeLook*` blendshapes. At build time, every animation that moves one listed here also fades the `EyeLook*` blendshapes, following how far it is moved.

| Setting | Description |
|-|-|
| Slider | How much to fade |
| Left Eye, Right Eye or Both Eyes | Which eyes it fades |
| Up & Down or Whole | **Up & Down** (the default) fades only the up and down `EyeLook*` blendshapes, **Whole** fades all of them |
| Eye button | Shown while **Preview** is on. Sets the blendshape to full and applies its fade. One **Left Eye** and one **Right Eye** entry can be previewed together |

#### Blinking

Each setting has a lock. Locked uses the recommended value, unlocked allows a custom one.

| Setting | Description |
|-|-|
| Duration | Seconds a whole blink takes, picked at random in between, `0.05` to `1`. Default `0.25` and `0.55` |
| Phases | Share of the duration spent in **Close**, **Hold** and **Open**. Default `25%`, `15%` and `60%` |
| Repeat Chance | Chance a blink repeats, rolled again after each repeat. Default `0.3` |
| Max Repeats | Most times a blink can repeat in a row, `0` to `2`. Default `1` |
| Repeat Interval | Seconds before a repeat, picked at random in between, `0` to `1`. Default `0.15` and `0.35` |

#### Blink Behavior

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

#### Dilation Range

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

#### Blink Dilation

Blendshapes that close the eyes. At build time, every animation that moves one of them also dilates that eye's pupil. Past `0.9`, the pupil dilates by **Amount**. This builds as an **Ease** tree on top of **Pupil Behavior**, with **Amount** as its range. It is smoothed in two passes with the `Touch` [Frame Time](#frame-time) factor.

| Setting | Description |
|-|-|
| Amount | How much the pupils dilate, `0` to `1`. Default `0.25` |
| Use Eyelid Tracking | Off by default. Also dilates when `VAP/EyeLidLeft` or `VAP/EyeLidRight` is shut past the same point, whichever of the two is more shut |
| Left Eye, Right Eye or Both Eyes | Which pupils it dilates |

#### Pupil Behavior

Moves the pupils from parameters with the same graph as **Blink Behavior**, edited in the **Pupil Behavior** window. Each eye has its own entries: **Entry Left** and **Entry Right**, and every **Ease** and **Direct** entry is for one eye. Each **Dilation** node has one value: from `0` to `1` in **Entry** trees, and from `-1` (constricts) to `1` (dilates) in **Ease** and **Direct** trees. Moving a node between them converts its value. Parameters should already be smoothed.

| Entry | Description |
|-|-|
| Entry (green) | Sets the dilation from its tree, on the same scale as the parameters: `0` constricts fully, the **Neutral Value** changes nothing and `1` dilates fully. Without a tree it stays at the **Neutral Value** |
| Ease (pink) | Fades out within its own largest value of fully constricted or fully dilated. For example, a `-0.25` value takes `0.5` to `0.25` and `0.25` to `0`. Halfway along its parameter it takes `0.125` from `0.5` but only `0.0625` from `0.125`. The range comes from the tree's lowest and highest values |
| Direct (yellow) | Added on top after every **Ease** entry of its eye and **Blink Dilation**, kept within **Dilation Range** |

Old lists convert on their own. **Eased Additive** entries become **Ease** entries and **Linear Additive** entries become **Direct** entries, each with a Left and a Right **1D** tree on its parameter. One-eye entries leave the other eye at `0`. **Linear Additive** amounts now add after easing instead of before. The first edit saves the trees.

The parameter names below are the defaults. The **Eye Look Parameters** section of a [VRC Avatar Descriptor Enhancements](#-vrc-avatar-descriptor-enhancements) or [VRCFury Full Controller](#-vrcfury-full-controller) can use other names for all of them except `VAP/Pupil/LeftBlink`, `VAP/Pupil/RightBlink`, `VAP/EyeLook/BlinkTotalLeft`, `VAP/EyeLook/BlinkTotalRight`, `VAP/Pupil/LeftTotal` and `VAP/Pupil/RightTotal`.

<details>
<summary><b>Expression Parameters Inputs</b></summary>

| Property | Type | Range | Values |
|-|-|-|-|
| UserEyeTrackingSensitivity | Float | 0 to 1 | 0 moves the eyes as far as the tracking says, 1 doubles how far they move. Only used while the user's own eye tracking is on. |
| EyeLook/Derp | Float | 0 to 1 | 0 is normal, 1 makes the eyes point apart, the left eye out to the left and the right eye out to the right. |
| EyeLook/Blinking | Bool | Off or On | On blinks whenever VRChat's simulated eye tracking blinks, Off keeps the eyelids open. On by default. Not used while the user's own eye tracking is on. |
| EyeLook/LeftDilation | Float | 0 to 1 | The user's dilation of the left eye: where neutral lands, with `0` and `1` staying in place. Defaults to the **Neutral Value** (`0.5`), which changes nothing. Saved and synced. Added at build time when it doesn't exist. |
| EyeLook/RightDilation | Float | 0 to 1 | Same for the right eye. When it is `None`, the right eye uses the left one. |

The dilation parameters are only used when the pupil dilation is built.

</details>

<details>
<summary><b>Animator Parameter Inputs</b></summary>

For advanced setups. Animations can set these directly instead of using **Eye Look Fade** and **Blink Behavior**.

| Property | Type | Range | Values |
|-|-|-|-|
| VAP/EyeLook/ShutLidLeft | Float | 0 to 1 | 1 shuts the left eyelid without eye tracking. Only used when **Blink Behavior** has no **Entry Left** tree. |
| VAP/EyeLook/ShutLidRight | Float | 0 to 1 | Same for the right eyelid. |
| VAP/EyeLook/LeftFade | Float | 0 to 1 | Fades the left eye's `EyeLook*` blendshapes in all directions, 1 fades them fully. **Eye Look Fade** sets it in animations at build time. |
| VAP/EyeLook/RightFade | Float | 0 to 1 | Same for the right eye. |
| VAP/EyeLook/LeftVerticalFade | Float | 0 to 1 | Fades only the up and down `EyeLook*` blendshapes of the left eye. **Eye Look Fade** sets it in animations at build time. |
| VAP/EyeLook/RightVerticalFade | Float | 0 to 1 | Same for the right eye. |
| VAP/Pupil/LeftBlink | Float | 0 to 1 | How closed the left eye is for **Blink Dilation**. Past `0.9`, the left pupil gets its blink dilation. **Blink Dilation** sets it at build time in every animation that moves one of its blendshapes. With **Use Eyelid Tracking**, `VAP/EyeLidLeft` shut past the same point also counts. |
| VAP/Pupil/RightBlink | Float | 0 to 1 | Same for the right eye. |

</details>

<details>
<summary><b>Animator Parameter Outputs</b></summary>

| Property | Type | Range | Values |
|-|-|-|-|
| VAP/EyeLeftX | Float | -1 to 1 | -1 looks fully left, 0 looks straight ahead, 1 looks fully right. Left and right are from the avatar's point of view. |
| VAP/EyeLeftY | Float | -1 to 1 | -1 looks fully down, 0 looks straight ahead, 1 looks fully up. |
| VAP/EyeRightX | Float | -1 to 1 | -1 looks fully left, 0 looks straight ahead, 1 looks fully right. Left and right are from the avatar's point of view. |
| VAP/EyeRightY | Float | -1 to 1 | -1 looks fully down, 0 looks straight ahead, 1 looks fully up. |
| VAP/EyeLidLeft | Float | 0 to 1 | 0 is fully shut, 0.75 is normally open, 1 is wide open. It follows the user's tracked left eyelid, or the blinking and **Blink Behavior** without eye tracking. **Blink Behavior** trees can push it below 0, so it is best read through 1D or 2D blend trees or transitions, which treat anything below 0 as 0. |
| VAP/EyeLidRight | Float | 0 to 1 | 0 is fully shut, 0.75 is normally open, 1 is wide open. It follows the user's tracked right eyelid, or the blinking and **Blink Behavior** without eye tracking. **Blink Behavior** trees can push it below 0, so it is best read through 1D or 2D blend trees or transitions, which treat anything below 0 as 0. |
| VAP/EyeLook/BlinkTotalLeft | Float | -1 to 1 | How shut **Blink Behavior**'s **Entry Left** has the left eyelid. Only added when an **Ease Left** entry has a tree. |
| VAP/EyeLook/BlinkTotalRight | Float | -1 to 1 | Same for the right eyelid. |
| VAP/Pupil/LeftDilation | Float | 0 to 1 | The left pupil's dilation after **Dilation Range**. 0 is constricted, 1 is dilated. At rest it is the user's dilation setting, kept within the range. |
| VAP/Pupil/RightDilation | Float | 0 to 1 | Same for the right pupil. |
| VAP/Pupil/LeftTotal | Float | -1 to 2 | The left pupil's dilation with **Direct Left** entries, before **Dilation Range**. Only added when a **Direct Left** entry has a tree. |
| VAP/Pupil/RightTotal | Float | -1 to 2 | Same for the right pupil. |

After Eye Sensitivity, each eye's X and Y are limited together to a round range, so looking straight left, right, up or down still reaches `1`, but a full diagonal comes out at about `0.71` on both.

</details>

## 🧩 VRC Eye Look Deprecated Compatibility

Makes **VRC Eye Look** use the parameter names of the old **VAP Better Blink** and **VAP Eye Rotation** prefabs, so menus and animations made for them keep working.

### Configuration
| Setting | Description |
|-|-|
| VAP Better Blink | Uses the parameter names of the old **VAP Better Blink** prefab. On by default |
| VAP Eye Rotation | Uses the parameter names of the old **VAP Eye Rotation** prefab. On by default |

### Parameters

With **VAP Eye Rotation** on:

| Property | Type | Range | Values |
|-|-|-|-|
| Derp | Float | 0 to 1 | Expression parameter used instead of `EyeLook/Derp`. |
| VAP/EyeLook/LeftEaseOut | Float | 0 to 1 | Animator input used instead of `VAP/EyeLook/LeftFade`. Fades the left eye's `EyeLook*` blendshapes in all directions, 1 fades them fully. **Eye Look Fade** is turned off. |
| VAP/EyeLook/RightEaseOut | Float | 0 to 1 | Same for the right eye, instead of `VAP/EyeLook/RightFade`. |
| VAP/EyeLook/LeftVerticalEaseOut | Float | 0 to 1 | Animator input used instead of `VAP/EyeLook/LeftVerticalFade`. Fades only the up and down `EyeLook*` blendshapes of the left eye. |
| VAP/EyeLook/RightVerticalEaseOut | Float | 0 to 1 | Same for the right eye, instead of `VAP/EyeLook/RightVerticalFade`. |
| VAP/FT/EyeLeftX, VAP/FT/EyeLeftY, VAP/FT/EyeRightX, VAP/FT/EyeRightY | Float | -1 to 1 | Animator outputs with the same values as `VAP/EyeLeftX`, `VAP/EyeLeftY`, `VAP/EyeRightX` and `VAP/EyeRightY`. |

With **VAP Better Blink** on:

| Property | Type | Range | Values |
|-|-|-|-|
| BlinkActive | Bool | Off or On | Expression parameter used instead of `EyeLook/Blinking`. |
| VAP/BlinkLeftOverride | Float | 0 to 1 | Animator input. 1 shuts the left eyelid without eye tracking. **Blink Behavior** is turned off. |
| VAP/BlinkRightOverride | Float | 0 to 1 | Same for the right eyelid. |
| VAP/BlinkLeft | Float | 0 to 1 | Animator output. 0 is open, 1 is fully shut. |
| VAP/BlinkRight | Float | 0 to 1 | Same for the right eyelid. |
| VAP/FT/EyeLidLeft, VAP/FT/EyeLidRight | Float | 0 to 1 | Animator outputs with the same values as `VAP/EyeLidLeft` and `VAP/EyeLidRight`. |

## 🧩 VRC Face Tracking BlendShape Set

Adds a **Blendshapes Set** to the avatar descriptor's **Face Tracking** at build time, so prefabs can bring their own. It has the same settings as the descriptor's Blendshapes Sets. Its name can't be used by another set on the avatar.

### Configuration
| Setting | Description |
|-|-|
| Auto-Fill Format | Fills the set from blendshapes named after the tracking keys. `*` is the key name, so `*Debug` maps `JawOpen` to `JawOpenDebug`. Left empty, auto-fill is off |

## 🧩 VRC Face Tracking BlendShape Set Hook

Renames blendshapes named after tracking keys in a format (ex. `JawOpenHook`) to the blendshape a Blendshapes Set uses for that key, so they move with it. Keys the set leaves empty only lose the format (ex. `MouthClosedHook` becomes `MouthClosed`).

### Configuration
| Setting | Description |
|-|-|
| Target Blendshapes Set | The set whose blendshapes are used |
| Face Tracking Meshes | The meshes whose blendshapes are renamed |

## 🧩 VRC Face Tracking Parameter Behaviors

Adds **Parameter Behaviors** to the avatar descriptor's **Face Tracking** at build time.

### Configuration
| Setting | Description |
|-|-|
| Blendshapes Set | Used by every behavior, unless **Per Behavior** is on |
| Animator, Blend Set and Blendshape | Tabs that hold normal Parameter Behaviors |
| Tracking Key | Tab that limits, by Max or Min, every blendshape a Blendshapes Set uses for a tracking key or a group of keys (ex. `LipFunnel`) |
| Generate Correctives Based on Tracking Keys | Under the **Blendshape** tab, on by default. Adds behaviors for blendshapes on the face tracking meshes named after two of the set's blendshapes followed by `Corrective` or `Morph` (ex. `MouthClosedLipPuckerCorrective`), driven by both. Uncheck any to leave it out |
| Copy All and Paste | Copy behaviors between components |

## 🧩 VRC PhysBone Collider Link

Links colliders to the **VRC PhysBones** on the same game object at build time. Existing entries are kept, and ones already in a list are skipped. With several **VRC PhysBones** on the game object, all of them are linked.

### Configuration
| Setting | Description |
|-|-|
| Add Collisions | Adds the colliders each row finds to the **Colliders** |
| Ignore Global Collision | Adds the **VRC PhysBones** to the ignored PhysBones of the global colliders each row finds |
| By Bone | Finds the **VRC PhysBone Colliders** whose **Root Transform** is the humanoid bone |
| By Bone Name | Finds the **VRC PhysBone Colliders** whose **Root Transform** is the first object in the armature with that name |
| By Name | Finds the **VRC PhysBone Colliders** on the first object of the avatar with that name |

## 🧩 VRC Random Trigger

Sets one of its output parameters at random intervals. Built into its own FX layer at build time.

### Configuration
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

## 🧩 VRC Remove Empty SubMenus

Removes every sub menu control of the avatar's menu that ends up with nothing inside at build time.

## 🧩 VRCFury Full Controller

A **VRCFury Full Controller** with the same **Menu**, **Frame Time**, **Play Audio Clips** and **Eye Look Parameters** sections as the [VRC Avatar Descriptor Enhancements](#-vrc-avatar-descriptor-enhancements), applied to the controllers, menus and parameters of that Full Controller. Right-click an existing **VRCFury** Full Controller and pick **Wrap with VAP**. Use **Unwrap** from the component menu to go back to a plain VRCFury component. Menu overrides are lost.

### Configuration
| Setting | Description |
|-|-|
| Menu Path | Moves its menus to another folder. Only the folder shared by every menu can be changed (ex. `Clothes/Underwear` and `Clothes/Top` share `Clothes`), and it is locked when they share none |

## 🧩 VRCFury Toggle

A **VRCFury Toggle** with the ability to override the **Default** value it starts at. Right-click an existing **VRCFury** Toggle and pick **Wrap with VAP**. Use **Unwrap** from the component menu to go back to a plain VRCFury component.

### Configuration
| Setting | Description |
|-|-|
| Menu | The toggle's menu item and its synced bits. Its checkbox or slider sets the start value, and can be changed on prefab instances |
| Menu Path | Moves the toggle to another folder. Only the folder can be changed, the toggle keeps its name |

---

# Tools

Editor tools that only help while working in Unity. They don't change the avatar.

## 🔧 Find Property Animations

Finds every animation in the project that changes a property.

### Instructions
1. Right-click a property in the Inspector, like a PhysBone setting or a blendshape, and pick **Find Animations Using This Property**.
2. For fields that can't be right-clicked, like a PhysBone's Rotation, open the component's **⋮** menu and pick **Find Animations Using This Component**. It lists every animation that changes that component, or turns its game object on or off.
3. A window lists each animation that changes it, with the path and property it uses.

Animations are matched by the object's name and the property, not the full path, so animations recorded from any root are found.

## 🔧 Simulate

A Scene view panel shown in play mode that simulates VRChat's blinking and tracking on avatars driven by [Gesture Manager](https://github.com/BlackStartx/VRC-Gesture-Manager). Changes made in play mode are not saved.

### Settings
| Setting | Description |
|-|-|
| Simulate Blink | Blinks like VRChat's simulated eye tracking while **Eye Tracking** is off. Its arrow sets the interval. Also in **Tools** > **VAP** > **Simulate VRChat Blink** |
| Eye Tracking | Turns on `UserEyeTracking`. Its arrow opens the eye look of each eye and the eye tracking keys. The eye look always applies, the keys only while on |
| Face Tracking | Turns on `UserFaceTracking`. Its arrow opens the face tracking keys, only while on |

Each key moves the avatar descriptor's **Blendshapes Sets** and **Parameter Behaviors**.

## 🔧 UV Bake Tool

Rebakes a texture from one UV map of a model to another, using [Blender](https://www.blender.org) in the background. Works on Windows, macOS and Linux.

### Instructions
1. Open **Tools** > **VAP** > **UV Bake Tool**.
2. Set **Blender** to the Blender executable, or click **Find** to look for it.
3. Pick the FBX **Model**. Its materials and UV maps are read from the file; click **Refresh** after re-exporting it.
4. Pick the **Material**, the **From UV** the texture is laid out on, the **To UV** to bake it onto, and the **Texture**.
5. Click **Bake**.

The result is saved next to the texture as `<texture>_<model>_<To UV>`, with the same size, file format and import settings.

### Settings
| Setting | Description |
|-|-|
| Margin (px) | How far the baked color extends past each UV island. Raise it if islands get dark edges |
| Bake Device | `Auto` uses the GPU when Blender finds one. Use `CPU` if the result comes out patchy or purple |

## 🔧 VRC Gizmos

Shows the VRChat SDK's gizmos of **VRC PhysBone**, **VRC PhysBone Collider**, **VRC Contact Sender** and **VRC Contact Receiver** components in the Scene view without selecting them, and can draw the avatar descriptor's colliders. Disabled components are skipped.

### Instructions
1. If the **VRC Gizmos** panel isn't shown, hover the Scene view and press the `` ` `` key (or click the Scene tab's **⋮** > **Overlay Menu**) and turn it on.
2. Turn on the needed toggles: cursor, pin and avatar.
3. Select a bone, or the object a component is on, then click the arrow next to the pin. It lists the PhysBones, colliders and contacts that target it or sit on it, to pin or unpin.

### Settings
| Setting | Description |
|-|-|
| Cursor | On: only draws what is selected (PhysBones whose root transform or any bone under it is selected, colliders and contacts whose root transform is selected, and components on the selected object). Off: draws every PhysBone, collider and contact |
| Pin | Draws pinned PhysBones, colliders and contacts while the cursor is on. Its arrow opens the list of selected and pinned ones |
| Avatar | Also draws the colliders set on every avatar descriptor (head, torso, hands, feet and fingers) |
| Clear Pins | Under the pin list, unpins everything |

PhysBones, colliders and contacts also get a pin icon in their component header. Pins are saved per project on this computer.

---

# Development

Run `git config core.hooksPath .githooks` once after cloning, so C# files in the package are formatted on commit.

To format every file, braces included, run `dotnet.exe format style VAP.Runtime.csproj --diagnostics IDE0011 --severity warn`, `dotnet format whitespace VAP.Runtime.csproj`, and the same two with `VAP.Tools.Editor.csproj`. These need the project files Unity makes.
