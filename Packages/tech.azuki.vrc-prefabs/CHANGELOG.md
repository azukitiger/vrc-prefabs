## Version 3.5.1
- Global FrameTime.

## Version 3.5.0
- Automatic Eye Look settings.

## Version 3.4.2
- Improve VRC Eye Look component.

## Version 3.4.1
- Clamped eye rotation for diagonals.

## Version 3.4.0
- Deprecated Better Blink prefab & Eye Rotation prefab.
- Added VRC Eye Look component.

## Version 3.3.3
- Fixed VRC Contact & Physbone smoothing parameter names.

## Version 3.3.2
- Animation property finder tool.

## Version 3.3.1
- Improved blendshape list viewer.

## Version 3.3.0
- Added `VAP/GestureRight/Idle` to logarithmic gestures.
- Fixed logarithmic gestures parameters not set as synced.
- Added  Animation Combiner component.

## Version 3.2.1
- Disable face tracking debug on upload.

## Version 3.2.0
- Avatar eyes are only controlled by one eye direction for non-face tracking.
- Deprecated mesh matcap.
- Updated derp blendtree.

## Version 3.1.18
- Update Menu tooltips.

## Version 3.1.17
- Changes to Menu feature.

## Version 3.1.16
- Unity 2022 fix.

## Version 3.1.15
- Fixed light mode colors for UI.

## Version 3.1.14
- Improve performance of Wall Collider animator.

## Version 3.1.13
- Fixed bug where menu path field is locked for toggles with no menu path.

## Version 3.1.12
- Allow overriding menu paths for VRCFury full controllers & toggles.

## Version 3.1.11
- Handle edge case to avoid double wrap.

## Version 3.1.10
- Added more context menu options for Menu.

## Version 3.1.9
- Parameters are unsynced and not saved instead of removed for VAP components.

## Version 3.1.8
- Menu style changes.

## Version 3.1.7
- UI/UX changes for VRC Gizmos.

## Version 3.1.6
- Fixed recording not working for Skinned Mesh Renderer.

## Version 3.1.5
- UI/UX improvements.

## Version 3.1.4
- Improve VRC gizmos tool.

## Version 3.1.3
- Rebranding.

## Version 3.1.2
- Update UI colors.

## Version 3.1.1
- New Skinned Mesh Renderer component with better features.
- Display Physbone colliders & Avatar colliders.
- Improve UI slightly of Physbone & Contact Gizmos.

## Version 3.1.0
- Deprecated prefabs that can be replaced by components.
- Tail wag can no longer be animated if it's off.
- Added new VAP components for smoothing physbone and contacts parameters.
- Improved Physbone Gizmos tool.
- Cleaned up UV Bake Tool.
- Physbone Gizmos now supports Contacts.

## Version 3.0.13
- Set PupilDilationFoward value to 0.5 by default in animator.

## Version 3.0.12
- Added missing derp eye rotations to FX controller.

## Version 3.0.11
- Improved Dilation Tracking blending with Emulated Dilation.

## Version 3.0.10
- Fixed issue where dilation could be incorrect for remote users.

## Version 3.0.9
- Updated Face Tracking Parameter Behaviors to handle auto corrective behaviors.

## Version 3.0.8
- Added Viseme sensitivity control.

## Version 3.0.7
- Fixed Eye Rotation Sensitivity not working for Additive Controller.
- Fixed Eyelid movement.
- Eye Rotation Sensitivity changed to only affect User Eye Tracking.
- Added new toggle for Pupil Dilation Emulation (enabled by default), can be combined with Dilation Tracking.

## Version 3.0.6
- Remove GogoLoco as dependency.

## Version 3.0.5
- Fixed compilation errors.

## Version 3.0.4
- VRChat Face Tracking implementation!
- Improved Ear Twitch logic.
- Custom eye blink no longer uses a bit parameter.
- Removed old face tracking implementation.

## Version 2.0.4
- Improved sound quality of audio files.

## Version 2.0.3
- Fixed remote smoothing for deprecated FT controller.

## Version 2.0.2
- Updated default size of nose boop.

## Version 2.0.1
- Set delay blinking from 2.5 - 4 seconds.
- Fixed blinking issues.

## Version 2.0.0
- Improved Blendtree Smoothing to be accurate across framerates (gestures, interactions & facetracking).
- Updated blinking to transition logarithmically instead of linearly, increased delay for blinking.
- Added TongueRoll support for Face Tracking.
- Added complimentary Eye Look blendshape support.
- Added Pupil Smoothing prefab.
- Reduce size of contact for pupil focus.
- Update GogoLoco menus.
- Removed Feral animations.

## Version 1.8.0
- Moved current version of VRCFT Unified Expression controller to `Deprecated` status to replace TongueOut & JawOpen helper with a corrective shape key: `TongueOutJawOpenCorrective`

## Version 1.7.10
- Removed `VAP/FT/EyeLidNeutralLeft` & `VAP/FT/EyeLidNeutralRight`.
- Removed wrong blendshapes on `Reset Unified Expressions Eyes` animation.
- Added `Override Unified Expressions Blendshapes Eye Tracking` animation.

## Version 1.7.9
- Remove tiling logic.

