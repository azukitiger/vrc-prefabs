# Version 3.11.5
- Github pages.

# Version 3.11.4
- Fix missing bell sound on Unity 2022.

# Version 3.11.3
- Add ignore global collision to physbone link.

# Version 3.11.2
- New component for linking physbone colliders.

# Version 3.10.3
- Fix Search Bar for Unity 2022.
- Fix icons.
- Face tracking simulation.
- Update UI for many components.

# Version 3.9.6
- UI improvements.
- Better component layouts.

# Version 3.9.2
- Made play audio clips draggable.
- Added hidden fields to Skinned Mesh Renderer.
- Added more validations to context menus.
- New lock buttons to use recommended values on certain components.

# Version 3.9.0
- Improved Blinking and Random Triggers.

# Version 3.8.8
- Updated default values of Eye Look component.
- Disable repeat config when max set to 0.

# Version 3.8.6
- Improved Random Trigger & Blink features.
- Add support for repeat delay.

# Version 3.8.3
- Improve Random Trigger component.
- Allow configuring what the Neutral value is for pupils.
- Fixed wrapping components reloading when making reverts.
- Replaced lists with graphs for Blink & Pupil behaviors.

# Version 3.7.7
- Fixed missing blendshapes for Brow movement.
- Fixed UI bug when changing Rotation Values VRC in Eye Look component.
- Create VAP Full Controllers as last child objects.
- Unity 2022 fix for VRC Gizmos.
- Replaced Pupil Dilation Prefab with VRC Eye Look.

## Version 3.6.0
- Deprecate Transform section for smoothing components.
- UI updates.
- Added dialog box before converting VRC Avatar Descriptor Enhancements to VRCFury Full Controller.
- Updated order of items for VRC Avatar Descriptor Enhancements & VRCFury Full Controller.
- Fix Smoothing compatibility will non-global physbone & contacts under Full Controllers.
- Added Global FrameTime.
- Improve VRC Eye Look component.
- Clamped eye rotation for diagonals.
- Deprecated Better Blink prefab & Eye Rotation prefab.
- Added VRC Eye Look component.

## Version 3.3.3
- Fixed VRC Contact & Physbone smoothing parameter names.
- Animation property finder tool.
- Improved blendshape list viewer.
- Added `VAP/GestureRight/Idle` to logarithmic gestures.
- Fixed logarithmic gestures parameters not set as synced.
- Added  Animation Combiner component.

## Version 3.2.1
- Disable face tracking debug on upload.
- Avatar eyes are only controlled by one eye direction for non-face tracking.
- Deprecated mesh matcap.
- Updated derp blendtree.

## Version 3.1.18
- Update Menu tooltips.
- Changes to Menu feature.
- Unity 2022 fix.
- Fixed light mode colors for UI.
- Improve performance of Wall Collider animator.
- Fixed bug where menu path field is locked for toggles with no menu path.
- Allow overriding menu paths for VRCFury full controllers & toggles.
- Handle edge case to avoid double wrap.
- Added more context menu options for Menu.
- Parameters are unsynced and not saved instead of removed for VAP components.
- Fixed recording not working for Skinned Mesh Renderer.
- Rebranding.
- Update UI colors.
- New Skinned Mesh Renderer component with better features.
- Display Physbone colliders & Avatar colliders.
- Deprecated prefabs that can be replaced by components.
- Tail wag can no longer be animated if it's off.
- Added new VAP components for smoothing physbone and contacts parameters.
- Cleaned up UV Bake Tool.
- Physbone Gizmos now supports Contacts & improved Physbone Gizmos tool.

## Version 3.0.13
- Set PupilDilationFoward value to 0.5 by default in animator.
- Improved Dilation Tracking blending with Emulated Dilation.
- Updated Face Tracking Parameter Behaviors to handle auto corrective behaviors.
- Added Viseme sensitivity control.
- Eye Rotation Sensitivity changed to only affect User Eye Tracking.
- Added new toggle for Pupil Dilation Emulation (enabled by default), can be combined with Dilation Tracking.
- VRChat Face Tracking implementation!
- Improved Ear Twitch logic.
- Custom eye blink no longer uses a bit parameter.
- Removed old face tracking implementation.

## Version 2.0.4
- Improved sound quality of audio files.
- Improved Blendtree Smoothing to be accurate across framerates (gestures, interactions & facetracking).
- Updated blinking to transition logarithmically instead of linearly, increased delay for blinking.
- Added TongueRoll support for Face Tracking.
- Added complimentary Eye Look blendshape support.
- Added Pupil Smoothing prefab.
- Reduce size of contact for pupil focus.
- Update GogoLoco menus.
- Removed Feral animations.
