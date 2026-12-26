using System;
using System.Collections.Generic;
using System.IO;
using HijackHighway.Core;
using HijackHighway.Data;
using UnityEngine;

namespace HijackHighway.Systems.Save
{
    [Serializable]
    public class PlayerSaveData
    {
        public int saveFormat;
        public int highScoreDistance;
        public int rewardDay, dailyMask, medalMask;
        public int lastLoginClaimDay, loginStep, jobRotation;
        public int[] dailyStats = new int[6], careerStats = new int[6];
        public int totalCoins = 50; // Small starter gift so new players feel welcomed
        public int completedMissionsCount;
        internal int PurchasedUpgrades => Mathf.Clamp(fuelUpgradeLevel, 1, 10)
            + Mathf.Clamp(magnetUpgradeLevel, 1, 10) + Mathf.Clamp(incomeUpgradeLevel, 1, 10) - 3;

        internal string GrantLooks() => ProfileRules.GrantLooks(ownedLooks, completedMissionsCount, PurchasedUpgrades);

        internal string NextLook(bool tuning, string lookId = null) => NextLook(tuning, out _, lookId);

        internal string NextLook(bool tuning, out float fraction, string lookId = null)
        {
            fraction = 1f;
            foreach (var m in ProfileRules.Milestones)
            {
                if (lookId != null ? m.id != lookId : m.tuning != tuning) continue;
                if (ownedLooks.Contains(m.id)) continue;
                int count = m.tuning ? PurchasedUpgrades : completedMissionsCount;
                fraction = Mathf.Clamp01((float)count / m.goal);
                string progress = $"{count}/{m.goal} {(m.tuning ? "UPGRADES" : "MISSIONS")}";
                return lookId == null ? $"NEXT SKIN: {m.name}  ·  {progress}" : $"FREE AFTER {m.goal} {(m.tuning ? "UPGRADES" : "MISSIONS")}  ·  {count} DONE";
            }
            return null;
        }
        public int totalRunsPlayed;
        public bool tutorialCompleted;
        // Capped active play only. Older profiles retain all distance-based unlocks.
        public float learningSeconds;
        public int coachHints;
        internal bool GuidedOpening => !tutorialCompleted ||
            (totalRunsPlayed < 3 && highScoreDistance < 300 && learningSeconds < 120f);
        public bool bgmEnabled = true;
        public bool sfxEnabled = true;
        public bool hapticsEnabled = true;
        public string equippedLook = "scout";
        public List<string> ownedLooks = new List<string> { "scout" };
        public string equippedVehicleId = "Taxi";
        public List<string> unlockedVehicleIds = new List<string> { "Taxi" };
        public int[] carHijacks = new int[15];      // wanted cars taken so far, in the order of CarHunt.Cars
        public int seenMaps = 1, startMap;          // bits and number of the map theme
        public int[] mapStars = new int[8], mapHijacks = new int[8];        // MapStars, by map theme
        public int starChests;

        // Casual 1-Tap Upgrade Levels (Level 1..10)
        public int fuelUpgradeLevel = 1;
        public int magnetUpgradeLevel = 1;
        public int incomeUpgradeLevel = 1;
        public int springShoes, magneticGloves, explosiveLanding, doubleJump, goldenTouch;
        public int saveEnd;
    }

    /// <summary>
    /// JSON Implementation of ISaveService.
    /// Serializes PlayerSaveData to local persistent storage with automatic flush on mobile pause/focus loss.
    /// </summary>
    public class JsonSaveService : MonoBehaviour, ISaveService
    {
        internal void RefreshDay(bool persist = true)
        {
            if (cachedData == null) return;
            int day=(int)(DateTime.Now.Date.Ticks/TimeSpan.TicksPerDay);
            if (cachedData.careerStats==null || cachedData.careerStats.Length!=6)
                Array.Resize(ref cachedData.careerStats,6);
            if (cachedData.dailyStats==null || cachedData.dailyStats.Length!=6)
                Array.Resize(ref cachedData.dailyStats,6);
            if (day<=cachedData.rewardDay) return;
            cachedData.rewardDay=day;
            cachedData.jobRotation=1;
            cachedData.dailyMask=0;
            Array.Clear(cachedData.dailyStats,0,6);
            if (persist) SaveAll();
        }

