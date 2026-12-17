using UnityEngine;

namespace HijackHighway.Data
{
    /// <summary>
    /// Data-Driven Library of real 3D Environment, Road Prop, Hazard, and Collectible Prefabs.
    /// Auto-wired to SimplePoly City + Low-Poly Vehicles + Polygonal Particles prefabs,
    /// and fully customizable by dragging your own handcrafted prefabs into the Inspector!
    /// </summary>
    [CreateAssetMenu(fileName = "MapPropLibrary", menuName = "Hijack Highway/Data/Map Prop Library")]
    public class MapPropLibrarySO : ScriptableObject
    {
        [Header("Roadside & Chunk Variant Props (SimplePoly City)")]
        public GameObject overheadSignalPrefab;
        public GameObject trafficConePrefab;
        public GameObject trafficBarrierPrefab;
        public GameObject bridgeFencePrefab;
        public GameObject streetLightPrefab;
        public GameObject roadConcreteTilePrefab;

        [Header("Action Event & Hazard Vehicles")]
        public GameObject rushTruckPrefab;

        [Header("Optional Custom Collectible / Feature Prefabs")]
        public GameObject coinPrefab;
        public GameObject powerupPrefab;
        public GameObject rampPrefab;
        public GameObject boostPadPrefab;

        [Header("VFX Accent Prefabs (Polygonal Particles)")]
        public GameObject powerupAuraVfxPrefab;
        public GameObject cannonFireballVfxPrefab;
        public GameObject waterCannonVfxPrefab;
    }
}
