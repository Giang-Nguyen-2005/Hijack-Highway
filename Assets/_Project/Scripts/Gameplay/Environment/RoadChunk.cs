using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Systems.Pool;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    public enum RoadChunkStyle
    {
        DowntownCity = 0,
        NeonOverpassGantry = 1,
        ConstructionSCurve = 2,
        CoastalExpressBridge = 3
    }

    /// <summary>
    /// Multi-Style Endless Highway Chunk powered by real SimplePoly City props via MapPropLibrarySO:
    /// - Automatically widens road asphalt to a spacious 4-lane highway
    /// - Dynamically switches between 4 clean visual styles using real low-poly prefabs (zero CreatePrimitive boxes!):
    ///   0. DowntownCity: Full urban shops & street lights
    ///   1. NeonOverpassGantry: Real overhead Traffic Signal portals along both shoulders
    ///   2. ConstructionSCurve: Real Traffic Cones lining alternating construction chicanes
    ///   3. CoastalExpressBridge: Open sky view (buildings hidden) with real steel Fence guardrails & Street Lights
    /// </summary>
    public class RoadChunk : MonoBehaviour, IPoolable
    {
        private const string MAP_PROP_LIBRARY_PATH = "Config/MapPropLibrary";

        [Header("Chunk Dimensions")]
        [SerializeField] private float chunkLength = 88.4f;
        [SerializeField] private Transform endPivot;

        private bool hasWidenedHighway;
        private readonly List<GameObject> buildingChildren = new List<GameObject>();
        private GameObject gantryDecorRoot;
        private GameObject chicaneDecorRoot;
        private GameObject bridgeDecorRoot;

        public float ChunkLength => chunkLength;
        public Vector3 EndPosition => endPivot != null ? endPivot.position : transform.position + new Vector3(0, 0, chunkLength);
        public RoadChunkStyle CurrentStyle { get; private set; } = RoadChunkStyle.DowntownCity;

        private void Awake()
        {
            ApplyWideHighwayLayoutOnce();
        }

        private void ApplyWideHighwayLayoutOnce()
        {
            if (hasWidenedHighway) return;
            hasWidenedHighway = true;

            int childCount = transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || child == endPivot) continue;

                string lowerName = child.name.ToLowerInvariant();
                Vector3 localPos = child.localPosition;

                if (lowerName.Contains("road"))
                {
                    Vector3 s = child.localScale;
                    s.x *= GameConstants.ROAD_WIDTH_MULTIPLIER;
                    child.localScale = s;
                }
                else if (Mathf.Abs(localPos.x) > 1.5f)
                {
                    localPos.x += Mathf.Sign(localPos.x) * GameConstants.ROADSIDE_PROP_SHIFT_X;
                    child.localPosition = localPos;

                    if (lowerName.Contains("building") || lowerName.Contains("grass"))
                    {
                        buildingChildren.Add(child.gameObject);
                    }
                }
            }

            // Keep the existing lane colliders and end pivots. The district mesh
            // replaces the old artwork only when the palette shader is supported.
            if (HighwayZoneDirector.Instance != null && HighwayZoneDirector.Instance.HasScenery)
            {
                HideLegacyArt();
                return;
            }
            BuildRealPropVariantDecorations();
            ApplyStyle(RoadChunkStyle.DowntownCity);
        }

        internal void HideLegacyArt()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        }

        public void ApplyStyle(RoadChunkStyle style)
        {
            ApplyWideHighwayLayoutOnce();
            CurrentStyle = style;

            bool showBuildings = style != RoadChunkStyle.CoastalExpressBridge;
            for (int i = 0; i < buildingChildren.Count; i++)
            {
                if (buildingChildren[i] != null) buildingChildren[i].SetActive(showBuildings);
            }

            if (gantryDecorRoot != null) gantryDecorRoot.SetActive(style == RoadChunkStyle.NeonOverpassGantry);
            if (chicaneDecorRoot != null) chicaneDecorRoot.SetActive(style == RoadChunkStyle.ConstructionSCurve);
            if (bridgeDecorRoot != null) bridgeDecorRoot.SetActive(style == RoadChunkStyle.CoastalExpressBridge);
        }

        private void BuildRealPropVariantDecorations()
        {
            MapPropLibrarySO lib = Resources.Load<MapPropLibrarySO>(MAP_PROP_LIBRARY_PATH);
            if (lib == null) return;

            // 1. Overpass Traffic Signal Portals (real SimplePoly Props_Traffic Signal_big)
            if (lib.overheadSignalPrefab != null)
            {
                gantryDecorRoot = new GameObject("Decor_TrafficSignals");
                gantryDecorRoot.transform.SetParent(transform, false);
                for (int i = 0; i < 3; i++)
                {
                    float z = 14f + i * 28f;
                    SpawnDecorProp(lib.overheadSignalPrefab, gantryDecorRoot.transform, new Vector3(-8.6f, 0f, z), Quaternion.Euler(0f, 90f, 0f), 1.35f);
                    SpawnDecorProp(lib.overheadSignalPrefab, gantryDecorRoot.transform, new Vector3(8.6f, 0f, z), Quaternion.Euler(0f, -90f, 0f), 1.35f);
                }
            }

            // 2. Construction Chicane (real SimplePoly Props_Traffic cone along alternating edges)
            if (lib.trafficConePrefab != null)
            {
                chicaneDecorRoot = new GameObject("Decor_ConstructionCones");
                chicaneDecorRoot.transform.SetParent(transform, false);
                for (int i = 0; i < 6; i++)
                {
                    float zFirst = 8f + i * 5.2f;
                    SpawnDecorProp(lib.trafficConePrefab, chicaneDecorRoot.transform, new Vector3(-7.6f, 0f, zFirst), Quaternion.identity, 1.35f);

                    float zSecond = 46f + i * 5.2f;
                    SpawnDecorProp(lib.trafficConePrefab, chicaneDecorRoot.transform, new Vector3(7.6f, 0f, zSecond), Quaternion.identity, 1.35f);
                }
            }

            // 3. Coastal Express Bridge (real SimplePoly Props_Fence + Props_Street Light)
            if (lib.bridgeFencePrefab != null || lib.streetLightPrefab != null)
            {
                bridgeDecorRoot = new GameObject("Decor_ExpressBridge");
                bridgeDecorRoot.transform.SetParent(transform, false);
                for (int side = -1; side <= 1; side += 2)
                {
                    float xRail = side * 8.5f;
                    if (lib.bridgeFencePrefab != null)
                    {
                        for (float z = 4f; z < chunkLength - 2f; z += 5.5f)
                        {
                            SpawnDecorProp(lib.bridgeFencePrefab, bridgeDecorRoot.transform, new Vector3(xRail, 0f, z), Quaternion.Euler(0f, 90f, 0f), 1.4f);
                        }
                    }

                    if (lib.streetLightPrefab != null)
                    {
                        for (int p = 0; p < 5; p++)
                        {
                            float zPost = 8f + p * 18f;
                            Quaternion rot = side < 0 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, -90f, 0f);
                            SpawnDecorProp(lib.streetLightPrefab, bridgeDecorRoot.transform, new Vector3(xRail + side * 0.4f, 0f, zPost), rot, 1.2f);
                        }
                    }
                }
            }
        }

        private void SpawnDecorProp(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            GameObject inst = Instantiate(prefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = Vector3.one * scale;

            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public void OnSpawn()
        {
            ApplyWideHighwayLayoutOnce();
        }

        public void OnDespawn()
        {
        }
    }
}