        internal static readonly string[] Goals={"DISTANCE","CARS HIJACKED","NEAR MISSES","PERFECT HIJACKS","AIR TIME","CARS SMASHED"};
        internal static readonly string[] Art={"Road","Hijack","Dodge","Perfect","Wings","Smash"};
        static readonly int[] dailyTargets={800,8,6,2,6,4};
        static readonly int[] firstTier={2000,20,15,5,18,10};
        // A missed day never wipes progress. Day seven rolls over on the next claimable date.
        internal const int LoginSlot = 22;
        internal const int GraffitiDistance = 1000;
        internal static readonly int[] LoginCoins = { 25, 35, 40, 50, 60, 75, 125 };
        internal int LoginIndex => cachedData.loginStep >= 7 && !Claimed(LoginSlot)
            ? 0 : Mathf.Clamp(cachedData.loginStep, 0, 7);
        internal bool UnlockGraffiti()
        {
            if (cachedData.highScoreDistance < GraffitiDistance || cachedData.ownedLooks.Contains("graffiti")) return false;
            cachedData.ownedLooks.Add("graffiti");
            return true;
        }

        internal int Metric(int slot)
        {
            if (slot >= 3) return (slot-3)%6;
            int day = cachedData.rewardDay;
            // Preserve today's jobs on existing installations until the next reset.
            if (cachedData.jobRotation == 0) return slot*2+((day >> slot)&1);
            return slot*2 + ((((day & 7) * 5) >> slot) & 1);
        }
        internal int Target(int slot) => slot<3 ? dailyTargets[Metric(slot)] *
            (cachedData.jobRotation == 0 ? 4 : 3 + (cachedData.rewardDay + slot) % 3) / 4 :
            firstTier[Metric(slot)] * ((slot-3)/6==0 ? 1 : (slot-3)/6==1 ? 5 : 20);
        internal int Prize(int slot) => slot == LoginSlot ? LoginCoins[Mathf.Min(6, LoginIndex)] :
            slot==21 ? 350 : slot<3 ? (cachedData.jobRotation == 0 ? 30 : 80 + 20 * ((cachedData.rewardDay + slot) % 3)) :
            slot < 9 ? 150 : slot < 15 ? 400 : 800;
        internal int Progress(int slot)
        {
            int m=Metric(slot);
            int value=(slot<3 ? cachedData.dailyStats : cachedData.careerStats)[m];
            return m==4 ? value/1000 : value;
        }
        internal bool Claimed(int slot) => slot == LoginSlot ? cachedData.lastLoginClaimDay >= cachedData.rewardDay : slot==21 ? (cachedData.dailyMask&8)!=0 :
            slot<3 ? (cachedData.dailyMask&(1<<slot))!=0 : (cachedData.medalMask&(1<<(slot-3)))!=0;
        internal bool Ready(int slot) => !readBlocked && !Claimed(slot) && (slot == LoginSlot || (slot==21 ?
            Progress(0)>=Target(0) && Progress(1)>=Target(1) && Progress(2)>=Target(2) :
            Progress(slot)>=Target(slot)));
        internal bool Claim(int slot,int shownDay)
        {
            RefreshDay();
            if(slot<0 || slot>LoginSlot || shownDay!=cachedData.rewardDay || !Ready(slot)) return false;
            int prize=Prize(slot), daily=cachedData.dailyMask, medals=cachedData.medalMask;
            int last=cachedData.lastLoginClaimDay, step=cachedData.loginStep;
            if(slot==LoginSlot)
            {
                cachedData.loginStep=LoginIndex+1;
                cachedData.lastLoginClaimDay=cachedData.rewardDay;
            }
            else if(slot==21) cachedData.dailyMask|=8;
            else if(slot<3) cachedData.dailyMask|=1<<slot;
            else cachedData.medalMask|=1<<(slot-3);
            cachedData.totalCoins+=prize;
            if (TrySave()) return true;
            cachedData.totalCoins-=prize;
            cachedData.dailyMask=daily;
            cachedData.medalMask=medals;
            cachedData.lastLoginClaimDay=last;
            cachedData.loginStep=step;
            return false;
        }

        private const string SAVE_FILE_NAME = "save_data.json";
        private string saveFilePath;
        private PlayerSaveData cachedData;
        private const int CurrentFormat = 1;
        private const int EndMarker = 70401;
        private string Previous => saveFilePath + ".prev";
        private string Staging => Pending + ".write";
        private string Backup => saveFilePath + ".bak";
        private string Pending => saveFilePath + ".tmp";
        private string lastCommitted;
        private bool readBlocked;
        internal bool SaveFailed { get; private set; }
        internal bool PurchaseCancelled { get; private set; }
        internal bool ReadBlocked => readBlocked;
        // A retry writes the existing profile, never replays a checkpoint or purchase.
        // Scene reloads destroy this service, but must not discard earned progress.
        private static PlayerSaveData carriedProfile;
        private static string carriedBaseline, carriedPath;
        private static readonly List<string> pendingCaptures = new List<string>();
        internal static event Action<string> CaptureSaved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            carriedProfile = null;
            carriedBaseline = carriedPath = null;
            pendingCaptures.Clear();
            CaptureSaved = null;
        }

