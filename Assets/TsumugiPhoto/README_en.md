# Tsumugi Photo (つむぎ撮影) v0.1

Take beautiful photos of your customized avatar, right inside Unity.

A small photo studio for the Unity Editor. You can photograph an avatar even before you upload it.

The window is in Japanese only. Japanese labels are quoted below together with their meaning.

## Features
- Backgrounds: solid color (any color), white, black, gradient (any two colors), five pastel colors
- Lighting: front, diagonal, backlight, soft shadow
- Fit the camera to the height of the avatar on the marker: full body, bust-up, face close-up
- Save and recall camera positions: full body, bust-up, face close-up, and three free slots
- Export a PNG at the Game view resolution, with an optional transparent background
- A marker in the Scene view that shows where to place the avatar (it never appears in photos)
- Undo (Ctrl+Z) for background, lighting and camera changes
- Remove all studio objects with one button

## Requirements
- Unity 2022.3.22f1 (Windows)
- The Built-in Render Pipeline. URP and HDRP are not supported
- No other tools are needed, including the VRChat SDK

## Install
Drag the `.unitypackage` into the Project window and press Import. It is installed to `Assets/TsumugiPhoto`.

If an earlier version is already installed, read "Updating" below first.

## How to use
1. Open Tools → つむぎ撮影 → 撮影スタジオ and press 「撮影スタジオを作る」 (Create the studio)
2. Place your avatar on the pink circle in the Scene view, facing the way the arrow points
3. Choose 「背景」 (background), 「ライト」 (lighting) and 「カメラ」 (camera) while watching the Game view, then press 「撮影する（PNG）」 (Shoot)

Photos are saved in `Assets/TsumugiPhoto_Generated`. Right-click a file and choose Show in Explorer to open the folder. Earlier photos are never overwritten.

For a transparent background, tick 「背景を透過する」 before you shoot.

### Changing the photo size
Photos have the same size as the Game view. Pick a size such as 1920×1080 in the menu at the top left of the Game view (it may say Free Aspect). Use the "+" at the bottom of that menu to add a size.

### Changing the camera position
Press 「全身」 (full body), 「バストアップ」 (bust-up) or 「顔アップ」 (face) to move the camera to a position that fits the height of the avatar on the marker. Press it again after you switch avatars or change the avatar's size.

To shoot from a position of your own:
1. Move around in the Scene view until the avatar looks the way you want
2. Press 「カメラをSceneビューの視点に合わせる」 (Match the camera to the Scene view)
3. To keep it, press 「今の位置を保存」 (Save the current position) next to a slot

Once you save a position to the full body, bust-up or face slot, that slot uses the saved position instead of fitting to the height.

Fitting works for a humanoid avatar standing within 1 m of the marker. If none is found, positions for an avatar about 1.4 m tall are used.

Saved positions are stored in `Assets/TsumugiPhoto_Generated/TsumugiPhoto_CameraSlots.json` and work in every scene of the project. Delete that file to make the full body, bust-up and face slots fit to the height again.

### If your avatar is not at the origin
Move `TsumugiPhoto_Studio` in the Hierarchy to the avatar. The camera and light move with it.

## Effect on your scene
- Everything is created under `TsumugiPhoto_Studio`. Objects already in your scene are not changed
- Do not rename `TsumugiPhoto_Studio` or the objects under it. The window can no longer control them if you do
- Only the studio light affects photos. Scene lights (including lights attached to the avatar), ambient light, fog and baked light probes are switched off only while the studio camera draws, and are restored right away
- While the studio exists, the Game view shows the studio camera. It goes back to normal when you remove the studio
- 「撮影用オブジェクトをまとめて削除」 (Remove all studio objects) removes only studio objects. Photos and saved camera positions stay
- Studio objects are tagged EditorOnly, so they are not included in builds. Nothing is attached to your avatar

