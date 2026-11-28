using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CodexWallpaper
{
    internal static class CodexAppearance
    {
        internal static bool SetDarkMode(string executable)
        {
            var start = new ProcessStartInfo(executable, "app-server --stdio")
            {
                WorkingDirectory = Path.GetDirectoryName(executable), UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (Process server = Process.Start(start))
            {
                if (server == null)
                    throw new IOException("无法启动 Codex 配置服务。");
                var deadline = Stopwatch.StartNew();
                server.BeginErrorReadLine();
                try
                {
                    var serializer = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
                    Send(server, "{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"codex-wallpaper\",\"version\":\"" + AppInfo.Version + "\"}}}");
                    Receive(server, serializer, deadline, 1);
                    Send(server, "{\"method\":\"initialized\"}");

                    if (ReadMode(server, serializer, deadline, 2) == "dark")
                        return false;

                    Send(server, "{\"id\":3,\"method\":\"config/value/write\",\"params\":{\"keyPath\":\"desktop.appearanceTheme\",\"value\":\"dark\",\"mergeStrategy\":\"replace\"}}");
                    Receive(server, serializer, deadline, 3);
                    if (ReadMode(server, serializer, deadline, 4) != "dark")
                        throw new IOException("Codex 的有效颜色模式没有变为深色。");
                    return true;
                }
                finally
                {
                    server.StandardInput.Close();
                    if (!server.WaitForExit(500))
                    {
                        try { server.Kill(); }
                        catch (InvalidOperationException) { }
                    }
                }
            }
        }

        private static void Send(Process server, string request)
        {
            server.StandardInput.WriteLine(request);
            server.StandardInput.Flush();
        }

        private static Dictionary<string, object> Receive(Process server, JavaScriptSerializer serializer, Stopwatch deadline, int id)
        {
            const int timeoutMilliseconds = 8000;
            while (deadline.ElapsedMilliseconds < timeoutMilliseconds)
            {
                var next = server.StandardOutput.ReadLineAsync();
                if (!next.Wait(Math.Max(0, timeoutMilliseconds - (int)deadline.ElapsedMilliseconds)))
                    break;
                if (next.Result == null)
                    throw new IOException("Codex 配置服务提前退出。");

                var response = serializer.Deserialize<Dictionary<string, object>>(next.Result);
                object responseId, result;
                if (response == null || !response.TryGetValue("id", out responseId) || !Object.Equals(responseId, id))
                    continue;
                if (response.TryGetValue("result", out result) && result is Dictionary<string, object>)
                    return (Dictionary<string, object>)result;
                throw new IOException("Codex 未接受颜色模式设置。");
            }
            throw new TimeoutException("连接 Codex 配置服务超时。");
        }

        private static string ReadMode(Process server, JavaScriptSerializer serializer, Stopwatch deadline, int id)
        {
            Send(server, "{\"id\":" + id + ",\"method\":\"config/read\",\"params\":{}}");
            Dictionary<string, object> result = Receive(server, serializer, deadline, id);
            object configValue, desktopValue, theme;
            if (result.TryGetValue("config", out configValue) && configValue is Dictionary<string, object> &&
                ((Dictionary<string, object>)configValue).TryGetValue("desktop", out desktopValue) && desktopValue is Dictionary<string, object> &&
                ((Dictionary<string, object>)desktopValue).TryGetValue("appearanceTheme", out theme))
                return theme as string;
            return null;
        }
    }
}
