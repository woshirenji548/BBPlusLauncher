using System;
using System.IO;

namespace BBPlusLauncher.Core
{
    public static class Logger
    {
        public static event Action<string> Message;

        public static void Write(string text)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + text;
            try
            {
                File.AppendAllText(Path.Combine(Config.DataDir, "launcher.log"), line + Environment.NewLine);
            }
            catch
            {
                // 日志文件写入失败不影响主流程
            }

            var handler = Message;
            if (handler != null)
            {
                try { handler(line); } catch { /* 忽略单个订阅者异常 */ }
            }
        }
    }
}
