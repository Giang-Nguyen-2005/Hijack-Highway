using UnityEngine;

namespace HijackHighway.Data
{
    public enum VehicleUnlockTier
    {
        StarterFree = 0,
        CivilianTraffic = 1,
        RodeoCapture = 2,
        ShopExclusive = 3
    }

    /// <summary>
    /// ScriptableObject defining specifications, performance stats, and metadata for vehicles.
    /// Follows Data-Driven Design for easy balancing without editing code.
    /// </summary>
    [CreateAssetMenu(fileName = "NewVehicleData", menuName = "Hijack Highway/Data/Vehicle Data")]
    public class VehicleDataSO : ScriptableObject
    {
        [Header("Identity & Meta")]
        [SerializeField] private string vehicleName = "Taxi";
        [SerializeField] private Sprite vehicleIcon;
        [SerializeField] private VehicleUnlockTier unlockTier = VehicleUnlockTier.ShopExclusive;
        [SerializeField] private int unlockPriceCoins = 100;
        [SerializeField] private float captureHoldSeconds = 4.5f;

        [Header("Performance Stats")]
        [SerializeField] private float baseSpeed = 18.0f;
        [SerializeField] private float steerSensitivity = 12.0f;
        [SerializeField] private float maxFuelDurationSeconds = 12.0f; // Time before vehicle breaks down

        [Header("Skill Configuration")]
        [SerializeField] private string skillName = "None";
        [SerializeField] private float skillCooldownSeconds = 5.0f;
        [SerializeField] private float skillDurationSeconds = 3.0f;

        [Header("Visual Prefab")]
        [SerializeField] private GameObject vehiclePrefab;

        public string VehicleName => vehicleName;
        public Sprite VehicleIcon => vehicleIcon;
        public VehicleUnlockTier UnlockTier => unlockTier;
        public int UnlockPriceCoins => unlockPriceCoins;
        public float CaptureHoldSeconds => captureHoldSeconds;
        public float BaseSpeed => baseSpeed;
        public float SteerSensitivity => steerSensitivity;
        public float MaxFuelDurationSeconds => maxFuelDurationSeconds;
        public string SkillName => skillName;
        public float SkillCooldownSeconds => skillCooldownSeconds;
        public float SkillDurationSeconds => skillDurationSeconds;
        public GameObject VehiclePrefab => vehiclePrefab;
    }
}