        internal static bool RecordCapture(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (!pendingCaptures.Contains(id)) pendingCaptures.Add(id);
            return ServiceLocator.TryGet<ISaveService>(out var service) &&
                service is JsonSaveService save && save && save.TrySave();
        }

        public PlayerSaveData Data => cachedData;

        private void Awake()
        {
            saveFilePath = Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
            ServiceLocator.Register<ISaveService>(this);
            if (carriedProfile != null && carriedPath == saveFilePath)
            {
                cachedData = carriedProfile;
                lastCommitted = carriedBaseline;
                carriedProfile = null;
                SaveFailed = true;
            }
            else LoadSaveData();
            cachedData.saveFormat = CurrentFormat;
            cachedData.saveEnd = EndMarker;
            // Resolve against the same catalog as TrafficSpawner before UI and traffic Start.
            bool changed = RepairEquippedVehicle(cachedData);
            if (ProfileRules.RefundLegacyJump(ref cachedData.totalCoins, ref cachedData.doubleJump))
                changed = true;
            if (UnlockGraffiti()) changed = true;
            if (cachedData.GrantLooks() != null) changed = true;
            RefreshDay();
            if (changed || SaveFailed || pendingCaptures.Count > 0) TrySave();
        }

        private static bool RepairEquippedVehicle(PlayerSaveData data)
        {
            if (data.equippedVehicleId == "Taxi") return false;
            foreach (var vehicle in Resources.LoadAll<VehicleDataSO>("Data"))
            {
                if (!vehicle || !vehicle.VehiclePrefab || vehicle.VehicleName != data.equippedVehicleId)
                    continue;
                if (vehicle.UnlockPriceCoins <= 0 || data.unlockedVehicleIds.Contains(vehicle.VehicleName))
                    return false;
            }
            // Keep retired unlock IDs so a later catalog update can restore ownership.
            data.equippedVehicleId = "Taxi";
            return true;
        }

        private void OnDestroy()
        {
            if (SaveFailed && !readBlocked)
            {
                carriedProfile = cachedData;
                carriedBaseline = lastCommitted;
                carriedPath = saveFilePath;
            }
            if (ServiceLocator.TryGet<ISaveService>(out var current) && ReferenceEquals(current, this))
                ServiceLocator.Unregister<ISaveService>();
        }

        private static PlayerSaveData Decode(string json)
        {
            // Legacy files have no format marker. Preserve the field initializers they relied on.
            if (string.IsNullOrWhiteSpace(json) || !json.TrimEnd().EndsWith("}") ||
                !json.Contains("\"totalCoins\"") || !json.Contains("\"equippedVehicleId\""))
                throw new ArgumentException("Incomplete player save.");
            var data = new PlayerSaveData();
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.saveFormat > CurrentFormat)
                throw new NotSupportedException("Save created by a newer version. Update the game.");
            if (data.saveFormat == 0 && (json.Contains("\"saveFormat\"") || json.Contains("\"saveEnd\"")))
                throw new ArgumentException("Invalid save format marker.");
            if (data.saveFormat < 0 || (data.saveFormat != 0 &&
                (data.saveEnd != EndMarker || data.careerStats?.Length != 6 || data.dailyStats?.Length != 6 ||
                 data.ownedLooks == null || data.unlockedVehicleIds == null ||
                 !json.Contains("\"ownedLooks\"") || !json.Contains("\"unlockedVehicleIds\"") ||
                 !json.Contains("\"careerStats\"") || !json.Contains("\"dailyStats\""))))
                throw new ArgumentException("Incomplete profile data.");
            if (data.totalCoins < 0 || data.highScoreDistance < 0 || data.totalRunsPlayed < 0 ||
                data.completedMissionsCount < 0 || float.IsNaN(data.learningSeconds) ||
                float.IsInfinity(data.learningSeconds))
                throw new ArgumentException("Invalid player save values.");

