using HarmonyLib;
using Rewired;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace CupheadAutoFire;

// ── Shared helpers ────────────────────────────────────────────────────────────

static class FireButtonHelper
{
    internal static readonly MethodInfo GetButton =
        AccessTools.Method(typeof(Player), "GetButton", new[] { typeof(int) });
    internal static readonly MethodInfo GetButtonDown =
        AccessTools.Method(typeof(Player), "GetButtonDown", new[] { typeof(int) });

    internal static List<CodeInstruction> NegateFireButton(
        IEnumerable<CodeInstruction> instructions, int skipCount = 0)
    {
        int negated = 0;
        var result = new List<CodeInstruction>();
        var list = new List<CodeInstruction>(instructions);
        for (int i = 0; i < list.Count; i++)
        {
            result.Add(list[i]);
            if (i > 0
                && list[i - 1].opcode == OpCodes.Ldc_I4_3
                && (list[i].Calls(GetButton) || list[i].Calls(GetButtonDown)))
            {
                if (skipCount > 0)
                    skipCount--;
                else
                {
                    negated++;
                    result.Add(new CodeInstruction(OpCodes.Ldc_I4_0));
                    result.Add(new CodeInstruction(OpCodes.Ceq));
                }
            }
        }
        Plugin.LogInfo($"  NegateFireButton: {negated} negation(s) inserted");
        return result;
    }
}

// ── Patch 1: common transpiler — negate all GetButton/GetButtonDown(3) ──

[HarmonyPatch]
static class CommonFireButtonPatch
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        var methods = new List<MethodBase>();
        // Level
        methods.Add(AccessTools.Method(typeof(LevelPlayerWeaponManager), "SwitchWeapon"));
        // Plane — regular methods (CheckBasic handled separately by Prefix)
        methods.Add(AccessTools.Method(typeof(PlanePlayerWeaponManager), "OnLevelStart"));
        methods.Add(AccessTools.Method(typeof(PlanePlayerWeaponManager), "SwitchToWeapon"));
        methods.Add(AccessTools.Method(typeof(PlanePlayerWeaponManager), "CheckEx"));
        methods.Add(AccessTools.Method(typeof(PlanePlayerWeaponManager), "CancelEX"));
        methods.Add(AccessTools.Method(typeof(PlanePlayerWeaponManager), "SwitchWeapon"));
        // Plane — coroutine state machines
        foreach (var t in typeof(PlanePlayerWeaponManager).GetNestedTypes(
            BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (t.Name.StartsWith("<ex_cr>") || t.Name.StartsWith("<super_cr>"))
            {
                var m = AccessTools.Method(t, "MoveNext");
                if (!ReferenceEquals(m, null))
                    methods.Add(m);
            }
        }
        return methods;
    }

    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        Plugin.LogInfo($"CommonFireButtonPatch on {original.DeclaringType?.Name}.{original.Name}");
        return FireButtonHelper.NegateFireButton(instructions);
    }
}

// ── Patch 2: HandleWeaponFiring ──

[HarmonyPatch(typeof(LevelPlayerWeaponManager), "HandleWeaponFiring")]
static class HandleWeaponFiringPatch
{
    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        Plugin.LogInfo("HandleWeaponFiringPatch transpiler running");
        return FireButtonHelper.NegateFireButton(instructions, skipCount: 1);
    }
}

// ── Patch 3: OnRevive ──

[HarmonyPatch(typeof(PlanePlayerWeaponManager), "OnRevive")]
static class OnRevivePatch
{
    [HarmonyPostfix]
    static void Postfix(PlanePlayerWeaponManager __instance)
    {
        __instance.IsShooting = true;
    }
}

// ── Patch 4: CheckBasic — direct Prefix replacement (matches reference mod) ──

[HarmonyPatch(typeof(PlanePlayerWeaponManager), "CheckBasic")]
static class CheckBasicPatch
{
    static readonly AccessTools.FieldRef<PlanePlayerWeaponManager, Weapon> _currentWeapon =
        AccessTools.FieldRefAccess<PlanePlayerWeaponManager, Weapon>("currentWeapon");
    static readonly AccessTools.FieldRef<PlanePlayerWeaponManager, Weapon> _unshrunkWeapon =
        AccessTools.FieldRefAccess<PlanePlayerWeaponManager, Weapon>("unshrunkWeapon");
    static readonly MethodInfo _startBasic =
        AccessTools.Method(typeof(PlanePlayerWeaponManager), "StartBasic");
    static readonly MethodInfo _endBasic =
        AccessTools.Method(typeof(PlanePlayerWeaponManager), "EndBasic");
    static readonly MethodInfo _switchWeapon =
        AccessTools.Method(typeof(PlanePlayerWeaponManager), "SwitchWeapon", new[] { typeof(Weapon) });

    [HarmonyPrefix]
    static bool Prefix(PlanePlayerWeaponManager __instance)
    {
        var actions = __instance.player.input.actions;
        var stats = __instance.player.stats;

        if (stats.Loadout.charm == Charm.charm_EX)
            return false;

        if ((!actions.GetButtonDown(3)
                || (actions.GetButtonTimePressed(3) > 0f && !__instance.IsShooting))
            && stats.StoneTime <= 0f
            && !actions.GetButton(3))
        {
            if (stats.Loadout.charm == Charm.charm_curse
                && stats.CurseCharmLevel >= 0 && !__instance.player.Shrunk)
            {
                int[] ids = WeaponProperties.CharmCurse.availableShmupWeaponIDs;
                int num;
                for (num = (int)_currentWeapon(__instance);
                     num == (int)_currentWeapon(__instance);
                     num = ids[Random.Range(0, ids.Length)]) { }
                _switchWeapon.Invoke(__instance, new object[] { (Weapon)num });
            }
            else
            {
                _startBasic.Invoke(__instance, null);
            }
        }
        else if (actions.GetButtonUp(3)
                 || (__instance.IsShooting && stats.StoneTime > 0f))
        {
            _endBasic.Invoke(__instance, null);
        }
        else if (actions.GetButton(3) && __instance.IsShooting)
        {
            _endBasic.Invoke(__instance, null);
        }
        else if ((!__instance.player.Shrunk && _unshrunkWeapon(__instance) != Weapon.None)
                 || (__instance.IsShooting && __instance.player.Shrunk
                     && _currentWeapon(__instance) != Weapon.plane_weapon_peashot))
        {
            _endBasic.Invoke(__instance, null);
            if (!actions.GetButton(3))
                _startBasic.Invoke(__instance, null);
        }

        return false;
    }
}
