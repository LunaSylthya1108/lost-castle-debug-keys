using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>君临：P1 开战时缩放技能间隔。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "Start")]
    internal static class OverlordHunterStartPatch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.ApplyPhaseOne(__instance);
        }
    }

    /// <summary>君临：P2 开战时缩放技能间隔与贴身爆炸间隔。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "Start")]
    internal static class OverlordHunterP2StartPatch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.ApplyPhaseTwo(__instance);
        }
    }

    /// <summary>君临：箭雨支数与落点半径。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "OnEventCastArrowFall")]
    internal static class OverlordArrowRainPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo count = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.ArrowCount));
            MethodInfo radius = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.ArrowRadius));
            foreach (CodeInstruction ci in instructions)
            {
                if (ci.opcode == OpCodes.Ldc_I4_S && Convert.ToInt32(ci.operand) == 30)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = count;
                }
                else if (ci.opcode == OpCodes.Ldc_R4 && (float)ci.operand == 2.5f)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = radius;
                }
                yield return ci;
            }
        }
    }

    /// <summary>君临：换武器所需的 attack3 次数。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "EvtChangeClass")]
    internal static class OverlordClassChangePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo steps = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.ClassChangeSteps));
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (list[i].opcode == OpCodes.Ldc_I4_2
                    && (list[i + 1].opcode == OpCodes.Blt || list[i + 1].opcode == OpCodes.Blt_S))
                {
                    list[i].opcode = OpCodes.Call;
                    list[i].operand = steps;
                }
            }
            return list;
        }
    }

    /// <summary>君临：突进触发距离。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateDashAtk")]
    internal static class OverlordDashRangePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo range25 = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.DashRange25));
            MethodInfo range2 = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.DashRange2));
            MethodInfo range3 = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.DashRange3));
            for (int i = 0; i < list.Count - 1; i++)
            {
                CodeInstruction ci = list[i];
                if (ci.opcode != OpCodes.Ldc_R4)
                {
                    continue;
                }
                OpCode next = list[i + 1].opcode;
                if (next != OpCodes.Bge_Un && next != OpCodes.Bge_Un_S)
                {
                    continue;
                }
                float value = (float)ci.operand;
                if (value == 2.5f)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = range25;
                }
                else if (value == 2f)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = range2;
                }
                else if (value == 3f)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = range3;
                }
            }
            return list;
        }
    }

    /// <summary>君临：P2 贴身爆炸落点偏移。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateNearbyExplosion")]
    internal static class OverlordNearbyExplosionPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo offset = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.NearbyOffset));
            MethodInfo neg = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.NearbyOffsetNeg));
            foreach (CodeInstruction ci in instructions)
            {
                if (ci.opcode == OpCodes.Ldc_R4)
                {
                    float value = (float)ci.operand;
                    if (value == -3f)
                    {
                        ci.opcode = OpCodes.Call;
                        ci.operand = neg;
                    }
                    else if (value == 3f)
                    {
                        ci.opcode = OpCodes.Call;
                        ci.operand = offset;
                    }
                }
                yield return ci;
            }
        }
    }

    /// <summary>君临：P2 每波水晶弹数量。</summary>
    [HarmonyPatch]
    internal static class OverlordBulletCountPatch
    {
        private static MethodBase TargetMethod()
        {
            foreach (Type type in typeof(AI_Boss_EvilHunter_P2).GetNestedTypes(BindingFlags.NonPublic))
            {
                if (type.Name.Contains("BulletCastProcess"))
                {
                    return AccessTools.Method(type, "MoveNext");
                }
            }
            return null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo limit = AccessTools.PropertyGetter(typeof(Overlord), nameof(Overlord.BulletsPerWave));
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (list[i].opcode == OpCodes.Ldc_I4_8
                    && (list[i + 1].opcode == OpCodes.Blt || list[i + 1].opcode == OpCodes.Blt_S))
                {
                    list[i].opcode = OpCodes.Call;
                    list[i].operand = limit;
                }
            }
            return list;
        }
    }

    /// <summary>君临：P1 伤害硬度。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "EvtSetDamageInfoHardValue")]
    internal static class OverlordHardValuePatch
    {
        private static void Prefix(ref int __0)
        {
            __0 = Overlord.ScaleHardValue(__0);
        }
    }

    /// <summary>君临：P2 伤害硬度。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "EvtSetDamageHardValue")]
    internal static class OverlordHardValueP2Patch
    {
        private static void Prefix(ref int __0)
        {
            __0 = Overlord.ScaleHardValue(__0);
        }
    }
}
