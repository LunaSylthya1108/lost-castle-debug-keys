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

    /// <summary>君临：额外推进一阶段各攻击计时，提高出招频率。</summary>
    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateAttack0")]
    internal static class OverlordTickAttack0Patch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack0_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateAttack1")]
    internal static class OverlordTickAttack1Patch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack1_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateAttack2")]
    internal static class OverlordTickAttack2Patch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack2_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateAttack3")]
    internal static class OverlordTickAttack3Patch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack3_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateSkill")]
    internal static class OverlordTickSkillPatch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_skill_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter), "UpdateDashAtk")]
    internal static class OverlordTickDashPatch
    {
        private static void Postfix(AI_Boss_EvilHunter __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_dashAtk_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateAttack0")]
    internal static class OverlordTickP2Attack0Patch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack0_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateAttack1")]
    internal static class OverlordTickP2Attack1Patch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack1_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateAttack2")]
    internal static class OverlordTickP2Attack2Patch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack2_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateAttack3")]
    internal static class OverlordTickP2Attack3Patch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_attack3_timer");
        }
    }

    [HarmonyPatch(typeof(AI_Boss_EvilHunter_P2), "UpdateSkill")]
    internal static class OverlordTickP2SkillPatch
    {
        private static void Postfix(AI_Boss_EvilHunter_P2 __instance)
        {
            Overlord.BoostAttackTimer(__instance, "cast_skill_timer");
        }
    }

    /// <summary>君临：弓箭手射出的箭全部按穿刺箭处理，命中后继续飞行。</summary>
    [HarmonyPatch(typeof(Anim_NormalArrow), "attackCollided")]
    internal static class OverlordPiercingArrowPatch
    {
        private static bool Prefix(Anim_NormalArrow __instance)
        {
            return !Overlord.ArrowPierces(__instance);
        }
    }

    /// <summary>君临：落箭同样按穿刺处理。</summary>
    [HarmonyPatch(typeof(Anim_FallDownArrow), "attackCollided")]
    internal static class OverlordPiercingFallArrowPatch
    {
        private static bool Prefix(Anim_FallDownArrow __instance)
        {
            return !Overlord.ArrowPierces(__instance);
        }
    }

    /// <summary>君临：二阶段开场 15 秒无敌。</summary>
    [HarmonyPatch(typeof(Creature), "BeAttacked", new Type[] { typeof(AttackInfo), typeof(float), typeof(bool) })]
    internal static class OverlordPhaseGuardPatch
    {
        private static bool Prefix(Creature __instance)
        {
            return !Overlord.IsInvincible(__instance);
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
