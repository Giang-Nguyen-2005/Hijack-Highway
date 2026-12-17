# Local code lookup

Open the Hijack Highway repository root in either assistant. Both use AGENTS.md. No separate hooks or global assistant configuration are required.

On a fresh Windows machine with Python 3.10+ run from the project root.

    python Tools/map.py --setup
    python Tools/map.py HighwayActionDirector
    python Tools/map.py SpawnSingleCoin --budget 180
    python Tools/map.py "traffic" --raw --budget 350
    python Tools/map.py --refresh

Setup downloads the pinned Graphify CLI into an isolated environment. Normal lookups use the local code-only update command. The map covers C# in Assets/_Project/Scripts and Tests, excluding bin and obj. Each lookup checks a content fingerprint. A miss rebuilds from a temporary copy of those files. Cached graphs contain source metadata and remain under %LOCALAPPDATA%/HijackHighwayTools, outside Git. Old fingerprints may be removed there when idle.

The compact view lists up to four entries per file with approximate character budgeting. Graphify may infer links and miss runtime references. Use rg for an exhaustive caller search. For parallel tasks, share the branch, owned files and last verified result. No recurring background task runs.
