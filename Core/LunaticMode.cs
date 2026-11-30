using System;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        private static HeroBase burdenHero;
        private static bool burdenApplied;
        private static float burdenFactor = 1f;
        private static float timeRemaining;
        private static int timeLimitCachedLevel = -1;
        private static int timePenaltyHp;
        private static int pendingRoomHeal;
        private static readonly System.Collections.Generic.HashSet<int> eliteApplied =
            new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> exploded =
            new System.Collections.Generic.HashSet<int>();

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
        internal static int FrenzyLevel
        {
            get { return ClampLevel(DebugPlugin.ContractFrenzyLevel); }
        }
        internal static int TimeLimitLevel
        {
            get { return ClampLevel(DebugPlugin.ContractTimeLimitLevel, 3); }
        }
        internal static int EliteLevel
        {
            get { return ClampLevel(DebugPlugin.ContractEliteLevel); }
        }
        internal static int BurdenLevel
        {
            get { return ClampLevel(DebugPlugin.ContractBurdenLevel); }
        }
        internal static int ReflectLevel
        {
            get { return ClampLevel(DebugPlugin.ContractReflectLevel); }
        }
        internal static int SuicideLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSuicideLevel); }
        }
        internal static int BarrenLevel
        {
            get { return ClampLevel(DebugPlugin.ContractBarrenLevel); }
        }
        internal static int RiskPoints
        {
            get
            {
                return HpLevel + AtkLevel + SpeedLevel + WeakLevel + CorrodeLevel
                    + ArmorLevel + RegenLevel + FragileLevel
                    + FrenzyLevel + TimeLimitLevel + EliteLevel + BurdenLevel
                    + ReflectLevel + SuicideLevel + BarrenLevel;
            }
        }
        internal const int MaxRisk = 73;

        /// <summary>按总风险折算的合约评级（仅展示）。</summary>
        internal static string RiskRating
        {
            get
            {
                float r = (float)RiskPoints / MaxRisk;
                if (r >= 0.8f) return "S";
                if (r >= 0.6f) return "A";
                if (r >= 0.4f) return "B";
                if (r >= 0.2f) return "C";
                return "D";
            }
        }

        private static int ClampLevel(BepInEx.Configuration.ConfigEntry<int> entry, int max = 5)
        {
            return entry != null ? Mathf.Clamp(entry.Value, 0, max) : 0;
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
        /// <summary>狂乱：敌人残血时的额外伤害倍率。</summary>
        internal static float FinalFrenzyMult
        {
            get { return 1f + 0.5f * FrenzyLevel; }
        }
        /// <summary>负重：我方移速/攻速倍率。</summary>
        internal static float FinalBurdenFactor
        {
            get { return Mathf.Max(0.35f, 1f - 0.08f * BurdenLevel); }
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
            ApplyBurden();
            TickTimeLimit();
            ApplyPendingRoomHeal();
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
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.001f * lv));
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
            RevertBurden();
            exploded.Clear();
            eliteApplied.Clear();
            timeRemaining = 0f;
            timeLimitCachedLevel = -1;
            timePenaltyHp = 0;
            pendingRoomHeal = 0;
            nextSupplyCheck = 0f;
        }

        /// <summary>换关时重置限时与一次性状态；时限扣掉的血量留到下一个房间恢复。</summary>
        internal static void OnSceneChanged()
        {
            if (timePenaltyHp > 0)
            {
                pendingRoomHeal += timePenaltyHp;
                timePenaltyHp = 0;
            }
            exploded.Clear();
            eliteApplied.Clear();
            timeRemaining = 0f;
            timeLimitCachedLevel = -1;
        }

        /// <summary>进入下一个房间后，把上个房间因超时损失的生命补回（不超过上限）。</summary>
        private static void ApplyPendingRoomHeal()
        {
            if (pendingRoomHeal <= 0)
            {
                return;
            }
            Hero h = GetHero();
            if (h == null || !h.IsAlive)
            {
                return;
            }
            try
            {
                var pi = h.propertiesInspector;
                if (pi == null)
                {
                    return;
                }
                int hp = Mathf.Min(pi.maxHp, pi.CurrentHp + pendingRoomHeal);
                pi.CurrentHp = hp;
                SingleLog.Log.LogInfo("[LUNATIC] room transition heal +" + pendingRoomHeal + " -> hp=" + hp);
                pendingRoomHeal = 0;
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] room heal failed: " + ex.Message);
            }
        }

        internal static float TimeRemaining
        {
            get { return Mathf.Max(0f, timeRemaining); }
        }

        /// <summary>当前是否处于准备房间/菜单等不计时场景。</summary>
        internal static bool TimerPaused
        {
            get { return !IsDungeonScene(CurrentSceneName()); }
        }

        private static string CurrentSceneName()
        {
            try
            {
                return SceneManager.GetActiveScene().name;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>只有真正的关卡场景才计时（排除 StartStage 准备房间、主菜单、剧情场景）。</summary>
        private static bool IsDungeonScene(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            string n = name.ToLowerInvariant();
            return n.StartsWith("level") || n.StartsWith("boss")
                || n.StartsWith("pvp") || n.StartsWith("challengestage");
        }

        private static float TimeLimitSeconds
        {
            get
            {
                switch (TimeLimitLevel)
                {
                    case 1: return 300f;
                    case 2: return 240f;
                    case 3: return 180f;
                    default: return 0f;
                }
            }
        }

        private static Hero GetHero()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null || dd.heros.Count == 0)
            {
                return null;
            }
            return dd.heros[0];
        }

        /// <summary>时限合约：倒计时结束后每秒扣 1% 最大生命，最低保留 1 点。</summary>
        private static void TickTimeLimit()
        {
            int lv = TimeLimitLevel;
            if (!Enabled || lv <= 0)
            {
                timeRemaining = 0f;
                timeLimitCachedLevel = -1;
                return;
            }
            // 准备房间/菜单/剧情场景不计时，进入关卡后重新起步
            if (!IsDungeonScene(CurrentSceneName()))
            {
                timeRemaining = 0f;
                timeLimitCachedLevel = -1;
                return;
            }
            Hero h = GetHero();
            if (h == null || !h.IsAlive)
            {
                return;
            }
            if (timeLimitCachedLevel != lv)
            {
                timeLimitCachedLevel = lv;
                timeRemaining = TimeLimitSeconds;
                SingleLog.Log.LogInfo("[LUNATIC] time limit " + TimeLimitSeconds + "s");
            }
            if (timeRemaining > 0f)
            {
                timeRemaining = Mathf.Max(0f, timeRemaining - 1f);
                return;
            }
            try
            {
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
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.01f));
                if (hp - dmg < 1)
                {
                    dmg = hp - 1;
                }
                pi.CurrentHp = hp - dmg;
                timePenaltyHp += dmg;
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] time limit tick failed: " + ex.Message);
            }
        }

        /// <summary>负重合约：按等级削减我方移速与动作/攻速。</summary>
        private static void ApplyBurden()
        {
            int lv = BurdenLevel;
            Hero h = Enabled && lv > 0 ? GetHero() : null;
            bool want = h != null && h.IsAlive;
            float factor = FinalBurdenFactor;
            if (burdenApplied && (!want || burdenHero != h || !Mathf.Approximately(burdenFactor, factor)))
            {
                RevertBurden();
            }
            if (!want || burdenApplied)
            {
                return;
            }
            try
            {
                burdenHero = h;
                burdenApplied = true;
                burdenFactor = factor;
                h.moveSpeed_factor *= factor;
                h.multiplyAnimSpeedFactor(factor);
                SingleLog.Log.LogInfo("[LUNATIC] burden applied x" + factor.ToString("F2"));
            }
            catch (Exception ex)
            {
                burdenApplied = false;
                burdenHero = null;
                SingleLog.Log.LogWarning("[LUNATIC] burden apply failed: " + ex.Message);
            }
        }

        private static void RevertBurden()
        {
            if (!burdenApplied)
            {
                return;
            }
            burdenApplied = false;
            try
            {
                if (burdenHero != null)
                {
                    burdenHero.moveSpeed_factor /= Mathf.Max(0.01f, burdenFactor);
                    burdenHero.multiplyAnimSpeedFactor(1f / Mathf.Max(0.01f, burdenFactor));
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] burden revert failed: " + ex.Message);
            }
            burdenHero = null;
        }

        /// <summary>贫瘠合约：按概率抑制金币/装备掉落。</summary>
        internal static bool ShouldSuppressDrop()
        {
            int lv = BarrenLevel;
            if (!Enabled || lv <= 0)
            {
                return false;
            }
            return UnityEngine.Random.value < 0.12f * lv;
        }

        /// <summary>自爆合约：敌人死亡时对周围英雄造成伤害。</summary>
        internal static void OnMonsterDied(Monster m)
        {
            if (!Enabled || m == null)
            {
                return;
            }
            int lv = SuicideLevel;
            if (lv <= 0)
            {
                return;
            }
            if (!exploded.Add(m.GetInstanceID()))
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
                int baseDmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.04f * lv));
                Vector3 pos = m.transform.position;
                DDSystem dd = DDSystem.Instance;
                if (dd == null || dd.heros == null)
                {
                    return;
                }
                for (int i = 0; i < dd.heros.Count; i++)
                {
                    Hero h = dd.heros[i];
                    if (h == null || !h.IsAlive)
                    {
                        continue;
                    }
                    Vector3 hpos = h.transform.position;
                    float dx = hpos.x - pos.x;
                    float dy = hpos.y - pos.y;
                    if (dx * dx + dy * dy > 9f)
                    {
                        continue;
                    }
                    var hpi = h.propertiesInspector;
                    if (hpi == null)
                    {
                        continue;
                    }
                    int hp = hpi.CurrentHp;
                    if (hp <= 1)
                    {
                        continue;
                    }
                    int dmg = Mathf.Min(baseDmg, Mathf.Max(1, Mathf.RoundToInt(hpi.maxHp * 0.5f)));
                    hpi.CurrentHp = Mathf.Max(1, hp - dmg);
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] suicide explode failed: " + ex.Message);
            }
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

                int eliteLv = EliteLevel;
                if (eliteLv > 0 && !m.m_isBoss && UnityEngine.Random.value < 0.08f * eliteLv)
                {
                    if (eliteApplied.Add(m.GetInstanceID()))
                    {
                        int eliteHp = Mathf.Max(1, pi.maxHp * 2);
                        pi.maxHp = eliteHp;
                        pi.CurrentHp = eliteHp;
                        pi.attack = Mathf.Max(1, Mathf.RoundToInt(pi.attack * 1.5f));
                        m.transform.localScale *= 1.2f;
                        TintGold(m);
                        SingleLog.Log.LogInfo("[LUNATIC] elite " + m.name + " hp=" + eliteHp);
                    }
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] scale monster failed: " + ex.Message);
            }
        }

        /// <summary>精英化标记：把怪物所有 Sprite 染成金色。</summary>
        private static void TintGold(Monster m)
        {
            try
            {
                SpriteRenderer[] list = m.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < list.Length; i++)
                {
                    SpriteRenderer sr = list[i];
                    if (sr == null)
                    {
                        continue;
                    }
                    Color c = sr.color;
                    sr.color = new Color(Mathf.Min(1f, c.r), c.g * 0.82f, c.b * 0.3f, c.a);
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] elite tint failed: " + ex.Message);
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
                    // 狂乱：攻击者残血时额外增伤
                    if (FrenzyLevel > 0)
                    {
                        Monster fm = atk.GetComponentInParent<Monster>();
                        if (fm != null && fm.IsAlive)
                        {
                            var fpi = fm.propertiesInspector;
                            if (fpi != null && fpi.maxHp > 0
                                && fpi.CurrentHp <= Mathf.RoundToInt(fpi.maxHp * 0.3f))
                            {
                                m *= FinalFrenzyMult;
                            }
                        }
                    }
                    info.origin_damage = Mathf.Max(1, Mathf.RoundToInt(info.origin_damage * m));
                }
                else if (heroAtk != null)
                {
                    float m = FinalPlayerDamageMult;
                    info.origin_damage = Mathf.Max(1, Mathf.RoundToInt(info.origin_damage * m));
                    ApplyReflect(heroAtk, info.origin_damage);
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] scale damage failed: " + ex.Message);
            }
        }

        /// <summary>荆棘合约：我方攻击敌人时按伤害比例反噬自身，最低保留 1 点生命。</summary>
        private static void ApplyReflect(HeroBase h, int damage)
        {
            int lv = ReflectLevel;
            if (!Enabled || lv <= 0 || h == null || damage <= 0)
            {
                return;
            }
            try
            {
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
                int dmg = Mathf.Max(1, Mathf.RoundToInt(damage * 0.03f * lv));
                pi.CurrentHp = Mathf.Max(1, hp - dmg);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] reflect failed: " + ex.Message);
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
