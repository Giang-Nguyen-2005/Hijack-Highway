using HijackHighway.Core;

namespace HijackHighway.Systems.Save
{
    /// <summary>
    /// Contract for save/load services. Allows swapping storage implementations (JSON, Binary, Cloud).
    /// </summary>
    public interface ISaveService : IService
    {
        void Save<T>(string key, T data);
        T Load<T>(string key, T defaultValue = default);
        bool HasKey(string key);
        void DeleteKey(string key);
        void SaveAll();
    }
}
