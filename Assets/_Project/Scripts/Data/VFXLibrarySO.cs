using UnityEngine;

namespace HijackHighway.Data
{
    /// <summary>
    /// Centralized Mobile VFX Prefab Library loaded from Resources/VFX/VFXLibraryConfig.
    /// Holds URP-ready Polygonal Particles Mobile prefabs for explosions, sparks, fire, smoke, and splashes.
    /// </summary>
    [CreateAssetMenu(fileName = "VFXLibraryConfig", menuName = "Hijack Highway/VFX/VFX Library Config")]
    public class VFXLibrarySO : ScriptableObject
    {
        [Header("Impact & Explosion FX")]
        public GameObject crashExplosionFx;
        public GameObject smashExplosionFx;
        public GameObject hijackBurstFx;
        public GameObject barrierDebrisFx;
        public GameObject rampLaunchPuffFx;
        public GameObject coinSparkleFx;
        public GameObject waterSplashFx;

        [Header("Persistent Vehicle Aura FX")]
        public GameObject engineSmokeLoopFx;
        public GameObject engineFireLoopFx;
        public GameObject feverFlameLoopFx;
    }
}
