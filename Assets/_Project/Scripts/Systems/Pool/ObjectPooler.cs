using System;
using System.Collections.Generic;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Pool
{
    /// <summary>
    /// Generic component-based Object Pooler service registered in ServiceLocator.
    /// Eliminates Instantiate/Destroy GC spikes on mobile devices and notifies all IPoolable components.
    /// </summary>
    public class ObjectPooler : MonoBehaviour, IService
    {
        [Serializable]
        public struct PoolConfig
        {
            public GameObject prefab;
            public int initialSize;
            public bool allowAutoExpand;
        }

        [Header("Pre-warm Pool Configurations")]
        [SerializeField] private List<PoolConfig> prewarmPools = new List<PoolConfig>();

        private readonly Dictionary<int, Queue<GameObject>> poolDictionary = new Dictionary<int, Queue<GameObject>>();
        // Only queued instances belong here. Collected coins deactivate before recycling.
        private readonly HashSet<GameObject> returned = new HashSet<GameObject>();

        private Transform poolParent;

        private void Awake()
        {
            poolParent = new GameObject("[PooledObjects]").transform;
            poolParent.SetParent(transform);

            ServiceLocator.Register<ObjectPooler>(this);
            PrewarmAllPools();
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<ObjectPooler>();
        }

        private void PrewarmAllPools()
        {
            foreach (var config in prewarmPools)
            {
                if (config.prefab != null && config.initialSize > 0)
                {
                    CreatePool(config.prefab, config.initialSize);
                }
            }
        }

        public void CreatePool(GameObject prefab, int initialSize)
        {
            if (prefab == null) return;
            int key = prefab.GetInstanceID();

            if (!poolDictionary.ContainsKey(key))
            {
                poolDictionary.Add(key, new Queue<GameObject>());

            }

            Queue<GameObject> poolQueue = poolDictionary[key];

            for (int i = poolQueue.Count; i < initialSize; i++)
            {
                GameObject instance = InstantiateNewInstance(prefab);
                returned.Add(instance);
                poolQueue.Enqueue(instance);
            }
        }

        public T Spawn<T>(T prefabComponent, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            GameObject prefab = prefabComponent.gameObject;
            GameObject instance = SpawnGameObject(prefab, position, rotation, parent);
            return instance.GetComponent<T>();
        }

        public GameObject SpawnGameObject(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null) return null;

            int key = prefab.GetInstanceID();

            if (!poolDictionary.ContainsKey(key))
            {
                CreatePool(prefab, 0);
            }

            Queue<GameObject> poolQueue = poolDictionary[key];
            GameObject instance = null;

            while (poolQueue.Count > 0 && instance == null)
            {
                instance = poolQueue.Dequeue();
                returned.Remove(instance);
            }

            if (instance == null)
            {
                instance = InstantiateNewInstance(prefab);
            }

            instance.transform.SetParent(parent);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);

            using (UnityEngine.Pool.ListPool<IPoolable>.Get(out var poolables))
            {
                instance.GetComponents(poolables);
                for (int i = 0; i < poolables.Count; i++) poolables[i].OnSpawn();
            }

            return instance;
        }

        public void DespawnGameObject(GameObject instance, GameObject originalPrefab)
        {
            if (instance == null || !returned.Add(instance)) return;

            using (UnityEngine.Pool.ListPool<IPoolable>.Get(out var poolables))
            {
                instance.GetComponents(poolables);
                for (int i = 0; i < poolables.Count; i++) poolables[i].OnDespawn();
            }

            instance.SetActive(false);
            if (poolParent != null)
            {
                instance.transform.SetParent(poolParent);
            }

            if (originalPrefab != null && poolDictionary.TryGetValue(originalPrefab.GetInstanceID(), out var poolQueue))
            {
                poolQueue.Enqueue(instance);
                return;
            }
            returned.Remove(instance);
            Destroy(instance);
        }

        private GameObject InstantiateNewInstance(GameObject prefab)
        {
            GameObject instance = Instantiate(prefab, poolParent);
            instance.SetActive(false);
            return instance;
        }
    }
}
