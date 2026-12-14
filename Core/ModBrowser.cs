using System;
using System.Collections.Generic;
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

        /// <summary>访问本机接口用：必须短超时，绝不能把界面卡住。</summary>
        private static readonly HttpClient Local = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };

        private static Process _server;
        private static Task _starting;
        private static string _python;
        private static string _lastError;
        private static readonly object _pyLock = new object();
        private static bool _pyChecked;
        private static bool _pyOk;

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

        /// <summary>
        /// 找一个能用的 python（python / py -3 / python3）。
        /// 注意：这里绝对不能同步读进程输出——Windows 上 `python` 可能只是应用商店的
        /// 占位程序（python.exe 别名），它不退出、也不输出，同步 ReadToEnd 会把界面永久卡死。
        /// 所以：异步读 + 硬超时 + 超时就杀进程。
        /// </summary>
        private static string FindPython()
        {
            lock (_pyLock)
            {
                if (_pyChecked) return _python;
                _pyChecked = true;
                _python = null;
                _pyOk = false;

                var candidates = new[]
                {
                    new[] { "python", "-V" },
                    new[] { "py", "-3", "-V" },
                    new[] { "python3", "-V" },
                };
                foreach (var c in candidates)
                {
                    Process p = null;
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

                        p = Process.Start(psi);
                        if (p == null) continue;

                        var readOut = p.StandardOutput.ReadToEndAsync();
                        var readErr = p.StandardError.ReadToEndAsync();

                        if (!p.WaitForExit(3000))
                        {
                            // 商店占位程序 / 卡住的解释器，直接杀掉，别等了
                            try { p.Kill(true); } catch { }
                            continue;
                        }

                        string outp;
                        try { outp = (readOut.Wait(800) ? readOut.Result : "") + (readErr.Wait(800) ? readErr.Result : ""); }
                        catch { outp = ""; }

                        if (p.ExitCode == 0 && outp.IndexOf("Python 3", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _python = c[0] + (c.Length > 2 ? "|" + c[1] : "");
                            _pyOk = true;
                            return _python;
                        }
                    }
                    catch
                    {
                        // 这个候选没有，试下一个
                    }
                    finally
                    {
                        try { if (p != null) p.Dispose(); } catch { }
                    }
                }
                return null;
            }
        }

        /// <summary>本机有没有 Python 3。读的是缓存结果，永远不会阻塞界面线程。</summary>
        public static bool HasPython => _pyOk;

        /// <summary>在后台线程探测 Python（第一次可能花几秒），用于界面异步刷新。</summary>
        public static async Task<bool> HasPythonAsync()
        {
            if (_pyOk) return true;
            return await Task.Run(() => FindPython() != null).ConfigureAwait(false);
        }

        /// <summary>用户装完 Python 后点「重新检测」时清缓存。</summary>
        public static void ResetPythonCache()
        {
            lock (_pyLock)
            {
                _pyChecked = false;
                _python = null;
                _pyOk = false;
            }
        }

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

        private static async Task<bool> IsUpAsync()
        {
            try
            {
                string body = await Local.GetStringAsync(BaseUrl + "/").ConfigureAwait(false);
                return body != null && body.Contains("banana_mods");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>确保本地接口在跑；返回 false 时看 LastError。全程异步，不碰界面线程。</summary>
        public static async Task<bool> EnsureAsync()
        {
            if (_pyOk == false && _pyChecked == false)
            {
                // 还没探测过就先探测，省得下面白等 20 秒
                await HasPythonAsync().ConfigureAwait(false);
            }

            if (await IsUpAsync().ConfigureAwait(false)) return true;

            Task starting;
            lock (_pyLock)
            {
                if (_starting == null || _starting.IsCompleted)
                    _starting = Task.Run(() => Start());
                starting = _starting;
            }
            try { await starting.ConfigureAwait(false); } catch { }

            return await IsUpAsync().ConfigureAwait(false);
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
                _lastError = "没有找到 Python 3。点上面的「下载并安装 Python」装上（勾选 Add to PATH），装完点「重新检测」再回来。";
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
                    if (IsUpAsync().GetAwaiter().GetResult()) return;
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

        /// <summary>香蕉网搜索结果（给「更新」按钮查最新版本用）。</summary>
        public class ModSearchHit
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string Version { get; set; }
            public string Url { get; set; }
            public string Game { get; set; }
        }

        public static async Task<List<ModSearchHit>> SearchAsync(string keyword)
        {
            var list = new List<ModSearchHit>();
            if (string.IsNullOrWhiteSpace(keyword)) return list;
            try
            {
                string json = await GetJsonAsync("/api/search?q=" + Uri.EscapeDataString(keyword) + "&detail=1")
                    .ConfigureAwait(false);
                using (var doc = System.Text.Json.JsonDocument.Parse(json))
                {
                    System.Text.Json.JsonElement items;
                    if (!doc.RootElement.TryGetProperty("items", out items) ||
                        items.ValueKind != System.Text.Json.JsonValueKind.Array)
                        return list;

                    foreach (var it in items.EnumerateArray())
                    {
                        var hit = new ModSearchHit();
                        System.Text.Json.JsonElement v;
                        if (it.TryGetProperty("id", out v) && v.ValueKind == System.Text.Json.JsonValueKind.Number)
                            hit.Id = v.GetInt32();
                        if (it.TryGetProperty("name", out v) && v.ValueKind == System.Text.Json.JsonValueKind.String)
                            hit.Name = v.GetString();
                        if (it.TryGetProperty("version", out v) && v.ValueKind == System.Text.Json.JsonValueKind.String)
                            hit.Version = v.GetString();
                        if (it.TryGetProperty("url", out v) && v.ValueKind == System.Text.Json.JsonValueKind.String)
                            hit.Url = v.GetString();
                        if (it.TryGetProperty("game", out v) && v.ValueKind == System.Text.Json.JsonValueKind.String)
                            hit.Game = v.GetString();
                        if (hit.Id > 0) list.Add(hit);
                    }
                }
            }
            catch
            {
                // 接口没起来 / 香蕉网抽风，上层退回浏览器搜索
            }
            return list;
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
