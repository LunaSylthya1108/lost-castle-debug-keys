using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>黑幕：大领主哈伍德（EvilEarl P1 / P2 / P3）专属强化数值。</summary>
    internal static class BlackCurtain
    {
        /// <summary>词条只在炼狱模式开启时生效。</summary>
        private static int Active(int level)
        {
            return LunaticMode.Enabled ? level : 0;
        }

        internal static int BulletLevel
        {
            get { return Active(LunaticMode.BlackBulletLevel); }
        }
        internal static int CrystalLevel
        {
            get { return Active(LunaticMode.BlackCrystalLevel); }
        }
        internal static int BlinkLevel
        {
            get { return Active(LunaticMode.BlackBlinkLevel); }
        }
        internal static int BurstLevel
        {
            get { return Active(LunaticMode.BlackBurstLevel); }
        }
        internal static int ShockwaveLevel
        {
            get { return Active(LunaticMode.BlackShockwaveLevel); }
        }
        internal static int LaserLevel
        {
            get { return Active(LunaticMode.BlackLaserLevel); }
        }
        internal static int ClapLevel
        {
            get { return Active(LunaticMode.BlackClapLevel); }
        }
        internal static int FanLevel
        {
            get { return Active(LunaticMode.BlackFanLevel); }
        }
        internal static int StormLevel
        {
            get { return Active(LunaticMode.BlackStormLevel); }
        }
        internal static int FloodLevel
        {
            get { return Active(LunaticMode.BlackFloodLevel); }
        }
        internal static int HpLevel
        {
            get { return Active(LunaticMode.BlackHpLevel); }
        }
        internal static int AttackLevel
        {
            get { return Active(LunaticMode.BlackAttackLevel); }
        }
        internal static int SpeedLevel
        {
            get { return Active(LunaticMode.BlackSpeedLevel); }
        }
        internal static int AttackSpeedLevel
        {
            get { return Active(LunaticMode.BlackAttackSpeedLevel); }
        }

        /// <summary>一阶段暗弹间隔倍率，原生 3 秒。</summary>
        internal static float BulletIntervalMult
        {
            get { return 1f - 0.08f * BulletLevel; }
        }
        /// <summary>一阶段水晶冷却倍率，原生 10 秒。</summary>
        internal static float CrystalCooldownMult
        {
            get { return 1f - 0.08f * CrystalLevel; }
        }
        /// <summary>水晶发射弹幕间隔倍率，原生 2.5 秒。</summary>
        internal static float CrystalBurstMult
        {
            get { return 1f - 0.1f * CrystalLevel; }
        }
        /// <summary>一阶段瞬影间隔倍率，原生 5 秒。</summary>
        internal static float BlinkIntervalMult
        {
            get { return 1f - 0.1f * BlinkLevel; }
        }
        /// <summary>一阶段周身魔爆额外圈数（每圈 6 个落点）。</summary>
        internal static int ExtraBurstRings
        {
            get { return BurstLevel; }
        }
        /// <summary>二阶段地裂冲击间隔倍率，原生 6 秒。</summary>
        internal static float ShockwaveIntervalMult
        {
            get { return 1f - 0.08f * ShockwaveLevel; }
        }
        /// <summary>二阶段湮灭光柱间隔倍率，原生 8 秒。</summary>
        internal static float LaserIntervalMult
        {
            get { return 1f - 0.08f * LaserLevel; }
        }
        /// <summary>二阶段连射间隔倍率，原生 4 秒。</summary>
        internal static float ShootIntervalMult
        {
            get { return 1f - 0.08f * LaserLevel; }
        }
        /// <summary>二阶段重锤间隔倍率，原生 5 秒。</summary>
        internal static float ClapIntervalMult
        {
            get { return 1f - 0.08f * ClapLevel; }
        }
        /// <summary>二阶段震地伤害倍率，原生 1.1 倍。</summary>
        internal static float QuakeDamageMult
        {
            get { return 1.1f * (1f + 0.2f * ClapLevel); }
        }
        /// <summary>二阶段扇形魔爆判定概率，原生 60%。</summary>
        internal static int FanChance
        {
            get { return Mathf.Min(100, 60 + 8 * FanLevel); }
        }
        /// <summary>三阶段魔弹间隔倍率，原生 0.5 秒。</summary>
        internal static float StormIntervalMult
        {
            get { return Mathf.Max(0.35f, 1f - 0.1f * StormLevel); }
        }
        /// <summary>三阶段每次魔爆最少个数，原生 3。</summary>
        internal static int ExplosionMin
        {
            get { return 3 + FloodLevel; }
        }
        /// <summary>三阶段每次魔爆最多个数，原生 5（不包含）。</summary>
        internal static int ExplosionMax
        {
            get { return 5 + FloodLevel; }
        }
        /// <summary>三阶段魔爆间隔倍率，原生 1 秒。</summary>
        internal static float ExplosionIntervalMult
        {
            get { return 1f - 0.1f * FloodLevel; }
        }

        private static float Scale(float value, float mult)
        {
            return Mathf.Max(0.15f, value * mult);
        }

        /// <summary>一阶段：暗弹 / 水晶 / 瞬影间隔与基础四维。</summary>
        internal static void ApplyPhaseOne(AI_Boss_EvilEarl ai)
        {
            if (ai == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_EvilEarl), "monster").GetValue(ai) as Monster;
            ApplyStats(monster);
            ScaleField(ai, "cast_bullet_interval", BulletIntervalMult);
            ScaleField(ai, "cast_crystal_interval", CrystalCooldownMult);
            ScaleField(ai, "cast_crystal_bullet_interval", CrystalBurstMult);
            ScaleField(ai, "cast_blink_interval", BlinkIntervalMult);
        }

        /// <summary>二阶段：地裂 / 光柱 / 连射 / 重锤间隔与基础四维。</summary>
        internal static void ApplyPhaseTwo(AI_Boss_EvilEarl_P2 ai)
        {
            if (ai == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_EvilEarl_P2), "monster").GetValue(ai) as Monster;
            ApplyStats(monster);
            ScaleField(ai, "cast_shockwave_interval", ShockwaveIntervalMult);
            ScaleField(ai, "cast_laser_interval", LaserIntervalMult);
            ScaleField(ai, "cast_shoot_bullet_interval", ShootIntervalMult);
            ScaleField(ai, "cast_heavy_clap_interval", ClapIntervalMult);
        }

        /// <summary>三阶段：魔弹 / 魔爆间隔与基础四维。</summary>
        internal static void ApplyPhaseThree(AI_Boss_EvilEarl_P3 ai)
        {
            if (ai == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_EvilEarl_P3), "monster").GetValue(ai) as Monster;
            ApplyStats(monster);
            ScaleField(ai, "cast_shoot_bullet_interval", StormIntervalMult);
            ScaleField(ai, "cast_explosion_interval", ExplosionIntervalMult);
        }

        private static void ScaleField(object instance, string name, float mult)
        {
            if (Mathf.Approximately(mult, 1f))
            {
                return;
            }
            FieldInfo field = AccessTools.Field(instance.GetType(), name);
            if (field == null || field.FieldType != typeof(float))
            {
                return;
            }
            field.SetValue(instance, Scale((float)field.GetValue(instance), mult));
        }

        private static readonly HashSet<int> statsApplied = new HashSet<int>();

        /// <summary>基础四维：生命、攻击、移速、攻速；三阶段各自实例分别生效。</summary>
        private static void ApplyStats(Monster monster)
        {
            if (monster == null)
            {
                return;
            }
            if (!statsApplied.Add(monster.GetInstanceID()))
            {
                return;
            }
            Creature.PropertiesInspector pi = monster.propertiesInspector;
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
                monster.moveSpeed_factor *= 1f + 0.2f * SpeedLevel;
            }
            if (AttackSpeedLevel > 0)
            {
                monster.multiplyAnimSpeedFactor(1f + 0.05f * AttackSpeedLevel);
            }
            SingleLog.Log.LogInfo("[BLACKCURTAIN] boss stats hp=" + pi.maxHp + " atk=" + pi.attack);
        }

        private static DDSystem system;

        private static DDSystem System
        {
            get
            {
                if (system == null)
                {
                    GameObject go = GameObject.Find("system");
                    if (go != null)
                    {
                        system = go.GetComponent<DDSystem>();
                    }
                }
                return system;
            }
        }

        /// <summary>一阶段周身魔爆：满级追加若干圈，每圈沿用原生 6 个落点。</summary>
        internal static void ExtraBurst(AI_Boss_EvilEarl ai, Vector3 center)
        {
            int rings = ExtraBurstRings;
            if (rings <= 0 || ai == null || System == null)
            {
                return;
            }
            Monster monster = AccessTools.Field(typeof(AI_Boss_EvilEarl), "monster").GetValue(ai) as Monster;
            if (monster == null)
            {
                return;
            }
            int damage = monster.propertiesInspector.attack;
            int dir = monster.getDir();
            for (int r = 1; r <= rings; r++)
            {
                float radius = 1.5f + 1.2f * r;
                for (int i = 0; i < 6; i++)
                {
                    float angle = Mathf.PI * 2f * i / 6f;
                    Vector2 pos = new Vector2(center.x + Mathf.Cos(angle) * radius * dir,
                        center.y + Mathf.Sin(angle) * radius * 0.45f);
                    SpawnExplosion(pos, damage);
                }
            }
            SingleLog.Log.LogInfo("[BLACKCURTAIN] extra burst rings=" + rings + " dmg=" + damage);
        }

        private static void SpawnExplosion(Vector2 pos, int damage)
        {
            DDSystem dd = System;
            if (dd == null || dd.effectsMgr == null)
            {
                return;
            }
            GameObject effect = dd.effectsMgr.getEffectByName("demon_power_explode");
            if (effect == null)
            {
                return;
            }
            effect.transform.position = pos;
            Transform dmg = effect.transform.Find("noumenon/damageObject");
            if (dmg == null)
            {
                return;
            }
            DamageInfo info = dmg.GetComponent<DamageInfo>();
            if (info == null)
            {
                return;
            }
            info.damage = damage;
            info.tag = "eDamage_collider";
        }
    }
}
