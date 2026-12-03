using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostCastleDebug
{

    [HarmonyPatch(typeof(TestThings), "CleanScene")]
    [HarmonyPatch(typeof(TestThings), "CleanScene")]
    internal static class CleanSceneBossPatch
    {
        private static bool Prefix()
        {
            return !BossTools.KillAllProperly();
        }
    }



    [HarmonyPatch(typeof(HeroBase), "GetArmorSpeed")]
    [HarmonyPatch(typeof(HeroBase), "GetArmorSpeed")]
    internal static class ArmorSpeedTipPatch
    {
        private static bool Prefix(ref float __result)
        {
            // P2-10 + P3-13: 由 Config 控制, 默认关闭
            if (DebugPlugin.ArmorSpeedEnabled == null || !DebugPlugin.ArmorSpeedEnabled.Value) return true;
            __result = 5f;
            return false;
        }
    }



    [HarmonyPatch(typeof(HeroBase), "ResetHardValueByArmor")]
    [HarmonyPatch(typeof(HeroBase), "ResetHardValueByArmor")]
    internal static class ArmorMoveSpeedPatch
    {
        private static void Postfix(HeroBase __instance)
        {
            if (__instance == null) return;
            // P2-10: 默认 -1f 关闭, 用户开启则覆盖
            if (DebugPlugin.ArmorMoveSpeedOverride == null || DebugPlugin.ArmorMoveSpeedOverride.Value < 0f) return;
            __instance.MoveSpeed = DebugPlugin.ArmorMoveSpeedOverride.Value;
        }
    }



    internal static class PlayerGodMode
    {
        internal static bool EnabledFor(Creature creature)
        {
            if (!(creature is HeroBase) || DebugPlugin.GodModeEnabled == null
                || !DebugPlugin.GodModeEnabled.Value)
            {
                return false;
            }
            var pi = creature.propertiesInspector;
            if (pi != null && pi.CurrentHp < pi.maxHp)
            {
                pi.CurrentHp = pi.maxHp;
            }
            return true;
        }
    }

    /// <summary>真正的玩家免伤：覆盖 HeroBase 的受击覆写与原生 debuff 伤害。</summary>
    [HarmonyPatch]
    internal static class PlayerGodModeDamagePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(HeroBase), "BeAttacked",
                new Type[] { typeof(AttackInfo), typeof(float), typeof(bool) });
            yield return AccessTools.Method(typeof(Creature), "BeAttackedByDebuff",
                new Type[] { typeof(int), typeof(Debuff.DebuffType), typeof(Transform) });
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Creature __instance, ref int __result)
        {
            if (!PlayerGodMode.EnabledFor(__instance))
            {
                return true;
            }
            __result = 0;
            return false;
        }
    }

    /// <summary>拦截绕过 BeAttacked 的直接伤害、受击动画与墙面伤害入口。</summary>
    [HarmonyPatch]
    internal static class PlayerGodModeDirectDamagePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Creature), "DamageCalculate", new Type[] { typeof(int) });
            yield return AccessTools.Method(typeof(Creature), "DamageCalculate",
                new Type[] { typeof(int), typeof(int), typeof(bool), typeof(Vector3) });
            yield return AccessTools.Method(typeof(Creature), "DamageCalculateByDebuff",
                new Type[] { typeof(int), typeof(AttackInfo) });
            yield return AccessTools.Method(typeof(Creature), "BeAttackedLie",
                new Type[] { typeof(AttackInfo), typeof(float) });
            yield return AccessTools.Method(typeof(Creature), "BeAttackedByWall",
                new Type[] { typeof(int), typeof(Vector3) });
            yield return AccessTools.Method(typeof(Creature), "RpcBeAttacked", new Type[] { typeof(string) });
            yield return AccessTools.Method(typeof(HeroBase), "BeAttacked", Type.EmptyTypes);
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Creature __instance)
        {
            return !PlayerGodMode.EnabledFor(__instance);
        }
    }

    /// <summary>无敌期间不进入玩家死亡、倒地死亡或网络死亡流程。</summary>
    [HarmonyPatch]
    internal static class PlayerGodModeDeathPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(HeroBase), "die", Type.EmptyTypes);
            yield return AccessTools.Method(typeof(Hero), "die", Type.EmptyTypes);
            yield return AccessTools.Method(typeof(HeroBase), "DieOnGround", Type.EmptyTypes);
            yield return AccessTools.Method(typeof(HeroBase), "RpcBeAttackDie");
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Creature __instance)
        {
            return !PlayerGodMode.EnabledFor(__instance);
        }
    }


    [HarmonyPatch(typeof(ActionInfo), "UsedSkill")]
    [HarmonyPatch(typeof(ActionInfo), "UsedSkill")]
    internal static class NoSkillCdPatch
    {
        private static void Postfix(ActionInfo __instance)
        {
            // P3-13: 默认关闭
            if (DebugPlugin.NoSkillCdEnabled == null || !DebugPlugin.NoSkillCdEnabled.Value) return;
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
                    __instance.CurChargeValue = __instance.MaxChargeValue;
                    return;
                }
            }
        }

    }



    [HarmonyPatch(typeof(HeroBase), "UseSkill")]
    [HarmonyPatch(typeof(HeroBase), "UseSkill")]
    internal static class GodSwordComboPatch
    {
        

        private static void Postfix(HeroBase __instance, bool __result)
        {
            Equipment eq = __instance != null ? __instance.Weapon : null;
            SingleLog.Log.LogInfo("[COMBO] useskill result=" + __result + " weapon="
                + (eq != null ? eq.itemName : "null") + " cat="
                + (eq != null ? eq.category.ToString() : "-"));
            if (__result)
            {
                GodSwordCombo.TryStart(__instance);
            }
        }
    }



    [HarmonyPatch(typeof(Equipment), "Start")]
    internal static class HolySwordEnhancementPatch
    {
        private static void Postfix(Equipment __instance)
        {
            if (__instance == null || __instance.itemName != "Holy Sword")
            {
                return;
            }
            List<Equipment.EquipAttribute> attributes = __instance.basicAttributes;
            for (int i = 0; attributes != null && i < attributes.Count; i++)
            {
                if (attributes[i] != null && attributes[i].type == Equipment.EquipAttributeType.ATTACK
                    && attributes[i].value >= 150)
                {
                    return;
                }
            }
            MaxStatTool.WriteJustice(SingleLog.Log, __instance);
            SingleLog.Log.LogInfo("[WEAPON] Holy Sword attributes matched to God Sword; native skill preserved: "
                + __instance.skill);
        }
    }



    /// <summary>
    /// 原生吸血天赋在部分击杀通知中会越界；隔离该监听器的异常，避免中断 Boss 动画与死亡标记。
    /// </summary>
    [HarmonyPatch(typeof(LifeStealGenius), "MonsterDead")]
    internal static class LifeStealGeniusMonsterDeadPatch
    {
        private static bool warningLogged;

        private static Exception Finalizer(Exception __exception)
        {
            if (__exception is ArgumentOutOfRangeException)
            {
                if (!warningLogged)
                {
                    warningLogged = true;
                    SingleLog.Log.LogWarning("[FIX] isolated native LifeStealGenius kill notification error");
                }
                return null;
            }
            return __exception;
        }
    }



    /// <summary>调试开关：允许同名被动通过拾取检查，不再被原生合并或升级流程吞掉。</summary>
    [HarmonyPatch(typeof(BagSystem), "PickupCheck")]
    internal static class RepeatPassivePickupCheckPatch
    {
        private static bool Prefix(Item item, ref bool __result)
        {
            Props props = item as Props;
            if (DebugPlugin.RepeatPassivePickupEnabled == null
                || !DebugPlugin.RepeatPassivePickupEnabled.Value
                || props == null || (int)props.props_type != 1)
            {
                return true;
            }
            __result = true;
            return false;
        }
    }



    /// <summary>调试开关：重复被动作为独立实例加入 passive_props，使原生逐实例属性计算叠加。</summary>
    [HarmonyPatch(typeof(BagSystem), "IsHasPassProps")]
    internal static class RepeatPassiveDedupPatch
    {
        private static bool Prefix(Props props, ref bool __result)
        {
            if (DebugPlugin.RepeatPassivePickupEnabled == null
                || !DebugPlugin.RepeatPassivePickupEnabled.Value
                || props == null || (int)props.props_type != 1)
            {
                return true;
            }
            __result = false;
            return false;
        }
    }



    [HarmonyPatch(typeof(BagSystem), "PickupItem")]
    internal static class PassiveStackTracePatch
    {
        private static void Postfix(BagSystem __instance, Item item)
        {
            Props props = item as Props;
            if (DebugPlugin.RepeatPassivePickupEnabled == null
                || !DebugPlugin.RepeatPassivePickupEnabled.Value
                || props == null || (int)props.props_type != 1
                || __instance.passive_props == null)
            {
                return;
            }
            int count = 0;
            for (int i = 0; i < __instance.passive_props.Count; i++)
            {
                Props owned = __instance.passive_props[i];
                if (owned != null && owned.itemName == props.itemName)
                {
                    count++;
                }
            }
            SingleLog.Log.LogInfo("[PASSIVE] " + props.itemName + " instances=" + count);
        }
    }



    internal static class MonsterDieTracePatch
    {
        

        private static void Postfix(Monster __instance)
        {
            SingleLog.Log.LogInfo("[TRACE] MonsterDie " + __instance.name + " boss=" + __instance.m_isBoss
                + " dead=" + __instance.isHadDead);
        }
    }



    [HarmonyPatch(typeof(Monster), "die")]
    [HarmonyPatch(typeof(Monster), "die")]
    internal static class MonsterDieTrace2Patch
    {
        private static void Postfix(Monster __instance)
        {
            SingleLog.Log.LogInfo("[TRACE] die " + __instance.name
                + " boss=" + __instance.m_isBoss + " dead=" + __instance.isHadDead);
        }
    }



    [HarmonyPatch(typeof(BossAI), "BossDie")]
    [HarmonyPatch(typeof(BossAI), "BossDie")]
    internal static class BossDieTracePatch
    {
        private static void Postfix(BossAI __instance)
        {
            SingleLog.Log.LogInfo("[TRACE] BossDie "
                + __instance.gameObject.name + " ai=" + __instance.GetType().Name);
        }
    }



    [HarmonyPatch(typeof(BossKilledSub), "BossKilled")]
    [HarmonyPatch(typeof(BossKilledSub), "BossKilled")]
    internal static class BossKilledTracePatch
    {
        private static void Postfix(Monster m)
        {
            SingleLog.Log.LogInfo("[TRACE] BossKilled notified: "
                + (m == null ? "null" : m.name));
        }
    }



    [HarmonyPatch(typeof(BossStageCtrl), "Update")]
    [HarmonyPatch(typeof(BossStageCtrl), "Update")]
    internal static class BossStageTracePatch
    {
        
        private static float nextTime;
        private static float allDeadSince = -1f;
        private static int allDeadPhase = 0;
        private static bool deathSpiritResumeStarted;
        private static float deathSpiritDeadSince = -1f;
        private static readonly HashSet<string> recoveredBosses = new HashSet<string>();
        private static string chapter4ForcedStage = "";

        // P0-3: 换关时清 recovered 集合
        internal static void ResetRecovered()
        {
            recoveredBosses.Clear();
            allDeadSince = -1f;
            allDeadPhase = 0;
            deathSpiritResumeStarted = false;
            deathSpiritDeadSince = -1f;
            chapter4ForcedStage = "";
        }

        // P1-6: 可通过 BepInExConfig 扩展. 默认列表与原硬编码一致
        // "AI_Boss_EvilHunter_P2", "AI_Boss_DemonLord_Final", "AI_Boss_EvilEarl_P3"
        private static readonly string[] ExitWayNearBosses = new[]
        {
            "AI_Boss_EvilHunter_P2",
            "AI_Boss_DemonLord_Final",
            "AI_Boss_EvilEarl_P3"
        };

        private static void ForceChapter4Exit()
        {
            try
            {
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc == null || sc.cur_stage == null)
                {
                    return;
                }
                if (sc.cur_stage.level != StageLevel.level_4 && sc.cur_stage.level != StageLevel.level_hidden)
                {
                    return;
                }
                string sn = sc.cur_stage.name;
                if (sn == chapter4ForcedStage)
                {
                    return;
                }
                if (sc.cur_stage.exit_ways == null || sc.cur_stage.exit_ways.Count == 0)
                {
                    SingleLog.Log.LogWarning("[FIX] chapter4 no exit way");
                    return;
                }
                StageWay way = sc.cur_stage.exit_ways[0];
                if (way == null)
                {
                    SingleLog.Log.LogWarning("[FIX] chapter4 exit way null");
                    return;
                }
                chapter4ForcedStage = sn;
                SingleLog.Log.LogInfo("[FIX] " + sc.cur_stage.level + " force exit, scene=" + way.to_scene_name);
                sc.StageWayActive(way);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] chapter4 force exit failed: " + ex.Message);
            }
        }

        private static void PlayBossDieAnim(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.FieldInfo f = null;
                while (t != null && f == null)
                {
                    f = t.GetField("monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (f == null)
                    {
                        f = t.GetField("_monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    }
                    t = t.BaseType;
                }
                object anim = f == null ? null : f.GetValue(ai);
                if (anim == null)
                {
                    SingleLog.Log.LogWarning("[FIX] no monsterAnim field on " + ai.GetType().Name);
                    return;
                }
                System.Reflection.MethodInfo die = anim.GetType().GetMethod("die", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
                if (die == null)
                {
                    SingleLog.Log.LogWarning("[FIX] no die() on " + anim.GetType().Name);
                    return;
                }
                die.Invoke(anim, null);
                SingleLog.Log.LogInfo("[FIX] played die anim " + ai.GetType().Name);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] play die anim failed: " + ex.Message);
            }
        }

        private static void InvokeBossDieOver(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                System.Reflection.MethodInfo mi = t.GetMethod("EvtDieOver", bf);
                if (mi == null)
                {
                    mi = t.GetMethod("EvilHunterDieOver", bf);
                }
                if (mi != null)
                {
                    mi.Invoke(ai, null);
                    SingleLog.Log.LogInfo("[FIX] invoked " + mi.Name + " on " + t.Name);
                    return;
                }
                RestoreInputLayer();
                SingleLog.Log.LogInfo("[FIX] no dieOver method on " + t.Name + ", input restored");
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] invoke dieOver failed: " + ex.Message);
                RestoreInputLayer();
            }
        }

        private static void RestoreInputLayer()
        {
            try
            {
                if (DDSystem.Instance != null && DDSystem.Instance.inputCtrl != null)
                {
                    DDSystem.Instance.inputCtrl.inputLayer = InputController.InputLayer.GAME;
                }
            }
            catch (System.Exception)
            {
            }
        }

        private static void PlaceExitWaysNear(BossAI ai)
        {
            try
            {
                // P1-6: 用列表 + 相对位置偏移, 支持 Config.BossExitOffsetX 覆盖
                string tn = ai.GetType().Name;
                bool matched = false;
                for (int i = 0; i < ExitWayNearBosses.Length; i++)
                {
                    if (tn == ExitWayNearBosses[i]) { matched = true; break; }
                }
                if (!matched)
                {
                    return;
                }
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc != null && sc.cur_stage != null
                    && (sc.cur_stage.level == StageLevel.level_4 || sc.cur_stage.level == StageLevel.level_hidden))
                {
                    return;
                }
                if (sc == null || sc.cur_stage == null || sc.cur_stage.exit_ways == null)
                {
                    SingleLog.Log.LogWarning("[FIX] no stage / exit_ways");
                    return;
                }
                // P1-6: 相对玩家或 Boss 位置偏移, 避免硬编码 (18,0,0) 落进墙里
                Vector3 center = ai.transform.position;
                float offsetX = DebugPlugin.BossExitOffsetX != null ? DebugPlugin.BossExitOffsetX.Value : 18f;
                int n = sc.cur_stage.exit_ways.Count;
                for (int i = 0; i < n; i++)
                {
                    StageWay way = sc.cur_stage.exit_ways[i];
                    if (way != null)
                    {
                        way.transform.position = center + new Vector3(offsetX, 0f, 0f);
                    }
                }
                SingleLog.Log.LogInfo("[FIX] exit_ways=" + n + " moved near " + tn
                    + " center=" + center + " offsetX=" + offsetX);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] place exit failed: " + ex.Message);
            }
        }

        private static void TryResumeDeathSpiritPhase(BossStageCtrl owner, List<Monster> list, float now)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Monster first = list[i];
                if (first == null || first.IsAlive)
                {
                    continue;
                }
                AI_Boss_DeathSpirit firstAi = first.GetComponent<AI_Boss_DeathSpirit>();
                if (firstAi == null)
                {
                    continue;
                }
                Monster second = firstAi.death_spirit_p2;
                AI_Boss_DeathSpiritFinal_MainBody secondAi = second != null
                    ? second.GetComponent<AI_Boss_DeathSpiritFinal_MainBody>()
                    : UnityEngine.Object.FindObjectOfType<AI_Boss_DeathSpiritFinal_MainBody>();
                if (secondAi == null || second == null)
                {
                    deathSpiritDeadSince = -1f;
                    return;
                }

                // 原生流程已经启动二阶段，或旧版本曾跳过 ChangeBossUI 时，补齐 Boss 列表和血条切换。
                if (secondAi.isStartAI || !second.IsAlive)
                {
                    deathSpiritResumeStarted = true;
                    deathSpiritDeadSince = -1f;
                    EnsureDeathSpiritPhaseRegistered(owner, firstAi, second);
                    return;
                }
                if (deathSpiritResumeStarted)
                {
                    return;
                }
                if (deathSpiritDeadSince < 0f)
                {
                    deathSpiritDeadSince = now;
                    return;
                }
                if (now - deathSpiritDeadSince < 8f)
                {
                    return;
                }
                deathSpiritResumeStarted = true;
                owner.StartCoroutine(ResumeDeathSpiritPhase(owner, firstAi, secondAi));
                return;
            }
            deathSpiritDeadSince = -1f;
        }

        private static void InvokeDeathSpiritTransitionMethod(AI_Boss_DeathSpirit firstAi, string name)
        {
            MethodInfo method = typeof(AI_Boss_DeathSpirit).GetMethod(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null)
            {
                throw new MissingMethodException(typeof(AI_Boss_DeathSpirit).FullName, name);
            }
            method.Invoke(firstAi, null);
        }

        private static void EnsureDeathSpiritPhaseRegistered(BossStageCtrl owner,
            AI_Boss_DeathSpirit firstAi, Monster second)
        {
            List<Monster> current = Traverse.Create(owner).Field("boss_list").GetValue<List<Monster>>();
            if (current != null && current.Contains(second))
            {
                return;
            }
            InvokeDeathSpiritTransitionMethod(firstAi, "ChangeBossUI");
            allDeadSince = -1f;
            allDeadPhase = 0;
            SingleLog.Log.LogInfo("[FIX] DeathSpirit boss list/UI switched to phase2");
        }

        private static IEnumerator ResumeDeathSpiritPhase(BossStageCtrl owner,
            AI_Boss_DeathSpirit firstAi, AI_Boss_DeathSpiritFinal_MainBody secondAi)
        {
            SingleLog.Log.LogInfo("[FIX] DeathSpirit native phase transition pending");
            yield return new WaitForSeconds(1f);
            Monster second = secondAi != null ? secondAi.GetComponent<Monster>() : null;
            if (secondAi == null || second == null)
            {
                yield break;
            }
            if (secondAi.isStartAI || !second.IsAlive)
            {
                EnsureDeathSpiritPhaseRegistered(owner, firstAi, second);
                yield break;
            }

            try
            {
                // BornSickle 包含一阶段退场、二阶段 Born、ChangeBossUI、StartAI 的完整原生流程。
                InvokeDeathSpiritTransitionMethod(firstAi, "BornSickle");
                SingleLog.Log.LogInfo("[FIX] DeathSpirit native BornSickle called");
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] DeathSpirit BornSickle failed: " + ex);
            }

            float waited = 0f;
            while (waited < 35f)
            {
                yield return new WaitForSeconds(1f);
                waited += 1f;
                if (secondAi == null || second == null)
                {
                    yield break;
                }
                if (secondAi.isStartAI || !second.IsAlive)
                {
                    EnsureDeathSpiritPhaseRegistered(owner, firstAi, second);
                    RestoreInputLayer();
                    SingleLog.Log.LogInfo("[FIX] DeathSpirit native transition completed");
                    yield break;
                }
            }

            // 原生镰刀协程被异常打断时，仍按 Born -> ChangeBossUI -> StartAI 的原生顺序恢复。
            try
            {
                SingleLog.Log.LogWarning("[FIX] DeathSpirit native transition timed out, completing sequence");
                secondAi.Born();
                SingleLog.Log.LogInfo("[FIX] DeathSpirit phase2 native Born called");
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] DeathSpirit Born failed: " + ex);
                yield break;
            }
            yield return new WaitForSeconds(2f);
            try
            {
                EnsureDeathSpiritPhaseRegistered(owner, firstAi, second);
                if (!secondAi.isStartAI)
                {
                    secondAi.StartAI();
                    SingleLog.Log.LogInfo("[FIX] DeathSpirit phase2 native StartAI called");
                }
                RestoreInputLayer();
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] DeathSpirit transition completion failed: " + ex);
            }
        }

        private static bool HasLivingBossInStage()
        {
            try
            {
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc == null || sc.cur_stage == null || sc.cur_stage.monster_layer == null)
                {
                    return false;
                }
                Monster[] arr = sc.cur_stage.monster_layer.GetComponentsInChildren<Monster>(true);
                for (int i = 0; i < arr.Length; i++)
                {
                    Monster m = arr[i];
                    if (m == null || !m.m_isBoss || !m.IsAlive)
                    {
                        continue;
                    }
                    if (m.photonView != null && m.photonView.isActived)
                    {
                        return true;
                    }
                }
            }
            catch (System.Exception)
            {
            }
            return false;
        }

        private static bool Prefix(BossStageCtrl __instance)
        {
            if (DebugPlugin.BossForceExitEnabled == null || !DebugPlugin.BossForceExitEnabled.Value)
            {
                return true;
            }
            try
            {
                List<Monster> list = Traverse.Create(__instance).Field("boss_list").GetValue<List<Monster>>();
                if (list == null)
                {
                    return true;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Monster first = list[i];
                    AI_Boss_DeathSpirit firstAi = first != null
                        ? first.GetComponent<AI_Boss_DeathSpirit>() : null;
                    if (firstAi != null && firstAi.death_spirit_p2 != null
                        && firstAi.death_spirit_p2.IsAlive)
                    {
                        // 一阶段不是最终死亡；等 ChangeBossUI 换成二阶段后再允许原生结算。
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FIX] DeathSpirit settlement guard failed: " + ex.Message);
            }
            return true;
        }

        private static void Postfix(BossStageCtrl __instance)
        {
            if (BossRush.SuppressNativeRewards) return;
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.BossForceExitEnabled == null || !DebugPlugin.BossForceExitEnabled.Value) return;

            float now = UnityEngine.Time.unscaledTime;
            if (now < nextTime)
            {
                return;
            }
            nextTime = now + 1f;
            try
            {
                List<Monster> list = HarmonyLib.Traverse.Create(__instance)
                    .Field("boss_list").GetValue<List<Monster>>();
                if (list == null)
                {
                    return;
                }
                string s = "";
                bool allDead = list.Count > 0;
                for (int i = 0; i < list.Count; i++)
                {
                    Monster m = list[i];
                    if (m == null)
                    {
                        s += "[null]";
                        allDead = false;
                        continue;
                    }
                    bool active = m.photonView != null && m.photonView.isActived;
                    if (!active || m.IsAlive)
                    {
                        allDead = false;
                    }
                    s += "[" + m.name + " alive=" + m.IsAlive + " pv=" + active
                        + " had=" + m.isHadDead + "]";
                }
                HarmonyLib.Traverse t = HarmonyLib.Traverse.Create(__instance);
                bool isBossDie = t.Field("isBossDie").GetValue<bool>();
                SingleLog.Log.LogInfo("[TRACE] bosslist " + s + " isBossDie=" + isBossDie
                    + " gameOver=" + GameSettingMgr.singleton.isGameOver
                    + " sceneOver=" + (DDSystem.Instance != null && DDSystem.Instance.stageCtrl != null
                        && DDSystem.Instance.stageCtrl.isEveryClientsLoadSceneOver));
                TryResumeDeathSpiritPhase(__instance, list, now);
                if (!allDead)
                {
                    allDeadSince = -1f;
                    return;
                }
                if (allDeadSince < 0f)
                {
                    allDeadSince = now;
                    allDeadPhase++;
                    return;
                }
                if (HasLivingBossInStage())
                {
                    SingleLog.Log.LogInfo("[FIX] another boss/phase still alive, skip repair");
                    allDeadSince = -1f;
                    return;
                }
                float needWait = isBossDie ? (allDeadPhase <= 1 ? 8f : 6f) : 20f;
                if (now - allDeadSince > needWait)
                {
                    List<Monster> snapshot = new List<Monster>(list);
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        Monster m = snapshot[i];
                        if (m == null || recoveredBosses.Contains(m.name))
                        {
                            continue;
                        }
                        if (!m.isHadDead)
                        {
                            try
                            {
                                System.Reflection.MethodInfo md = typeof(Monster).GetMethod("MonsterDie",
                                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                if (md == null)
                                {
                                    SingleLog.Log.LogWarning("[FIX] no MonsterDie method");
                                    continue;
                                }
                                md.Invoke(m, null);
                                recoveredBosses.Add(m.name);
                                SingleLog.Log.LogInfo("[FIX] forced MonsterDie " + m.name);
                            }
                            catch (System.Exception ex)
                            {
                                SingleLog.Log.LogWarning("[FIX] force MonsterDie failed " + m.name + ": " + ex);
                            }
                            continue;
                        }
                        BossAI ai = m.GetComponent<BossAI>();
                        if (ai == null)
                        {
                            ai = m.GetComponentInChildren<BossAI>(true);
                        }
                        if (ai == null)
                        {
                            SingleLog.Log.LogWarning("[FIX] no BossAI on " + m.name);
                            recoveredBosses.Add(m.name);
                            continue;
                        }
                        try
                        {
                            ai.BossDie();
                            recoveredBosses.Add(m.name);
                            SingleLog.Log.LogInfo("[FIX] replayed BossDie " + m.name);
                        }
                        catch (System.Exception ex)
                        {
                            SingleLog.Log.LogWarning("[FIX] BossDie failed " + m.name + ": " + ex);
                            recoveredBosses.Add(m.name);
                            PlayBossDieAnim(ai);
                        }
                        if (!isBossDie)
                        {
                            SingleLog.Log.LogInfo("[FIX] boss fight not ended yet (phase pending), replay death only: " + m.name);
                            continue;
                        }
                        PlaceExitWaysNear(ai);
                        InvokeBossDieOver(ai);
                        if (ai.GetType().Name == "AI_Boss_DeathLord_II")
                        {
                            PlayBossDieAnim(ai);
                        }
                    }
                }
                if (now - allDeadSince > 45f || (isBossDie && now - allDeadSince > 30f))
                {
                    ForceChapter4Exit();
                }
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[TRACE] bosslist error " + ex);
            }
        }
    }

}
