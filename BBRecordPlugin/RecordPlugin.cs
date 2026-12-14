using System;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace BBRecordPlugin
{
    /// <summary>
    /// 游玩记录插件：由启动器自动装进 BepInEx\plugins。
    /// 只做游戏能给出的那部分——这一局什么时候开始、什么时候结束、共多久；
    /// 种子 / 死亡 / 商店用时这类游戏内部数据游戏没有对外暴露，仍然在启动器的记录页手填。
    /// 每 30 秒落一次盘，游戏崩了也不会丢整局。
    /// </summary>
    [BepInPlugin("bbpluslauncher.record", "BB+ 游玩记录", "1.0.0")]
    public class RecordPlugin : BaseUnityPlugin
    {
        private const float BeatInterval = 30f;

        private DateTime _start;
        private float _lastBeat;
        private string _path;
        private bool _closed;

        private static string AutoDir
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "BBPlusLauncher", "records", "auto");
            }
        }

        private void Awake()
        {
            _start = DateTime.Now;
            try
            {
                string dir = AutoDir;
                Directory.CreateDirectory(dir);
                _path = Path.Combine(dir, "s_" + _start.ToString("yyyyMMdd_HHmmss") + ".json");
                Write(null, "start");
            }
            catch (Exception ex)
            {
                Warn("写记录失败：" + ex.Message);
            }
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastBeat < BeatInterval) return;
            _lastBeat = now;
            Write(null, "beat");
        }

        private void OnApplicationQuit()
        {
            Write(DateTime.Now, "quit");
            _closed = true;
        }

        private void OnDestroy()
        {
            if (!_closed) Write(DateTime.Now, "destroy");
        }

        private void Write(DateTime? end, string reason)
        {
            if (_path == null) return;
            try
            {
                var seconds = (end.HasValue ? end.Value : DateTime.Now) - _start;
                var sb = new StringBuilder();
                sb.Append("{");
                sb.Append("\"id\":\"").Append(_start.ToString("yyyyMMdd_HHmmss")).Append("\",");
                sb.Append("\"start\":\"").Append(Iso(_start)).Append("\",");
                if (end.HasValue) sb.Append("\"end\":\"").Append(Iso(end.Value)).Append("\",");
                else sb.Append("\"end\":null,");
                sb.Append("\"seconds\":").Append(Math.Round(seconds.TotalSeconds, 1).ToString(CultureInfo.InvariantCulture)).Append(",");
                sb.Append("\"reason\":\"").Append(reason).Append("\"");
                sb.Append("}");
                File.WriteAllText(_path, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Warn("写记录失败：" + ex.Message);
            }
        }

        private static string Iso(DateTime t)
        {
            return t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static void Warn(string msg)
        {
            try { Debug.LogWarning("[BB+ 记录] " + msg); }
            catch { }
        }
    }
}
