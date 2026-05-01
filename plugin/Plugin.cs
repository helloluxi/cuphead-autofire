using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace CupheadAutoFire;

[BepInPlugin("com.luxi.cuphead.autofire", "AutoFire", "1.0.0")]
public class Plugin : BaseUnityPlugin
{
    internal static new ManualLogSource Logger;

    void Awake()
    {
        Logger = base.Logger;
        var gb = FireButtonHelper.GetButton;
        var gbd = FireButtonHelper.GetButtonDown;
        LogInfo($"GetButton    : {Fmt(gb)}");
        LogInfo($"GetButtonDown: {Fmt(gbd)}");
        try
        {
            var harmony = new Harmony("com.luxi.cuphead.autofire");
            harmony.PatchAll();
            var patched = new System.Collections.Generic.List<System.Reflection.MethodBase>(
                harmony.GetPatchedMethods());
            LogInfo($"PatchAll OK — {patched.Count} methods patched:");
            foreach (var m in patched)
                LogInfo($"  {m.DeclaringType?.Name}.{m.Name}");
        }
        catch (System.Exception e)
        {
            LogInfo($"PatchAll EXCEPTION: {e}");
        }
    }

    static string Fmt(System.Reflection.MethodInfo m) =>
        ReferenceEquals(m, null) ? "NULL" : $"{m.DeclaringType?.FullName}::{m.Name}";

    internal static void LogInfo(string msg) => Logger.LogInfo(msg);
}
