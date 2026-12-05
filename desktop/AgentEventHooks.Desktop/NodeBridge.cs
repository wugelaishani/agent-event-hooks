using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AgentEventHooks.Desktop
{
    internal static class NodeBridge
    {
        public static string FindProjectRoot()
        {
            var start = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            var current = start;
            for (var i = 0; current != null && i < 12; i++, current = current.Parent)
            {
                var package = Path.Combine(current.FullName, "package.json");
                var bridge = Path.Combine(current.FullName, "desktop", "bridge.mjs");
                var entry = Path.Combine(current.FullName, "index.js");
                if (File.Exists(package) && File.Exists(bridge) && File.Exists(entry))
                    return current.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        public static string Send(string nodeExecutable, string projectRoot, Dictionary<string, object> request)
        {
            var bridgePath = Path.Combine(projectRoot, "desktop", "bridge.mjs");
            if (!File.Exists(bridgePath))
                throw new FileNotFoundException("Node bridge not found.", bridgePath);

            var info = new ProcessStartInfo();
            info.FileName = String.IsNullOrWhiteSpace(nodeExecutable) ? "node" : nodeExecutable.Trim();
            info.Arguments = Quote(bridgePath);
            info.WorkingDirectory = projectRoot;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;

            using (var process = new Process())
            {
                process.StartInfo = info;
                if (!process.Start())
                    throw new InvalidOperationException("Node process did not start.");

                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                process.StandardInput.WriteLine(JsonUtil.Create().Serialize(request));
                process.StandardInput.Close();

                if (!process.WaitForExit(15000))
                {
                    try { process.Kill(); } catch { }
                    throw new TimeoutException("Local Node bridge timed out after 15 seconds.");
                }
                Task.WaitAll(stdout, stderr);

                if (process.ExitCode != 0)
                    throw new InvalidOperationException("Node bridge failed: " + stderr.Result.Trim());
                if (String.IsNullOrWhiteSpace(stdout.Result))
                    throw new InvalidOperationException("Node bridge returned an empty response. " + stderr.Result.Trim());
                return stdout.Result.Trim();
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }
    }
}
