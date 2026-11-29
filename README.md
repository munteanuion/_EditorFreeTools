Installing : Unity->Package Manager->Click Button + ->Select Git URL->Paste URL: https://github.com/munteanuion/_EditorFreeTools.git

Ready Solutions To Use For Editor:
* NaughtyAttributes -> https://github.com/dbrizov/NaughtyAttributes.git#upm
* HeapExplorer -> https://github.com/pschraut/UnityHeapExplorer.git#4.3.0
* FastReload -> https://github.com/handzlikchris/FastScriptReload.git?path=Assets
* JumpTo -> https://github.com/improck/jumpto.git#upm

## Free Animator LOD

Runtime system that reduces animator and skinned mesh cost with distance. Add `Free Animator LOD Object` to a character and the manager is created automatically with default bands; no scene setup is required.

### Setup

1. Add `Free Animator LOD Object` to a character root that contains an `Animator`. `Tools > Free Animator LOD > Add To Selected` adds it to every selected character root.
2. Optional: add `Free Animator LOD Manager` to the scene to pick a camera and a profile. `Tools > Free Animator LOD > Create Profile` creates a profile asset; assign it to the manager, or to an object to override it locally.
3. Press Play. Disable the component, the manager, or call `DisableSystem()` to restore everything.

### Default bands

| Start distance | Update interval | Skin quality | Hide renderers |
|---|---|---|---|
| 0 m | every frame | Auto | no |
| 10 m | every 2nd frame | Bone4 | no |
| 25 m | every 4th frame | Bone2 | no |
| 45 m | every 6th frame | Bone2 | no |
| 80 m | every 10th frame | Bone1 | no |
| 150 m | stopped | Bone1 | yes |

### How it works

- An `Update Interval` of N evaluates the animator once every N frames and multiplies `Animator.speed` by N, so animation time stays real. `0` keeps the animator stopped.
- `Hide Renderers` disables the tracked `SkinnedMeshRenderer`s from that distance onward and also stops the animator. Enable it on the last band to stop skinning and rendering for distant characters.
- Distances are checked every few frames per object (default 6) and band changes use a 15% hysteresis margin, so animators do not flicker at band borders.
- Works with any render pipeline and does not require a Unity `LODGroup`; the two can be used together.

### Notes

- While a character is controlled, the system owns `Animator.enabled` and `Animator.speed` (and `Animator.cullingMode` when a culling mode is selected). All values are restored when the component, the manager, or the system is disabled.
- Speed changes made by other scripts (pause, slow motion) are adopted as the effective speed.
- With an interval above 1, root motion and animation events are applied once per interval instead of every frame. Keep gameplay-critical characters on the near band.
- `Culling Mode` is opt-in. The culling modes stop offscreen root motion, which is standard Unity behaviour.
- The object inspector warns when tracked renderers use `Update When Offscreen`; disabling it avoids forced offscreen skinning.
- Missing or destroyed `SkinnedMeshRenderer` entries are skipped safely and removed from the list automatically on Awake and when control starts. Hierarchy-inactive skins stay tracked, so enabling them at runtime keeps the correct skin quality and LOD behaviour.
- While a hide band is active, every tracked renderer stays off, including skins your code enables at runtime; they are restored when the band ends.
- Requires Unity 2021.3 or newer. No extra dependencies.