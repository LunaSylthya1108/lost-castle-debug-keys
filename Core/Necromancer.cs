using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>死灵：隐藏关亡灵之主 DeathSpirit 一阶段与最终阶段专属强化。</summary>
    internal static class Necromancer
    {
        private static readonly MethodInfo BornEvilGateMethod =
            AccessTools.Method(typeof(AI_Boss_DeathSpirit), "EvtBornEvilGate");
        private static readonly MethodInfo BornLightningMethod =
            AccessTools.Method(typeof(AI_Boss_DeathSpirit), "EvtBornLightning");
        private static readonly FieldInfo HeadDamageInfoField =
            AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_Head_Base), "m_damageInfo");
        private static readonly FieldInfo HeadAnimatorField =
            AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_Head_Base), "m_animator");
        private static readonly FieldInfo HeadRangeLbField =
            AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_Head_Base), "atk_range_LB");
        private static readonly FieldInfo HeadRangeRtField =
            AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_Head_Base), "atk_range_RT");
        private static readonly HashSet<int> bossStatsApplied = new HashSet<int>();
        private static readonly HashSet<int> headStatsApplied = new HashSet<int>();
        private static readonly HashSet<string> timerLogs = new HashSet<string>();
        private static readonly HashSet<string> candidateLogs = new HashSet<string>();
        private static bool spawningExtra;

        internal static int CooldownLevel { get { return Active(LunaticMode.NecromancerCooldownLevel); } }
        internal static int SoulScytheLevel { get { return Active(LunaticMode.NecromancerSoulScytheLevel); } }
        internal static int ScytheArrayLevel { get { return Active(LunaticMode.NecromancerScytheArrayLevel); } }
        internal static int PursuitLevel { get { return Active(LunaticMode.NecromancerPursuitLevel); } }
        internal static int OffHandLevel { get { return Active(LunaticMode.NecromancerOffHandLevel); } }
        internal static int HpLevel { get { return Active(LunaticMode.NecromancerHpLevel); } }
        internal static int AttackLevel { get { return Active(LunaticMode.NecromancerAttackLevel); } }
        internal static int SpeedLevel { get { return Active(LunaticMode.NecromancerSpeedLevel); } }
        internal static int AttackSpeedLevel { get { return Active(LunaticMode.NecromancerAttackSpeedLevel); } }

        private static int Active(int level)
        {
            return LunaticMode.Enabled ? level : 0;
        }

        internal static float CooldownMult { get { return 1f - 0.12f * CooldownLevel; } }
        internal static float TickBoost { get { return 2f * CooldownLevel; } }
        internal static float AreaCooldownMult { get { return 1f - 0.06f * CooldownLevel; } }
        internal static float AreaTickBoost { get { return 0.25f * CooldownLevel; } }

        internal static int AreaAttackTotal(int level)
        {
            return level > 0 ? 2 + (level - 1) / 3 : 1;
        }

        internal static IEnumerator ApplyPhaseOneNextFrame(AI_Boss_DeathSpirit ai)
        {
            yield return new WaitForEndOfFrame();
            ApplyPhaseOne(ai);
        }

        internal static IEnumerator ApplyPhaseTwoNextFrame(AI_Boss_DeathSpiritFinal_MainBody ai)
        {
            yield return new WaitForEndOfFrame();
            ApplyPhaseTwo(ai);
        }

        private static void ApplyPhaseOne(AI_Boss_DeathSpirit ai)
        {
            if (ai == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_DeathSpirit), "monster").GetValue(ai) as Monster;
            ApplyMonsterStats(monster);
            ScaleDamageInfo(ai, "m_damageInfo");
            if (CooldownLevel > 0)
            {
                ScaleField(ai, "sickle_slash_interval", CooldownMult);
                ScaleField(ai, "evil_bullet_gate_interval", AreaCooldownMult);
                ScaleField(ai, "evil_lightning_interval", AreaCooldownMult);
                ScaleField(ai, "nearby_explosion_interval", AreaCooldownMult);
            }
            SingleLog.Log.LogInfo("[NECROMANCER] DeathSpirit P1 ready cooldown=" + CooldownLevel
                + " slash=" + ReadField(ai, "sickle_slash_interval")
                + " gate=" + ReadField(ai, "evil_bullet_gate_interval")
                + " lightning=" + ReadField(ai, "evil_lightning_interval")
                + " explosion=" + ReadField(ai, "nearby_explosion_interval"));
        }

        private static void ApplyPhaseTwo(AI_Boss_DeathSpiritFinal_MainBody ai)
        {
            if (ai == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_MainBody), "monster").GetValue(ai) as Monster;
            ApplyMonsterStats(monster);
            ScaleDamageInfo(ai, "m_damageInfo");
            if (CooldownLevel > 0)
            {
                ScaleField(ai, "cast_lightning_interval", CooldownMult);
            }
            SingleLog.Log.LogInfo("[NECROMANCER] DeathSpirit final ready cooldown=" + CooldownLevel
                + " lightning=" + ReadField(ai, "cast_lightning_interval"));
        }

        internal static void InspectMonster(Monster monster)
        {
            if (monster == null)
            {
                return;
            }
            BossAI boss = monster.GetComponent<BossAI>();
            if (boss == null)
            {
                return;
            }
            string type = boss.GetType().FullName;
            if (type.Contains("DeathSpirit") && candidateLogs.Add(type))
            {
                SingleLog.Log.LogInfo("[NECROMANCER] DeathSpirit candidate " + type);
            }
        }

        private static void ApplyMonsterStats(Monster monster)
        {
            if (monster == null
                || (monster.GetComponent<AI_Boss_DeathSpirit>() == null
                    && monster.GetComponent<AI_Boss_DeathSpiritFinal_MainBody>() == null))
            {
                return;
            }
            Creature.PropertiesInspector pi = monster.propertiesInspector;
            if (pi == null || !bossStatsApplied.Add(monster.GetInstanceID()))
            {
                return;
            }
            if (HpLevel > 0)
            {
                int hp = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * (1f + HpLevel)));
                pi.maxHp = hp;
                pi.CurrentHp = hp;
            }
            if (AttackLevel > 0)
            {
                pi.attack = Mathf.Max(1, Mathf.RoundToInt(pi.attack * (1f + 0.3f * AttackLevel)));
            }
            if (SpeedLevel > 0)
            {
                monster.moveSpeed_factor *= 1f + 0.2f * SpeedLevel;
            }
            if (AttackSpeedLevel > 0)
            {
                monster.multiplyAnimSpeedFactor(1f + 0.05f * AttackSpeedLevel);
            }
            SingleLog.Log.LogInfo("[NECROMANCER] DeathSpirit stats " + monster.name
                + " hp=" + pi.maxHp + " atk=" + pi.attack
                + " moveFactor=" + monster.moveSpeed_factor);
        }

        internal static void BoostPhaseOneTimers(AI_Boss_DeathSpirit ai)
        {
            BoostCountdownTimer(ai, "sickle_slash_timer", TickBoost);
            BoostCountdownTimer(ai, "evil_bullet_gate_timer", AreaTickBoost);
            BoostCountdownTimer(ai, "evil_lightning_timer", AreaTickBoost);
            BoostCountdownTimer(ai, "nearby_explosion_timer", AreaTickBoost);
        }

        internal static void BoostPhaseTwoTimers(AI_Boss_DeathSpiritFinal_MainBody ai)
        {
            BoostCountdownTimer(ai, "cast_lightning_timer", TickBoost);
        }

        private static void BoostCountdownTimer(object ai, string fieldName, float boost)
        {
            if (CooldownLevel <= 0 || ai == null)
            {
                return;
            }
            FieldInfo field = AccessTools.Field(ai.GetType(), fieldName);
            if (field == null || field.FieldType != typeof(float))
            {
                return;
            }
            float timer = (float)field.GetValue(ai);
            if (timer > 0f)
            {
                field.SetValue(ai, timer - Time.deltaTime * boost);
            }
            LogTimer(ai, fieldName, timer, boost);
        }

        /// <summary>魂首 atk_timer 是向上累计，额外增加才能缩短出手间隔。</summary>
        internal static void BoostHeadTimer(AI_Boss_DeathSpiritFinal_Head_Base ai)
        {
            if (CooldownLevel <= 0 || ai == null)
            {
                return;
            }
            FieldInfo field = AccessTools.Field(typeof(AI_Boss_DeathSpiritFinal_Head_Base), "atk_timer");
            float timer = (float)field.GetValue(ai);
            field.SetValue(ai, timer + Time.deltaTime * TickBoost);
            LogTimer(ai, "atk_timer", timer, TickBoost);
        }

        private static void LogTimer(object ai, string fieldName, float value, float boost)
        {
            string key = ((UnityEngine.Object)ai).GetInstanceID() + ":" + fieldName;
            if (timerLogs.Add(key))
            {
                SingleLog.Log.LogInfo("[NECROMANCER] timer active " + ai.GetType().Name
                    + "." + fieldName + " value=" + value + " extra=x" + boost);
            }
        }

        /// <summary>魔弹门是常规攻击事件；转阶段 BornSickle 绝不重复。</summary>
        internal static void RepeatEvilGate(AI_Boss_DeathSpirit ai)
        {
            if (SoulScytheLevel <= 0 || spawningExtra || !Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return;
            }
            int extra = AreaAttackTotal(SoulScytheLevel) - 1;
            spawningExtra = true;
            try
            {
                for (int i = 0; i < extra; i++)
                {
                    BornEvilGateMethod.Invoke(ai, null);
                }
                SingleLog.Log.LogInfo("[NECROMANCER] evil gates extra=" + extra);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[NECROMANCER] evil gate failed: " + ex.Message);
            }
            finally
            {
                spawningExtra = false;
            }
        }

        internal static void RepeatLightning(AI_Boss_DeathSpirit ai)
        {
            if (ScytheArrayLevel <= 0 || spawningExtra || !Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return;
            }
            int extra = AreaAttackTotal(ScytheArrayLevel) - 1;
            spawningExtra = true;
            try
            {
                for (int i = 0; i < extra; i++)
                {
                    BornLightningMethod.Invoke(ai, null);
                }
                SingleLog.Log.LogInfo("[NECROMANCER] evil lightning extra=" + extra);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[NECROMANCER] lightning failed: " + ex.Message);
            }
            finally
            {
                spawningExtra = false;
            }
        }

        internal static float ScalePursuitDistance(float value, BossAI ai)
        {
            if (PursuitLevel <= 0 || ai == null)
            {
                return value;
            }
            if (ai is AI_Boss_DeathSpirit || ai is AI_Boss_DeathSpiritFinal_MainBody)
            {
                return value / (1f + 0.15f * PursuitLevel);
            }
            return value;
        }

        internal static IEnumerator ApplyHeadNextFrame(AI_Boss_DeathSpiritFinal_Head_Base ai)
        {
            yield return new WaitForEndOfFrame();
            ApplyHead(ai);
        }

        private static void ApplyHead(AI_Boss_DeathSpiritFinal_Head_Base ai)
        {
            if (ai == null || !headStatsApplied.Add(ai.GetInstanceID()))
            {
                return;
            }
            if (CooldownLevel > 0)
            {
                ai.atk_interval *= CooldownMult;
            }
            if (AttackLevel > 0)
            {
                ai.atk_damage = Mathf.Max(1, Mathf.RoundToInt(ai.atk_damage * (1f + 0.3f * AttackLevel)));
                DamageInfo damage = HeadDamageInfoField.GetValue(ai) as DamageInfo;
                if (damage != null)
                {
                    damage.damage = ai.atk_damage;
                }
            }
            if (SpeedLevel > 0)
            {
                ai.move_speed *= 1f + 0.2f * SpeedLevel;
            }
            if (OffHandLevel > 0)
            {
                ai.move_speed *= 1f + 0.2f * OffHandLevel;
                ExpandHeadRange(ai, 1f + 0.15f * PursuitLevel);
            }
            else if (PursuitLevel > 0)
            {
                ExpandHeadRange(ai, 1f + 0.15f * PursuitLevel);
            }
            if (AttackSpeedLevel > 0)
            {
                Animator animator = HeadAnimatorField.GetValue(ai) as Animator;
                if (animator != null)
                {
                    animator.speed *= 1f + 0.05f * AttackSpeedLevel;
                }
            }
            SingleLog.Log.LogInfo("[NECROMANCER] head " + ai.GetType().Name
                + " interval=" + ai.atk_interval + " damage=" + ai.atk_damage
                + " moveSpeed=" + ai.move_speed);
        }

        private static void ExpandHeadRange(AI_Boss_DeathSpiritFinal_Head_Base ai, float factor)
        {
            if (PursuitLevel <= 0)
            {
                return;
            }
            Transform lb = HeadRangeLbField.GetValue(ai) as Transform;
            Transform rt = HeadRangeRtField.GetValue(ai) as Transform;
            if (lb == null || rt == null)
            {
                return;
            }
            Vector3 center = (lb.position + rt.position) * 0.5f;
            lb.position = center + (lb.position - center) * factor;
            rt.position = center + (rt.position - center) * factor;
        }

        internal static int ScaleHeadAttackLimit(int value)
        {
            return value + OffHandLevel;
        }

        private static void ScaleDamageInfo(object instance, string fieldName)
        {
            if (AttackLevel <= 0)
            {
                return;
            }
            FieldInfo field = AccessTools.Field(instance.GetType(), fieldName);
            DamageInfo damage = field != null ? field.GetValue(instance) as DamageInfo : null;
            if (damage != null)
            {
                damage.damage = Mathf.Max(1, Mathf.RoundToInt(damage.damage * (1f + 0.3f * AttackLevel)));
            }
        }

        private static string ReadField(object instance, string name)
        {
            FieldInfo field = AccessTools.Field(instance.GetType(), name);
            return field != null ? field.GetValue(instance).ToString() : "missing";
        }

        private static void ScaleField(object instance, string name, float mult)
        {
            FieldInfo field = AccessTools.Field(instance.GetType(), name);
            if (field != null && field.FieldType == typeof(float))
            {
                field.SetValue(instance, (float)field.GetValue(instance) * mult);
            }
        }
    }
}
