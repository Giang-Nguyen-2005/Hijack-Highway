Green Hook V2 | Blender 4.4
Build with blender -b --factory-startup -P build.py then python effects.py (Pillow, Windows Arial).
Each mast starts at ground level. Mount Socket at (3.12,15,0) in Unity local space and mirror the assembly on the opposite roadside. Overview includes the separate socket on all three poles.
Use vertex color COLOR (sRGB) or TransitPalette.png via UV0, point filtering, mipmaps off. Helix.png is a separate tiling cable texture, U along cable, V around cable, repeat both.
Talons.fbx contains the root plus three animated jaws. Keep the hierarchy. Tail pivot, Blender +Y longitudinal. 30 fps frames 1-19, fully open at frame 10. Claws.gif is slowed down for review.
Launcher is a wrist prop with a local muzzle at Blender (0,.143,.09). Verify wrist axes in Unity before attaching.
Lock.png and Perfect.png are transparent flipbooks. Use manifest.json, zero-based impact frame. No Unity scene or runtime changes.
