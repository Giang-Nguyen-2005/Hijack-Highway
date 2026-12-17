using System;
using System.Collections.Generic;
using System.IO;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Save
{
    [Serializable]
    public class PlayerSaveData
    {
        public int highScoreDistance;
        public int rewardDay, dailyMask, medalMask;
        public int lastLoginClaimDay, loginStep, jobRotation;
        public int[] dailyStats = new int[6], careerStats = new int[6];
        public int totalCoins = 50; // Small starter gift so new players feel welcomed
        public int completedMissionsCount;
        public int totalRunsPlayed;
        public bool tutorialCompleted;
        public bool bgmEnabled = true;
        public bool sfxEnabled = true;
        public bool hapticsEnabled = true;
        public string equippedLook = "graffiti";
        public List<string> ownedLooks = new List<string> { "graffiti" };
        public string equippedVehicleId = "Taxi";
        public List<string> unlockedVehicleIds = new List<string> { "Taxi" };

        // Casual 1-Tap Upgrade Levels (Level 1..10)
        public int fuelUpgradeLevel = 1;
        public int magnetUpgradeLevel = 1;
        public int incomeUpgradeLevel = 1;
        public int springShoes, magneticGloves, explosiveLanding, doubleJump, goldenTouch;
    }

    /// <summary>
    /// JSON Implementation of ISaveService.
    /// Serializes PlayerSaveData to local persistent storage with automatic flush on mobile pause/focus loss.
    /// </summary>
    public class JsonSaveService : MonoBehaviour, ISaveService
    {
        internal void RefreshDay()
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
            SaveAll();
        }

        internal static readonly string[] Goals={"DRIVE","HIJACK CARS","NEAR MISSES","PERFECT HIJACKS","AIR TIME","SMASH CARS"};
        internal static readonly string[] Art={"Road","Hijack","Dodge","Perfect","Wings","Smash"};
        static readonly int[] dailyTargets={800,8,6,2,6,4};
        static readonly int[] firstTier={2000,20,15,5,18,10};
        // A missed day never wipes progress. Day seven rolls over on the next claimable date.
        internal const int LoginSlot = 22;
        internal const int ScoutDistance = 1000;
        internal static readonly int[] LoginCoins = { 25, 35, 40, 50, 60, 75, 125 };
        internal int LoginIndex => cachedData.loginStep >= 7 && !Claimed(LoginSlot)
            ? 0 : Mathf.Clamp(cachedData.loginStep, 0, 7);
        internal bool UnlockScout()
        {
            if (cachedData.highScoreDistance < ScoutDistance || cachedData.ownedLooks.Contains("scout")) return false;
            cachedData.ownedLooks.Add("scout");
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
            slot==21 ? 80 : slot<3 ? (cachedData.jobRotation == 0 ? 30 : 25 + 10 * ((cachedData.rewardDay + slot) % 3)) : 50*((slot-3)/6+1);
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
            SaveAll();
            if(lastCommitted==JsonUtility.ToJson(cachedData,true)) return true;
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
        private string Backup => saveFilePath + ".bak";
        private string Pending => saveFilePath + ".tmp";
        private string lastCommitted;
        private bool readBlocked;

        public PlayerSaveData Data => cachedData;

        private void Awake()
        {
            saveFilePath = Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
            ServiceLocator.Register<ISaveService>(this);
            LoadSaveData();
            RefreshDay();
            if (UnlockScout()) SaveAll();
            // Legacy Double Jump / Roof Bounce used the same key as Wingsuit.
            if (cachedData.doubleJump > 0)
            {
                int level = Mathf.Clamp(cachedData.doubleJump, 0, 3);
                cachedData.totalCoins += 350 * level * (level + 1) / 2;
                cachedData.doubleJump = 0;
                SaveAll();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveAll();
            }
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<ISaveService>();
        }

        private static PlayerSaveData Decode(string json)
        {
            // Older saves already contained these fields. Missing arrays are migrated in RefreshDay.
            if (string.IsNullOrWhiteSpace(json) || !json.TrimEnd().EndsWith("}") ||
                !json.Contains("\"totalCoins\"") || !json.Contains("\"equippedVehicleId\""))
                throw new ArgumentException("Incomplete player save.");
            var data = new PlayerSaveData();
            JsonUtility.FromJsonOverwrite(json,data);
            if(data.totalCoins<0 || data.highScoreDistance<0 || data.totalRunsPlayed<0 ||
                string.IsNullOrWhiteSpace(data.equippedVehicleId))
                throw new ArgumentException("Invalid player save values.");
            if(data.ownedLooks==null) data.ownedLooks=new List<string>();
            if(!data.ownedLooks.Contains("graffiti")) data.ownedLooks.Add("graffiti");
            if(string.IsNullOrEmpty(data.equippedLook) || !data.ownedLooks.Contains(data.equippedLook)) data.equippedLook="graffiti";
            if(data.unlockedVehicleIds==null) data.unlockedVehicleIds=new List<string>();
            if(!data.unlockedVehicleIds.Contains("Taxi")) data.unlockedVehicleIds.Add("Taxi");
            return data;
        }

        private void LoadSaveData()
        {
            try
            {
                // An interrupted promotion can leave a complete temp file but no primary.
                foreach(string path in new[]{saveFilePath, Pending, Backup})
                {
                    if(!File.Exists(path)) continue;
                    string json=File.ReadAllText(path);
                    try { cachedData=Decode(json); }
                    catch(ArgumentException ex)
                    {
                        // Preserve the original bytes for manual recovery, even if both copies fail.
                        string archive=path+".corrupt-"+Guid.NewGuid().ToString("N");
                        File.Move(path,archive);
                        Debug.LogWarning($"[Save] {ex.Message} Moved unreadable file to {archive}");
                        continue;
                    }
                    if(path==saveFilePath) lastCommitted=json;
                    else
                    {
                        if(path==Pending) File.Move(path,saveFilePath);
                        else File.Copy(path,saveFilePath);
                        lastCommitted=json;
                        Debug.LogWarning($"[Save] Recovered progress from {path}");
                    }
                    return;
                }
                cachedData=new PlayerSaveData();
            }
            catch(Exception ex)
            {
                // Storage failures must not trigger a reset on the next pause.
                readBlocked=true;
                if(cachedData==null) cachedData=new PlayerSaveData();
                Debug.LogError($"[Save] Storage inaccessible. Saving suspended until reload. {ex.Message}");
            }
        }

        public void Save<T>(string key, T data)
        {
            SaveAll();
        }

        public T Load<T>(string key, T defaultValue = default)
        {
            return defaultValue;
        }

        public bool HasKey(string key) => File.Exists(saveFilePath) || File.Exists(Backup) || File.Exists(Pending);

        public void DeleteKey(string key)
        {
            foreach(string path in new[]{Pending,Backup,saveFilePath})
                if(File.Exists(path)) File.Delete(path);
            cachedData=new PlayerSaveData();
            lastCommitted=null;
            readBlocked=false;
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
            SaveAll();
            if (lastCommitted == JsonUtility.ToJson(cachedData, true)) return true;
            equipped = previous;
            if (buying)
            {
                cachedData.totalCoins += price;
                collection.Remove(id);
            }
            return false;
        }

        public void SaveAll()
        {
            if (cachedData == null || readBlocked) return;

            try
            {
                string json = JsonUtility.ToJson(cachedData, true);
                if(json==lastCommitted && File.Exists(saveFilePath)) return;
                if(File.Exists(saveFilePath) && File.ReadAllText(saveFilePath)!=lastCommitted)
                {
                    Debug.LogError("[Save] Primary file changed outside the session. Refusing to overwrite it.");
                    return;
                }
                File.WriteAllText(Pending,json);
                if(File.ReadAllText(Pending)!=json) throw new IOException("Incomplete temp write.");
                // Same-directory renames also work on platforms without File.Replace.
                if(File.Exists(saveFilePath))
                {
                    if(File.Exists(Backup)) File.Delete(Backup);
                    File.Move(saveFilePath,Backup);
                }
                File.Move(Pending,saveFilePath);
                lastCommitted=json;
                if(!File.Exists(Backup)) File.Copy(saveFilePath,Backup);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[JsonSaveService] Failed to write save file: {ex.Message}");
            }
        }
    }
}
