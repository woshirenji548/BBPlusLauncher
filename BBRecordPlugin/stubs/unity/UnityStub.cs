// 造一个最小可用的 UnityEngine.CoreModule 形状，只为编译通过；
// 运行时由游戏自己的 UnityEngine.CoreModule.dll 顶上，所以类型名/签名必须一模一样。
namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class GameObject : Object
    {
    }

    public sealed class Time
    {
        public static float time { get { return 0f; } }
        public static float deltaTime { get { return 0f; } }
        public static float unscaledTime { get { return 0f; } }
        public static float realtimeSinceStartup { get { return 0f; } }
    }

    public sealed class Application
    {
        public static string persistentDataPath { get { return null; } }
        public static bool isPlaying { get { return true; } }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }
}
