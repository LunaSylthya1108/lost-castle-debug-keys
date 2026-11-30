using System;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>
    /// 炼狱模式（Lunatic）：比游戏自带噩梦更狠。
    /// - 敌人最大生命 ×N，移动/动作速度 +X%（在 Monster.initPropertiesInspector 时施加）
    /// - 敌人打玩家伤害 ×N，玩家打敌人伤害 ×N（在 Creature.BeAttacked 时结算）
    /// - 完全关闭补给掉落（瓶罐与敌人都不掉）
    /// </summary>
    internal static class LunaticMode
    {
        private static bool supplyOverridden;
        private static int savedBreakProb;
        private static int savedEnemyProb;
        private static float nextSupplyCheck;

        internal static bool Enabled
        {
            get { return DebugPlugin.LunaticEnabled != null && DebugPlugin.LunaticEnabled.Value; }
        }
        internal static float EnemyHpMult
        {
            get { return DebugPlugin.LunaticEnemyHp != null ? Mathf.Max(1f, DebugPlugin.LunaticEnemyHp.Value) : 3f; }
        }
        internal static float SpeedAdd
        {
            get { return DebugPlugin.LunaticSpeedAdd != null ? Mathf.Max(0f, DebugPlugin.LunaticSpeedAdd.Value) : 0.4f; }
        }
        internal static float EnemyDamageMult
        {
            get { return DebugPlugin.LunaticEnemyDamage != null ? Mathf.Max(1f, DebugPlugin.LunaticEnemyDamage.Value) : 1.5f; }
        }
        internal static float PlayerDamageMult
        {
            get { return DebugPlugin.LunaticPlayerDamage != null ? Mathf.Max(0.05f, DebugPlugin.LunaticPlayerDamage.Value) : 0.7f; }
        }
        internal static bool NoSupply
        {
            get { return DebugPlugin.LunaticNoSupply != null && DebugPlugin.LunaticNoSupply.Value; }
        }

        // === 危机合约 ===
        internal static int HpLevel
        {
            get { return ClampLevel(DebugPlugin.ContractHpLevel); }
        }
        internal static int AtkLevel
        {
            get { return ClampLevel(DebugPlugin.ContractAtkLevel); }
        }
        internal static int SpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSpeedLevel); }
        }
        internal static int WeakLevel
        {
            get { return ClampLevel(DebugPlugin.ContractWeakLevel); }
        }
        internal static int CorrodeLevel
        {
            get { return ClampLevel(DebugPlugin.ContractCorrodeLevel); }
        }
        internal static int ArmorLevel
        {
            get { return ClampLevel(DebugPlugin.ContractArmorLevel); }
        }
        internal static int RegenLevel
        {
            get { return ClampLevel(DebugPlugin.ContractRegenLevel); }
        }
        internal static int FragileLevel
        {
            get { return ClampLevel(DebugPlugin.ContractFragileLevel); }
        }
        internal static bool NoSupplyUse
        {
            get { return Enabled && DebugPlugin.ContractNoSupplyUse != null && DebugPlugin.ContractNoSupplyUse.Value; }
        }
        internal static int RiskPoints
        {
            get
            {
                int n = HpLevel + AtkLevel + SpeedLevel + WeakLevel + CorrodeLevel
                    + ArmorLevel + RegenLevel + FragileLevel;
                if (NoSupplyUse) n += 2;
                return n;
            }
        }
        internal const int MaxRisk = 42;

        private static int ClampLevel(BepInEx.Configuration.ConfigEntry<int> entry)
        {
            return entry != null ? Mathf.Clamp(entry.Value, 0, 5) : 0;
        }

        /// <summary>合约叠加后的最终倍率。</summary>
        internal static float FinalEnemyHpMult
        {
            get { return EnemyHpMult * (1f + 0.4f * HpLevel); }
        }
        internal static float FinalSpeedAdd
        {
            get { return SpeedAdd + 0.15f * SpeedLevel; }
        }
        internal static float FinalEnemyDamageMult
        {
            get { return EnemyDamageMult + 0.3f * AtkLevel; }
        }
        internal static float FinalPlayerDamageMult
        {
            get { return Mathf.Max(0.05f, PlayerDamageMult * (1f - 0.15f * WeakLevel)); }
        }
        internal static float FinalEnemyArmorMult
        {
            get { return 1f + 0.3f * ArmorLevel; }
        }
        internal static float FinalPlayerTakenMult
        {
            get { return 1f + 0.1f * FragileLevel; }
        }

        /// <summary>每帧调用：维持补给掉落覆盖状态，配置关闭时还原。</summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < nextSupplyCheck)
            {
                return;
            }
            nextSupplyCheck = Time.unscaledTime + 1f;
            if (Enabled && NoSupply)
            {
                ApplyNoSupply();
            }
            else
            {
                RestoreSupply();
            }
            ApplyCorrosion();
            ApplyMonsterRegen();
        }

        /// <summary>立即执行一次（NPC 开关触发时用）。</summary>
        internal static void ForceTick()
        {
            nextSupplyCheck = 0f;
            Tick();
        }

        /// <summary>腐蚀合约：每秒按最大生命百分比扣血，最低保留 1 点。</summary>
        private static void ApplyCorrosion()
        {
            int lv = CorrodeLevel;
            if (!Enabled || lv <= 0)
            {
                return;
            }
            try
            {
                DDSystem dd = DDSystem.Instance;
                if (dd == null || dd.heros == null || dd.heros.Count == 0)
                {
                    return;
                }
                Hero h = dd.heros[0];
                if (h == null || !h.IsAlive)
                {
                    return;
                }
                var pi = h.propertiesInspector;
                if (pi == null)
                {
                    return;
                }
                int hp = pi.CurrentHp;
                if (hp <= 1)
                {
                    return;
                }
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.004f * lv));
                if (hp - dmg < 1)
                {
                    dmg = hp - 1;
                }
                pi.CurrentHp = hp - dmg;
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] corrosion failed: " + ex.Message);
            }
        }

        /// <summary>再生合约：所有存活敌人每秒回复一定比例最大生命。</summary>
        private static void ApplyMonsterRegen()
        {
            int lv = RegenLevel;
            if (!Enabled || lv <= 0)
            {
                return;
            }
            try
            {
                Monster[] monsters = UnityEngine.Object.FindObjectsOfType<Monster>();
                float pct = 0.005f * lv;
                for (int i = 0; i < monsters.Length; i++)
                {
                    Monster m = monsters[i];
                    if (m == null || !m.IsAlive)
                    {
                        continue;
                    }
                    var pi = m.propertiesInspector;
                    if (pi == null || pi.CurrentHp >= pi.maxHp)
                    {
                        continue;
                    }
                    int add = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * pct));
                    pi.CurrentHp = Mathf.Min(pi.maxHp, pi.CurrentHp + add);
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] regen failed: " + ex.Message);
            }
        }

        /// <summary>开关关闭时调用，保证补给概率还原。</summary>
        internal static void Reset()
        {
            RestoreSupply();
            nextSupplyCheck = 0f;
        }

        /// <summary>Monster.initPropertiesInspector Postfix：按倍率强化怪物。</summary>
        internal static void ScaleMonster(Monster m)
        {
            if (!Enabled || m == null)
            {
                return;
            }
            try
            {
                var pi = m.propertiesInspector;
                if (pi == null)
                {
                    return;
                }
                int hp = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * FinalEnemyHpMult));
                pi.maxHp = hp;
                pi.CurrentHp = hp;

                float add = FinalSpeedAdd;
                if (add > 0f)
                {
                    m.moveSpeed_factor *= (1f + add);
                    m.multiplyAnimSpeedFactor(1f + add);
                }
                float armor = FinalEnemyArmorMult;
                if (armor > 1f)
                {
                    pi.defence = Mathf.Max(0, Mathf.RoundToInt(pi.defence * armor));
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] scale monster failed: " + ex.Message);
            }
        }

        /// <summary>Creature.BeAttacked Prefix：按阵营缩放伤害。</summary>
        internal static void ScaleDamage(Creature victim, AttackInfo info)
        {
            if (!Enabled || victim == null || info == null || info.attacker == null)
            {
                return;
            }
            try
            {
                Transform atk = info.attacker;
                if (atk == null || atk == victim.transform)
                {
                    return;
                }
                HeroBase heroAtk = atk.GetComponentInParent<HeroBase>();
                if (victim is HeroBase)
                {
                    // 玩家/友军打玩家 → 不缩放
                    if (heroAtk != null)
                    {
                        return;
                    }
                    float m = FinalEnemyDamageMult * FinalPlayerTakenMult;
                    info.origin_damage = Mathf.Max(1, Mathf.RoundToInt(info.origin_damage * m));
                }
                else if (heroAtk != null)
                {
                    float m = FinalPlayerDamageMult;
                    info.origin_damage = Mathf.Max(1, Mathf.RoundToInt(info.origin_damage * m));
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] scale damage failed: " + ex.Message);
            }
        }

        private static SuppliesDropSys GetSupplySys()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.itemDropSys == null)
            {
                return null;
            }
            return dd.itemDropSys.supply_dropSys;
        }

        private static void ApplyNoSupply()
        {
            SuppliesDropSys sys = GetSupplySys();
            if (sys == null)
            {
                return;
            }
            if (!supplyOverridden)
            {
                savedBreakProb = sys.supply_drop_prob_forBreakEntity;
                savedEnemyProb = sys.supply_drop_prob_forEnemy;
                supplyOverridden = true;
                SingleLog.Log.LogInfo("[LUNATIC] supply drops disabled (was break=" + savedBreakProb
                    + " enemy=" + savedEnemyProb + ")");
            }
            if (sys.supply_drop_prob_forBreakEntity != 0)
            {
                sys.supply_drop_prob_forBreakEntity = 0;
            }
            if (sys.supply_drop_prob_forEnemy != 0)
            {
                sys.supply_drop_prob_forEnemy = 0;
            }
        }

        private static void RestoreSupply()
        {
            if (!supplyOverridden)
            {
                return;
            }
            supplyOverridden = false;
            try
            {
                SuppliesDropSys sys = GetSupplySys();
                if (sys != null)
                {
                    sys.supply_drop_prob_forBreakEntity = savedBreakProb;
                    sys.supply_drop_prob_forEnemy = savedEnemyProb;
                    SingleLog.Log.LogInfo("[LUNATIC] supply drops restored (break=" + savedBreakProb
                        + " enemy=" + savedEnemyProb + ")");
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] restore supply failed: " + ex.Message);
            }
        }
    }
}
