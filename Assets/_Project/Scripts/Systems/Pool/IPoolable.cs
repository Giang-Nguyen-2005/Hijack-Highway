namespace HijackHighway.Systems.Pool
{
    /// <summary>
    /// Lifecycle interface for game objects managed by ObjectPooler.
    /// Provides explicit hooks for initialization and cleanup when spawned/despawned.
    /// </summary>
    public interface IPoolable
    {
        /// <summary>
        /// Called when the object is retrieved from the pool.
        /// </summary>
        void OnSpawn();

        /// <summary>
        /// Called when the object is returned to the pool.
        /// </summary>
        void OnDespawn();
    }
}
