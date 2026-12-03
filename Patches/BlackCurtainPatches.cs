using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>黑幕：一阶段开场缩放暗弹 / 水晶 / 瞬影间隔与基础四维。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl), "Start")]
    internal static class BlackCurtainP1StartPatch
    {
        private static void Postfix(AI_Boss_EvilEarl __instance)
        {
            BlackCurtain.ApplyPhaseOne(__instance);
        }
    }

    /// <summary>黑幕：二阶段开场缩放地裂 / 光柱 / 连射 / 重锤间隔与基础四维。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl_P2), "Start")]
    internal static class BlackCurtainP2StartPatch
    {
        private static void Postfix(AI_Boss_EvilEarl_P2 __instance)
        {
            BlackCurtain.ApplyPhaseTwo(__instance);
        }
    }

    /// <summary>黑幕：三阶段开场缩放魔弹 / 魔爆间隔与基础四维。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl_P3), "Start")]
    internal static class BlackCurtainP3StartPatch
    {
        private static void Postfix(AI_Boss_EvilEarl_P3 __instance)
        {
            BlackCurtain.ApplyPhaseThree(__instance);
        }
    }

    /// <summary>黑幕：一阶段周身魔爆追加圈数。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl), "OnEventEvilExplosion")]
    internal static class BlackCurtainBurstPatch
    {
        private static void Postfix(AI_Boss_EvilEarl __instance, Vector3 __1)
        {
            BlackCurtain.ExtraBurst(__instance, __1);
        }
    }

    /// <summary>黑幕：二阶段震地伤害倍率。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl_P2), "EvtBornQuake")]
    internal static class BlackCurtainQuakePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo mult = AccessTools.PropertyGetter(typeof(BlackCurtain), nameof(BlackCurtain.QuakeDamageMult));
            foreach (CodeInstruction ci in instructions)
            {
                if (ci.opcode == OpCodes.Ldc_R4 && (float)ci.operand == 1.1f)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = mult;
                }
                yield return ci;
            }
        }
    }

    /// <summary>黑幕：二阶段扇形魔爆判定概率。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl_P2), "OnEventBornEvilExplosionAround")]
    internal static class BlackCurtainFanPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo chance = AccessTools.PropertyGetter(typeof(BlackCurtain), nameof(BlackCurtain.FanChance));
            foreach (CodeInstruction ci in instructions)
            {
                if ((ci.opcode == OpCodes.Ldc_I4_S && Convert.ToInt32(ci.operand) == 60)
                    || (ci.opcode == OpCodes.Ldc_I4 && Convert.ToInt32(ci.operand) == 60))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = chance;
                }
                yield return ci;
            }
        }
    }

    /// <summary>黑幕：三阶段每次魔爆的数量区间。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilEarl_P3), "OnEventBornEvilExplosion")]
    internal static class BlackCurtainExplosionCountPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo min = AccessTools.PropertyGetter(typeof(BlackCurtain), nameof(BlackCurtain.ExplosionMin));
            MethodInfo max = AccessTools.PropertyGetter(typeof(BlackCurtain), nameof(BlackCurtain.ExplosionMax));
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (list[i].opcode == OpCodes.Ldc_I4_3 && list[i + 1].opcode == OpCodes.Ldc_I4_5)
                {
                    list[i].opcode = OpCodes.Call;
                    list[i].operand = min;
                    list[i + 1].opcode = OpCodes.Call;
                    list[i + 1].operand = max;
                }
            }
            return list;
        }
    }
}
