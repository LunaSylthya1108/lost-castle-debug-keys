using System.Reflection;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>君临：堕落的宝藏猎人（P1 / P2）专属强化数值。</summary>
    internal static class Overlord
    {
        internal static int CooldownLevel
        {
            get { return Active(LunaticMode.OverlordCooldownLevel); }
        }
        internal static int BarrageLevel
        {
            get { return Active(LunaticMode.OverlordBarrageLevel); }
        }
        internal static int BlastLevel
        {
            get { return Active(LunaticMode.OverlordBlastLevel); }
        }
        internal static int PursuitLevel
        {
            get { return Active(LunaticMode.OverlordPursuitLevel); }
        }
        internal static int HardnessLevel
        {
            get { return Active(LunaticMode.OverlordHardnessLevel); }
        }
        internal static int HpLevel
        {
            get { return Active(LunaticMode.OverlordHpLevel); }
        }
        internal static int AttackLevel
        {
            get { return Active(LunaticMode.OverlordAttackLevel); }
        }
        internal static int SpeedLevel
        {
            get { return Active(LunaticMode.OverlordSpeedLevel); }
        }
        internal static int AttackSpeedLevel
        {
            get { return Active(LunaticMode.OverlordAttackSpeedLevel); }
        }
        internal static int PierceLevel
        {
            get { return Active(LunaticMode.OverlordPierceLevel); }
        }
        internal static int NoFallLevel
        {
            get { return Active(LunaticMode.OverlordNoFallLevel); }
        }
        internal static int PhaseGuardLevel
        {
            get { return Active(LunaticMode.OverlordPhaseGuardLevel); }
        }

        /// <summary>词条只在炼狱模式开启时生效。</summary>
        private static int Active(int level)
        {
            return LunaticMode.Enabled ? level : 0;
        }

        /// <summary>全部技能冷却倍率，满级 0.6。</summary>
        internal static float CooldownMult
        {
            get { return 1f - 0.08f * CooldownLevel; }
        }
        /// <summary>箭雨支数，原生 30。</summary>
        internal static int ArrowCount
        {
            get { return 30 + 6 * BarrageLevel; }
        }
        /// <summary>箭雨落点椭圆半径，原生 2.5。</summary>
        internal static float ArrowRadius
        {
            get { return 2.5f * (1f + 0.1f * BarrageLevel); }
        }
        /// <summary>P2 每波水晶弹数量，原生 8。</summary>
        internal static int BulletsPerWave
        {
            get { return 8 + 2 * BarrageLevel; }
        }
        /// <summary>P2 贴身爆炸间隔倍率，原生 1 秒。</summary>
        internal static float NearbyIntervalMult
        {
            get { return 1f - 0.12f * BlastLevel; }
        }
        /// <summary>P2 贴身爆炸落点横向偏移，原生 ±3。</summary>
        internal static float NearbyOffset
        {
            get { return 3f * (1f + 0.12f * BlastLevel); }
        }
        internal static float NearbyOffsetNeg
        {
            get { return -NearbyOffset; }
        }
        internal static float DashRange25
        {
            get { return 2.5f * (1f + 0.15f * PursuitLevel); }
        }
        internal static float DashRange2
        {
            get { return 2f * (1f + 0.15f * PursuitLevel); }
        }
        internal static float DashRange3
        {
            get { return 3f * (1f + 0.15f * PursuitLevel); }
        }
        /// <summary>换武器所需 attack3 次数，原生 2；3 级起每次换。</summary>
        internal static int ClassChangeSteps
        {
            get { return PursuitLevel >= 3 ? 1 : 2; }
        }
        internal static float HardValueMult
        {
            get { return 1f + 0.2f * HardnessLevel; }
        }

        internal static int ScaleHardValue(int value)
        {
            return HardnessLevel > 0 ? Mathf.Max(1, Mathf.RoundToInt(value * HardValueMult)) : value;
        }

        /// <summary>P1：缩放全部攻击/突进/技能间隔与基础四维。</summary>
        internal static void ApplyPhaseOne(AI_Boss_EvilHunter ai)
        {
            if (ai == null)
            {
                return;
            }
            ApplyMonsterStats(AccessTools.Field(typeof(AI_Boss_EvilHunter), "monster").GetValue(ai) as Monster);
            if (CooldownLevel <= 0)
            {
                return;
            }
            float m = CooldownMult;
            ScaleField(ai, "cast_attack0_interval", m);
            ScaleField(ai, "cast_attack1_interval", m);
            ScaleField(ai, "cast_attack2_interval", m);
            ScaleField(ai, "cast_attack3_interval", m);
            ScaleField(ai, "cast_dashAtk_interval", m);
            ScaleField(ai, "cast_skill_interval", m);
        }

        /// <summary>P2：缩放攻击/技能间隔、贴身爆炸间隔与基础四维。</summary>
        internal static void ApplyPhaseTwo(AI_Boss_EvilHunter_P2 ai)
        {
            if (ai == null)
            {
                return;
            }
            ApplyMonsterStats(AccessTools.Field(typeof(AI_Boss_EvilHunter_P2), "monster").GetValue(ai) as Monster);
            if (CooldownLevel > 0)
            {
                float m = CooldownMult;
                ScaleField(ai, "cast_attack0_interval", m);
                ScaleField(ai, "cast_attack1_interval", m);
                ScaleField(ai, "cast_attack2_interval", m);
                ScaleField(ai, "cast_attack3_interval", m);
                ScaleField(ai, "cast_skill_interval", m);
            }
            if (BlastLevel > 0)
            {
                ScaleField(ai, "cast_nearby_explosion_interval", NearbyIntervalMult);
            }
            if (PhaseGuardLevel > 0)
            {
                Monster monster = AccessTools.Field(typeof(AI_Boss_EvilHunter_P2), "monster").GetValue(ai) as Monster;
                MarkInvincible(monster);
            }
        }

        /// <summary>基础四维：生命、攻击、移速、攻速。</summary>
        private static void ApplyBaseStats(Monster monster)
        {
            if (monster == null)
            {
                return;
            }
            Teran.Creature.PropertiesInspector pi = monster.propertiesInspector;
            if (pi == null)
            {
                return;
            }
            if (HpLevel > 0)
            {
                int hp = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * (1f + 0.4f * HpLevel)));
                pi.maxHp = hp;
                pi.CurrentHp = hp;
            }
            if (AttackLevel > 0)
            {
                pi.attack = Mathf.Max(1, Mathf.RoundToInt(pi.attack * (1f + 0.3f * AttackLevel)));
            }
            if (SpeedLevel > 0)
            {
                monster.moveSpeed_factor *= (1f + 0.2f * SpeedLevel);
            }
            if (AttackSpeedLevel > 0)
            {
                monster.multiplyAnimSpeedFactor(1f + 0.05f * AttackSpeedLevel);
            }
            if (NoFallLevel > 0)
            {
                monster.m_isCanFellDown = false;
            }
        }

        private static readonly System.Collections.Generic.HashSet<int> bossStatsApplied =
            new System.Collections.Generic.HashSet<int>();

        /// <summary>宝藏猎人初始化属性后应用基础四维；两阶段都走这里，按实例去重。</summary>
        internal static void ApplyMonsterStats(Monster monster)
        {
            if (monster == null)
            {
                return;
            }
            if (monster.GetComponent<AI_Boss_EvilHunter>() == null
                && monster.GetComponent<AI_Boss_EvilHunter_P2>() == null)
            {
                return;
            }
            if (!bossStatsApplied.Add(monster.GetInstanceID()))
            {
                return;
            }
            ApplyBaseStats(monster);
            SingleLog.Log.LogInfo("[OVERLORD] boss stats hp=" + monster.propertiesInspector.maxHp
                + " atk=" + monster.propertiesInspector.attack);
        }

        private static readonly System.Collections.Generic.Dictionary<int, float> invincibleUntil =
            new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>二阶段开场无敌 15 秒。</summary>
        private static void MarkInvincible(Monster monster)
        {
            if (monster == null)
            {
                return;
            }
            invincibleUntil[monster.GetInstanceID()] = Time.time + 15f;
            SingleLog.Log.LogInfo("[OVERLORD] phase 2 invincible 15s");
        }

        /// <summary>受击拦截：二阶段开场 15 秒内免疫伤害。</summary>
        internal static bool IsInvincible(Creature creature)
        {
            if (PhaseGuardLevel <= 0 || creature == null)
            {
                return false;
            }
            int id = creature.GetInstanceID();
            float until;
            if (!invincibleUntil.TryGetValue(id, out until))
            {
                return false;
            }
            if (Time.time >= until)
            {
                invincibleUntil.Remove(id);
                return false;
            }
            return true;
        }

        /// <summary>弓箭手的箭是否按穿刺处理。</summary>
        internal static bool ArrowPierces(FlyingObj arrow)
        {
            if (PierceLevel <= 0 || arrow == null)
            {
                return false;
            }
            Transform owner = arrow.damageSourceInfo.owner;
            if (owner == null)
            {
                FieldInfo ownerField = AccessTools.Field(typeof(FlyingObj), "owner");
                GameObject go = ownerField != null ? ownerField.GetValue(arrow) as GameObject : null;
                if (go != null)
                {
                    owner = go.transform;
                }
            }
            return owner != null && owner.GetComponentInParent<AI_Boss_EvilHunter>() != null;
        }

        /// <summary>攻击计时额外推进倍率：每级 +50%，满级 3 倍。</summary>
        internal static float TickBoost
        {
            get { return 0.5f * CooldownLevel; }
        }

        /// <summary>在原生 Update 之后额外推进攻击计时，直接提高出招频率。</summary>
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
            if (timer <= 0f)
            {
                return;
            }
            field.SetValue(ai, timer - Time.deltaTime * TickBoost);
        }

        private static void ScaleField(object instance, string name, float mult)
        {
            FieldInfo field = AccessTools.Field(instance.GetType(), name);
            if (field == null || field.FieldType != typeof(float))
            {
                return;
            }
            float value = (float)field.GetValue(instance);
            field.SetValue(instance, value * mult);
        }
    }
}
