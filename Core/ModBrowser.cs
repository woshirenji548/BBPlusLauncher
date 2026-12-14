using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BBPlusLauncher.Core
{
    /// <summary>
    /// 香蕉网（GameBanana）模组浏览：脚本内嵌在 exe 里，首次用时释放到数据目录，
    /// 然后拉起 python 起本地只读接口，界面全走 http://127.0.0.1:8791。
    /// </summary>
    public static class ModBrowser
    {
        public const int Port = 8791;
        public static string BaseUrl => "http://127.0.0.1:" + Port;

        /// <summary>脚本与缓存目录：%APPDATA%\BBPlusLauncher\tools</summary>
        public static string ToolsDir => Path.Combine(Config.DataDir, "tools");
        public static string ScriptPath => Path.Combine(ToolsDir, "banana_mods.py");
        public static string DownloadDir => Path.Combine(ToolsDir, "mods", "downloads");

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        private static Process _server;
        private static Task _starting;
        private static string _python;
        private static string _lastError;

        public static string LastError => _lastError;

        /// <summary>把内嵌的爬虫脚本写出来。</summary>
        private static void ExtractScript()
        {
            Directory.CreateDirectory(ToolsDir);
            var asm = Assembly.GetExecutingAssembly();
            string resName = null;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (name.EndsWith("banana_mods.py", StringComparison.OrdinalIgnoreCase))
                {
                    resName = name;
                    break;
                }
            }
            if (resName == null) throw new InvalidOperationException("程序里没有打包模组脚本。");

            using (var stream = asm.GetManifestResourceStream(resName))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string text = reader.ReadToEnd();
                if (!File.Exists(ScriptPath) || new FileInfo(ScriptPath).Length != Encoding.UTF8.GetByteCount(text))
                    File.WriteAllText(ScriptPath, text, new UTF8Encoding(false));
            }
        }

        /// <summary>找一个能用的 python（py -3 / python / python3）。</summary>
        private static string FindPython()
        {
            if (_python != null) return _python;
            var candidates = new[]
            {
                new[] { "python", "-V" },
                new[] { "py", "-3", "-V" },
                new[] { "python3", "-V" },
            };
            foreach (var c in candidates)
            {
                try
                {
                    var psi = new ProcessStartInfo(c[0])
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    for (int i = 1; i < c.Length; i++) psi.ArgumentList.Add(c[i]);
                    using (var p = Process.Start(psi))
                    {
                        if (p == null) continue;
                        string outp = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(3000);
                        if (p.HasExited && p.ExitCode == 0 && outp.IndexOf("Python 3", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _python = c[0] + (c.Length > 2 ? "|" + c[1] : "");
                            return _python;
                        }
                    }
                }
                catch
                {
                    // 这个候选没有，试下一个
                }
            }
            return null;
        }

        /// <summary>本机有没有 Python 3（模组接口就是靠它跑的）。</summary>
        public static bool HasPython => FindPython() != null;

        /// <summary>Python 安装包放在 GitHub Release 里，链接固定。</summary>
        public const string PythonInstallerUrl =
            "https://github.com/woshirenji548/BBPlusLauncher/releases/latest/download/python-installer.exe";

        /// <summary>把 Python 安装包下下来并拉起安装程序（用户点下一步就行）。</summary>
        public static async Task<string> InstallPythonAsync(IProgress<string> progress = null)
        {
            try
            {
                Directory.CreateDirectory(ToolsDir);
                string target = Path.Combine(ToolsDir, "python-installer.exe");
                if (progress != null) progress.Report("正在从 GitHub 下载 Python 安装包…");
                byte[] bytes = await Http.GetByteArrayAsync(PythonInstallerUrl).ConfigureAwait(false);
                File.WriteAllBytes(target, bytes);
                if (progress != null) progress.Report("下载完成，正在启动安装程序…");
                Process.Start(new ProcessStartInfo(target)
                {
                    UseShellExecute = true,
                    Arguments = "/passive InstallAllUsers=0 PrependPath=1 Include_test=0"
                });
                return target;
            }
            catch (Exception ex)
            {
                _lastError = "下载 Python 安装包失败：" + ex.Message + "（也可以手动去 GitHub Release 下 python-installer.exe）";
                return null;
            }
        }

        private static bool IsUp()
        {
            try
            {
                string body = Http.GetStringAsync(BaseUrl + "/").Result;
                return body != null && body.Contains("banana_mods");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>确保本地接口在跑；返回 false 时看 LastError。</summary>
        public static async Task<bool> EnsureAsync()
        {
            if (IsUp()) return true;
            if (_starting != null && !_starting.IsCompleted)
            {
                await _starting;
                return IsUp();
            }
            _starting = Task.Run(() => Start());
            await _starting;
            return IsUp();
        }

        private static void Start()
        {
            try
            {
                ExtractScript();
            }
            catch (Exception ex)
            {
                _lastError = "释放模组脚本失败：" + ex.Message;
                return;
            }

            string python = FindPython();
            if (python == null)
            {
                _lastError = "没有找到 Python 3。装一个（勾选 Add to PATH）后点重试就行。";
                return;
            }

            try
            {
                if (_server != null && !_server.HasExited) return;
                string exe = python;
                bool launcher = false;
                int bar = python.IndexOf('|');
                if (bar > 0)
                {
                    exe = python.Substring(0, bar);
                    launcher = true;
                }

                var psi = new ProcessStartInfo(exe)
                {
                    WorkingDirectory = ToolsDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                if (launcher) psi.ArgumentList.Add("-3");
                psi.ArgumentList.Add(ScriptPath);
                psi.ArgumentList.Add("serve");
                psi.ArgumentList.Add("--port");
                psi.ArgumentList.Add(Port.ToString());

                _server = Process.Start(psi);
                if (_server == null)
                {
                    _lastError = "Python 没能启动。";
                    return;
                }
                _server.OutputDataReceived += (s, e) => { if (e.Data != null) Logger.Write("[模组接口] " + e.Data); };
                _server.ErrorDataReceived += (s, e) => { if (e.Data != null) Logger.Write("[模组接口] " + e.Data); };
                _server.BeginOutputReadLine();
                _server.BeginErrorReadLine();

                for (int i = 0; i < 40; i++)
                {
                    Thread.Sleep(500);
                    if (IsUp()) return;
                    if (_server.HasExited) break;
                }
                _lastError = "本地接口没起来，看启动器日志（设置页能打开）里的「模组接口」行。";
            }
            catch (Exception ex)
            {
                _lastError = "启动模组接口失败：" + ex.Message;
            }
        }

        public static async Task<string> GetJsonAsync(string path)
        {
            return await Http.GetStringAsync(BaseUrl + path).ConfigureAwait(false);
        }

        public static async Task<byte[]> GetBytesAsync(string path)
        {
            return await Http.GetByteArrayAsync(BaseUrl + path).ConfigureAwait(false);
        }

        /// <summary>下模组文件：接口会等下载完再回 JSON，所以超时给很长。</summary>
        public static async Task<string> DownloadAsync(int modId, int? fileId, Action<string> progress)
        {
            string url = BaseUrl + "/api/download/" + modId + (fileId.HasValue ? "?file=" + fileId.Value : "");
            progress?.Invoke("正在下载，别关窗口……");
            using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(40)))
            using (var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
            {
                var resp = await client.GetAsync(url, cts.Token).ConfigureAwait(false);
                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new InvalidOperationException("下载失败：" + body);
                return body;
            }
        }

        public static void StopServer()
        {
            try
            {
                if (_server != null && !_server.HasExited) _server.Kill(true);
            }
            catch
            {
                // 关不掉就算了，系统会回收
            }
        }
    }
}
