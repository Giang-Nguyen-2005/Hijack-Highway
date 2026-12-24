"""Disposable copy for the Skyfang measurements: python sky_copy.py <empty folder>. The project itself is only read."""
from pathlib import Path
import shutil,sys
here=Path(__file__).resolve().parent; root=here.parents[1]; out=Path(sys.argv[1]).resolve(); d=out/'Project'; s=d/'Assets/_Project/Scripts'
if out.is_relative_to(root) or d.exists(): raise SystemExit('Choose a new folder outside the project')
for n in ('Assets','Packages','ProjectSettings'): shutil.copytree(root/n,d/n)
def p(f,*rs):
    f=Path(f); t=f.read_bytes().decode('utf-8-sig'); crlf='\r\n' in t; t=t.replace('\r\n','\n')
    for a,b,c in rs:
        assert t.count(a)==c,(f,a,t.count(a)); t=t.replace(a,b)
    f.write_bytes((t.replace('\n','\r\n') if crlf else t).encode('utf-8'))
p(d/'ProjectSettings/ProjectSettings.asset',('productName: HIJACK HIGHWAY','productName: HH Sky Lab',1))
p(s/'Systems/Save/JsonSaveService.cs',('save_data.json','sky_lab.json',1),('public bool tutorialCompleted;','public bool tutorialCompleted = true;',1),
  ('public string equippedLook = "graffiti";','public string equippedLook = global::SkyProbe.Look;',1),
  ('ownedLooks = new List<string> { "graffiti" };','ownedLooks = new List<string> { "graffiti", global::SkyProbe.Look };',1))
p(s/'Gameplay/Environment/RareRideController.cs',('internal void UseWings() => wingsUntil = 0f;','internal void UseWings() => wingsUntil = 0f;\n        internal void ProbeWings() => wingsUntil = Time.time + WingsDuration;',1))
p(s/'Gameplay/Environment/TrafficSpawner.cs',('internal void UseWings() => rareRides?.UseWings();','internal void UseWings() => rareRides?.UseWings();\n        internal void ProbeWings() => rareRides?.ProbeWings();',1))
p(s/'Gameplay/Environment/HighwayPropSpawner.cs',('        internal bool ClearForTruck(','''        internal void ProbeRamp(float x, float z) => SpawnRampWithSkyCoinArc(x, z);
        internal void ProbeBarrier(float x, float z)
        {
            var o = pooler.SpawnGameObject(hazardTemplatePrefab, new Vector3(x, 0, z), Quaternion.identity);
            if (o.TryGetComponent<RoadHazard>(out var h)) h.Initialize(playerController);
            activeHazards.Add(o);
        }
        internal int ProbePierce(float x, float from, float to)
        {
            int n = 0;
            foreach (var list in new[] { activeRamps, activeHazards }) foreach (var o in list)
                if (o && o.activeSelf) { var p = o.transform.position; if (p.y > -.9f && p.z > from && p.z < to && Mathf.Abs(p.x - x) < 2.6f) n++; }
            return n;
        }

        internal bool ClearForTruck(''',1))
p(s/'Gameplay/Player/PlayerFSM/SlowMoJumpingState.Skyfang.cs',('internal SkyfangHunt Hunt => hunt;','internal SkyfangHunt Hunt => hunt;\n        internal int ProbePhase => skyfangFlight ? (int)skyfangPhase : 0;\n        internal void ProbeSteer(float d) => SteerGlider(d);\n        internal void ProbeRescue() { if (isDiving) return; var v = CurrentCatchCandidate != null ? CurrentCatchCandidate : NearestAhead(1f, 34f, 9f); if (v != null) BeginDiveOntoVehicle(v); }',1))
p(s/'Gameplay/Player/SkyfangFlightFX.cs',
  ('        private void LateUpdate()\n        {','        private void LateUpdate()\n        {\n            double probe0 = global::SkyProbe.Now;\n            ProbeStep();\n            global::SkyProbe.FxMs += global::SkyProbe.Now - probe0;\n            if (visible) { global::SkyProbe.FxVerts = verts.Count; global::SkyProbe.FxTris = (tris.Count + inkTris.Count + veilTris.Count) / 3; }\n        }\n\n        private void ProbeStep()\n        {',1))
shutil.copy(here/'SkyProbe.cs',d/'Assets/SkyProbe.cs')
(d/'Assets/Editor').mkdir(exist_ok=True); shutil.copy(here/'SkyBuild.cs',d/'Assets/Editor/SkyBuild.cs')
shutil.copy(here/'sky_run.cjs',out/'sky_run.cjs')
print('Ready:',d)
