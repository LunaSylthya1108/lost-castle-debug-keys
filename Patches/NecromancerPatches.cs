using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;

namespace LostCastleDebug
{
    [HarmonyPatch(typeof(AI_Boss_DeathLord_II), "Start")]
    internal static class NecromancerPhaseOneStartPatch
    {
        private static void Postfix(AI_Boss_DeathLord_II __instance)
        {
            __instance.StartCoroutine(Necromancer.ApplyPhaseOneNextFrame(__instance));
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_P2), "Start")]
    internal static class NecromancerPhaseTwoStartPatch
    {
        private static void Postfix(AI_Boss_DeathLord_II_P2 __instance)
        {
            __instance.StartCoroutine(Necromancer.ApplyPhaseTwoNextFrame(__instance));
        }
    }

    /// <summary>亡者狂热：两阶段必定执行的真实攻击计时推进。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathLord_II), "Update")]
    internal static class NecromancerPhaseOneUpdatePatch
    {
        private static void Postfix(AI_Boss_DeathLord_II __instance)
        {
            Necromancer.BoostAttackTimer(__instance, "heavyAtk_timer");
            Necromancer.BoostAttackTimer(__instance, "reaphookThrow_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_P2), "Update")]
    internal static class NecromancerPhaseTwoUpdatePatch
    {
        private static void Postfix(AI_Boss_DeathLord_II_P2 __instance)
        {
            Necromancer.BoostAttackTimer(__instance, "biteAtk_timer");
        }
    }

    /// <summary>亡者狂热：一阶段重击与投镰计时。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathLord_II), "UpdateHeavyAttack")]
    internal static class NecromancerHeavyAttackPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return NecromancerThresholds.Scale(instructions,
                AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScalePursuitRange)), 3f, 0.8f, 4f);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II), "UpdateReaphookThrow")]
    internal static class NecromancerReaphookAttackPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return NecromancerThresholds.Scale(instructions,
                AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScalePursuitRange)), 4f, 1.5f, 7f);
        }
    }

    /// <summary>亡者狂热：二阶段追咬计时。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_P2), "UpdateAtkBite")]
    internal static class NecromancerBiteAttackPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return NecromancerThresholds.Scale(instructions,
                AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScalePursuitRange)), 2.1f, 0.8f, 4f);
        }
    }

    /// <summary>魂镰轮回与万魂镰阵：只增强隐藏关本次投出的原生双镰。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathLord_II), "OnEventBornReaphook")]
    internal static class NecromancerReaphookSpawnPatch
    {
        private static void Prefix(out HashSet<int> __state)
        {
            __state = Necromancer.CaptureReaphooks();
        }

        private static void Postfix(HashSet<int> __state)
        {
            Necromancer.EnhanceReaphooks(__state);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_OffHand), "Start")]
    internal static class NecromancerOffHandStartPatch
    {
        private static void Postfix(AI_Boss_DeathLord_II_OffHand __instance)
        {
            Necromancer.ApplyOffHand(__instance);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_OffHand), "attack")]
    internal static class NecromancerOffHandAttackPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return NecromancerThresholds.Scale(instructions,
                AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScaleOffHandRange)), 2f, 0.4f);
        }
    }

    [HarmonyPatch(typeof(AI_Boss_DeathLord_II_OffHand), "Update")]
    internal static class NecromancerOffHandDashPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo scale = AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScaleOffHandDashSpeed));
            for (int i = 0; i < list.Count; i++)
            {
                yield return list[i];
                if (list[i].opcode == OpCodes.Ldc_R4 && (float)list[i].operand == 4f
                    && i + 1 < list.Count && list[i + 1].opcode == OpCodes.Mul)
                {
                    yield return new CodeInstruction(OpCodes.Call, scale);
                }
            }
        }
    }

    /// <summary>仅缩放距离比较常量，保留同名数值在动画与计时公式中的原生含义。</summary>
    internal static class NecromancerThresholds
    {
        internal static IEnumerable<CodeInstruction> Scale(IEnumerable<CodeInstruction> instructions,
            MethodInfo scale, params float[] targets)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction instruction = list[i];
                yield return instruction;
                if (instruction.opcode != OpCodes.Ldc_R4
                    || Array.IndexOf(targets, (float)instruction.operand) < 0 || i + 1 >= list.Count)
                {
                    continue;
                }
                OpCode next = list[i + 1].opcode;
                if (next == OpCodes.Bge_Un || next == OpCodes.Bge_Un_S)
                {
                    yield return new CodeInstruction(OpCodes.Call, scale);
                }
            }
        }
    }
}
