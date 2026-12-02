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

        /// <summary>P1：缩放全部攻击/突进/技能间隔。</summary>
        internal static void ApplyPhaseOne(AI_Boss_EvilHunter ai)
        {
            if (CooldownLevel <= 0 || ai == null)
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

        /// <summary>P2：缩放攻击/技能间隔与贴身爆炸间隔。</summary>
        internal static void ApplyPhaseTwo(AI_Boss_EvilHunter_P2 ai)
        {
            if (ai == null)
            {
                return;
            }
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
