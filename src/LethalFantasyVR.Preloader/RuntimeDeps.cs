using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace LethalFantasyVR.Preloader
{
    /// <summary>
    /// BepInEx 5 preloader patcher. Patches nothing: it only copies the native OpenXR files
    /// (UnityOpenXR.dll, openxr_loader.dll and the subsystem manifest) into the game's Data folder,
    /// where Unity looks for them while starting up. Runs before the engine registers XR subsystems.
    /// </summary>
    public static class RuntimeDeps
    {
        public static IEnumerable<string> TargetDLLs => Array.Empty<string>();
        public static void Patch(AssemblyDefinition assembly) { }

        static readonly ManualLogSource Log = Logger.CreateLogSource("LFVR.Preloader");

        public static void Initialize()
        {
            try
            {
                // The plugin folder name may differ (VirtualReality, mod managers): find it by LFVR.dll.
                string src = Path.Combine(Paths.PluginPath, "VirtualReality", "RuntimeDeps");
                if (!Directory.Exists(src))
                    foreach (string dll in Directory.GetFiles(Paths.PluginPath, "LFVR.dll", SearchOption.AllDirectories))
                    {
                        string c = Path.Combine(Path.GetDirectoryName(dll), "RuntimeDeps");
                        if (Directory.Exists(c)) { src = c; break; }
                    }
                string data = Path.Combine(Paths.GameRootPath, Path.GetFileNameWithoutExtension(Paths.ExecutablePath) + "_Data");
                if (!Directory.Exists(src)) { Log.LogWarning("RuntimeDeps folder missing: " + src); return; }

                int copied = 0;
                foreach (string file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(src.Length + 1);
                    string dst = Path.Combine(data, rel);
                    var fi = new FileInfo(file);
                    var fo = new FileInfo(dst);
                    if (fo.Exists && fo.Length == fi.Length && fo.LastWriteTimeUtc >= fi.LastWriteTimeUtc) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(file, dst, true);
                    copied++;
                }
                Log.LogInfo(copied == 0 ? "OpenXR runtime files up to date." : $"Copied {copied} OpenXR runtime file(s) into {data}.");
            }
            catch (Exception e)
            {
                Log.LogError("Copying OpenXR runtime files failed: " + e);
            }
        }
    }
}
