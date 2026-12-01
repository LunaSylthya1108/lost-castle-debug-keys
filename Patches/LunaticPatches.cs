using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>炼狱模式：怪物初始化属性时强化 HP 与速度。</summary>
    [HarmonyPatch(typeof(Monster), "initPropertiesInspector")]
    internal static class LunaticMonsterStatsPatch
    {
        private static void Postfix(Monster __instance)
        {
            LunaticMode.ScaleMonster(__instance);
        }
    }

    /// <summary>炼狱模式：受击时按阵营缩放伤害。</summary>
    [HarmonyPatch(typeof(Creature), "BeAttacked", new Type[] { typeof(AttackInfo), typeof(float), typeof(bool) })]
    internal static class LunaticDamagePatch
    {
        private static void Prefix(Creature __instance, AttackInfo __0)
        {
            LunaticMode.ScaleDamage(__instance, __0);
        }
    }

    /// <summary>自爆合约：怪物死亡时对周围英雄造成范围伤害。</summary>
    [HarmonyPatch(typeof(Monster), "die")]
    internal static class LunaticMonsterDiePatch
    {
        private static void Postfix(Monster __instance)
        {
            LunaticMode.OnMonsterDied(__instance);
        }
    }

    /// <summary>炼狱保底：原生清房结算后发放黄金宝箱与随机被动。</summary>
    [HarmonyPatch(typeof(GameStage), "MasterConfirmStageClear")]
    internal static class LunaticRoomRewardPatch
    {
        private static void Postfix(GameStage __instance)
        {
            LunaticMode.OnRoomClear(__instance);
        }
    }

    /// <summary>资源枯竭合约：按概率抑制敌人金币掉落。</summary>
    [HarmonyPatch(typeof(CoinDropSys), "EnemyKilled")]
    internal static class LunaticCoinDropPatch
    {
        private static bool Prefix(ref Coin __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = null;
                return false;
            }
            return true;
        }
    }

    /// <summary>资源枯竭合约：按概率抑制破坏物金币掉落。</summary>
    [HarmonyPatch(typeof(CoinDropSys), "EntityBreak")]
    internal static class LunaticCoinBreakPatch
    {
        private static bool Prefix(ref Coin __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = null;
                return false;
            }
            return true;
        }
    }

    /// <summary>资源枯竭合约：按概率抑制装备掉落。</summary>
    [HarmonyPatch(typeof(EquipmentDropSys), "isDropEquip")]
    internal static class LunaticEquipDropPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>技力迟滞合约：降低玩家当前武器技能的充能速度。</summary>
    [HarmonyPatch(typeof(ActionInfo), "UpdateCoolingTime")]
    internal static class LunaticWeaponCooldownPatch
    {
        private static void Prefix(ActionInfo __instance, ref float __0)
        {
            if (!LunaticMode.Enabled || LunaticMode.CooldownLevel <= 0)
            {
                return;
            }
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null)
            {
                return;
            }
            for (int i = 0; i < dd.heros.Count; i++)
            {
                HeroBase hero = dd.heros[i];
                if (hero != null && hero.Skill == __instance)
                {
                    __0 /= LunaticMode.FinalWeaponCooldownMult;
                    return;
                }
            }
        }
    }

    /// <summary>医疗管制合约：按比例降低正向生命恢复。</summary>
    [HarmonyPatch(typeof(Hero), "RecoverHp")]
    internal static class LunaticMedicalPatch
    {
        private static void Prefix(ref int hp)
        {
            if (hp > 0 && LunaticMode.Enabled && LunaticMode.MedicalLevel > 0)
            {
                hp = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(hp * LunaticMode.FinalHealingMult));
            }
        }
    }

    /// <summary>斗争本能：在普通敌人 AI 初始化完成后缩短攻击与技能间隔。</summary>
    [HarmonyPatch(typeof(MonsterAI), "Start")]
    internal static class LunaticAggressionPatch
    {
        private static void Postfix(MonsterAI __instance)
        {
            if (LunaticMode.Enabled && LunaticMode.AggressionLevel > 0)
            {
                __instance.StartCoroutine(LunaticMode.ApplyAggressionNextFrame(__instance));
            }
            if (LunaticMode.Enabled && LunaticMode.NightmareVariantLevel > 0)
            {
                // 等派生 AI 的 Start 也结束后再判断 isCanSoulErosive；与原生入口通过实例 ID 去重。
                __instance.StartCoroutine(LunaticMode.ForceNightmareVariant(__instance));
            }
        }
    }

    /// <summary>斗争本能：缩减各 Boss 的原生攻击/技能冷却字段。</summary>
    [HarmonyPatch(typeof(BossAI), "Start")]
    internal static class LunaticBossAggressionPatch
    {
        private static void Postfix(BossAI __instance)
        {
            if (LunaticMode.Enabled && LunaticMode.AggressionLevel > 0)
            {
                __instance.StartCoroutine(LunaticMode.ApplyBossAggressionNextFrame(__instance));
            }
        }
    }

    /// <summary>噩梦侵蚀：保留原生变体外观、属性与额外招式，强制通过变体判定。</summary>
    [HarmonyPatch(typeof(MonsterAI), "DelayWaitSyncSeed")]
    internal static class LunaticNightmareVariantPatch
    {
        private static bool Prefix(MonsterAI __instance, ref IEnumerator __result)
        {
            if (!LunaticMode.Enabled || LunaticMode.NightmareVariantLevel <= 0
                || !__instance.isCanSoulErosive)
            {
                return true;
            }
            __result = LunaticMode.ForceNightmareVariant(__instance);
            return false;
        }
    }

    /// <summary>Boss 攻击决策中的目标距离按合约倍率折算，从而允许更远施法。</summary>
    [HarmonyPatch]
    internal static class LunaticBossSkillRangePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] types = typeof(BossAI).Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (type == typeof(BossAI) || !typeof(BossAI).IsAssignableFrom(type))
                {
                    continue;
                }
                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int j = 0; j < methods.Length; j++)
                {
                    MethodInfo method = methods[j];
                    if (!method.ContainsGenericParameters && method.GetMethodBody() != null
                        && IsRangeDecisionMethod(method.Name))
                    {
                        yield return method;
                    }
                }
            }
        }

        private static bool IsRangeDecisionMethod(string name)
        {
            if (name == "Update" || name == "ChoiceAttackMode"
                || name.StartsWith("UpdateCast", StringComparison.Ordinal))
            {
                return true;
            }
            return name.StartsWith("Attack", StringComparison.Ordinal)
                && name.IndexOf("Move", StringComparison.OrdinalIgnoreCase) < 0
                && name.IndexOf("End", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            MethodInfo scale = AccessTools.Method(typeof(LunaticMode), nameof(LunaticMode.ScaleBossRangeValue));
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                {
                    continue;
                }
                MethodBase called = instruction.operand as MethodBase;
                if (called == null)
                {
                    continue;
                }
                bool distance = called.DeclaringType == typeof(MyMath) && called.Name == "Distance";
                bool abs = __originalMethod.Name != "Update" && called.DeclaringType == typeof(Mathf)
                    && called.Name == "Abs" && called is MethodInfo
                    && ((MethodInfo)called).ReturnType == typeof(float);
                if (distance || abs)
                {
                    yield return new CodeInstruction(OpCodes.Call, scale);
                }
            }
        }
    }
}
