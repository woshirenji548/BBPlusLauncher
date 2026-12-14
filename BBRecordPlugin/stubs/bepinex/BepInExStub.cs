// BepInEx 5 的最小形状：插件只需要 BaseUnityPlugin 和 [BepInPlugin]。
// 同样是编译期占位，运行时用游戏目录里真正的 BepInEx.dll。
namespace BepInEx
{
    using System;
    using UnityEngine;

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public class BepInPlugin : Attribute
    {
        public string GUID { get; private set; }
        public string Name { get; private set; }
        public string Version { get; private set; }

        public BepInPlugin(string GUID, string Name, string Version)
        {
            this.GUID = GUID;
            this.Name = Name;
            this.Version = Version;
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class BepInDependency : Attribute
    {
        public BepInDependency(string DependencyGUID) { }
    }

    public abstract class BaseUnityPlugin : UnityEngine.MonoBehaviour
    {
    }
}

namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public void Log(object data) { }
        public void LogInfo(object data) { }
        public void LogMessage(object data) { }
        public void LogWarning(object data) { }
        public void LogError(object data) { }
        public void LogDebug(object data) { }
    }
}
