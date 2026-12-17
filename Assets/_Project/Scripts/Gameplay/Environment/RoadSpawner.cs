using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Player;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Endless Highway Road Spawner cycling seamlessly through 4 visual RoadChunkStyles
    /// (DowntownCity, NeonOverpassGantry, ConstructionSCurve, CoastalExpressBridge).
    /// </summary>
    public class RoadSpawner : MonoBehaviour
    {
        [Header("Road Prefabs & Configuration")]
        [SerializeField] private GameObject roadChunkPrefab;
        [SerializeField] private int initialChunkCount = 5;
        [SerializeField] private float behindRecycleDistance = 95.0f;

        [Header("Target Tracking")]
        [SerializeField] private Transform targetTransform;

        private readonly Queue<GameObject> activeChunks = new Queue<GameObject>();
        private Vector3 nextSpawnPosition = Vector3.zero;
        private ObjectPooler pooler;
        private int spawnedChunkIndex;

        private void Start()
        {
            ServiceLocator.TryGet<ObjectPooler>(out pooler);

            if (targetTransform == null)
            {
                var player = FindFirstObjectByType<PlayerController>();
                if (player != null) targetTransform = player.transform;
            }

            // Start right after pre-placed chunk if one exists at origin
            var existingChunk = FindFirstObjectByType<RoadChunk>();
            if (existingChunk != null)
            {
                nextSpawnPosition = existingChunk.EndPosition;
            }

            for (int i = 0; i < initialChunkCount; i++)
            {
                SpawnNextChunk();
            }
        }

        private void Update()
        {
            if (targetTransform == null || roadChunkPrefab == null) return;

            if (activeChunks.Count > 0)
            {
                GameObject firstChunk = activeChunks.Peek();
                if (firstChunk != null && targetTransform.position.z - firstChunk.transform.position.z > behindRecycleDistance)
                {
                    RecycleOldestChunk();
                    SpawnNextChunk();
                }
            }
        }

        private void SpawnNextChunk()
        {
            GameObject chunkObj = pooler != null
                ? pooler.SpawnGameObject(roadChunkPrefab, nextSpawnPosition, Quaternion.identity)
                : Instantiate(roadChunkPrefab, nextSpawnPosition, Quaternion.identity);

            if (chunkObj != null && chunkObj.TryGetComponent<RoadChunk>(out var chunk))
            {
                // Rotate chunk styles so highway scenery constantly evolves!
                RoadChunkStyle style = (RoadChunkStyle)(spawnedChunkIndex % 4);
                chunk.ApplyStyle(style);
                nextSpawnPosition = chunk.EndPosition;
            }
            else
            {
                nextSpawnPosition += new Vector3(0, 0, 88.4f);
            }

            spawnedChunkIndex++;
            activeChunks.Enqueue(chunkObj);
        }

        private void RecycleOldestChunk()
        {
            if (activeChunks.Count == 0) return;

            GameObject oldestChunk = activeChunks.Dequeue();

            if (pooler != null)
            {
                pooler.DespawnGameObject(oldestChunk, roadChunkPrefab);
            }
            else if (oldestChunk != null)
            {
                Destroy(oldestChunk);
            }
        }
    }
}
