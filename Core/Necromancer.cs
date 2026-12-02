using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>死灵：隐藏关亡灵之主（P1 / P2）专属强化数值。</summary>
    internal static class Necromancer
    {
        private static readonly FieldInfo FlyDirField = AccessTools.Field(typeof(FlyingObj), "flyDir");
        private static readonly FieldInfo SpeedVecField = AccessTools.Field(typeof(FlyingObj), "speed_vec");
        private static readonly HashSet<int> bossStatsApplied = new HashSet<int>();
        private static readonly HashSet<string> timerLogs = new HashSet<string>();
        private static readonly HashSet<string> candidateLogs = new HashSet<string>();

        internal static int CooldownLevel
        {
            get { return Active(LunaticMode.NecromancerCooldownLevel); }
        }
        internal static int SoulScytheLevel
        {
            get { return Active(LunaticMode.NecromancerSoulScytheLevel); }
        }
        internal static int ScytheArrayLevel
        {
            get { return Active(LunaticMode.NecromancerScytheArrayLevel); }
        }
        internal static int PursuitLevel
        {
            get { return Active(LunaticMode.NecromancerPursuitLevel); }
        }
        internal static int OffHandLevel
        {
            get { return Active(LunaticMode.NecromancerOffHandLevel); }
        }
        internal static int HpLevel
        {
            get { return Active(LunaticMode.NecromancerHpLevel); }
        }
        internal static int AttackLevel
        {
            get { return Active(LunaticMode.NecromancerAttackLevel); }
        }
        internal static int SpeedLevel
        {
            get { return Active(LunaticMode.NecromancerSpeedLevel); }
        }
        internal static int AttackSpeedLevel
        {
            get { return Active(LunaticMode.NecromancerAttackSpeedLevel); }
        }

        private static int Active(int level)
        {
            return LunaticMode.Enabled ? level : 0;
        }

        internal static float CooldownMult
        {
            get { return 1f - 0.12f * CooldownLevel; }
        }
        internal static float TickBoost
        {
            get { return 2f * CooldownLevel; }
        }

        internal static IEnumerator ApplyPhaseOneNextFrame(AI_Boss_DeathLord_II ai)
        {
            yield return new WaitForEndOfFrame();
            ApplyPhaseOne(ai);
        }

        internal static IEnumerator ApplyPhaseTwoNextFrame(AI_Boss_DeathLord_II_P2 ai)
        {
            yield return new WaitForEndOfFrame();
            ApplyPhaseTwo(ai);
        }

        /// <summary>P1：重击与投镰冷却，以及隐藏关 Boss 基础四维。</summary>
        internal static void ApplyPhaseOne(AI_Boss_DeathLord_II ai)
        {
            if (ai == null)
            {
                return;
            }
            ApplyMonsterStats(AccessTools.Field(typeof(AI_Boss_DeathLord_II), "monster").GetValue(ai) as Monster);
            if (CooldownLevel > 0)
            {
                ScaleField(ai, "heavyAtk_interval", CooldownMult);
                ScaleField(ai, "reaphookThrow_interval", CooldownMult);
            }
            SingleLog.Log.LogInfo("[NECROMANCER] P1 ready cooldown=" + CooldownLevel
                + " heavyInterval=" + ReadField(ai, "heavyAtk_interval")
                + " hookInterval=" + ReadField(ai, "reaphookThrow_interval"));
        }

        /// <summary>P2：追咬冷却，以及隐藏关 Boss 基础四维。</summary>
        internal static void ApplyPhaseTwo(AI_Boss_DeathLord_II_P2 ai)
        {
            if (ai == null)
            {
                return;
            }
            ApplyMonsterStats(AccessTools.Field(typeof(AI_Boss_DeathLord_II_P2), "monster").GetValue(ai) as Monster);
            if (CooldownLevel > 0)
            {
                ScaleField(ai, "biteAtk_interval", CooldownMult);
            }
            SingleLog.Log.LogInfo("[NECROMANCER] P2 ready cooldown=" + CooldownLevel
                + " biteInterval=" + ReadField(ai, "biteAtk_interval"));
        }

        /// <summary>记录实际 DeathLord 类型，但不强化非隐藏关版本。</summary>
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
            if (type.Contains("DeathLord") && candidateLogs.Add(type))
            {
                SingleLog.Log.LogInfo("[NECROMANCER] DeathLord candidate " + type);
            }
        }

        /// <summary>仅匹配隐藏关两类 AI，第三章 AI_Boss_DeathLord 不会进入这里。</summary>
        internal static void ApplyMonsterStats(Monster monster)
        {
            if (monster == null
                || (monster.GetComponent<AI_Boss_DeathLord_II>() == null
                    && monster.GetComponent<AI_Boss_DeathLord_II_P2>() == null))
            {
                return;
            }
            Teran.Creature.PropertiesInspector pi = monster.propertiesInspector;
            if (pi == null || !bossStatsApplied.Add(monster.GetInstanceID()))
            {
                return;
            }
            if (HpLevel > 0)
            {
                int hp = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * (1f + 1.0f * HpLevel)));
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
            SingleLog.Log.LogInfo("[NECROMANCER] hidden boss stats " + monster.name
                + " hp=" + pi.maxHp + " atk=" + pi.attack);
        }

        /// <summary>在原生 Update 后额外推进攻击计时，提高隐藏关 Boss 出招频率。</summary>
        internal static void BoostAttackTimer(object ai, string fieldName)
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
                field.SetValue(ai, timer - Time.deltaTime * TickBoost);
            }
            string logKey = ((UnityEngine.Object)ai).GetInstanceID() + ":" + fieldName;
            if (timerLogs.Add(logKey))
            {
                SingleLog.Log.LogInfo("[NECROMANCER] timer active " + ai.GetType().Name
                    + "." + fieldName + " value=" + timer + " extra=x" + TickBoost);
            }
        }

        internal static float ScalePursuitRange(float value)
        {
            return PursuitLevel > 0 ? value * (1f + 0.15f * PursuitLevel) : value;
        }

        /// <summary>记录投镰前的回旋镰，Postfix 只处理本次新生成的两把。</summary>
        internal static HashSet<int> CaptureReaphooks()
        {
            if (SoulScytheLevel <= 0 && ScytheArrayLevel <= 0)
            {
                return null;
            }
            HashSet<int> ids = new HashSet<int>();
            DeathLordBoomerang[] existing = Object.FindObjectsOfType<DeathLordBoomerang>();
            for (int i = 0; i < existing.Length; i++)
            {
                ids.Add(existing[i].GetInstanceID());
            }
            return ids;
        }

        /// <summary>强化本次原生双镰，并克隆额外魂镰；各客户端沿用原生本地投射物流程。</summary>
        internal static void EnhanceReaphooks(HashSet<int> previous)
        {
            if (previous == null)
            {
                return;
            }
            try
            {
                DeathLordBoomerang[] current = Object.FindObjectsOfType<DeathLordBoomerang>();
                List<DeathLordBoomerang> born = new List<DeathLordBoomerang>();
                for (int i = 0; i < current.Length; i++)
                {
                    if (!previous.Contains(current[i].GetInstanceID()))
                    {
                        born.Add(current[i]);
                    }
                }
                born.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
                float speedMult = 1f + 0.1f * SoulScytheLevel;
                for (int i = 0; i < born.Count; i++)
                {
                    DeathLordBoomerang scythe = born[i];
                    scythe.turn_timer += SoulScytheLevel;
                    scythe.fly_Dist *= 1f + 0.1f * SoulScytheLevel;
                    if (SoulScytheLevel > 0)
                    {
                        Vector3 speedVec = (Vector3)SpeedVecField.GetValue(scythe);
                        if (speedVec != Vector3.zero)
                        {
                            SpeedVecField.SetValue(scythe, speedVec * speedMult);
                        }
                        scythe.speed *= speedMult;
                    }
                }

                int extra = ScytheArrayLevel;
                for (int i = 0; born.Count > 0 && i < extra; i++)
                {
                    DeathLordBoomerang source = born[i % born.Count];
                    float sourceAngle = GetFlyAngle(source);
                    float spread = (i % 2 == 0 ? 1f : -1f) * (10f + 5f * (i / 2));
                    float targetAngle = Mathf.Clamp(sourceAngle + spread, -55f, 55f);
                    GameObject cloneObject = Object.Instantiate(source.gameObject,
                        source.transform.position, source.transform.rotation, source.transform.parent);
                    cloneObject.transform.localScale = source.transform.localScale;
                    DeathLordBoomerang clone = cloneObject.GetComponent<DeathLordBoomerang>();
                    float sourceCos = Mathf.Max(0.1f, Mathf.Cos(sourceAngle * Mathf.Deg2Rad));
                    clone.speed = source.speed / sourceCos;
                    clone.SetFlyDir(targetAngle);
                    SpeedVecField.SetValue(clone, Vector3.zero);
                }
                SingleLog.Log.LogInfo("[NECROMANCER] soul scythes native=" + born.Count
                    + " extra=" + extra + " turnBonus=" + SoulScytheLevel);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[NECROMANCER] soul scythe enhancement failed: " + ex.Message);
            }
        }

        private static float GetFlyAngle(DeathLordBoomerang scythe)
        {
            Vector3 direction = (Vector3)FlyDirField.GetValue(scythe);
            return Mathf.Atan2(direction.y, Mathf.Abs(direction.x)) * Mathf.Rad2Deg;
        }

        /// <summary>两只浮游魂侍：移动、攻击欲望、攻击距离与突进速度。</summary>
        internal static void ApplyOffHand(AI_Boss_DeathLord_II_OffHand ai)
        {
            if (ai == null || OffHandLevel <= 0)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(MonsterAI), "monster").GetValue(ai) as Monster;
            if (monster != null)
            {
                monster.MoveSpeed *= 1f + 0.2f * OffHandLevel;
            }
            FieldInfo restProb = AccessTools.Field(typeof(AI_Boss_DeathLord_II_OffHand), "rest_prob");
            int rest = (int)restProb.GetValue(ai);
            restProb.SetValue(ai, Mathf.Max(0, rest - OffHandLevel));
            SingleLog.Log.LogInfo("[NECROMANCER] offhand level=" + OffHandLevel
                + " restProb=" + restProb.GetValue(ai));
        }

        internal static float ScaleOffHandRange(float value)
        {
            return OffHandLevel > 0 ? value * (1f + 0.15f * OffHandLevel) : value;
        }

        internal static float ScaleOffHandDashSpeed(float value)
        {
            return OffHandLevel > 0 ? value * (1f + 0.15f * OffHandLevel) : value;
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