## Notes
- **If shadows do not change with the lighting**: lilToon materials with the Shadow setting turned off show no shading from any direction. Only the brightness changes, so the four presets look almost the same. The same goes for shaders that ignore the light direction, such as Toon Lit for Quest
- Other objects in the scene (floors, other avatars) also appear in photos. Hide them while you shoot. In scenes with baked lighting, floors and walls keep their baked light
- In transparent photos, see-through parts such as lace can look slightly lighter or darker than in photos with a background
- With tall hats or long ears, the tips may be cut off in the face close-up. Hats much taller than the head are also cut off in the bust-up and full-body shots. In that case, set the camera from the Scene view and save the position
- If the Game view is tall and narrow, the ends of outstretched arms may be cut off in the full-body shot
- Back up important projects before use

## Updating
**Delete the old version before you import the new one.** If you import over it, files that no longer exist in the new version are left behind and can cause errors.
1. Close the Tsumugi Photo window if it is open
2. Delete the `Assets/TsumugiPhoto` folder in the Project window
3. Import the new `.unitypackage`

**Do not delete the `Assets/TsumugiPhoto_Generated` folder.** It holds your photos and saved camera positions. The names are similar, so please be careful.

If you put your own files in `Assets/TsumugiPhoto`, move them somewhere else first. The same steps also fix errors caused by importing over an old version.

To uninstall, press 「撮影用オブジェクトをまとめて削除」, save the scene, and then delete `Assets/TsumugiPhoto`.

## What has been tested
Tested on Unity 2022.3.22f1 (Windows 11):
- With simple shapes: every background, all four lighting presets, saving and recalling camera positions, PNG export, transparency, Undo and removing the studio, in both Linear and Gamma color space
- The Game view and the PNG match, apart from edge smoothing
- With one publicly distributed lilToon 2.4.1 avatar: full-body, bust-up and face photos, transparency, and shooting in Play mode. All three slots kept the same framing when the avatar was scaled to 0.7x and 1.3x. This avatar has the Shadow setting turned off
- In a project with the VRChat SDK (Avatars) 3.10.7 and lilToon 1.10.3: importing without errors or warnings, and using backgrounds, lighting, camera positions, transparency, Undo, removing the studio and shooting in Play mode with the same avatar. When the avatar was built with the SDK while the studio was still in the scene (without uploading), no studio objects ended up in the avatar
- With the lilToon Shadow setting of the same avatar turned on: the shading changes with each of the four presets, and transparency works
- With the Quest version of the same avatar (VRChat/Mobile/Toon Lit), and with its shader replaced by Poiyomi Toon 10.0.33 (default settings), both in Linear: none of the four presets blows out to white, and transparency works
- With the robot avatar that comes with the VRChat SDK, and with the avatar above after resizing its bones (long legs with a small head, short legs with a large head): the face and body fit in all three height-fitted slots
- In a scene with baked lighting: the color of the light probes does not stay on the avatar
- Importing over an old version: tested with a mock old version containing a file that was later removed. Importing over it left the old file and caused an error; deleting the folder first fixed it. The scene, photos and saved camera positions did not change
- Installed together with IroKae v0.4 and Tsumugi Coordinate (つむぎコーデ帳) v0.1 in one project without errors

Not tested yet:
- macOS and Windows 10
- Projects with Modular Avatar
- Actually uploading to VRChat with the studio still in the scene
- lilToon avatars that come with the Shadow setting turned on, avatars made for Poiyomi, and avatars using shaders not listed above
- Fitting the camera to other publicly distributed avatars

## Terms of use
- Free for individuals and companies, including commercial use such as product photos and commissioned shoots
- This tool places no restrictions on the photos you take. Please follow the terms of the avatar and outfits
- You may modify this tool for your own use
- Redistributing, re-uploading or selling this tool is not allowed, whether modified or not
- Credit is not required, but a mention of "Tsumugi Photo" or tsumugi-tool is appreciated
- The author is not liable for any damage caused by using this tool

## Use of generative AI
The program and documents were made with generative AI, and the tool has been tested in Unity.

## Contact
Made by tsumugi-tool (https://tsumugi-tool.booth.pm/)

Please send a message on BOOTH with your Unity version, what you did, and any Console messages starting with `[tsumugi-tool Photo]`.

This tool is made by an individual and is not affiliated with VRChat Inc.
