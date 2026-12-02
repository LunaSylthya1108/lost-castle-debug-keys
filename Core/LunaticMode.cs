using System;
using System.Collections;
using HarmonyLib;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostCastleDebug
{
    /// <summary>
    /// 炼狱模式（Lunatic）：比游戏自带噩梦更狠。
    /// - 敌人最大生命 ×N，移动/动作速度 +X%（在 Monster.initPropertiesInspector 时施加）
    /// - 敌人打玩家伤害 ×N，玩家打敌人伤害 ×N（在 Creature.BeAttacked 时结算）
    /// </summary>
    internal static class LunaticMode
    {
        private static float nextTickAt;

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
        private static readonly System.Collections.Generic.HashSet<int> rewardedStages =
            new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> forcedNightmareVariants =
            new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> inheritedBoarVariants =
            new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> revivedSteelArmors =
            new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> steelRespawnChildren =
            new System.Collections.Generic.HashSet<int>();
        private static int steelReinforcementSceneVersion;
        internal const string BoarReplacementMarker = "LC_UPPER_ZOMBIE_BOAR";

        internal static bool Enabled
        {
            get { return DebugPlugin.LunaticEnabled != null && DebugPlugin.LunaticEnabled.Value; }
        }
        /// <summary>原生单格堆叠上限；炼狱模式下由 9 放宽到 99。</summary>
        internal static int NativeStackLimit()
        {
            return Enabled ? 99 : 9;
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
        internal static int PrecisionLevel
        {
            get { return ClampLevel(DebugPlugin.ContractPrecisionLevel); }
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
        internal static int CooldownLevel
        {
            get { return ClampLevel(DebugPlugin.ContractCooldownLevel); }
        }
        internal static int MedicalLevel
        {
            get { return ClampLevel(DebugPlugin.ContractMedicalLevel); }
        }
        internal static int AggressionLevel
        {
            get { return ClampLevel(DebugPlugin.ContractAggressionLevel); }
        }
        internal static int NightmareVariantLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNightmareVariantLevel, 1); }
        }
        internal static int EvolutionLevel
        {
            get { return ClampLevel(DebugPlugin.ContractEvolutionLevel); }
        }
        internal static int EvolutionChancePercent
        {
            get { return EvolutionLevel >= 5 ? 100 : EvolutionLevel * 15; }
        }
        internal static int SteelEliteLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelEliteLevel, 1); }
        }
        internal static int SteelReinforcementLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelReinforcementLevel, 1); }
        }
        internal static int SteelHpLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelHpLevel); }
        }
        internal static int SteelSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelSpeedLevel, 1); }
        }
        internal static int SteelAttackLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelAttackLevel); }
        }
        internal static int SteelReviveLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelReviveLevel, 1); }
        }
        internal static int SteelToughnessLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelToughnessLevel); }
        }
        internal static int SteelAttackSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelAttackSpeedLevel); }
        }
        internal static int SteelOverflowLevel
        {
            get { return ClampLevel(DebugPlugin.ContractSteelOverflowLevel); }
        }
        internal static int OverlordCooldownLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordCooldownLevel); }
        }
        internal static int OverlordBarrageLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordBarrageLevel); }
        }
        internal static int OverlordBlastLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordBlastLevel); }
        }
        internal static int OverlordPursuitLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordPursuitLevel); }
        }
        internal static int OverlordHardnessLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordHardnessLevel); }
        }
        internal static int OverlordHpLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordHpLevel); }
        }
        internal static int OverlordAttackLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordAttackLevel); }
        }
        internal static int OverlordSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordSpeedLevel); }
        }
        internal static int OverlordAttackSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordAttackSpeedLevel); }
        }
        internal static int OverlordPierceLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordPierceLevel, 1); }
        }
        internal static int OverlordNoFallLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordNoFallLevel, 1); }
        }
        internal static int OverlordPhaseGuardLevel
        {
            get { return ClampLevel(DebugPlugin.ContractOverlordPhaseGuardLevel, 1); }
        }
        internal static int NecromancerCooldownLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerCooldownLevel); }
        }
        internal static int NecromancerSoulScytheLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerSoulScytheLevel); }
        }
        internal static int NecromancerScytheArrayLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerScytheArrayLevel); }
        }
        internal static int NecromancerPursuitLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerPursuitLevel); }
        }
        internal static int NecromancerOffHandLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerOffHandLevel); }
        }
        internal static int NecromancerHpLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerHpLevel); }
        }
        internal static int NecromancerAttackLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerAttackLevel); }
        }
        internal static int NecromancerSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerSpeedLevel); }
        }
        internal static int NecromancerAttackSpeedLevel
        {
            get { return ClampLevel(DebugPlugin.ContractNecromancerAttackSpeedLevel); }
        }
        internal static int RiskPoints
        {
            get
            {
                return HpLevel + AtkLevel + SpeedLevel + WeakLevel + CorrodeLevel
                    + ArmorLevel + PrecisionLevel + FragileLevel
                    + FrenzyLevel + TimeLimitLevel + EliteLevel + BurdenLevel
                    + ReflectLevel + SuicideLevel + BarrenLevel + CooldownLevel + MedicalLevel
                    + AggressionLevel + NightmareVariantLevel + EvolutionLevel
                    + SteelEliteLevel + SteelReinforcementLevel + SteelHpLevel + SteelSpeedLevel
                    + SteelAttackLevel + SteelReviveLevel + SteelToughnessLevel + SteelAttackSpeedLevel
                    + SteelOverflowLevel + OverlordCooldownLevel + OverlordBarrageLevel + OverlordBlastLevel
                    + OverlordPursuitLevel + OverlordHardnessLevel
                    + OverlordHpLevel + OverlordAttackLevel + OverlordSpeedLevel
                    + OverlordAttackSpeedLevel + OverlordPierceLevel + OverlordNoFallLevel
                    + OverlordPhaseGuardLevel
                    + NecromancerCooldownLevel + NecromancerSoulScytheLevel + NecromancerScytheArrayLevel
                    + NecromancerPursuitLevel + NecromancerOffHandLevel + NecromancerHpLevel
                    + NecromancerAttackLevel + NecromancerSpeedLevel + NecromancerAttackSpeedLevel;
            }
        }
        internal const int MaxRisk = 216;

        /// <summary>按总风险折算合约评级；SSS 始终只在达到当前风险上限时出现。</summary>
        internal static string RiskRating
        {
            get
            {
                if (RiskPoints >= MaxRisk) return "SSS";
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
        /// <summary>技力迟滞：冷却时长倍率，充能增量按此值除算。</summary>
        internal static float FinalWeaponCooldownMult
        {
            get { return 1f + 0.15f * CooldownLevel; }
        }
        /// <summary>医疗管制：正向生命恢复倍率。</summary>
        internal static float FinalHealingMult
        {
            get { return Mathf.Max(0.25f, 1f - 0.15f * MedicalLevel); }
        }
        /// <summary>斗争本能：敌方攻击与技能冷却间隔倍率。</summary>
        internal static float FinalEnemyAttackIntervalMult
        {
            get { return Mathf.Max(0.3f, 1f - 0.1f * AggressionLevel); }
        }
        /// <summary>按前后摇缩减比例换算动画速度。</summary>
        internal static float FinalEnemyAttackAnimFactor
        {
            get { return 1f / Mathf.Max(0.35f, 1f - 0.08f * AggressionLevel); }
        }
        internal static float BossSkillRangeMult
        {
            get { return 1f + 0.15f * AggressionLevel; }
        }

        internal static float ScaleBossRangeValue(float value)
        {
            return Enabled && AggressionLevel > 0 ? value / BossSkillRangeMult : value;
        }

        /// <summary>在原生实例化前选择上位 prefab；仅对词条指定的下位怪投掷概率。</summary>
        internal static bool TryGetUpperReplacement(string source, out string target)
        {
            target = source;
            if (!Enabled || EvolutionLevel <= 0)
            {
                return false;
            }
            string[] choices;
            switch (source)
            {
                case "goblin_rogue":
                    choices = new[] { "goblin_berserker" };
                    break;
                case "skull":
                case "skull_armed":
                    choices = new[] { "skull_bronzeGuard", "skull_soldier_sword", "skull_soldier_axe" };
                    break;
                case "ghostInArms":
                    choices = new[] { "demonArmor_spear", "demonArmor_sword" };
                    break;
                case "zombie_boar":
                    choices = new[] { "skull_boarRider" };
                    break;
                case "orthrus_s":
                    choices = new[] { "orthrus" };
                    break;
                case "demon_soldier":
                    choices = new[] { "demonZealot" };
                    break;
                default:
                    return false;
            }
            if (EvolutionLevel < 5 && UnityEngine.Random.value >= 0.15f * EvolutionLevel)
            {
                return false;
            }
            target = choices[UnityEngine.Random.Range(0, choices.Length)];
            return true;
        }

        /// <summary>替换正常房间的场景预置怪；保留原生父节点，避免影响清房遍历。</summary>
        internal static bool TryReplaceSceneMonster(MonsterAI ai)
        {
            if (ai == null || !Enabled || EvolutionLevel <= 0 || !Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return false;
            }
            string source = NormalizeSceneMonsterName(ai.gameObject.name);
            string target;
            if (!TryGetUpperReplacement(source, out target))
            {
                return false;
            }
            try
            {
                Transform oldTransform = ai.transform;
                Transform parent = oldTransform.parent;
                int siblingIndex = oldTransform.GetSiblingIndex();
                object[] data = source == "zombie_boar" && target == "skull_boarRider"
                    ? AddBoarReplacementMarker(null)
                    : null;
                GameObject upper = Photon.Pun.PhotonNetwork.InstantiateRoomObject(
                    target, oldTransform.position, oldTransform.rotation, 0, data);
                if (upper == null)
                {
                    return false;
                }
                if (parent != null)
                {
                    upper.transform.SetParent(parent, true);
                    upper.transform.SetSiblingIndex(siblingIndex);
                }
                Photon.Pun.PhotonNetwork.Destroy(ai.gameObject);
                SingleLog.Log.LogInfo("[LUNATIC] upper replacement scene " + source + " -> " + target
                    + " level=" + EvolutionLevel);
                return true;
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] scene upper replacement failed: " + source
                    + " -> " + target + " : " + ex.Message);
                return false;
            }
        }

        private static string NormalizeSceneMonsterName(string name)
        {
            string normalized = name.Replace("(Clone)", "").Trim();
            int suffix = normalized.LastIndexOf(" (", System.StringComparison.Ordinal);
            if (suffix > 0 && normalized.EndsWith(")"))
            {
                string number = normalized.Substring(suffix + 2, normalized.Length - suffix - 3);
                int ignored;
                if (int.TryParse(number, out ignored))
                {
                    normalized = normalized.Substring(0, suffix);
                }
            }
            return normalized;
        }

        internal static bool IsDemonArmor(Component component)
        {
            if (component == null)
            {
                return false;
            }
            string name = NormalizeSceneMonsterName(component.gameObject.name);
            return name == "demonArmor_spear" || name == "demonArmor_sword";
        }

        /// <summary>把野猪替换来源附带在 Photon 实例化数据中，保证联机端也能继承噩梦外观。</summary>
        internal static object[] AddBoarReplacementMarker(object[] data)
        {
            int length = data != null ? data.Length : 0;
            for (int i = 0; i < length; i++)
            {
                if (data[i] is string && (string)data[i] == BoarReplacementMarker)
                {
                    return data;
                }
            }
            object[] marked = new object[length + 1];
            if (length > 0)
            {
                System.Array.Copy(data, marked, length);
            }
            marked[length] = BoarReplacementMarker;
            return marked;
        }

        internal static void OnUpperReplacementSpawn(MonsterAI ai)
        {
            if (!(ai is AI_Skull_Rider))
            {
                return;
            }
            Photon.Pun.PhotonView view = ai.GetComponent<Photon.Pun.PhotonView>();
            object[] data = view != null ? view.InstantiationData : null;
            bool marked = false;
            for (int i = 0; data != null && i < data.Length; i++)
            {
                if (data[i] is string && (string)data[i] == BoarReplacementMarker)
                {
                    marked = true;
                    break;
                }
            }
            if (marked && inheritedBoarVariants.Add(ai.GetInstanceID()))
            {
                ai.StartCoroutine(InheritBoarNightmare(ai));
            }
        }

        /// <summary>替换自僵尸野猪时，按原生规则让骑士座下的野猪保留噩梦变体。</summary>
        private static IEnumerator InheritBoarNightmare(MonsterAI ai)
        {
            Monster monster = null;
            while (ai != null)
            {
                monster = Traverse.Create(ai).Field("monster").GetValue<Monster>();
                if (monster != null && monster.Sync_Seed != 0)
                {
                    break;
                }
                yield return new WaitForSeconds(0.1f);
            }
            if (ai == null || monster == null)
            {
                yield break;
            }

            bool nightmare = Enabled && NightmareVariantLevel > 0;
            DDSystem dd = DDSystem.Instance;
            if (!nightmare && dd != null && dd.stageCtrl != null && dd.stageCtrl.level == StageLevel.level_5)
            {
                nightmare = true;
            }
            if (!nightmare && GameDifficultyMode.getSingleton() != null
                && GameDifficultyMode.getSingleton().Mode == GameDifficultyMode.DifficultyMode.Nightmare)
            {
                UnityEngine.Random.State state = UnityEngine.Random.state;
                UnityEngine.Random.InitState(monster.Sync_Seed);
                nightmare = UnityEngine.Random.Range(0, 100) < 20;
                UnityEngine.Random.state = state;
            }
            if (!nightmare)
            {
                yield break;
            }

            try
            {
                int partCount = AttachInheritedBoarNightmareParts(ai);
                if (partCount == 0)
                {
                    SingleLog.Log.LogWarning("[LUNATIC] inherited boar nightmare parts missing");
                    yield break;
                }
                Traverse traverse = Traverse.Create(ai);
                traverse.Field("m_isSoulErosion").SetValue(true);
                monster.MaxEstimatespeed = 6f;
                IEnumerator nativeParameter = traverse.Method("SetSoulErosionParameterDelay").GetValue<IEnumerator>();
                if (nativeParameter != null)
                {
                    ai.StartCoroutine(nativeParameter);
                }
                SingleLog.Log.LogInfo("[LUNATIC] inherited boar nightmare " + ai.name
                    + " parts=" + partCount);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] inherited boar nightmare failed: " + ex.Message);
            }
        }

        private static int AttachInheritedBoarNightmareParts(MonsterAI ai)
        {
            GameObject source = Resources.Load<GameObject>("zombie_boar");
            Transform body = ai.transform.Find("noumenon/body");
            Transform head = ai.transform.Find("noumenon/body/head");
            if (source == null || body == null || head == null)
            {
                return 0;
            }
            int count = 0;
            Transform[] children = source.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                string name = child.name;
                if (name.IndexOf("soulEro", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                Transform parent = name.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? body
                    : name.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0 ? head : null;
                if (parent == null)
                {
                    continue;
                }
                Transform existing = parent.Find(name);
                if (existing != null)
                {
                    existing.gameObject.SetActive(true);
                    count++;
                    continue;
                }
                GameObject clone = UnityEngine.Object.Instantiate(child.gameObject, parent);
                clone.name = name;
                Transform cloneTransform = clone.transform;
                cloneTransform.localPosition = child.localPosition;
                cloneTransform.localRotation = child.localRotation;
                cloneTransform.localScale = child.localScale;
                clone.SetActive(true);
                count++;
            }
            return count;
        }

        /// <summary>每秒执行一次合约效果。</summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < nextTickAt)
            {
                return;
            }
            nextTickAt = Time.unscaledTime + 1f;
            ApplyCorrosion();
            ApplyBurden();
            TickTimeLimit();
            ApplyPendingRoomHeal();
        }

        /// <summary>立即执行一次（NPC 开关触发时用）。</summary>
        internal static void ForceTick()
        {
            nextTickAt = 0f;
            Tick();
        }

        /// <summary>腐蚀合约：每秒按最大生命百分比扣血，最低保留最大生命的 40%。</summary>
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
                // 腐化不把生命压到最大生命的 40% 以下
                int floorHp = Mathf.Max(1, Mathf.CeilToInt(pi.maxHp * 0.4f));
                if (hp <= floorHp)
                {
                    return;
                }
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.001f * lv));
                if (hp - dmg < floorHp)
                {
                    dmg = hp - floorHp;
                }
                pi.CurrentHp = hp - dmg;
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] corrosion failed: " + ex.Message);
            }
        }

        /// <summary>原生房间清场确认后发放炼狱保底奖励；同一房间实例只发一次。</summary>
        internal static void OnRoomClear(GameStage stage)
        {
            if (!Enabled || stage == null)
            {
                return;
            }
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (stage.entry_way == null || scene.StartsWith("StartStage", StringComparison.OrdinalIgnoreCase))
            {
                SingleLog.Log.LogInfo("[LUNATIC] initial room rewards skipped stage=" + stage.GetInstanceID());
                return;
            }
            int id = stage.GetInstanceID();
            if (!rewardedStages.Add(id))
            {
                return;
            }
            DebugPlugin plugin = DebugPlugin.Instance;
            if (plugin == null)
            {
                rewardedStages.Remove(id);
                return;
            }
            plugin.SpawnLunaticRoomRewards();
            SingleLog.Log.LogInfo("[LUNATIC] room clear rewards stage=" + id);
        }

        /// <summary>开关关闭时调用，撤销持续型效果。</summary>
        internal static void Reset()
        {
            RevertBurden();
            exploded.Clear();
            eliteApplied.Clear();
            rewardedStages.Clear();
            forcedNightmareVariants.Clear();
            inheritedBoarVariants.Clear();
            revivedSteelArmors.Clear();
            steelRespawnChildren.Clear();
            steelReinforcementSceneVersion++;
            timeRemaining = 0f;
            timeLimitCachedLevel = -1;
            timePenaltyHp = 0;
            pendingRoomHeal = 0;
            nextTickAt = 0f;
        }

        /// <summary>换关时重置限时与一次性状态；时限扣掉的血量留到下一个房间恢复。</summary>
        internal static void OnSceneChanged()
        {
            steelReinforcementSceneVersion++;
            if (timePenaltyHp > 0)
            {
                pendingRoomHeal += timePenaltyHp;
                timePenaltyHp = 0;
            }
            exploded.Clear();
            eliteApplied.Clear();
            forcedNightmareVariants.Clear();
            inheritedBoarVariants.Clear();
            revivedSteelArmors.Clear();
            steelRespawnChildren.Clear();
            timeRemaining = 0f;
            timeLimitCachedLevel = -1;
            if (Enabled && SteelReinforcementLevel > 0 && Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                DebugPlugin.Instance.StartCoroutine(SpawnSteelReinforcements(
                    SceneManager.GetActiveScene().name, steelReinforcementSceneVersion));
            }
        }

        /// <summary>钢甲：每个实际战斗房间加载完成后，在区域内生成两个随机类型的恶灵铠甲。</summary>
        private static IEnumerator SpawnSteelReinforcements(string sceneName, int version)
        {
            GameStage stage = null;
            float timeoutAt = Time.unscaledTime + 15f;
            while (version == steelReinforcementSceneVersion && Time.unscaledTime < timeoutAt)
            {
                if (CurrentSceneName() != sceneName)
                {
                    yield break;
                }
                DDSystem dd = DDSystem.Instance;
                if (dd != null && dd.stageCtrl != null && dd.stageCtrl.cur_stage != null
                    && dd.stageCtrl.isEveryClientsLoadSceneOver)
                {
                    stage = dd.stageCtrl.cur_stage;
                    break;
                }
                yield return new WaitForSeconds(0.1f);
            }
            if (stage == null || version != steelReinforcementSceneVersion
                || !Enabled || SteelReinforcementLevel <= 0
                || stage.entry_way == null || !HasNativeCombatants(stage))
            {
                yield break;
            }

            float minX = stage.camera_min_x + 1f;
            float maxX = stage.camera_max_x - 1f;
            float minY = stage.camera_min_y + 0.5f;
            float maxY = stage.up_ground_y - 0.5f;
            if (maxX < minX)
            {
                minX = stage.camera_min_x;
                maxX = stage.camera_max_x;
            }
            if (maxY < minY)
            {
                minY = stage.camera_min_y;
                maxY = stage.up_ground_y;
            }
            int spawned = 0;
            Vector3 previous = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                Vector3 position = Vector3.zero;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    position = new Vector3(UnityEngine.Random.Range(minX, maxX),
                        UnityEngine.Random.Range(minY, maxY), 0f);
                    if (i == 0 || Vector3.Distance(position, previous) >= 2f)
                    {
                        break;
                    }
                }
                previous = position;
                string prefabName = UnityEngine.Random.value < 0.5f
                    ? "demonArmor_spear" : "demonArmor_sword";
                EntityToken token = new EntityToken();
                token.sync_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
                GameObject armor = PunGameLobbyCtrl.InstantiateMasterObject(
                    prefabName, position, Quaternion.identity, 0, token.data);
                if (armor == null)
                {
                    continue;
                }
                armor.SetActive(true);
                if (stage.monster_layer != null)
                {
                    armor.transform.SetParent(stage.monster_layer, true);
                }
                armor.transform.position = position;
                spawned++;
                SingleLog.Log.LogInfo("[LUNATIC] steel reinforcement " + prefabName
                    + " scene=" + sceneName + " pos=" + position);
            }
            SingleLog.Log.LogInfo("[LUNATIC] steel reinforcements spawned " + spawned
                + "/2 scene=" + sceneName);
        }

        private static bool HasNativeCombatants(GameStage stage)
        {
            if (stage.GetComponent<BossStageCtrl>() != null)
            {
                return true;
            }
            if (stage.monster_layer == null)
            {
                return false;
            }
            Monster[] monsters = stage.monster_layer.GetComponentsInChildren<Monster>(true);
            return monsters.Length > 0;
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

        /// <summary>时限合约：倒计时结束后每秒扣 1% 最大生命，最低保留最大生命的 40%。</summary>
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
                // 时限不把生命压到最大生命的 40% 以下
                int floorHp = Mathf.Max(1, Mathf.CeilToInt(pi.maxHp * 0.4f));
                if (hp <= floorHp)
                {
                    return;
                }
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * 0.01f));
                if (hp - dmg < floorHp)
                {
                    dmg = hp - floorHp;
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

        /// <summary>钢甲：原个体首次死亡时正常结算，并在死亡位置生成一个不再补生的同类型新个体。</summary>
        internal static void RespawnSteelArmor(Monster m)
        {
            if (!Enabled || SteelReviveLevel <= 0 || !IsDemonArmor(m)
                || !Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return;
            }
            int id = m.GetInstanceID();
            if (steelRespawnChildren.Contains(id) || !revivedSteelArmors.Add(id))
            {
                return;
            }
            try
            {
                string prefabName = NormalizeSceneMonsterName(m.gameObject.name);
                Vector3 position = m.transform.position;
                Quaternion rotation = m.transform.rotation;
                Transform parent = m.transform.parent;
                EntityToken token = new EntityToken();
                token.sync_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
                GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(
                    prefabName, position, rotation, 0, token.data);
                if (go == null)
                {
                    SingleLog.Log.LogWarning("[LUNATIC] steel armor respawn failed: instantiate returned null");
                    return;
                }
                Monster replacement = go.GetComponent<Monster>();
                steelRespawnChildren.Add(replacement.GetInstanceID());
                go.SetActive(true);
                if (parent != null)
                {
                    go.transform.SetParent(parent, true);
                }
                go.transform.position = position;
                go.transform.rotation = rotation;
                SingleLog.Log.LogInfo("[LUNATIC] steel armor respawned " + prefabName
                    + " pos=" + position + " id=" + replacement.GetInstanceID());
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] steel armor respawn failed: " + ex);
            }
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

                bool steelArmor = IsDemonArmor(m);
                if (steelArmor && SteelHpLevel > 0)
                {
                    hp = Mathf.Max(1, Mathf.RoundToInt(pi.maxHp * (1f + 0.4f * SteelHpLevel)));
                    pi.maxHp = hp;
                    pi.CurrentHp = hp;
                }
                if (steelArmor && SteelAttackLevel > 0)
                {
                    pi.attack = Mathf.Max(1, Mathf.RoundToInt(pi.attack * (1f + 0.3f * SteelAttackLevel)));
                }
                if (steelArmor && SteelSpeedLevel > 0)
                {
                    m.moveSpeed_factor *= 2f;
                }
                if (steelArmor && SteelToughnessLevel > 0)
                {
                    int toughness = 200 * SteelToughnessLevel;
                    m.m_beAttackedHardValueBase = toughness;
                    Traverse.Create(m).Field("m_beAttackedHardValue").SetValue(toughness);
                    Traverse.Create(m).Field("m_FellDownHardValue").SetValue(0);
                }

                float add = FinalSpeedAdd;
                if (add > 0f)
                {
                    m.moveSpeed_factor *= (1f + add);
                    m.multiplyAnimSpeedFactor(1f + add);
                }
                if (AggressionLevel > 0)
                {
                    m.multiplyAnimSpeedFactor(FinalEnemyAttackAnimFactor);
                }
                float armor = FinalEnemyArmorMult;
                if (armor > 1f)
                {
                    pi.defence = Mathf.Max(0, Mathf.RoundToInt(pi.defence * armor));
                }

                int eliteLv = EliteLevel;
                bool makeElite = !m.m_isBoss && ((steelArmor && SteelEliteLevel > 0)
                    || (eliteLv > 0 && UnityEngine.Random.value < 0.08f * eliteLv));
                if (makeElite)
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

        /// <summary>等原生 Start 完成后再缩减攻击间隔，避免被各 AI 的初始化覆盖。</summary>
        internal static IEnumerator ApplyAggressionNextFrame(MonsterAI ai)
        {
            yield return new WaitForEndOfFrame();
            bool steelHaste = ai != null && IsDemonArmor(ai) && SteelAttackSpeedLevel > 0;
            if (!Enabled || ai == null || (AggressionLevel <= 0 && !steelHaste))
            {
                yield break;
            }
            float steelIntervalFactor = steelHaste ? 1f - 0.1f * SteelAttackSpeedLevel : 1f;
            float factor = ActionIntervalMult(ai);
            Traverse traverse = Traverse.Create(ai);
            ai.attack_rate *= factor;
            float skillRate = traverse.Field("skill_rate").GetValue<float>();
            traverse.Field("skill_rate").SetValue(skillRate * factor);
            float attackTimer = traverse.Field("attack_timer").GetValue<float>();
            float skillTimer = traverse.Field("skill_timer").GetValue<float>();
            traverse.Field("attack_timer").SetValue(Mathf.Min(attackTimer, ai.attack_rate));
            traverse.Field("skill_timer").SetValue(Mathf.Min(skillTimer, skillRate * factor));
            ScaleAttackIntervals(ai, factor);
            if (steelHaste)
            {
                Monster armor = ai.GetComponent<Monster>();
                float animationFactor = 1f / Mathf.Max(0.1f, steelIntervalFactor);
                if (armor != null)
                {
                    armor.multiplyAnimSpeedFactor(animationFactor);
                }
                SingleLog.Log.LogInfo("[LUNATIC] steel attack haste " + ai.name
                    + " interval=x" + factor.ToString("F2") + " anim=x" + animationFactor.ToString("F2"));
            }
        }

        /// <summary>普通敌人的真实攻击/歇息计时倍率；钢甲攻速可独立于斗争本能生效。</summary>
        internal static float ActionIntervalMult(Component ai)
        {
            float factor = AggressionLevel > 0 ? FinalEnemyAttackIntervalMult : 1f;
            if (IsDemonArmor(ai) && SteelAttackSpeedLevel > 0)
            {
                factor *= Mathf.Max(0.1f, 1f - 0.1f * SteelAttackSpeedLevel);
            }
            return factor;
        }

        internal static IEnumerator ApplyBossAggressionNextFrame(BossAI ai)
        {
            yield return new WaitForEndOfFrame();
            if (!Enabled || AggressionLevel <= 0 || ai == null)
            {
                yield break;
            }
            ScaleAttackIntervals(ai, FinalEnemyAttackIntervalMult);
            SingleLog.Log.LogInfo("[LUNATIC] aggression " + ai.GetType().Name
                + " interval=x" + FinalEnemyAttackIntervalMult.ToString("F2")
                + " range=x" + BossSkillRangeMult.ToString("F2"));
        }

        private static void ScaleAttackIntervals(Component ai, float factor)
        {
            System.Reflection.FieldInfo[] fields = ai.GetType().GetFields(
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                System.Reflection.FieldInfo field = fields[i];
                if (field.FieldType != typeof(float))
                {
                    continue;
                }
                string name = field.Name.ToLowerInvariant();
                bool offensive = name.Contains("attack") || name.Contains("atk")
                    || name.Contains("skill") || name.Contains("cast");
                bool interval = name.EndsWith("interval", StringComparison.Ordinal)
                    || name.EndsWith("attackcd", StringComparison.Ordinal)
                    || name.EndsWith("attacktime", StringComparison.Ordinal)
                    || name.EndsWith("_attack_time", StringComparison.Ordinal);
                if (!offensive || !interval)
                {
                    continue;
                }
                float value = (float)field.GetValue(ai);
                if (value > 0f)
                {
                    field.SetValue(ai, value * factor);
                }
            }
        }

        /// <summary>沿用原生 soulErosion 初始化，但跳过噩梦难度与 20% 随机判定。</summary>
        internal static IEnumerator ForceNightmareVariant(MonsterAI ai)
        {
            if (ai == null || !Enabled || NightmareVariantLevel <= 0)
            {
                yield break;
            }
            yield return new WaitForEndOfFrame();
            if (ai == null || !Enabled || NightmareVariantLevel <= 0 || !ai.isCanSoulErosive)
            {
                yield break;
            }
            if (!forcedNightmareVariants.Add(ai.GetInstanceID()))
            {
                yield break;
            }
            Traverse traverse = Traverse.Create(ai);
            Monster monster = traverse.Field("monster").GetValue<Monster>();
            SingleLog.Log.LogInfo("[LUNATIC] nightmare variant queued " + ai.name
                + " ai=" + ai.GetType().Name);
            while (ai != null && monster != null && monster.Sync_Seed == 0)
            {
                yield return new WaitForSeconds(0.1f);
            }
            if (ai == null || monster == null || !Enabled || NightmareVariantLevel <= 0
                || !ai.isCanSoulErosive)
            {
                yield break;
            }
            try
            {
                traverse.Field("m_isSoulErosion").SetValue(true);
                monster.MaxEstimatespeed = 6f;
                Transform[] children = ai.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    Transform child = children[i];
                    if (child != null && child.name.IndexOf("soulErosion", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        child.gameObject.SetActive(true);
                    }
                }
                IEnumerator nativeParameter = traverse.Method("SetSoulErosionParameterDelay").GetValue<IEnumerator>();
                if (nativeParameter != null)
                {
                    ai.StartCoroutine(nativeParameter);
                }
                SingleLog.Log.LogInfo("[LUNATIC] nightmare variant " + ai.name);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] nightmare variant failed: " + ex.Message);
            }
        }

        /// <summary>Creature.BeAttacked Prefix：按阵营缩放伤害，并结算精确打击。</summary>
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
                    // 精确打击：沿用原生 1.5 倍暴击结算，原生暴击不重复判定
                    int precisionLv = PrecisionLevel;
                    if (!info.isCritial && precisionLv > 0
                        && UnityEngine.Random.Range(0, 100) < 5 * precisionLv)
                    {
                        info.isCritial = true;
                    }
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

        /// <summary>荆棘合约：我方攻击敌人时按伤害比例反噬自身，最低保留最大生命的 40%。</summary>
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
                // 荆棘不把生命压到最大生命的 40% 以下
                int floorHp = Mathf.Max(1, Mathf.CeilToInt(pi.maxHp * 0.4f));
                if (hp <= floorHp)
                {
                    return;
                }
                int dmg = Mathf.Max(1, Mathf.RoundToInt(damage * 0.03f * lv));
                pi.CurrentHp = Mathf.Max(floorHp, hp - dmg);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[LUNATIC] reflect failed: " + ex.Message);
            }
        }
    }
}