            data.ownedLooks ??= new List<string>();
            if (!data.ownedLooks.Contains("scout")) data.ownedLooks.Add("scout");
            if (string.IsNullOrEmpty(data.equippedLook) || !data.ownedLooks.Contains(data.equippedLook) ||
                ProfileRules.Retired(data.equippedLook))
                data.equippedLook = "scout";
            data.unlockedVehicleIds ??= new List<string>();
            if (data.carHijacks == null || data.carHijacks.Length != 15) Array.Resize(ref data.carHijacks, 15);
            if (data.mapStars == null || data.mapStars.Length != 8) Array.Resize(ref data.mapStars, 8);
            if (data.mapHijacks == null || data.mapHijacks.Length != 8) Array.Resize(ref data.mapHijacks, 8);
            if (!data.unlockedVehicleIds.Contains("Taxi")) data.unlockedVehicleIds.Add("Taxi");
            return data;
        }

        private void LoadSaveData()
        {
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                // An inaccessible profile is not an empty slot. Only a missing file can be skipped.
                bool damaged = false;
                bool badPrimary = false;
                foreach (string path in new[] { saveFilePath, Pending, Backup, Previous })
                {
                    string json;
                    try { json = File.ReadAllText(path); }
                    catch (FileNotFoundException) { continue; }
                    PlayerSaveData candidate;
                    try { candidate = Decode(json); }
                    catch (ArgumentException ex)
                    {
                        damaged = true;
                        if (path == saveFilePath) badPrimary = true;
                        Debug.LogWarning($"[Save] Invalid {path}: {ex.Message}");
                        continue;
                    }

                    cachedData = candidate;
                    if (path != saveFilePath)
                    {
                        // Leave the known-good source in place until a durable copy is installed.
                        WriteStaging(json);
                        if (badPrimary) Archive(saveFilePath);
                        File.Move(Staging, saveFilePath);
                        Debug.LogWarning($"[Save] Recovered progress from {path}");
                    }
                    lastCommitted = json;
                    return;
                }
                if (damaged)
                    throw new InvalidDataException("No readable profile. Original files preserved.");
                cachedData = new PlayerSaveData();
            }
            catch (Exception ex)
            {
                readBlocked = SaveFailed = true;
                cachedData ??= new PlayerSaveData();
                Debug.LogError($"[Save] Saving suspended until reload. {ex.Message}");
            }
        }

        private static void Archive(string path)
        {
            File.Move(path, path + ".corrupt-" + Guid.NewGuid().ToString("N"));
        }

        private void WriteStaging(string json)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
            using (var stream = new FileStream(Staging, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
#if UNITY_WEBGL && !UNITY_EDITOR
                stream.Flush();
#else
                stream.Flush(true);
#endif
            }
            if (File.ReadAllText(Staging) != json) throw new IOException("Incomplete temporary save.");
        }

        public void Save<T>(string key, T data)
        {
            SaveAll();
        }

        public T Load<T>(string key, T defaultValue = default)
        {
            return defaultValue;
        }

        public bool HasKey(string key) => File.Exists(saveFilePath) || File.Exists(Backup) || File.Exists(Previous) || File.Exists(Pending);

        public void DeleteKey(string key)
        {
            foreach(string path in new[]{Staging,Pending,Previous,Backup,saveFilePath})
                if(File.Exists(path)) File.Delete(path);
            cachedData=new PlayerSaveData { saveFormat = CurrentFormat, saveEnd = EndMarker };
            lastCommitted=null;
            readBlocked=false;
            PurchaseCancelled=false;
            SaveFailed=false;
            carriedProfile=null;
            pendingCaptures.Clear();
        }

        internal event Action VehicleEquipped;

        internal bool CommitLook(string id, int cost)
        {
            if (cachedData == null) return false;
            return CommitSelection(id, cost, cachedData.ownedLooks, ref cachedData.equippedLook);
        }

        internal bool CommitVehicle(string id, int price, bool purchase)
        {
            if (cachedData == null) return false;
            bool owned = price == 0 || cachedData.unlockedVehicleIds.Contains(id);
            // An equip click must never spend coins, even if the view is stale.
            if (owned == purchase) return false;
            if (!CommitSelection(id, price, cachedData.unlockedVehicleIds,
                ref cachedData.equippedVehicleId, allowFree: true)) return false;
            VehicleEquipped?.Invoke();
            return true;
        }

        private bool CommitSelection(string id, int price, List<string> collection,
            ref string equipped, bool allowFree = false)
        {
            if (readBlocked || price < 0 || string.IsNullOrWhiteSpace(id)) return false;
            bool buying = !collection.Contains(id);
            if (buying && ((!allowFree && price == 0) || cachedData.totalCoins < price)) return false;
            string previous = equipped;
            if (buying)
            {
                cachedData.totalCoins -= price;
                collection.Add(id);
            }
            equipped = id;
            if (TrySave()) return true;
            PurchaseCancelled = buying;
            equipped = previous;
            if (buying)
            {
                cachedData.totalCoins += price;
                collection.Remove(id);
            }
            return false;
        }

        internal string LastUpgradeLook { get; private set; }

        private bool SaveUpgrade()
        {
            var owned = cachedData.ownedLooks;
            int previous = owned.Count;
            string reward = cachedData.GrantLooks();
            bool saved = false;
            try
            {
                saved = TrySave();
                if (saved) LastUpgradeLook = reward;
                return saved;
            }
            finally
            {
                if (!saved && owned.Count > previous) owned.RemoveRange(previous, owned.Count - previous);
            }
        }

        internal bool BuyLevel(ref int level, int next, int cost)
        {
            if (readBlocked || cachedData == null || cost <= 0 ||
                cachedData.totalCoins < cost || next <= level) return false;
            LastUpgradeLook = null;
            bool saved = ProfileRules.BuyLevel(ref cachedData.totalCoins, ref level, next, cost, SaveUpgrade);
            PurchaseCancelled = !saved;
            return saved;
        }

        public void SaveAll() => TrySave();

        internal bool TrySave()
        {
            bool verify = SaveFailed;
            SaveFailed = true;
            if (cachedData == null || readBlocked) return false;
            foreach (string id in pendingCaptures)
                if (!cachedData.unlockedVehicleIds.Contains(id)) cachedData.unlockedVehicleIds.Add(id);

            try
            {
                string json = JsonUtility.ToJson(cachedData, true);
                bool hasPrimary = File.Exists(saveFilePath);
                if (json != lastCommitted || !hasPrimary || pendingCaptures.Count > 0 || verify)
                    WriteVerified(json, hasPrimary);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[JsonSaveService] Failed to write save file: {ex.Message}");
                return false;
            }

            PurchaseCancelled = false;
            SaveFailed = false;
            // Observers run after commit. A UI failure must never roll back a durable purchase.
            if (pendingCaptures.Count > 0)
            {
                var saved = pendingCaptures.ToArray();
                pendingCaptures.Clear();
                foreach (var id in saved)
                {
                    try { CaptureSaved?.Invoke(id); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
            }
            return true;
        }

        private void WriteVerified(string json, bool hasPrimary)
        {
            if (hasPrimary && File.ReadAllText(saveFilePath) != lastCommitted)
                throw new IOException("Primary changed outside this session. Refusing to overwrite.");
            if (!hasPrimary && lastCommitted != null &&
                (!File.Exists(Backup) || File.ReadAllText(Backup) != lastCommitted))
                throw new IOException("Missing primary and matching backup.");

            // Even an unchanged profile must exercise the write path on explicit retry.
            // A cancelled purchase may already have restored the exact original JSON.
            // Legacy .tmp is recoverable. Never recover an uncommitted purchase as a save.
            WriteStaging(json);
            if (hasPrimary)
            {
                // Never rotate a newer profile supplied by another writer during staging.
                if (File.ReadAllText(saveFilePath) != lastCommitted)
                    throw new IOException("Primary changed during save.");
                if (File.Exists(Pending)) File.Move(Pending, Pending + ".legacy-" + Guid.NewGuid().ToString("N"));
                if (File.Exists(Backup))
                {
                    if (File.Exists(Previous)) File.Delete(Previous);
                    File.Move(Backup, Previous);
                }
                File.Move(saveFilePath, Backup);
            }
            try { File.Move(Staging, saveFilePath); }
            catch (Exception)
            {
                // Keep the old primary available when promotion fails. Never replace
                // a competing writer. If restoration fails, the backup stays recoverable.
                if (hasPrimary && !File.Exists(saveFilePath))
                {
                    try { File.Move(Backup, saveFilePath); }
                    catch (Exception restoreError) { Debug.LogWarning($"[Save] Restore failed: {restoreError.Message}"); }
                }
                throw;
            }
            lastCommitted = json;
            // The primary is committed even if creating its first backup fails.
            if (!File.Exists(Backup))
            {
                try { File.Copy(saveFilePath, Backup); }
                catch (Exception ex) { Debug.LogWarning($"[Save] Backup unavailable: {ex.Message}"); }
            }
        }
    }
}
