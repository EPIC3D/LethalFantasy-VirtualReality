using System;
using System.Reflection;

namespace LethalFantasyVR
{
    /// Soft link to the LethalFantasy Gamepad mod (LFGamepad.dll), if installed: no reference, reflection only.
    internal static class PadInfo
    {
        static bool looked;
        static FieldInfo connected, kind;

        internal static bool Connected(out bool xbox)
        {
            xbox = false;
            if (!looked)
            {
                looked = true;
                Type t = null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    if (a.GetName().Name == "LFGamepad") { t = a.GetType("LethalFantasyGamepad.Pad"); break; }
                connected = t?.GetField("Connected", BindingFlags.Public | BindingFlags.Static);
                kind = t?.GetField("Kind", BindingFlags.Public | BindingFlags.Static);
                if (t != null) Plugin.Log.LogInfo("LethalFantasy Gamepad found: menu button help enabled.");
            }
            if (connected == null || !(bool)connected.GetValue(null)) return false;
            xbox = (kind?.GetValue(null) as string) == "XInput";
            return true;
        }
    }
}
