using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    [HarmonyPatch(typeof(AI_Boss_DeathSpirit), "Start")]
    internal static class NecromancerPhaseOneStartPatch
    {
        private static void Postfix(AI_Boss_DeathSpirit __instance)
        {
            __instance.StartCoroutine(Necromancer.ApplyPhaseOneNextFrame(__instance));
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathSpiritFinal_MainBody), "Start")]
    internal static class NecromancerPhaseTwoStartPatch
    {
        private static void Postfix(AI_Boss_DeathSpiritFinal_MainBody __instance)
        {
            __instance.StartCoroutine(Necromancer.ApplyPhaseTwoNextFrame(__instance));
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathSpirit), "Update")]
    internal static class NecromancerPhaseOneUpdatePatch
    {
        private static void Postfix(AI_Boss_DeathSpirit __instance)
        {
            Necromancer.BoostPhaseOneTimers(__instance);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathSpiritFinal_MainBody), "Update")]
    internal static class NecromancerPhaseTwoUpdatePatch
    {
        private static void Postfix(AI_Boss_DeathSpiritFinal_MainBody __instance)
        {
            Necromancer.BoostPhaseTwoTimers(__instance);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathSpirit), "EvtBornEvilGate")]
    internal static class NecromancerEvilGatePatch
    {
        private static void Postfix(AI_Boss_DeathSpirit __instance)
        {
            Necromancer.RepeatEvilGate(__instance);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathSpirit), "EvtBornLightning")]
    internal static class NecromancerLightningPatch
    {
        private static void Postfix(AI_Boss_DeathSpirit __instance)
        {
            Necromancer.RepeatLightning(__instance);
        }
    }

    /// <summary>魂首均为独立 MonoBehaviour；只补丁具体类型的 Start，避免基类与派生重复执行。</summary>
    [HarmonyPatch]
    internal static class NecromancerHeadStartPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return HeadMethods("Start");
        }

        private static void Postfix(AI_Boss_DeathSpiritFinal_Head_Base __instance)
        {
            __instance.StartCoroutine(Necromancer.ApplyHeadNextFrame(__instance));
        }

        internal static IEnumerable<MethodBase> HeadMethods(string name)
        {
            Type[] types = typeof(AI_Boss_DeathSpiritFinal_Head_Base).Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (type == typeof(AI_Boss_DeathSpiritFinal_Head_Base)
                    || !typeof(AI_Boss_DeathSpiritFinal_Head_Base).IsAssignableFrom(type))
                {
                    continue;
                }
                MethodInfo method = type.GetMethod(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                    null, Type.EmptyTypes, null);
                if (method != null && !method.IsAbstract)
                {
                    yield return method;
                }
            }
        }
    }

    [HarmonyPatch]
    internal static class NecromancerHeadUpdatePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return NecromancerHeadStartPatch.HeadMethods("Update");
        }

        private static void Postfix(AI_Boss_DeathSpiritFinal_Head_Base __instance)
        {
            Necromancer.BoostHeadTimer(__instance);
        }
    }

    /// <summary>游魂杀阵：提高本体允许同时出手的魂首数量。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathSpiritFinal_MainBody), "UpdateAttackJob")]
    internal static class NecromancerHeadConcurrencyPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo scale = AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScaleHeadAttackLimit));
            for (int i = 0; i < list.Count; i++)
            {
                yield return list[i];
                if (i + 1 < list.Count
                    && (list[i].opcode == OpCodes.Ldc_I4_4 || list[i].opcode == OpCodes.Ldc_I4_5)
                    && list[i + 1].opcode == OpCodes.Stloc_0)
                {
                    yield return new CodeInstruction(OpCodes.Call, scale);
                }
            }
        }
    }
}
