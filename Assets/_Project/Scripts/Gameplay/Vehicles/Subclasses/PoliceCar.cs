using System.Collections;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Police Car vehicle subclass.
    /// Skill: Siren Boost -> Increases speed by 1.75x, flashes red/blue siren lights,
    /// clears nearby lane traffic to the sides, and grants smash protection while boosting!
    /// </summary>
    public class PoliceCar : BaseVehicle
    {
        [Header("Police Car Specs")]
        [SerializeField] private float boostSpeedMultiplier = 1.75f;
        [SerializeField] private float boostDurationSeconds = 3.2f;
        [SerializeField] private float sirenClearRadius = 24.0f;

        private Light sirenLight;
        private static readonly Collider[] sirenBuffer = new Collider[16];

        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "SIREN BOOST";

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 5.5f;
            EnsureSirenLight();
        }

        private void EnsureSirenLight()
        {
            var lightObj = new GameObject("PoliceSirenLight");
            lightObj.transform.SetParent(RoofPivot, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            sirenLight = lightObj.AddComponent<Light>();
            sirenLight.type = LightType.Point;
            sirenLight.range = 12.0f;
            sirenLight.intensity = 4.5f;
            sirenLight.enabled = false;
        }

        public override void OnDespawn()
        {
            base.OnDespawn();
            if (sirenLight != null) sirenLight.enabled = false;
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(SirenBoostRoutine());
        }

        private IEnumerator SirenBoostRoutine()
        {
            IsSkillActive = true;
            SetSpeedMultiplier(boostSpeedMultiplier);
            RaiseSkillActivated("SIREN BOOST / TRAFFIC MOVES ASIDE");

            if (sirenLight != null) sirenLight.enabled = true;

            float elapsed = 0f;
            while (elapsed < boostDurationSeconds && IsPlayerHijacked && IsOperational)
            {
                elapsed += Time.deltaTime;

                // Alternate Red / Blue police strobe
                if (sirenLight != null)
                {
                    bool isRed = Mathf.FloorToInt(elapsed * 14f) % 2 == 0;
                    sirenLight.color = isRed ? new Color(1f, 0.1f, 0.15f) : new Color(0.1f, 0.45f, 1f);
                }

                // Part traffic ahead like Moses!
                int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.forward * 10f, sirenClearRadius, sirenBuffer);
                for (int i = 0; i < count; i++)
                {
                    var col = sirenBuffer[i];
                    if (col == null) continue;
                    var other = col.GetComponentInParent<BaseVehicle>();
                    if (other != null && other != this && other.transform.position.z > transform.position.z)
                    {
                        other.NudgeAwayFromLane(transform.position.x, 9.5f);
                    }
                }

                yield return null;
            }

            if (sirenLight != null) sirenLight.enabled = false;
            if (IsOperational) SetSpeedMultiplier(1.0f);
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
