# Hijack Highway | Codex and Antigravity

Unity 6000.3.10f1, portrait endless runner. Entry point Assets/Scenes/SampleScene.unity. Answer briefly in the user's language.

- For known symbols or a single file, use rg -n in Assets/_Project/Scripts and read just the relevant methods.
- For cross-system work start with python Tools/map.py SymbolName (local Graphify, auto-refresh). Output paths are relative to Assets/_Project/Scripts or repo-level Tests. > outgoing, < incoming. Results are abbreviated. Narrow to Class.Method, or use --raw --budget 500 for a broader query. If unavailable, use rg.
- Confirm edges in source. Check event subscribers, partial classes, scene/prefab wiring and Inspector references when relevant. Avoid broad scans of Library, builds, binary assets and logs. Show only useful error lines.
- For parallel work check git status --short for affected paths. Respect existing edits. Split by files, mention overlaps before editing. Share changed paths, checks and open issues at handoff.
- Skins: RunnerLooks.All lists them; Prefab() maps id to Resources/Characters/*, Dyed() marks Street Dive recolours. Each skin needs a Humanoid prefab whose controller is named ThiefAnimator (gates RoofBalanceIK) with states Riding, Jumping, Landing, Falling, IntroRun, AirDive.
- Chicken skin pipeline: Meshy FBX (Mixamo skeleton, rigged, no animation) -> Blender MCP runs Tools/Blender/chicken_clips.py (procedural clips, exported via NLA) -> Assets/Art/Characters/Chicken -> menu Hijack Highway/Rebuild Chicken Skin (ChickenSkinSetup.cs) builds Chicken_Visual.prefab.
- README.md has architecture and mission checks. Tests/Performance/FramePacing.md has measurements. Tests/Performance probes belong only in disposable copies. Follow the user's test preferences. Never claim unmeasured device results.
