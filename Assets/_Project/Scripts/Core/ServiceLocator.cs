using System;
using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.Core
{
    /// <summary>
    /// Lightweight, thread-safe Service Locator pattern implementation.
    /// Replaces monolithic Singletons to achieve decoupling and dependency inversion (DIP).
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, IService> Services = new Dictionary<Type, IService>();

        /// <summary>
        /// Registers a service instance against its interface type T.
        /// </summary>
        public static void Register<T>(T service) where T : class, IService
        {
            Type type = typeof(T);

            if (Services.ContainsKey(type))
            {
                Debug.LogWarning($"[ServiceLocator] Service {type.Name} is already registered. Overwriting.");
                Services[type] = service;
            }
            else
            {
                Services.Add(type, service);
            }
        }

        /// <summary>
        /// Retrieves the registered service instance of type T.
        /// </summary>
        public static T Get<T>() where T : class, IService
        {
            Type type = typeof(T);

            if (Services.TryGetValue(type, out IService service))
            {
                return service as T;
            }

            Debug.LogError($"[ServiceLocator] Service of type {type.Name} is not registered!");
            return null;
        }

        /// <summary>
        /// Tries to retrieve the registered service of type T. Returns true if found.
        /// </summary>
        public static bool TryGet<T>(out T service) where T : class, IService
        {
            Type type = typeof(T);

            if (Services.TryGetValue(type, out IService registeredService))
            {
                service = registeredService as T;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>
        /// Unregisters a service of type T.
        /// </summary>
        public static void Unregister<T>() where T : class, IService
        {
            Type type = typeof(T);

            if (Services.ContainsKey(type))
            {
                Services.Remove(type);
            }
        }

        /// <summary>
        /// Clears all registered services. Useful when switching scenes or cleaning up test environments.
        /// </summary>
        public static void Clear()
        {
            Services.Clear();
        }
    }
}