## Version 1.7.8
- UV Bake Tool fixes.

## Version 1.7.7
- UV Bake Tool AMD fix.

## Version 1.7.6
- New icons.

## Version 1.7.5
- Re-organized Gogo Loco.

## Version 1.7.4
- Added extra FT animations for additions.

## Version 1.7.3
- Delay Tracking Control fix by a second.

## Version 1.7.2
- Fixed Tracking Control changes when standalone.

## Version 1.7.1
- Added UV Bake tool.

## Version 1.7.0
- Re-organize files.

## Version 1.6.16
- Fix eye dilation.

## Version 1.6.15
- Remove `MouthRaiserUpper` & `MouthRaiserLower` 

## Version 1.6.14
- Fix Mouth Dimple blend tree.

## Version 1.6.13
- Eye dilation sad threshold update.

## Version 1.6.12
- Emulation Squint improvements.

## Version 1.6.11
- MouthUpperUp & MouthLowerDown now limited by MouthRaiserLower.
- MouthRaiserUpper & MouthRaiserLower now limited by LipFunnel.
- Removed LipSuckUpperMouthClosedCorrective & LipSuckLowerMouthClosedCorrective blendshapes.

## Version 1.6.10
- Fixed missing jaw forward blenshape animation.

## Version 1.6.9
- Many Face Tracking improvements and features.
- Fixed eye condition when Eye Tracking is off & Facial Expressions Disabled is on.
- Added EyeTrackingActive, ExpressionTrackingActive & LipTrackingActive animator parameters.
- Only turn on Facial Expressions Disabled when both Eye Tracking & Lip Tracking are on.
- Greatly improved FT emulation.

## Version 1.5.3
- Removed unused animations.
- Added blendshape offset tool.
- Fixed visemes toggle not working after switching worlds.

## Version 1.5.2
- Adjusted Bell System to be less annoying.

## Version 1.5.1
- Feral Toggle is now saved between worlds.

## Version 1.5.0
- Updated collider tags for Eye Poke, Foot Poke & Node Boop.
- Added Muzzle Global Collider Prefab.
- Updated Foot Poke Contact Receivers to be box shape type.
- Added Pupil Focus System Prefab.
- Disabled controller trigger weights when using menu gesture overrides.

## Version 1.4.23
- Fixed Left Gesture Victory behavior with Mayu.

## Version 1.4.23
- New Quest Controllers toggle to disable gesture weight & victory gestures.

## Version 1.4.22
- Only override Unified Expression blendshapes when tracking is active.

## Version 1.4.21
- Updated Floor Collider to disable on miss.

## Version 1.4.20
- Wall Collider no longer on by default for performance.

## Version 1.4.19
- Fixed gesture weights affecting gesture lock.
- Fixed rotation not being applied to floor collider.

## Version 1.4.18
- Fix remote tongue blep.

## Version 1.4.17
- Re-added local smoothing & remote testing toggles.

## Version 1.4.16
- Set icon size to 256.

## Version 1.4.15
- New icons for VRCFT.
- Fixed Tongue Out limit for VRCFT animator.
- Fixed VRCFT Local Smoothing slider now saved between worlds.
- Added Face Tracking Blep Gesture toggle.
- Updated Wall Raycast animator & fixed VRCFury update breaking parameter name.
- Disabled mipmaps for icons.

## Version 1.4.14
- Fixed visemes for VRCFT.

## Version 1.4.13
- Increased bell sound volume.
- Removed Remote Testing toggle for VRCFT prefab.
- Face Tracking Emulation toggle is off by default.
- Face Tracking Local Smoothing slider removed by default.
- Moved Face Tracking Visemes toggle under Settings, only disables visemes if Lip Tracking toggle active.
- Fixed TongueOut Limits 2D blendtree.

## Version 1.4.12
- Added Raycast Floor Collider prefab.
- Added Raycast Wall Collider prefab.
- Updated Heartbeat Counter to hide during upload.
- Updated Heartbeat Sound to play until next beat happens when listening.
- Replaced Parameter Drivers in favor of AAP for Bell Sound System.
- Updated Hearbeat Counter decals to avoid artifacts and bluriness.

## Version 1.4.11
- Adjusted bell sound sensitivity.

## Version 1.4.10
- Reduced jaw open amount when tongue out with face tracking limits.

## Version 1.4.9
- Deleted `Editor` folder.

## Version 1.4.8
- Fixed HR having the wrong expression parameter type & settings.

## Version 1.4.7
- Fixed HR value not updating the counter.

## Version 1.4.6
- Fixed Feral toggle for Gogo Loco.

## Version 1.4.5
- Fixed VAP/FT/Angry animation.

## Version 1.4.4
- Adjusted remote face tracking smoothing to be snappier.

## Version 1.4.3
- Default local face tracking smoothing to 0.

## Version 1.4.2
- Fixed eye tracking not activating.

## Version 1.4.1
- Fixed initial playback of heartbeat to match heart rate.
- Heartbeat float can now be compressed by VRCFury.
- Added toggle to heartbeat system to control counter visibility.
- Updated face tracking icons.
- Fixed Face Tracking mouth press blendshape being active all the time.

## Version 1.4.0
- Public release.
