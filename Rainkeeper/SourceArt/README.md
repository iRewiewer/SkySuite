# Shared Rainkeeper and Skyward source art

Original procedural models created locally with Blender 4.4.3. There are no downloaded models, external textures, or external asset licences.

Cloudreach-assets.blend contains independently editable asset collections. Cloudreach-suite-preview.png is the current catalogue. asset_manifest.json records exact bounds, mesh names, material slots, and triangle counts.

## Current generator

Run the generator from the Rainkeeper project folder.

    & 'G:\Blender\blender.exe' --background --python 'SourceArt\generate_suite_assets.py'

To export into Skyward, run the shared generator from the Skyward project folder.

    & 'G:\Blender\blender.exe' --background --python '..\Rainkeeper\SourceArt\generate_suite_assets.py'

The working directory selects the Unity project that receives the FBXs. The editable Blender file, previews, and asset manifest are shared here.

The suite generator uses the primitive/export helpers in generate_assets.py, preserves the legacy target/chair/island, and creates the five new clouds, five trees, true cloud bed, bird, and flower. Run **generate_suite_assets.py** for the current art; the older generator recreates the superseded conventional bed.

Generated FBXs go to `Assets/SkySuite/Art/Models` in the selected project. The Blender file stages the source models in rows for editing. FBX exports occur first, with roots at zero. Preserve manual edits before regenerating.

## Dimensions and origins

One unit is one metre. Exports use -Z forward / Y up. **Preserve the imported FBX root rotation in Unity**, typically 270 degrees X; resetting it swaps height/depth. Blender source XYZ dimensions map to Unity XZY. The table uses Unity width x height x depth, before scene scaling.

| Model | Dimensions, m | Triangles | Notes |
|---|---|---:|---|
| Cloud01 | 1.060 x 0.610 x 0.420 | 1,440 | Classic five-puff silhouette |
| Cloud02 | 1.220 x 0.450 x 0.340 | 1,440 | Wide low bank |
| Cloud03 | 1.180 x 0.470 x 0.440 | 1,440 | Broad low bank with gently raised overlapping puffs |
| Cloud04 | 1.250 x 0.420 x 0.340 | 1,440 | Tapered wispy silhouette |
| Cloud05 | 1.070 x 0.680 x 0.460 | 1,440 | Paired rounded puffs |
| Tree01 | 2.521 x 3.313 x 2.070 | 476 | Broad rounded canopy |
| Tree02 | 1.217 x 3.633 x 1.058 | 2,196 | Slender birch with bark marks |
| Tree03 | 1.813 x 3.410 x 1.860 | 252 | Layered conifer |
| Tree04 | 2.276 x 2.949 x 1.887 | 1,204 | Willow with hanging leaves |
| Tree05 | 2.317 x 3.000 x 1.837 | 1,404 | Pink flowering tree |
| CloudBed | 2.400 x 0.980 x 2.904 | 11,344 | Puffy raft, cloud pillows, rose cloud blanket; no frame or legs |
| Bird | 0.301 x 0.435 x 0.553 | 2,106 | Gold/coral bird, perch-level origin, separate hinged wings |
| Plant01 | 0.457 x 0.545 x 0.365 | 1,716 | Separate stem, leaves and blossom |
| CloudTarget | 0.600 x 0.344 x 0.246 | 2,640 | Legacy target retained |
| CloudChair | 0.641 x 0.982 x 0.554 | 1,204 | Legacy seated-game prop retained |
| FloatingIsland | 7.555 x 4.800 x 5.777 | 474 | Legacy forest island retained unchanged |
| GardenIsland | 7.555 x 2.450 x 5.777 | 90 | Flat grass and rock only; no built-in trees or stones |

Tree roots are at their ground level. Cloud bed source head direction is Blender +Y; use its pillows to verify facing on import. The bed top is approximately 0.65-0.9 m above the root, so place it beneath the player's comfortable head position. Clouds consist of overlapping smooth lobes, not watertight surfaces; simple Unity selection colliders are appropriate. No object includes physics colliders or imported animation.

The bird has Bird_BodyAndFace, Bird_WingLeft, and Bird_WingRight children. Wing object origins lie at their upper shoulder hinges for a simple acknowledgement flap. The flower has separate Plant01_Stem, Plant01_Leaves, and Plant01_Blossom meshes for staged growth.

Materials use named Principled base colours, roughness 0.7, metallic 0. Unity can remap these to its render pipeline. The preview uses AgX; final game lighting is reviewed separately.

## Rainkeeper garden surface

GardenIsland is the tree-free gameplay island. Its GardenIslandGrass mesh is a completely flat cap at Blender source Z=0.10 m (imported Unity Y=0.10 m before normalization). GardenIslandRock meets that cap and tapers downward to source Z=-2.35 m. Locate the soil/plant patch on the transformed Grass surface after applying runtime scale. Named material slots match the existing grass/rock style. The forest FloatingIsland export remains unchanged for distant scenery.

## Minimal export check

`verify_assets.py` reimports the selected project's exports and compares finite geometry, bounds, mesh names, and material slots. From Rainkeeper, run the following command.

    & 'G:\Blender\blender.exe' --background --python 'SourceArt\verify_assets.py'

From Skyward, pass `..\Rainkeeper\SourceArt\verify_assets.py` instead. The shared `validation.json` records the project checked and the reimport results. Review the imported assets separately in Unity.

See AUDIO.md for the original selectable audio loops.
