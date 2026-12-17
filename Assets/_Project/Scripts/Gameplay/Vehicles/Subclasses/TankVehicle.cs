using System.Collections;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Mechanics;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Armored Military Vehicle Subclass:
    /// - PASSIVE: Armored Hull -> Absorbs two collisions per vehicle spawn.
    /// - ACTIVE SKILL (CANNON BLAST): Fires a real Polygonal Particles FireBall projectile 52m down the lane,
    ///   obliterating all traffic ahead with real Explosion01_Mobile VFX & bonus coins!
    /// </summary>
    public class TankVehicle : BaseVehicle
    {
        [Header("Optional Custom Cannon VFX")]
        [SerializeField] private GameObject cannonFireballPrefab;
        [SerializeField] private GameObject explosionVfxPrefab;

        private static readonly Collider[] blastBuffer = new Collider[16];

        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "CANNON BLAST";
        protected override int StartingArmor => 2;

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 5.0f;

            if (cannonFireballPrefab == null)
            {
                MapPropLibrarySO lib = Resources.Load<MapPropLibrarySO>("Config/MapPropLibrary");
                if (lib != null) cannonFireballPrefab = lib.cannonFireballVfxPrefab;
            }
            if (explosionVfxPrefab == null)
            {
                VFXLibrarySO vfxLib = Resources.Load<VFXLibrarySO>("VFX/VFXLibraryConfig");
                if (vfxLib != null) explosionVfxPrefab = vfxLib.smashExplosionFx;
            }
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(FireCannonShellRoutine());
        }

        private IEnumerator FireCannonShellRoutine()
        {
            IsSkillActive = true;
            RaiseSkillActivated("CANNON BLAST!");

            if (CameraController.Instance != null)
            {
                CameraController.Instance.TriggerShake(0.28f, 0.45f);
            }

            GameObject shell = cannonFireballPrefab != null
                ? Instantiate(cannonFireballPrefab, transform.position + new Vector3(0f, 1.3f, 2.8f), Quaternion.identity)
                : new GameObject("CannonBlastTracer");

            shell.transform.position = transform.position + new Vector3(0f, 1.3f, 2.8f);
            shell.transform.localScale = Vector3.one * 0.9f;

            float traveled = 0f;
            float shellSpeed = 68f;
            while (traveled < 52f && shell != null)
            {
                float step = shellSpeed * Time.deltaTime;
                shell.transform.Translate(Vector3.forward * step, Space.World);
                traveled += step;

                int hits = Physics.OverlapSphereNonAlloc(shell.transform.position, 3.2f, blastBuffer);
                for (int i = 0; i < hits; i++)
                {
                    if (blastBuffer[i] == null) continue;
                    var victim = blastBuffer[i].GetComponentInParent<BaseVehicle>();
                    if (victim != null && victim != this && victim.IsOperational)
                    {
                        victim.SmashAway(shell.transform.position);
                        if (explosionVfxPrefab != null)
                        {
                            GameObject exp = Instantiate(explosionVfxPrefab, victim.transform.position + Vector3.up * 0.9f, Quaternion.identity);
                            exp.transform.localScale = Vector3.one * 1.1f;
                            Destroy(exp, 1.8f);
                        }
                        if (ScoreManager.Instance != null) ScoreManager.Instance.AddCoins(10);
                    }
                }

                yield return null;
            }

            if (shell != null) Destroy(shell);
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
