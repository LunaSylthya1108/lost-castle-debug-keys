using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    // P3-12: 统一日志入口
    internal static class SingleLog
    {
        internal static ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("LostCastleDebug");
    }

    [BepInPlugin("local.lostcastle.debug", "Lost Castle Debug Keys", "2.8.4")]
    public class DebugPlugin : BaseUnityPlugin
    {
        internal static DebugPlugin Instance { get; private set; }

        /// <summary>四色宝石（红蓝黄紫）的堆叠上限。</summary>
        internal const int GemStackLimit = 999;

        private TestThings attached;
        private MethodInfo dropItemMethod;
        private Harmony harmony;

        private bool poolsReady;
        private int poolSignature = int.MinValue;
        private float nextPoolCheck;  // P2-8: 节流
        private readonly List<ItemEntry> armorEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> weaponEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> passiveEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> activeEntries = new List<ItemEntry>();

        private readonly HashSet<string> spawnedArmors = new HashSet<string>();
        private readonly HashSet<string> spawnedWeapons = new HashSet<string>();

        private bool showMaster;
        private int masterTab; // 0=物品 1=角色 2=关卡 3=调试开关 4=日志 5=性能
        private int tab;
        private string search = "";
        private Vector2 scroll;
        private Vector2 bossRushScroll;
        private Vector2 cheatsScroll;
        private Rect windowRect = new Rect(40f, 30f, 1000f, 720f);
        private bool granting;
        private string grantProgress = "";
        private bool maxStatApplied;

        private GUIStyle windowStyle;
        private GUIStyle tabStyle;
        private GUIStyle tabActiveStyle;
        private GUIStyle entryStyle;
        private GUIStyle labelStyle;
        private GUIStyle dimStyle;
        private GUIStyle headerStyle;
        private GUIStyle searchStyle;
        private GUIStyle monsterHpStyle;
        private GUIStyle monsterHpShadowStyle;
        private Texture2D texAccent;
        private Font uiFont;

        private float savedTimeScale = 1f;
        private bool savedCursorVisible;
        private CursorLockMode savedCursorLock;
        private bool pausedByUs;

        // ===== Config entries (P1-5, P1-6, P2-10, P3-13) =====
        internal static ConfigEntry<bool> ForceDamageEnabled;
        internal static ConfigEntry<bool> NoSkillCdEnabled;
        internal static ConfigEntry<bool> ArmorSpeedEnabled;
        internal static ConfigEntry<float> ArmorMoveSpeedOverride;
        internal static ConfigEntry<bool> GodSwordComboEnabled;
        internal static ConfigEntry<bool> GodSwordBerserkEnabled;
        internal static ConfigEntry<float> GodSwordBerserkDamage;
        internal static ConfigEntry<float> GodSwordBerserkSpeed;

        // 炼狱模式
        internal static ConfigEntry<bool> LunaticEnabled;
        internal static ConfigEntry<float> LunaticEnemyHp;
        internal static ConfigEntry<float> LunaticSpeedAdd;
        internal static ConfigEntry<float> LunaticEnemyDamage;
        internal static ConfigEntry<float> LunaticPlayerDamage;

        // 危机合约（词条）
        internal static ConfigEntry<int> ContractHpLevel;
        internal static ConfigEntry<int> ContractAtkLevel;
        internal static ConfigEntry<int> ContractSpeedLevel;
        internal static ConfigEntry<int> ContractWeakLevel;
        internal static ConfigEntry<int> ContractCorrodeLevel;
        internal static ConfigEntry<int> ContractArmorLevel;
        internal static ConfigEntry<int> ContractPrecisionLevel;
        internal static ConfigEntry<int> ContractFragileLevel;
        internal static ConfigEntry<int> ContractFrenzyLevel;
        internal static ConfigEntry<int> ContractTimeLimitLevel;
        internal static ConfigEntry<int> ContractEliteLevel;
        internal static ConfigEntry<int> ContractBurdenLevel;
        internal static ConfigEntry<int> ContractReflectLevel;
        internal static ConfigEntry<int> ContractSuicideLevel;
        internal static ConfigEntry<int> ContractBarrenLevel;
        internal static ConfigEntry<int> ContractCooldownLevel;
        internal static ConfigEntry<int> ContractMedicalLevel;
        internal static ConfigEntry<int> ContractAggressionLevel;
        internal static ConfigEntry<int> ContractNightmareVariantLevel;
        internal static ConfigEntry<int> ContractEvolutionLevel;
        internal static ConfigEntry<int> ContractSteelEliteLevel;
        internal static ConfigEntry<int> ContractSteelReinforcementLevel;
        internal static ConfigEntry<int> ContractSteelHpLevel;
        internal static ConfigEntry<int> ContractSteelSpeedLevel;
        internal static ConfigEntry<int> ContractSteelAttackLevel;
        internal static ConfigEntry<int> ContractSteelReviveLevel;
        internal static ConfigEntry<int> ContractSteelToughnessLevel;
        internal static ConfigEntry<int> ContractSteelAttackSpeedLevel;
        internal static ConfigEntry<int> ContractSteelOverflowLevel;
        internal static ConfigEntry<int> ContractOverlordCooldownLevel;
        internal static ConfigEntry<int> ContractOverlordBarrageLevel;
        internal static ConfigEntry<int> ContractOverlordBlastLevel;
        internal static ConfigEntry<int> ContractOverlordPursuitLevel;
        internal static ConfigEntry<int> ContractOverlordHardnessLevel;
        internal static ConfigEntry<int> ContractOverlordHpLevel;
        internal static ConfigEntry<int> ContractOverlordAttackLevel;
        internal static ConfigEntry<int> ContractOverlordSpeedLevel;
        internal static ConfigEntry<int> ContractOverlordAttackSpeedLevel;
        internal static ConfigEntry<int> ContractOverlordPierceLevel;
        internal static ConfigEntry<int> ContractOverlordNoFallLevel;
        internal static ConfigEntry<int> ContractOverlordPhaseGuardLevel;
        internal static ConfigEntry<int> ContractNecromancerCooldownLevel;
        internal static ConfigEntry<int> ContractNecromancerSoulScytheLevel;
        internal static ConfigEntry<int> ContractNecromancerScytheArrayLevel;
        internal static ConfigEntry<int> ContractNecromancerPursuitLevel;
        internal static ConfigEntry<int> ContractNecromancerOffHandLevel;
        internal static ConfigEntry<int> ContractNecromancerHpLevel;
        internal static ConfigEntry<int> ContractNecromancerAttackLevel;
        internal static ConfigEntry<int> ContractNecromancerSpeedLevel;
        internal static ConfigEntry<int> ContractNecromancerAttackSpeedLevel;
        internal static ConfigEntry<int> ContractBlackBulletLevel;
        internal static ConfigEntry<int> ContractBlackCrystalLevel;
        internal static ConfigEntry<int> ContractBlackBlinkLevel;
        internal static ConfigEntry<int> ContractBlackBurstLevel;
        internal static ConfigEntry<int> ContractBlackShockwaveLevel;
        internal static ConfigEntry<int> ContractBlackLaserLevel;
        internal static ConfigEntry<int> ContractBlackClapLevel;
        internal static ConfigEntry<int> ContractBlackFanLevel;
        internal static ConfigEntry<int> ContractBlackStormLevel;
        internal static ConfigEntry<int> ContractBlackFloodLevel;
        internal static ConfigEntry<int> ContractBlackHpLevel;
        internal static ConfigEntry<int> ContractBlackAttackLevel;
        internal static ConfigEntry<int> ContractBlackSpeedLevel;
        internal static ConfigEntry<int> ContractBlackAttackSpeedLevel;
        internal static ConfigEntry<bool> MaxStatOverrideEnabled;
        internal static ConfigEntry<bool> BossForceExitEnabled;
        internal static ConfigEntry<float> BossExitOffsetX;
        internal static ConfigEntry<bool> GodModeEnabled;
        internal static ConfigEntry<bool> AutoHealEnabled;
        internal static ConfigEntry<bool> AutoPickupEnabled;
        internal static ConfigEntry<bool> RepeatPassivePickupEnabled;
        internal static ConfigEntry<bool> MonsterHealthEnabled;
        internal static ConfigEntry<bool> BossRushIncludeHidden;
        internal static ConfigEntry<bool> BossRushIncludeIceCave;
        internal static ConfigEntry<bool> BossRushIncludeRuin;
        internal static ConfigEntry<int> BossRushRecoveryMode;
        internal static ConfigEntry<float> BossRushIntermissionSeconds;
        internal static ConfigEntry<bool> BossRushNoContractExclusion;
        internal static ConfigEntry<bool> BossRushSkipDuplicateBoss;
        internal static ConfigEntry<KeyCode> KeyItemBrowser;
        internal static ConfigEntry<KeyCode> KeyForceBossDie;
        internal static ConfigEntry<KeyCode> KeyClearField;
        internal static ConfigEntry<KeyCode> KeyTimeScale;
        internal static ConfigEntry<KeyCode> KeyReloadConfig;
        internal static ConfigEntry<KeyCode> KeyAttrPanel;
        internal static ConfigEntry<KeyCode> KeyLogWindow;
        internal static ConfigEntry<KeyCode> KeyPerformanceWindow;
        internal static ConfigEntry<KeyCode> KeyTeleport;
        internal static ConfigEntry<KeyCode> KeySkipLevel;
        internal static ConfigEntry<KeyCode> KeyExportList;
        internal static ConfigEntry<KeyCode> KeyMasterPanel;
        internal static ConfigEntry<bool> UnlockFrameRate;
        internal static ConfigEntry<int> TargetFrameRate;
        internal static ConfigEntry<bool> ShowOnlyUnownedEnabled;
        internal static ConfigEntry<bool> LogWindowAutoOpen;
        private bool pendingAutoOpenLog;

        private static readonly float[] TimeScaleLevels = { 0.5f, 1f, 2f, 4f };
        private int timeScaleIndex = 1; // default 1x
        private float autoHealNextCheck;
        private float autoPickupNextCheck;
        private float godModeNextCheck;
        private float nextFrameRateCheck;

        // === 收藏夹 ===
        private readonly HashSet<string> favorites = new HashSet<string>();

        // === 实时日志窗口 ===
        private readonly List<string> ringLog = new List<string>();
        private const int RingLogCap = 200;
        private bool logCallbackRegistered;
        private Rect logWindowRect = new Rect(20f, 20f, 600f, 300f);
        private Vector2 logScroll;

        // === 属性面板 ===
        private Rect attrPanelRect = new Rect(100f, 100f, 420f, 260f);

        // === 危机合约独立界面 ===
        private sealed class ContractDef
        {
            internal string Id;
            internal string Group;
            internal string Section;
            internal string Name;
            internal Func<int, string> Effect;
            internal ConfigEntry<int> Entry;
            internal int Max;
            /// <summary>每级风险分：5 / 10 / 20 / 30。</summary>
            internal int Weight = 5;
        }

        private bool showContractPanel;
        private Rect contractRect = new Rect(120f, 30f, 1040f, 740f);
        private Vector2 contractScroll;
        private Vector2 contractSetScroll;
        private Vector2 contractOverviewScroll;
        private static ContractDef[] contractDefs;

        /// <summary>按权重累计的已选风险分。</summary>
        internal static int ContractRiskPoints
        {
            get
            {
                ContractDef[] defs = ContractDefs();
                int sum = 0;
                for (int i = 0; i < defs.Length; i++)
                {
                    if (defs[i].Entry != null)
                    {
                        sum += Mathf.Clamp(defs[i].Entry.Value, 0, defs[i].Max) * defs[i].Weight;
                    }
                }
                return sum;
            }
        }

        /// <summary>按权重累计的风险分上限；Boss Rush 词条不互斥时全额计入，否则君临与黑幕只取较高一组。</summary>
        internal static int ContractRiskCapacity
        {
            get
            {
                ContractDef[] defs = ContractDefs();
                int sum = 0;
                int king = 0;
                int black = 0;
                for (int i = 0; i < defs.Length; i++)
                {
                    int cap = defs[i].Max * defs[i].Weight;
                    sum += cap;
                    if (defs[i].Group == "君临")
                    {
                        king += cap;
                    }
                    else if (defs[i].Group == "黑幕")
                    {
                        black += cap;
                    }
                }
                if (BossRush.ContractExclusionDisabled)
                {
                    return sum;
                }
                return sum - Mathf.Min(king, black);
            }
        }
        private int contractGroup;
        private static readonly string[] ContractGroups = { "恶敌", "衰退", "险地", "缺失", "钢甲", "君临", "死灵", "黑幕" };
        private GUIStyle contractWindowStyle;
        private GUIStyle contractHeaderStyle;
        private GUIStyle contractTitleStyle;
        private GUIStyle contractMicroStyle;
        private GUIStyle contractEffectStyle;
        private GUIStyle contractEffectActiveStyle;
        private GUIStyle contractRiskStyle;
        private GUIStyle contractStepperStyle;
        private GUIStyle contractPipsStyle;
        private GUIStyle contractPipsDimStyle;
        private GUIStyle contractGroupGoldStyle;
        private GUIStyle cardStyle;
        private GUIStyle cardActiveStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle ratingStyle;
        private Texture2D texBarBg;
        private Texture2D texContractAccent;
        private Texture2D texContractMuted;
        private readonly Dictionary<string, Texture2D> ratingTex = new Dictionary<string, Texture2D>();

        // === 性能面板 ===
        private Rect perfPanelRect = new Rect(140f, 140f, 320f, 180f);
        private float lastPerfSample;
        private int frameCounter;
        private float fpsValue;

        // === 跳关 ===
        private Rect skipLevelRect = new Rect(160f, 160f, 400f, 400f);
        private Vector2 skipScroll;
        private int skipChapter;
        private int skipCategory;
        private static readonly string[] SkipChapterNames =
            { "第一章", "第二章", "第三章", "第四章", "第五章", "隐藏关", "冰窟", "废墟" };
        private static readonly string[] SkipCategoryNames = { "普通场景", "奖励房间", "Boss" };

        // === 最近刷出历史 ===
        private readonly Queue<string> recentSpawns = new Queue<string>();
        private const int RecentCap = 20;

        private void Awake()
        {
            Instance = this;
            // BepInEx config
            ForceDamageEnabled = Config.Bind("Cheats", "ForceDamage", false,
                "ForceCreatureDamage 开启 (会绕过死亡流程, 可能导致 Boss 卡关)");
            NoSkillCdEnabled = Config.Bind("Cheats", "NoSkillCd", false,
                "无技能冷却 (默认关闭)");
            ArmorSpeedEnabled = Config.Bind("Cheats", "ArmorSpeedPatch", false,
                "强制护甲速度补丁 (默认关闭)");
            ArmorMoveSpeedOverride = Config.Bind("Cheats", "MoveSpeedOverride", -1f,
                "覆盖护甲移动速度. -1 = 关闭. 5 = 强制 5f");
            GodSwordComboEnabled = Config.Bind("Cheats", "GodSwordCombo", true,
                "神剑三连/裁决天降技能 (默认开启)");
            GodSwordBerserkEnabled = Config.Bind("Cheats", "GodSwordBerserk", true,
                "持 God/Holy Sword 时附加狂暴 (伤害/移速/攻速提升)");
            GodSwordBerserkDamage = Config.Bind("Cheats", "GodSwordBerserkDamage", 1.5f,
                "狂暴伤害倍率 (1.5 = +50%)");
            GodSwordBerserkSpeed = Config.Bind("Cheats", "GodSwordBerserkSpeed", 0.3f,
                "狂暴速度加成 (0.3 = +30%)");

            // === 炼狱模式（比噩梦更狠）===
            LunaticEnabled = Config.Bind("Lunatic", "Enabled", true,
                "炼狱模式总开关");
            LunaticEnemyHp = Config.Bind("Lunatic", "EnemyHpMult", 3f,
                "敌人最大生命倍率 (3 = 300%)");
            LunaticSpeedAdd = Config.Bind("Lunatic", "EnemySpeedAdd", 0.4f,
                "敌人移速/攻速加成 (0.4 = +40%)");
            LunaticEnemyDamage = Config.Bind("Lunatic", "EnemyDamageMult", 1.5f,
                "敌人对玩家伤害倍率 (1.5 = 150%)");
            LunaticPlayerDamage = Config.Bind("Lunatic", "PlayerDamageMult", 0.7f,
                "玩家造成伤害倍率 (0.7 = 70%)");

            // === 危机合约（额外词条, 0~3 级）===
            ContractHpLevel = Config.Bind("Contracts", "HpLevel", 0, "生命膨胀: 敌人生命额外 +40%/级");
            ContractAtkLevel = Config.Bind("Contracts", "AtkLevel", 0, "火力压制: 敌人伤害额外 +30%/级");
            ContractSpeedLevel = Config.Bind("Contracts", "SpeedLevel", 0, "疾行: 敌人速度额外 +15%/级");
            ContractWeakLevel = Config.Bind("Contracts", "WeakLevel", 0, "虚弱: 玩家伤害额外 -15%/级");
            ContractCorrodeLevel = Config.Bind("Contracts", "CorrodeLevel", 0, "腐蚀: 每秒损失 0.1% 最大生命/级 (最低保留 40%)");
            ContractArmorLevel = Config.Bind("Contracts", "ArmorLevel", 0, "重甲: 敌人防御 +30%/级");
            ContractPrecisionLevel = Config.Bind("Contracts", "PrecisionLevel", 0, "精确打击: 敌方攻击暴击率 +5%/级, 沿用原生 1.5 倍暴击伤害");
            ContractFragileLevel = Config.Bind("Contracts", "FragileLevel", 0, "脆弱: 玩家受到伤害 +10%/级");
            ContractFrenzyLevel = Config.Bind("Contracts", "FrenzyLevel", 0, "狂乱: 敌人残血(30%以下)时伤害 +50%/级");
            ContractTimeLimitLevel = Config.Bind("Contracts", "TimeLimitLevel", 0, "时限: 每关限时 5/4/3 分钟, 超时每秒 -1% 最大生命, 最低保留 40% (0~3)");
            ContractEliteLevel = Config.Bind("Contracts", "EliteLevel", 0, "精英化: 8%/级 概率刷新强化精英 (生命x2/攻击x1.5/体型x1.2)");
            ContractBurdenLevel = Config.Bind("Contracts", "BurdenLevel", 0, "负重: 我方移速与攻速 -8%/级");
            ContractReflectLevel = Config.Bind("Contracts", "ReflectLevel", 0, "荆棘: 我方攻击时受到 3%/级 反伤 (最低保留 40%)");
            ContractSuicideLevel = Config.Bind("Contracts", "SuicideLevel", 0, "自爆: 敌人死亡时对 3 格内英雄造成 4%/级 最大生命伤害");
            ContractBarrenLevel = Config.Bind("Contracts", "BarrenLevel", 0, "资源枯竭: 金币/装备掉落 -12%/级");
            ContractCooldownLevel = Config.Bind("Contracts", "CooldownLevel", 0, "技力迟滞: 武器技能冷却时间 +15%/级, 最高 75%");
            ContractMedicalLevel = Config.Bind("Contracts", "MedicalLevel", 0, "医疗管制: 正向生命恢复效果 -15%/级, 最高 75%");
            ContractAggressionLevel = Config.Bind("Contracts", "AggressionLevel", 0, "斗争本能: 全体敌人(含Boss)真实攻击计时与间隔 -10%/级, 攻击前后摇 -8%/级, Boss 施法距离 +15%/级");
            ContractNightmareVariantLevel = Config.Bind("Contracts", "NightmareVariantLevel", 0, "噩梦侵蚀: 所有拥有噩梦变体的敌人变为噩梦变体 (0~1)");
            ContractEvolutionLevel = Config.Bind("Contracts", "EvolutionLevel", 0, "上位替代: 生成指定敌人时有 15%/级 概率替换为其上位, 测试期 5 级为 100%");
            ContractSteelEliteLevel = Config.Bind("Contracts.SteelArmor", "EliteLevel", 0, "钢甲: 两种恶灵铠甲必定为精英 (0~1)");
            ContractSteelReinforcementLevel = Config.Bind("Contracts.SteelArmor", "ReinforcementLevel", 0, "钢甲: 战斗房间初始随机生成 2 个恶灵铠甲 (0~1)");
            ContractSteelHpLevel = Config.Bind("Contracts.SteelArmor", "HpLevel", 0, "钢甲: 恶灵铠甲生命值每级 +40%, 满级 +200% (0~5)");
            ContractSteelSpeedLevel = Config.Bind("Contracts.SteelArmor", "SpeedLevel", 0, "钢甲: 恶灵铠甲移动速度 +100% (0~1)");
            ContractSteelAttackLevel = Config.Bind("Contracts.SteelArmor", "AttackLevel", 0, "钢甲: 恶灵铠甲攻击力每级 +30%, 满级 +150% (0~5)");
            ContractSteelReviveLevel = Config.Bind("Contracts.SteelArmor", "ReviveLevel", 0, "钢甲: 恶灵铠甲首次死亡后在原地生成一个同类型新个体 (0~1)");
            ContractSteelToughnessLevel = Config.Bind("Contracts.SteelArmor", "ToughnessLevel", 0, "钢甲: 恶灵铠甲韧性每级 200, 满级 1000 (0~5)");
            ContractSteelAttackSpeedLevel = Config.Bind("Contracts.SteelArmor", "AttackSpeedLevel", 0, "钢甲: 恶灵铠甲真实攻击计时、攻击间隔和前后摇每级 -10%, 满级 -50% (0~5)");
            ContractSteelOverflowLevel = Config.Bind("Contracts.SteelArmor", "OverflowLevel", 0, "钢甲: 恶灵铠甲每次释放 8 个环形魔爆, 只伤害玩家与玩家方召唤物; 1~5 级间隔为 6/4.5/3/2/1.5 秒, 每发伤害为攻击的 50%+25%*等级 (0~5)");
            ContractOverlordCooldownLevel = Config.Bind("Contracts.Overlord", "CooldownLevel", 0, "君临: 全部技能冷却每级 -8%, 攻击计时推进 +50%/级 (0~5)");
            ContractOverlordBarrageLevel = Config.Bind("Contracts.Overlord", "BarrageLevel", 0, "君临: 箭雨支数 +6/级, 每波水晶弹 +2/级, 箭雨落点半径 +10%/级 (0~5)");
            ContractOverlordBlastLevel = Config.Bind("Contracts.Overlord", "BlastLevel", 0, "君临: 二阶段贴身爆炸间隔 -12%/级, 落点偏移 +12%/级 (0~5)");
            ContractOverlordPursuitLevel = Config.Bind("Contracts.Overlord", "PursuitLevel", 0, "君临: 突进触发距离 +15%/级, 3 级起每次连段后换武器 (0~5)");
            ContractOverlordHardnessLevel = Config.Bind("Contracts.Overlord", "HardnessLevel", 0, "君临: 堕落的宝藏猎人伤害硬度 +20%/级 (0~5)");
            ContractOverlordHpLevel = Config.Bind("Contracts.Overlord", "HpLevel", 0, "君临: 堕落的宝藏猎人两阶段生命值每级 +40%, 满级 +200% (0~5)");
            ContractOverlordAttackLevel = Config.Bind("Contracts.Overlord", "AttackLevel", 0, "君临: 堕落的宝藏猎人两阶段攻击力每级 +30%, 满级 +150% (0~5)");
            ContractOverlordSpeedLevel = Config.Bind("Contracts.Overlord", "SpeedLevel", 0, "君临: 堕落的宝藏猎人两阶段移动速度每级 +20%, 满级 +100% (0~5)");
            ContractOverlordAttackSpeedLevel = Config.Bind("Contracts.Overlord", "AttackSpeedLevel", 0, "君临: 堕落的宝藏猎人两阶段动作速度每级 +5%, 满级 +25% (0~5)");
            ContractOverlordPierceLevel = Config.Bind("Contracts.Overlord", "PierceLevel", 0, "君临: 弓箭状态下射出的箭全部变为穿刺箭 (0~1)");
            ContractOverlordNoFallLevel = Config.Bind("Contracts.Overlord", "NoFallLevel", 0, "君临: 堕落的宝藏猎人不会因受击倒地 (0~1)");
            ContractOverlordPhaseGuardLevel = Config.Bind("Contracts.Overlord", "PhaseGuardLevel", 0, "君临: 二阶段开始时获得 15 秒无敌 (0~1)");
            ContractNecromancerCooldownLevel = Config.Bind("Contracts.Necromancer", "CooldownLevel", 0, "死灵: 近战/最终阶段/魂首冷却 -12%, 计时 +200%/级; 一阶段范围技冷却 -6%, 计时 +25%/级 (0~5)");
            ContractNecromancerSoulScytheLevel = Config.Bind("Contracts.Necromancer", "SoulScytheLevel", 0, "死灵: 一阶段魔弹门总数 2/2/2/3/3 道 (0~5)");
            ContractNecromancerScytheArrayLevel = Config.Bind("Contracts.Necromancer", "ScytheArrayLevel", 0, "死灵: 一阶段邪雷总数 2/2/2/3/3 道 (0~5)");
            ContractNecromancerPursuitLevel = Config.Bind("Contracts.Necromancer", "PursuitLevel", 0, "死灵: 一阶段施法距离与最终阶段魂首攻击范围 +15%/级 (0~5)");
            ContractNecromancerOffHandLevel = Config.Bind("Contracts.Necromancer", "OffHandLevel", 0, "死灵: 魂首移速 +20%/级, 同时出手上限 +1/级 (0~5)");
            ContractNecromancerHpLevel = Config.Bind("Contracts.Necromancer", "HpLevel", 0, "死灵: 隐藏关亡灵之主两阶段生命值 +100%/级 (0~5)");
            ContractNecromancerAttackLevel = Config.Bind("Contracts.Necromancer", "AttackLevel", 0, "死灵: 隐藏关亡灵之主两阶段攻击力 +30%/级 (0~5)");
            ContractNecromancerSpeedLevel = Config.Bind("Contracts.Necromancer", "SpeedLevel", 0, "死灵: 隐藏关亡灵之主两阶段移动速度 +20%/级 (0~5)");
            ContractNecromancerAttackSpeedLevel = Config.Bind("Contracts.Necromancer", "AttackSpeedLevel", 0, "死灵: 隐藏关亡灵之主两阶段动作速度 +5%/级 (0~5)");
            ContractBlackBulletLevel = Config.Bind("Contracts.BlackCurtain", "BulletLevel", 0, "黑幕: 一阶段暗弹间隔 -8%/级 (0~4)");
            ContractBlackCrystalLevel = Config.Bind("Contracts.BlackCurtain", "CrystalLevel", 0, "黑幕: 一阶段水晶冷却 -8%/级, 水晶弹间隔 -10%/级 (0~4)");
            ContractBlackBlinkLevel = Config.Bind("Contracts.BlackCurtain", "BlinkLevel", 0, "黑幕: 一阶段瞬影间隔 -10%/级 (0~4)");
            ContractBlackBurstLevel = Config.Bind("Contracts.BlackCurtain", "BurstLevel", 0, "黑幕: 一阶段周身魔爆额外 +1 圈/级, 每圈 6 个落点 (0~4)");
            ContractBlackShockwaveLevel = Config.Bind("Contracts.BlackCurtain", "ShockwaveLevel", 0, "黑幕: 二阶段地裂冲击间隔 -8%/级 (0~2)");
            ContractBlackLaserLevel = Config.Bind("Contracts.BlackCurtain", "LaserLevel", 0, "黑幕: 二阶段湮灭光柱与连射间隔 -8%/级 (0~2)");
            ContractBlackClapLevel = Config.Bind("Contracts.BlackCurtain", "ClapLevel", 0, "黑幕: 二阶段重锤间隔 -8%/级, 震地伤害 +20%/级 (0~2)");
            ContractBlackFanLevel = Config.Bind("Contracts.BlackCurtain", "FanLevel", 0, "黑幕: 二阶段扇形魔爆判定概率 60% +8%/级 (0~2)");
            ContractBlackStormLevel = Config.Bind("Contracts.BlackCurtain", "StormLevel", 0, "黑幕: 三阶段魔弹间隔 -10%/级 (0~2)");
            ContractBlackFloodLevel = Config.Bind("Contracts.BlackCurtain", "FloodLevel", 0, "黑幕: 三阶段每次魔爆 +1 个/级, 间隔 -10%/级 (0~2)");
            ContractBlackHpLevel = Config.Bind("Contracts.BlackCurtain", "HpLevel", 0, "黑幕: 大领主哈伍德三阶段生命值 +40%/级 (0~5)");
            ContractBlackAttackLevel = Config.Bind("Contracts.BlackCurtain", "AttackLevel", 0, "黑幕: 大领主哈伍德三阶段攻击力 +30%/级 (0~5)");
            ContractBlackSpeedLevel = Config.Bind("Contracts.BlackCurtain", "SpeedLevel", 0, "黑幕: 大领主哈伍德三阶段移动速度 +20%/级 (0~5)");
            ContractBlackAttackSpeedLevel = Config.Bind("Contracts.BlackCurtain", "AttackSpeedLevel", 0, "黑幕: 大领主哈伍德三阶段动作速度 +5%/级 (0~5)");
            MaxStatOverrideEnabled = Config.Bind("Cheats", "MaxStatOverride", true,
                "MaxStatTool 开启 (默认开启)");
            BossForceExitEnabled = Config.Bind("Cheats", "BossForceExit", true,
                "BossStageTracePatch 强制出口修复 (默认开启)");
            BossExitOffsetX = Config.Bind("Cheats", "BossExitOffsetX", 18f,
                "Boss 强制出口相对位置偏移 X");
            GodModeEnabled = Config.Bind("Cheats", "GodMode", false,
                "无敌模式 (免疫伤害与死亡, 并保持满血)");
            AutoHealEnabled = Config.Bind("Cheats", "AutoHeal", false,
                "自动回血 (每 0.5s 回满)");
            AutoPickupEnabled = Config.Bind("Cheats", "AutoPickup", false,
                "自动拾取附近 6 米内的非商店掉落物，不含武器/防具；消耗品、药水、投掷物达到堆叠上限后停止");
            RepeatPassivePickupEnabled = Config.Bind("Cheats", "RepeatPassivePickup", false,
                "允许重复拾取被动道具并按实例叠加原生效果");
            MonsterHealthEnabled = Config.Bind("Cheats", "ShowMonsterHealth", true,
                "在小怪与 Boss 脚下显示血条与 当前生命/最大生命 (友军不显示)");

            // === Boss Rush ===
            BossRushIncludeHidden = Config.Bind("BossRush", "IncludeHidden", true,
                "路线包含隐藏关亡灵之主");
            BossRushIncludeIceCave = Config.Bind("BossRush", "IncludeIceCave", false,
                "路线追加冰洞 DLC Boss");
            BossRushIncludeRuin = Config.Bind("BossRush", "IncludeRuin", false,
                "路线追加遗迹 DLC Boss");
            BossRushRecoveryMode = Config.Bind("BossRush", "RecoveryMode", 1,
                "每场恢复: 0=不恢复, 1=恢复最大生命30%, 2=回满");
            BossRushIntermissionSeconds = Config.Bind("BossRush", "IntermissionSeconds", 3f,
                "Boss 间过场等待秒数 (0~60)");
            BossRushNoContractExclusion = Config.Bind("BossRush", "NoContractExclusion", true,
                "Boss Rush 词条不互斥: 君临与黑幕可同时点亮并全额计入风险");
            BossRushSkipDuplicateBoss = Config.Bind("BossRush", "SkipDuplicateBoss", true,
                "Boss Rush 自动跳过重复 Boss（含季节与噩梦变体）");

            // === 快捷键配置 (可自定义) ===
            KeyItemBrowser = Config.Bind("Keys", "ItemBrowser", KeyCode.F6, "Ctrl+打开/关闭物品浏览器");
            KeyForceBossDie = Config.Bind("Keys", "ForceBossDie", KeyCode.F11, "Ctrl+强制Boss死亡");
            KeyClearField = Config.Bind("Keys", "ClearField", KeyCode.F11, "Ctrl+Shift+清场");
            KeyTimeScale = Config.Bind("Keys", "TimeScale", KeyCode.F3, "Ctrl+循环时间倍速");
            KeyReloadConfig = Config.Bind("Keys", "ReloadConfig", KeyCode.F5, "Ctrl+重载配置");
            KeyAttrPanel = Config.Bind("Keys", "AttrPanel", KeyCode.F9, "Ctrl+打开属性面板");
            KeyLogWindow = Config.Bind("Keys", "LogWindow", KeyCode.L, "Ctrl+Shift+打开实时日志窗口");
            KeyPerformanceWindow = Config.Bind("Keys", "PerfWindow", KeyCode.P, "Ctrl+Shift+打开性能面板");
            KeyTeleport = Config.Bind("Keys", "Teleport", KeyCode.D, "Ctrl+Shift+瞬移到鼠标位置");
            KeySkipLevel = Config.Bind("Keys", "SkipLevel", KeyCode.F12, "Ctrl+Shift+打开跳关面板");
            KeyExportList = Config.Bind("Keys", "ExportList", KeyCode.F2, "Ctrl+导出物品列表");
            KeyMasterPanel = Config.Bind("Keys", "MasterPanel", KeyCode.F2, "总调试面板开关（无 Ctrl/Shift）");

            // === 帧率 ===
            UnlockFrameRate = Config.Bind("Performance", "UnlockFrameRate", true,
                "解除帧率限制（关闭垂直同步并强制 targetFrameRate）");
            TargetFrameRate = Config.Bind("Performance", "TargetFrameRate", 240,
                "目标帧率（60~360）");

            // === UI 配置 ===
            ShowOnlyUnownedEnabled = Config.Bind("UI", "ShowOnlyUnowned", false, "浏览器仅显示未拥有物品");
            LogWindowAutoOpen = Config.Bind("UI", "LogWindowAutoOpen", false, "启动时自动打开日志页");

            harmony = new Harmony("local.lostcastle.debug");
            harmony.PatchAll(typeof(DebugPlugin).Assembly);
            SceneManager.sceneLoaded += OnSceneLoaded;
            RegisterLogCallback();
            LoadFavorites();
            LoadWindowRect();
            ApplyFrameRateLimit();
            if (LogWindowAutoOpen != null && LogWindowAutoOpen.Value)
            {
                pendingAutoOpenLog = true;
            }
            // 启动时打印一条带时间戳的日志确认配置加载成功
            SingleLog.Log.LogInfo("[BOOT] LostCastleDebug ready");
            TryAttach();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            BossRush.Reset();
            RestorePause();
            GodSwordBerserk.Reset();
            UnregisterLogCallback();
            SaveFavorites();
            SaveWindowRect();
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }

        // === 日志回调 ===
        private void RegisterLogCallback()
        {
            if (logCallbackRegistered) return;
            try
            {
                Application.logMessageReceivedThreaded += OnLogMsg;
                logCallbackRegistered = true;
            }
            catch
            {
                try
                {
                    Application.logMessageReceived += OnLogMsg;
                    logCallbackRegistered = true;
                }
                catch { }
            }
        }
        private void UnregisterLogCallback()
        {
            if (!logCallbackRegistered) return;
            try { Application.logMessageReceivedThreaded -= OnLogMsg; } catch { }
            try { Application.logMessageReceived -= OnLogMsg; } catch { }
            logCallbackRegistered = false;
        }
        private void OnLogMsg(string condition, string stackTrace, LogType type)
        {
            lock (ringLog)
            {
                ringLog.Add($"[{type}] {condition}");
                if (ringLog.Count > RingLogCap) ringLog.RemoveRange(0, ringLog.Count - RingLogCap);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttach();
            ApplyFrameRateLimit();
            maxStatApplied = false;
            if (showMaster)
            {
                SetBrowser(false);
            }
            // P0-3: 清静态缓存, 防止换关后污染
            MaxStatTool.ResetCache();
            GodSwordCombo.ResetCache();
            GodSwordBerserk.Reset();
            EquipOptimizer.ResetLogged();
            BossStageTracePatch.ResetRecovered();
            LunaticMode.OnSceneChanged();
            BossRush.OnSceneLoaded(scene.name);
        }

        private void Update()
        {
            if (attached == null)
            {
                TryAttach();
            }
            TryApplyMaxStats();
            HandleItemKeys();

            // === FPS 计数 ===
            frameCounter++;
            float nowPerf = Time.unscaledTime;
            if (nowPerf - lastPerfSample >= 0.5f)
            {
                fpsValue = frameCounter / (nowPerf - lastPerfSample);
                frameCounter = 0;
                lastPerfSample = nowPerf;
            }
            // 每 0.25s 强制一次帧率, 防止游戏在场景切换/设置界面里重置
            if (nowPerf >= nextFrameRateCheck)
            {
                nextFrameRateCheck = nowPerf + 0.25f;
                ApplyFrameRateLimit();
            }

            bool hasCtrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool hasShift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // 总面板开关（无 Ctrl/Shift 时响应，避免和 Ctrl+F2 导出冲突）
            if (!hasCtrl && !hasShift && Input.GetKeyDown(KeyMasterPanel.Value))
            {
                ToggleMaster(showMaster ? masterTab : 0);
            }
            if (pendingAutoOpenLog)
            {
                pendingAutoOpenLog = false;
                OpenMasterTab(4);
            }

            // Ctrl + 键
            if (hasCtrl)
            {
                if (Input.GetKeyDown(KeyItemBrowser.Value))
                {
                    ToggleMaster(0);
                }
                if (Input.GetKeyDown(KeyForceBossDie.Value))
                {
                    BossTools.ForceBossDeath(Logger);
                }
                if (Input.GetKeyDown(KeyTimeScale.Value))
                {
                    CycleTimeScale();
                }
                if (Input.GetKeyDown(KeyReloadConfig.Value))
                {
                    ReloadConfig();
                }
                if (Input.GetKeyDown(KeyAttrPanel.Value))
                {
                    OpenMasterTab(1);
                }
                if (Input.GetKeyDown(KeyExportList.Value))
                {
                    ExportItemList();
                }
            }

            // Ctrl + Shift + 键
            if (hasCtrl && hasShift)
            {
                if (Input.GetKeyDown(KeyClearField.Value))
                {
                    BossTools.KillAllProperly();
                    SingleLog.Log.LogInfo("[CLEAR] KillAllProperly triggered");
                }
                if (Input.GetKeyDown(KeyLogWindow.Value))
                {
                    OpenMasterTab(4);
                }
                if (Input.GetKeyDown(KeyPerformanceWindow.Value))
                {
                    OpenMasterTab(5);
                }
                if (Input.GetKeyDown(KeyTeleport.Value))
                {
                    TeleportToMouse();
                }
                if (Input.GetKeyDown(KeySkipLevel.Value))
                {
                    OpenMasterTab(2);
                }
            }

            // God/Holy Sword 狂暴: 持剑期间持续生效, 换武器/死亡自动撤销
            Hero berserkHero = GetHero();
            bool wantBerserk = GodSwordBerserkEnabled != null && GodSwordBerserkEnabled.Value
                && berserkHero != null && GodSwordCombo.IsEmpoweredSword(berserkHero);
            GodSwordBerserk.Tick(berserkHero, wantBerserk,
                GodSwordBerserkDamage != null ? GodSwordBerserkDamage.Value : 1.5f,
                GodSwordBerserkSpeed != null ? GodSwordBerserkSpeed.Value : 0.3f);

            // 炼狱模式: 每秒结算合约效果
            LunaticMode.Tick();
            BossRush.Tick();
            SteelOverflow.Tick();

            // 无敌: 每 0.2s 拉满血 (节流)
            if (GodModeEnabled != null && GodModeEnabled.Value && Time.unscaledTime >= godModeNextCheck)
            {
                godModeNextCheck = Time.unscaledTime + 0.2f;
                ForceFullHp();
            }
            // 自动回血: 每 0.5s 拉满血
            if (AutoHealEnabled != null && AutoHealEnabled.Value && Time.unscaledTime >= autoHealNextCheck && !IsBrowserPaused())
            {
                autoHealNextCheck = Time.unscaledTime + 0.5f;
                ForceFullHp();
            }
            if (AutoPickupEnabled != null && AutoPickupEnabled.Value
                && Time.unscaledTime >= autoPickupNextCheck && !IsBrowserPaused())
            {
                autoPickupNextCheck = Time.unscaledTime + 0.15f;
                AutoPickupNearby();
            }
        }

        private bool IsBrowserPaused()
        {
            return pausedByUs;
        }

        private void CycleTimeScale()
        {
            if (pausedByUs) return; // 浏览器暂停时不切
            timeScaleIndex = (timeScaleIndex + 1) % TimeScaleLevels.Length;
            float newScale = TimeScaleLevels[timeScaleIndex];
            Time.timeScale = newScale;
            SingleLog.Log.LogInfo("[TIME] timeScale -> " + newScale + "x");
        }

        // === 帧率解锁 ===
        private void ApplyFrameRateLimit()
        {
            if (UnlockFrameRate == null || !UnlockFrameRate.Value)
            {
                return;
            }
            try
            {
                if (QualitySettings.vSyncCount != 0)
                {
                    QualitySettings.vSyncCount = 0;
                }
                int target = Mathf.Clamp(TargetFrameRate != null ? TargetFrameRate.Value : 240, 30, 1000);
                if (Application.targetFrameRate != target)
                {
                    Application.targetFrameRate = target;
                    SingleLog.Log.LogInfo("[FPS] targetFrameRate -> " + target + " vSync=" + QualitySettings.vSyncCount);
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FPS] apply failed: " + ex.Message);
            }
        }

        private void ForceFullHp()
        {
            Hero hero = GetHero();
            if (hero == null || hero.propertiesInspector == null) return;
            var pi = hero.propertiesInspector;
            if (pi.CurrentHp < pi.maxHp)
            {
                pi.CurrentHp = pi.maxHp;
            }
        }

        /// <summary>每 0.15 秒请求拾取附近非装备掉落物；堆叠满或背包已满需要新格子时跳过。</summary>
        private void AutoPickupNearby()
        {
            DDSystem dd = DDSystem.Instance;
            Hero hero = null;
            if (dd != null && dd.heros != null)
            {
                for (int i = 0; i < dd.heros.Count; i++)
                {
                    Hero candidate = dd.heros[i];
                    if (candidate != null && candidate.IsOwner)
                    {
                        hero = candidate;
                        break;
                    }
                }
            }
            if (hero == null || !hero.IsAlive)
            {
                return;
            }
            BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
            if (bag == null)
            {
                return;
            }
            Item[] items = UnityEngine.Object.FindObjectsOfType<Item>();
            float radiusSquared = 36f;
            for (int i = 0; i < items.Length; i++)
            {
                Item item = items[i];
                if (item == null || !item.gameObject.activeInHierarchy || item.isPickup
                    || item.IsForSale || item.IsSpecialShop || item is Equipment)
                {
                    continue;
                }
                if ((item.transform.position - hero.transform.position).sqrMagnitude > radiusSquared)
                {
                    continue;
                }

                Props props = item as Props;
                bool gem = props != null && props.passive_type == Props.PassiveType.Common;
                bool stackable = !gem && bag.isHasItemInBagByName(item.itemName)
                    && bag.item_stack.ContainsKey(item.itemName);
                if (gem)
                {
                    // 四色宝石走 common_stack，不占背包格子，只受自身上限约束。
                    if (bag.common_stack.ContainsKey(props.common_category)
                        && bag.common_stack[props.common_category] >= GemStackLimit)
                    {
                        continue;
                    }
                }
                else if (stackable)
                {
                    // 已持有且可堆叠：只受堆叠上限约束，不占用新格子。
                    if (bag.IsItemFull(item, 1))
                    {
                        continue;
                    }
                }
                else if (bag.IsFull())
                {
                    // 背包格子已满：不再拾取需要新格子的物品。
                    continue;
                }
                if (item.NetId <= 0)
                {
                    // 未联网的本地实体直接本地拾取，宝石常见于此。
                    if (gem && item.PickUpOnLocal(hero.NetId))
                    {
                        SingleLog.Log.LogInfo("[PICKUP] gem local " + item.itemName);
                    }
                    continue;
                }
                try
                {
                    hero.OwnerPickUp(item.NetId);
                    SingleLog.Log.LogInfo("[PICKUP] " + (gem ? "gem " : "requested ")
                        + item.itemName + " id=" + item.NetId);
                }
                catch (Exception ex)
                {
                    SingleLog.Log.LogWarning("[PICKUP] failed " + item.itemName + ": " + ex.Message);
                }
            }
        }

        // === 一键重载配置 ===
        private void ReloadConfig()
        {
            try
            {
                Config.Reload();
                SingleLog.Log.LogInfo("[CFG] Config reloaded. GodMode=" + (GodModeEnabled?.Value) + " AutoHeal=" + (AutoHealEnabled?.Value));
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogError("[CFG] Reload failed: " + ex.Message);
            }
        }

        // === 瞬移到鼠标 ===
        private void TeleportToMouse()
        {
            Camera cam = Camera.main;
            if (cam == null) { SingleLog.Log.LogWarning("[TP] Camera.main is null"); return; }
            Hero hero = GetHero();
            if (hero == null) { SingleLog.Log.LogWarning("[TP] No hero"); return; }
            Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, 10f));
            Vector3 pos = new Vector3(mouseWorld.x, mouseWorld.y, hero.transform.position.z);
            hero.transform.position = pos;
            SingleLog.Log.LogInfo("[TP] Teleport -> " + pos);
        }

        // === 导出物品列表 ===
        private void ExportItemList()
        {
            try
            {
                EnsurePools(DDSystem.Instance);
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "BepInEx", "Export");
                System.IO.Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, "items_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
                var lines = new List<string>();
                lines.Add("=== Weapons (" + weaponEntries.Count + ") ===");
                foreach (var e in weaponEntries) lines.Add("  " + e.Label + "\t(" + e.Name + ")");
                lines.Add("=== Armors (" + armorEntries.Count + ") ===");
                foreach (var e in armorEntries) lines.Add("  " + e.Label + "\t(" + e.Name + ")");
                lines.Add("=== Passives (" + passiveEntries.Count + ") ===");
                foreach (var e in passiveEntries) lines.Add("  " + e.Label + "\t(" + e.Name + ")");
                lines.Add("=== Actives (" + activeEntries.Count + ") ===");
                foreach (var e in activeEntries) lines.Add("  " + e.Label + "\t(" + e.Name + ")");
                System.IO.File.WriteAllLines(file, lines);
                SingleLog.Log.LogInfo("[EXPORT] item list written -> " + file);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogError("[EXPORT] failed: " + ex.Message);
            }
        }

        // === 收藏夹持久化 ===
        private string FavorPath => System.IO.Path.Combine(Application.dataPath, "..", "BepInEx", "config", "lostcastle.favorites.json");
        [Serializable]
        private class FavoritesFile
        {
            public List<string> items = new List<string>();
        }

        private void LoadFavorites()
        {
            try
            {
                string p = FavorPath;
                if (!System.IO.File.Exists(p)) return;
                string json = System.IO.File.ReadAllText(p);
                if (string.IsNullOrEmpty(json)) return;
                favorites.Clear();
                // JsonUtility 不支持顶层数组, 新格式为 { "items": [...] }; 兼容旧数组格式
                if (json.TrimStart().StartsWith("{"))
                {
                    FavoritesFile data = UnityEngine.JsonUtility.FromJson<FavoritesFile>(json);
                    if (data != null && data.items != null)
                    {
                        for (int i = 0; i < data.items.Count; i++)
                        {
                            if (!string.IsNullOrEmpty(data.items[i])) favorites.Add(data.items[i]);
                        }
                    }
                }
                else
                {
                    string[] arr = UnityEngine.JsonUtility.FromJson<string[]>(json);
                    if (arr != null)
                    {
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (!string.IsNullOrEmpty(arr[i])) favorites.Add(arr[i]);
                        }
                    }
                }
                SingleLog.Log.LogInfo("[FAV] loaded " + favorites.Count + " favorites");
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FAV] load failed: " + ex.Message);
            }
        }
        private void SaveFavorites()
        {
            try
            {
                string p = FavorPath;
                string dir = System.IO.Path.GetDirectoryName(p);
                System.IO.Directory.CreateDirectory(dir);
                FavoritesFile data = new FavoritesFile();
                foreach (string n in favorites)
                {
                    data.items.Add(n);
                }
                System.IO.File.WriteAllText(p, UnityEngine.JsonUtility.ToJson(data));
                SingleLog.Log.LogInfo("[FAV] saved " + data.items.Count + " favorites");
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[FAV] save failed: " + ex.Message);
            }
        }
        private void ToggleFavorite(string name)
        {
            if (favorites.Contains(name)) favorites.Remove(name);
            else favorites.Add(name);
            SaveFavorites();
        }

        // === 窗口位置持久化 ===
        private string WindowRectPath => System.IO.Path.Combine(Application.dataPath, "..", "BepInEx", "config", "lostcastle.window.json");
        private void LoadWindowRect()
        {
            try
            {
                if (!System.IO.File.Exists(WindowRectPath)) return;
                string json = System.IO.File.ReadAllText(WindowRectPath);
                var dict = UnityEngine.JsonUtility.FromJson<SerializableRectDict>(json);
                if (dict != null)
                {
                    Rect r;
                    if (!string.IsNullOrEmpty(dict.browser) && TryParseRect(dict.browser, out r)) windowRect = r;
                    if (!string.IsNullOrEmpty(dict.log) && TryParseRect(dict.log, out r)) logWindowRect = r;
                    if (!string.IsNullOrEmpty(dict.attr) && TryParseRect(dict.attr, out r)) attrPanelRect = r;
                    if (!string.IsNullOrEmpty(dict.perf) && TryParseRect(dict.perf, out r)) perfPanelRect = r;
                    if (!string.IsNullOrEmpty(dict.skip) && TryParseRect(dict.skip, out r)) skipLevelRect = r;
                    // 旧版本保存的窗口太小，升级到总面板后强制放大
                    if (windowRect.width < 900f || windowRect.height < 620f)
                    {
                        windowRect = new Rect(windowRect.x, windowRect.y, 1000f, 720f);
                    }
                }
            }
            catch { }
        }
        private static bool TryParseRect(string s, out Rect r)
        {
            r = default(Rect);
            try
            {
                // 兼容两种格式:
                //   Rect.ToString() -> "(x:40.00, y:30.00, width:1000.00, height:794.00)"
                //   手写格式       -> "Rect (40, 30, 1000, 720)" / "40,30,1000,720"
                string inner = (s ?? "").Trim();
                if (inner.StartsWith("Rect"))
                {
                    inner = inner.Substring(4).Trim();
                }
                if (inner.StartsWith("(") && inner.EndsWith(")"))
                {
                    inner = inner.Substring(1, inner.Length - 2);
                }
                string[] parts = inner.Split(',');
                if (parts.Length != 4)
                {
                    return false;
                }
                float[] v = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    string token = parts[i].Trim();
                    int colon = token.LastIndexOf(':');
                    if (colon >= 0)
                    {
                        token = token.Substring(colon + 1);
                    }
                    if (!float.TryParse(token.Trim(), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out v[i]))
                    {
                        return false;
                    }
                }
                r = new Rect(v[0], v[1], v[2], v[3]);
                return true;
            }
            catch
            {
                return false;
            }
        }
        private void SaveWindowRect()
        {
            try
            {
                var dict = new SerializableRectDict
                {
                    browser = windowRect.ToString(),
                    log = logWindowRect.ToString(),
                    attr = attrPanelRect.ToString(),
                    perf = perfPanelRect.ToString(),
                    skip = skipLevelRect.ToString()
                };
                string dir = System.IO.Path.GetDirectoryName(WindowRectPath);
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(WindowRectPath, UnityEngine.JsonUtility.ToJson(dict));
            }
            catch { }
        }

        [Serializable]
        private class SerializableRectDict
        {
            public string browser; public string log; public string attr; public string perf; public string skip;
        }

        // === Spawn 带数量 ===
        private void SpawnWithCount(string itemName, int count)
        {
            DDSystem dd = DDSystem.Instance;
            Hero hero = GetHero();
            if (dd == null || hero == null) return;
            EnsurePools(dd);
            if (tab == 2)
            {
                for (int i = 0; i < count; i++) GrantPassive(hero, itemName);
                return;
            }
            string kind = tab == 0 ? "weapon" : (tab == 1 ? "armor" : "active");
            for (int i = 0; i < count; i++) Spawn(dd, hero, itemName, kind, -1, CurrentEntries().Count);
        }

        // === 历史记录 ===
        private void PushRecent(string name)
        {
            recentSpawns.Enqueue(name);
            if (recentSpawns.Count > RecentCap) recentSpawns.Dequeue();
        }

        private void TryAttach()
        {
            GameObject system = GameObject.Find("system");
            if (system == null)
            {
                return;
            }
            if (system.GetComponent<DDSystem>() == null)
            {
                return;
            }
            attached = system.GetComponent<TestThings>();
            if (attached == null)
            {
                attached = system.AddComponent<TestThings>();
                if (attached != null)
                {
                    Logger.LogInfo("debug keys attached to 'system'");
                }
            }
        }

        /// <summary>噩梦祭坛/NPC 开启时同步启用炼狱模式。</summary>
        internal static void SetLunaticFromNpc(bool on)
        {
            if (LunaticEnabled == null)
            {
                return;
            }
            if (LunaticEnabled.Value == on)
            {
                if (on)
                {
                    LunaticMode.ForceTick();
                }
                return;
            }
            LunaticEnabled.Value = on;
            if (on)
            {
                LunaticMode.ForceTick();
                SingleLog.Log.LogInfo("[LUNATIC] enabled by nightmare NPC, contracts risk=" + LunaticMode.RiskPoints);
            }
            else
            {
                LunaticMode.Reset();
                SingleLog.Log.LogInfo("[LUNATIC] disabled by nightmare NPC");
            }
        }

        private Hero GetHero()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null || dd.heros.Count == 0)
            {
                return null;
            }
            return dd.heros[0];
        }

        private void HandleItemKeys()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null || dd.heros.Count == 0)
            {
                return;
            }
            Hero hero = dd.heros[0];
            if (hero == null)
            {
                return;
            }
            if (Input.GetKey(KeyCode.LeftControl))
            {
                return;
            }

            // P2-8: EnsurePools 节流, 每 0.5s 最多一次
            if (Time.unscaledTime >= nextPoolCheck)
            {
                nextPoolCheck = Time.unscaledTime + 0.5f;
                EnsurePools(dd);
            }

            if (Input.GetKeyDown(KeyCode.F7))
            {
                SpawnRandomPassive(dd, hero);
            }
            else if (Input.GetKeyDown(KeyCode.F8))
            {
                SpawnRandom(dd, hero, NamesOf(armorEntries), spawnedArmors, "armor");
            }
            else if (Input.GetKeyDown(KeyCode.F9))
            {
                SpawnRandom(dd, hero, NamesOf(weaponEntries), spawnedWeapons, "weapon");
            }
            else if (Input.GetKeyDown(KeyCode.F10))
            {
                SpawnRandom(dd, hero, NamesOf(activeEntries), null, "active");
            }
        }

        private void TryApplyMaxStats()
        {
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.MaxStatOverrideEnabled == null || !DebugPlugin.MaxStatOverrideEnabled.Value)
            {
                return;
            }
            if (maxStatApplied)
            {
                return;
            }
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.equipMgr == null || dd.propsMgr == null)
            {
                return;
            }
            if (dd.equipMgr.weapons == null || dd.equipMgr.weapons.Count == 0)
            {
                return;
            }
            EnsurePools(dd);
            if (!poolsReady)
            {
                return;
            }
            maxStatApplied = true;
            Logger.LogInfo("[MAX] justice overrides enabled");
            MaxStatTool.Run(Logger, NamesOf(weaponEntries), NamesOf(armorEntries),
                new[] { "Holy Sword", "Sword Of Justice", "God Sword" }, "DragonKnight");
        }

        private static List<string> NamesOf(List<ItemEntry> entries)
        {
            List<string> names = new List<string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                names.Add(entries[i].Name);
            }
            return names;
        }

        private void EnsurePools(DDSystem dd)
        {
            EnsurePools(dd, false);
        }

        private void EnsurePools(DDSystem dd, bool force)
        {
            if (dd == null || dd.equipMgr == null || dd.propsMgr == null)
            {
                return;
            }
            int signature = PoolsSignature(dd);
            if (!force && poolsReady && signature == poolSignature)
            {
                return;
            }
            poolSignature = signature;
            weaponEntries.Clear();
            armorEntries.Clear();
            passiveEntries.Clear();
            activeEntries.Clear();

            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.cthulhu_weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.mysteriousSmithInShop_weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.dailyTaskRewardWeaponList, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.LockList, Equipment.EquipType.WEAPON);

            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.armors, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.outcrop_armors, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.dailyTaskRewardArmorList, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.LockList, Equipment.EquipType.ARMOR);

            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_common_list);
            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_elf_list);
            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_treasure_list);
            AddEntries(activeEntries, new HashSet<string>(), dd.propsMgr.active_props_list);

            poolsReady = true;
            weaponEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            armorEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            passiveEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            activeEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            Logger.LogInfo("pools: armor=" + armorEntries.Count + " weapon=" + weaponEntries.Count
                + " passive=" + passiveEntries.Count + " active=" + activeEntries.Count
                + " | armorSrc: armors=" + CountOf(dd.equipMgr.armors)
                + " outcrop=" + CountOf(dd.equipMgr.outcrop_armors)
                + " daily=" + CountOf(dd.equipMgr.dailyTaskRewardArmorList)
                + " lockArmor=" + CountLock(dd, Equipment.EquipType.ARMOR)
                + " || weaponSrc: weapons=" + CountOf(dd.equipMgr.weapons)
                + " cthulhu=" + CountOf(dd.equipMgr.cthulhu_weapons)
                + " smith=" + CountOf(dd.equipMgr.mysteriousSmithInShop_weapons)
                + " daily=" + CountOf(dd.equipMgr.dailyTaskRewardWeaponList)
                + " lockWeapon=" + CountLock(dd, Equipment.EquipType.WEAPON));
        }

        private static int PoolsSignature(DDSystem dd)
        {
            int h = 17;
            h = h * 31 + CountOf(dd.equipMgr.weapons);
            h = h * 31 + CountOf(dd.equipMgr.cthulhu_weapons);
            h = h * 31 + CountOf(dd.equipMgr.mysteriousSmithInShop_weapons);
            h = h * 31 + CountOf(dd.equipMgr.dailyTaskRewardWeaponList);
            h = h * 31 + CountOf(dd.equipMgr.armors);
            h = h * 31 + CountOf(dd.equipMgr.outcrop_armors);
            h = h * 31 + CountOf(dd.equipMgr.dailyTaskRewardArmorList);
            h = h * 31 + CountOf(dd.equipMgr.LockList);
            h = h * 31 + CountOf(dd.propsMgr.passive_common_list);
            h = h * 31 + CountOf(dd.propsMgr.passive_elf_list);
            h = h * 31 + CountOf(dd.propsMgr.passive_treasure_list);
            h = h * 31 + CountOf(dd.propsMgr.active_props_list);
            return h;
        }

        private static int CountOf<T>(List<T> list)
        {
            return list == null ? 0 : list.Count;
        }

        private static int CountLock(DDSystem dd, Equipment.EquipType type)
        {
            List<EquipmentInfo> list = dd.equipMgr.LockList;
            if (list == null)
            {
                return 0;
            }
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].type == type)
                {
                    n++;
                }
            }
            return n;
        }

        private static void AddEntries(List<ItemEntry> dest, HashSet<string> seen, List<EquipmentInfo> list, Equipment.EquipType? onlyType)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                EquipmentInfo info = list[i];
                if (info == null || string.IsNullOrEmpty(info.itemName))
                {
                    continue;
                }
                if (onlyType.HasValue && info.type != onlyType.Value)
                {
                    continue;
                }
                if (!seen.Add(info.itemName))
                {
                    continue;
                }
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info)));
            }
        }

        private static void AddEntries(List<ItemEntry> dest, HashSet<string> seen, List<PropsInfo> list)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                PropsInfo info = list[i];
                if (info == null || string.IsNullOrEmpty(info.itemName))
                {
                    continue;
                }
                if (!seen.Add(info.itemName))
                {
                    continue;
                }
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info)));
            }
        }

        private static string SafeShowName(ItemInfo info)
        {
            try
            {
                string s = info.GetItemNameForShow();
                if (!string.IsNullOrEmpty(s))
                {
                    return s;
                }
            }
            catch
            {
            }
            return info.itemName;
        }

        private void SpawnRandomPassive(DDSystem dd, Hero hero)
        {
            EnsurePools(dd);
            BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
            HashSet<string> owned = new HashSet<string>();
            if (bag != null && bag.passive_props != null)
            {
                for (int i = 0; i < bag.passive_props.Count; i++)
                {
                    Props p = bag.passive_props[i];
                    if (p != null)
                    {
                        owned.Add(p.itemName);
                    }
                }
            }
            List<string> pool = new List<string>();
            for (int i = 0; i < passiveEntries.Count; i++)
            {
                if (!owned.Contains(passiveEntries[i].Name))
                {
                    pool.Add(passiveEntries[i].Name);
                }
            }
            if (pool.Count == 0)
            {
                // 炼狱清房奖励必须始终能掉落；全收集后允许随机重复被动
                for (int i = 0; i < passiveEntries.Count; i++)
                {
                    pool.Add(passiveEntries[i].Name);
                }
            }
            if (pool.Count == 0)
            {
                Logger.LogWarning("passive pool empty");
                return;
            }
            string name = pool[UnityEngine.Random.Range(0, pool.Count)];
            Spawn(dd, hero, name, "passive", owned.Count, passiveEntries.Count);
        }

        /// <summary>炼狱模式清房保底：4 个黄金宝箱 + 1 个随机被动，均走正常掉落与拾取流程。</summary>
        internal void SpawnLunaticRoomRewards()
        {
            DDSystem dd = DDSystem.Instance;
            Hero hero = GetHero();
            if (dd == null || hero == null)
            {
                SingleLog.Log.LogWarning("[LUNATIC] reward skipped: hero or DDSystem missing");
                return;
            }
            EnsurePools(dd);
            // 原生资源：goldenChest = 黄金宝箱；goldChest = 黄金大宝箱
            const string goldenChestName = "goldenChest";
            int spawned = 0;
            Vector3 p = hero.transform.position;
            float[] xs = { -1.6f, 1.6f, -1.6f, 1.6f };
            float[] ys = { 0.7f, 0.7f, -0.7f, -0.7f };
            for (int i = 0; i < 4; i++)
            {
                EntityToken token = new EntityToken();
                token.sync_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
                Vector3 pos = p + new Vector3(xs[i], ys[i], 0f);
                GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(
                    goldenChestName, pos, Quaternion.identity, 0, token.data);
                if (go == null)
                {
                    continue;
                }
                go.SetActive(true);
                Chest chest = go.GetComponent<Chest>();
                if (chest != null)
                {
                    chest.chestType = ChestType.Golden;
                }
                spawned++;
            }
            if (spawned != 4)
            {
                SingleLog.Log.LogWarning("[LUNATIC] golden chest spawn incomplete: " + spawned + "/4");
            }
            SpawnRandomPassive(dd, hero);
            SingleLog.Log.LogInfo("[LUNATIC] rewards spawned goldenChests=" + spawned + " passive=1");
        }

        private void SpawnRandom(DDSystem dd, Hero hero, List<string> pool, HashSet<string> spawned, string kind)
        {
            if (pool == null || pool.Count == 0)
            {
                Logger.LogWarning(kind + " pool empty");
                return;
            }
            List<string> remain = new List<string>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (spawned == null || !spawned.Contains(pool[i]))
                {
                    remain.Add(pool[i]);
                }
            }
            if (remain.Count == 0 && spawned != null)
            {
                spawned.Clear();
                remain.AddRange(pool);
                Logger.LogInfo(kind + " pool exhausted, reset");
            }
            string name = remain[UnityEngine.Random.Range(0, remain.Count)];
            if (spawned != null)
            {
                spawned.Add(name);
            }
            Spawn(dd, hero, name, kind, remain.Count - 1, pool.Count);
        }

        private GameObject InstantiateItem(string itemName, Vector3 position)
        {
            EntityToken token = new EntityToken();
            // P2-9: 用 int.MinValue~int.MaxValue 范围, Random.Range 对 int 重载左闭右开
            token.sync_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(
                itemName,
                position,
                Quaternion.identity,
                0,
                token.data);
            if (go != null)
            {
                go.SetActive(true);
                Equipment spawned = go.GetComponent<Equipment>();
                if (spawned != null)
                {
                    if (itemName == "Holy Sword")
                    {
                        MaxStatTool.WriteJustice(Logger, spawned);
                    }
                    else if (itemName == "Sword Of Justice" || itemName == "God Sword")
                    {
                        MaxStatTool.WriteJustice(Logger, spawned);
                    }
                    else if (itemName == "DragonKnight")
                    {
                        MaxStatTool.WriteMax(Logger, spawned, MaxStatTool.cachedArmorBest, 0);
                    }
                }
                if (spawned != null && spawned.intro != null)
                {
                    string cn;
                    spawned.intro.TryGetValue(GameLanguage.SimplifiedChinese, out cn);
                    Logger.LogInfo("[MAX] spawned " + itemName + " intro=" + cn
                        + " atk=" + (spawned.basicAttributes.Count > 0
                            ? spawned.basicAttributes[0].value.ToString() : "none"));
                }
            }
            return go;
        }

        private void Spawn(DDSystem dd, Hero hero, string itemName, string kind, int remain, int total)
        {
            try
            {
                GameObject go = InstantiateItem(itemName, hero.transform.position);
                if (go == null)
                {
                    Logger.LogWarning("instantiate failed: " + itemName);
                    return;
                }
                Item item = go.GetComponent<Item>();
                if (item == null)
                {
                    Logger.LogWarning("no Item component: " + itemName);
                    return;
                }
                Equipment equip = item as Equipment;
                if (equip != null)
                {
                    equip.EnchantAttributeIndex = GetBestEnchantIndex(dd);
                    EquipOptimizer.Attach(go);
                }
                DropItem(dd, hero, item, kind, remain, total);
            }
            catch (Exception ex)
            {
                Logger.LogError("spawn failed: " + itemName + " " + ex);
            }
        }

        private static int GetBestEnchantIndex(DDSystem dd)
        {
            if (dd.attrsMgr == null || dd.attrsMgr.attribute_enchant == null || dd.attrsMgr.attribute_enchant.Length == 0)
            {
                return -1;
            }
            Equipment.EquipAttribute[] arr = dd.attrsMgr.attribute_enchant;
            int bestAttack = -1;
            int bestAttackValue = int.MinValue;
            int bestAny = 0;
            int bestAnyValue = int.MinValue;
            for (int i = 0; i < arr.Length; i++)
            {
                Equipment.EquipAttribute attr = arr[i];
                if (attr == null)
                {
                    continue;
                }
                if (attr.value > bestAnyValue)
                {
                    bestAnyValue = attr.value;
                    bestAny = i;
                }
                if (attr.type == Equipment.EquipAttributeType.ATTACK && attr.value > bestAttackValue)
                {
                    bestAttackValue = attr.value;
                    bestAttack = i;
                }
            }
            return bestAttack >= 0 ? bestAttack : bestAny;
        }

        private void DropItem(DDSystem dd, Hero hero, Item item, string kind, int remain, int total)
        {
            try
            {
                if (dropItemMethod == null)
                {
                    dropItemMethod = typeof(BagSystem).GetMethod(
                        "DropItem",
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new[] { typeof(Item), typeof(bool) },
                        null);
                }
                if (dropItemMethod == null)
                {
                    Logger.LogWarning("BagSystem.DropItem not found");
                    return;
                }
                BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
                if (bag == null)
                {
                    Logger.LogWarning("bag system not found");
                    return;
                }
                dropItemMethod.Invoke(bag, new object[] { item, false });
                Logger.LogInfo("dropped " + kind + ": " + item.name + " (remaining " + remain + "/" + total + ")");
            }
            catch (Exception ex)
            {
                Logger.LogError("drop failed: " + ex);
            }
        }

        private readonly HashSet<string> grantingItems = new HashSet<string>();

        private void GrantPassive(Hero hero, string itemName)
        {
            // P1-7: 单项防重入, 浏览器连点不会重复
            if (!grantingItems.Add(itemName))
            {
                Logger.LogWarning("already granting: " + itemName);
                return;
            }
            StartCoroutine(GrantPassiveRoutine(hero, itemName));
        }

        private IEnumerator GrantPassiveRoutine(Hero hero, string itemName)
        {
            try
            {
                yield return GrantOne(hero, itemName);
            }
            finally
            {
                grantingItems.Remove(itemName);
            }
        }

        private IEnumerator GrantOne(Hero hero, string itemName)
        {
            if (hero == null)
            {
                yield break;
            }
            GameObject go = null;
            try
            {
                go = InstantiateItem(itemName, hero.transform.position);
            }
            catch (Exception ex)
            {
                Logger.LogError("grant instantiate failed: " + itemName + " " + ex);
                yield break;
            }
            if (go == null)
            {
                Logger.LogWarning("grant instantiate failed: " + itemName);
                yield break;
            }
            yield return null;
            Item item = go.GetComponent<Item>();
            Props props = item as Props;
            if (props == null)
            {
                Logger.LogWarning("not a props: " + itemName);
                yield break;
            }
            try
            {
                props.GetWithoutPick(hero.NetId);
                Logger.LogInfo("granted passive: " + itemName);
            }
            catch (Exception ex)
            {
                Logger.LogError("grant failed: " + itemName + " " + ex);
            }
        }

        private void GrantAllPassives(Hero hero)
        {
            if (granting)
            {
                return;
            }
            StartCoroutine(GrantAllPassivesRoutine(hero));
        }

        private IEnumerator GrantAllPassivesRoutine(Hero hero)
        {
            granting = true;
            grantProgress = "准备中...";
            DDSystem dd = DDSystem.Instance;
            int granted = 0;
            int skipped = 0;
            try
            {
                EnsurePools(dd);
                for (int i = 0; i < passiveEntries.Count; i++)
                {
                    // P1-7: 循环内重查 owned, 避免 bag 在循环中变化导致跳过/重复
                    HashSet<string> owned = new HashSet<string>();
                    BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
                    if (bag != null && bag.passive_props != null)
                    {
                        for (int j = 0; j < bag.passive_props.Count; j++)
                        {
                            Props p = bag.passive_props[j];
                            if (p != null)
                            {
                                owned.Add(p.itemName);
                            }
                        }
                    }
                    string name = passiveEntries[i].Name;
                    if (owned.Contains(name))
                    {
                        skipped++;
                        continue;
                    }
                    grantProgress = "获得被动 " + (i + 1) + "/" + passiveEntries.Count + "：" + passiveEntries[i].Label;
                    yield return GrantOne(hero, name);
                    granted++;
                    yield return null;
                }
            }
            finally
            {
                granting = false;
                grantProgress = "";
                Logger.LogInfo("grant all passives done: granted=" + granted + " skipped=" + skipped);
            }
        }

        private void SetBrowser(bool open)
        {
            if (showMaster == open)
            {
                return;
            }
            showMaster = open;
            if (open)
            {
                savedTimeScale = Time.timeScale;
                pausedByUs = true;
                Time.timeScale = 0f;
                savedCursorVisible = Cursor.visible;
                savedCursorLock = Cursor.lockState;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                Hero hero = GetHero();
                if (hero != null)
                {
                    EnsurePools(DDSystem.Instance, true);
                }
            }
            else
            {
                RestorePause();
            }
        }

        private void ToggleMaster(int tabIndex)
        {
            if (showMaster && masterTab == tabIndex)
            {
                SetBrowser(false);
                return;
            }
            masterTab = tabIndex;
            SetBrowser(true);
        }

        private void OpenMasterTab(int tabIndex)
        {
            masterTab = tabIndex;
            SetBrowser(true);
        }

        private void RestorePause()
        {
            if (!pausedByUs)
            {
                return;
            }
            pausedByUs = false;
            Time.timeScale = savedTimeScale;
            Cursor.visible = savedCursorVisible;
            Cursor.lockState = savedCursorLock;
        }

        private void OnGUI()
        {
            if (windowStyle == null) EnsureStyles();
            DrawMonsterHealthOverlay();
            if (showMaster)
            {
                string[] names = { "物品", "角色", "关卡", "调试开关", "日志", "性能", "Boss Rush" };
                int mt = Mathf.Clamp(masterTab, 0, names.Length - 1);
                windowRect = GUILayout.Window(918273, windowRect, DrawMaster,
                    "Lost Castle 总调试面板 — " + names[mt] + "   (F2 开关)", windowStyle);
            }
            if (showContractPanel)
            {
                contractRect = GUILayout.Window(918274, contractRect, DrawContractWindow,
                    GUIContent.none, contractWindowStyle);
            }
        }

        private void DrawMonsterHealthOverlay()
        {
            if (MonsterHealthEnabled == null || !MonsterHealthEnabled.Value
                || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Camera cam = Camera.main;
            Hero hero = GetHero();
            if (cam == null || hero == null)
            {
                return;
            }
            Monster[] monsters = UnityEngine.Object.FindObjectsOfType<Monster>();
            Color oldColor = GUI.color;
            const float width = 86f;
            for (int i = 0; i < monsters.Length; i++)
            {
                Monster m = monsters[i];
                if (m == null || !m.IsAlive || m.MyTeamType == hero.MyTeamType)
                {
                    continue;
                }
                var pi = m.propertiesInspector;
                if (pi == null || pi.maxHp <= 0 || pi.CurrentHp <= 0)
                {
                    continue;
                }
                Vector3 screen = cam.WorldToScreenPoint(m.transform.position);
                if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width
                    || screen.y < 0f || screen.y > Screen.height)
                {
                    continue;
                }
                float x = screen.x - width * 0.5f;
                float y = Screen.height - screen.y + 8f;
                if (y < 0f || y + 27f > Screen.height)
                {
                    continue;
                }
                float ratio = Mathf.Clamp01((float)pi.CurrentHp / pi.maxHp);
                Rect back = new Rect(x, y, width, 7f);
                GUI.color = new Color(0f, 0f, 0f, 0.78f);
                GUI.DrawTexture(back, Texture2D.whiteTexture);
                GUI.color = Color.Lerp(new Color(0.9f, 0.18f, 0.15f, 0.95f),
                    new Color(0.25f, 0.9f, 0.35f, 0.95f), ratio);
                GUI.DrawTexture(new Rect(x + 1f, y + 1f, (width - 2f) * ratio, 5f),
                    Texture2D.whiteTexture);
                GUI.color = Color.white;
                string text = pi.CurrentHp + "/" + pi.maxHp;
                Rect label = new Rect(x, y + 7f, width, 20f);
                GUI.Label(new Rect(label.x + 1f, label.y + 1f, label.width, label.height),
                    text, monsterHpShadowStyle);
                GUI.Label(label, text, monsterHpStyle);
            }
            GUI.color = oldColor;
        }

        private void EnsureStyles()
        {
            if (windowStyle != null)
            {
                return;
            }
            // P2-11: 跨平台字体 fallback (Windows 微软雅黑 / Linux Noto Sans CJK / Steam Deck)
            string[] fontNames = new[]
            {
                "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun",
                "Noto Sans CJK SC", "Noto Sans CJK", "WenQuanYi Micro Hei", "WenQuanYi Zen Hei",
                "Source Han Sans SC", "Source Han Sans CN", "Source Han Sans",
                "PingFang SC", "Hiragino Sans GB",
                "Arial Unicode MS", "DejaVu Sans", "Arial"
            };
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(fontNames, 15);
                // 验证字体真的被解析, 否则退到系统里第一个含 CJK 字形的字体
                if (uiFont == null || !FontHasCJK(uiFont))
                {
                    string[] allFonts = Font.GetOSInstalledFontNames();
                    for (int i = 0; i < allFonts.Length; i++)
                    {
                        string f = allFonts[i];
                        if (f == null) continue;
                        string lower = f.ToLowerInvariant();
                        if (lower.Contains("cjk") || lower.Contains("han") || lower.Contains("yahei")
                            || lower.Contains("ming") || lower.Contains("hei") || lower.Contains("song")
                            || lower.Contains("fang") || lower.Contains("kai") || lower.Contains("pingfang")
                            || lower.Contains("hiragino") || lower.Contains("wenquanyi"))
                        {
                            uiFont = Font.CreateDynamicFontFromOSFont(f, 15);
                            if (uiFont != null && FontHasCJK(uiFont)) break;
                        }
                    }
                }
            }
            catch
            {
                uiFont = null;
            }
            Color panel = HexColor("20252F");
            Color border = HexColor("333C4B");
            Color btn = HexColor("262D39");
            Color btnHover = HexColor("313A49");
            Color accent = HexColor("3DDC97");
            Color text = HexColor("D8DFE9");
            Color dim = HexColor("8B94A5");
            Color row = HexColor("1C212A");
            Color rowHover = HexColor("2B3342");

            Texture2D texWindow = BorderTex(panel, border, 8);
            Texture2D texBtn = BorderTex(btn, border, 8);
            Texture2D texBtnHover = BorderTex(btnHover, border, 8);
            Texture2D texTabActive = BorderTex(accent, accent, 8);
            Texture2D texRow = BorderTex(row, row, 8);
            Texture2D texRowHover = BorderTex(rowHover, rowHover, 8);
            Texture2D texField = BorderTex(HexColor("161A21"), border, 8);
            texAccent = SolidTex(accent);

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.normal.background = texWindow;
            windowStyle.onNormal.background = texWindow;
            windowStyle.normal.textColor = text;
            windowStyle.onNormal.textColor = text;
            windowStyle.fontSize = 15;
            windowStyle.fontStyle = FontStyle.Bold;

            tabStyle = new GUIStyle(GUI.skin.button);
            tabStyle.fontSize = 14;
            tabStyle.normal.background = texBtn;
            tabStyle.hover.background = texBtnHover;
            tabStyle.active.background = texBtnHover;
            tabStyle.normal.textColor = text;
            tabStyle.hover.textColor = Color.white;
            tabStyle.active.textColor = Color.white;

            tabActiveStyle = new GUIStyle(tabStyle);
            tabActiveStyle.fontStyle = FontStyle.Bold;
            tabActiveStyle.normal.background = texTabActive;
            tabActiveStyle.hover.background = texTabActive;
            tabActiveStyle.normal.textColor = HexColor("0D1411");
            tabActiveStyle.hover.textColor = HexColor("0D1411");

            Color gold = HexColor("E8B93F");
            Texture2D texGold = BorderTex(gold, HexColor("F7DE8A"), 8);
            contractGroupGoldStyle = new GUIStyle(tabStyle);
            contractGroupGoldStyle.fontStyle = FontStyle.Bold;
            contractGroupGoldStyle.normal.background = texGold;
            contractGroupGoldStyle.hover.background = texGold;
            contractGroupGoldStyle.active.background = texGold;
            contractGroupGoldStyle.normal.textColor = HexColor("1B1508");
            contractGroupGoldStyle.hover.textColor = HexColor("1B1508");
            contractGroupGoldStyle.active.textColor = HexColor("1B1508");

            entryStyle = new GUIStyle(GUI.skin.button);
            entryStyle.fontSize = 14;
            entryStyle.alignment = TextAnchor.MiddleLeft;
            entryStyle.normal.background = texRow;
            entryStyle.hover.background = texRowHover;
            entryStyle.active.background = texRowHover;
            entryStyle.normal.textColor = text;
            entryStyle.hover.textColor = Color.white;
            entryStyle.active.textColor = Color.white;
            entryStyle.padding = new RectOffset(10, 8, 2, 2);

            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 14;
            labelStyle.alignment = TextAnchor.MiddleLeft;
            labelStyle.normal.textColor = text;

            dimStyle = new GUIStyle(labelStyle);
            dimStyle.normal.textColor = dim;
            dimStyle.fontSize = 12;

            monsterHpStyle = new GUIStyle(labelStyle);
            monsterHpStyle.fontSize = 12;
            monsterHpStyle.fontStyle = FontStyle.Bold;
            monsterHpStyle.alignment = TextAnchor.MiddleCenter;
            monsterHpStyle.fixedHeight = 20f;
            monsterHpStyle.padding = new RectOffset(0, 0, 0, 0);
            monsterHpStyle.normal.textColor = Color.white;
            monsterHpShadowStyle = new GUIStyle(monsterHpStyle);
            monsterHpShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f);

            headerStyle = new GUIStyle(labelStyle);
            headerStyle.fontSize = 15;
            headerStyle.fontStyle = FontStyle.Bold;
            headerStyle.normal.textColor = accent;

            searchStyle = new GUIStyle(GUI.skin.textField);
            searchStyle.fontSize = 14;
            searchStyle.normal.background = texField;
            searchStyle.focused.background = texField;
            searchStyle.normal.textColor = text;
            searchStyle.focused.textColor = text;
            searchStyle.padding = new RectOffset(8, 8, 4, 4);

            Color ccAccent = HexColor("F2B544");
            Color ccBorder = HexColor("424B55");
            contractWindowStyle = new GUIStyle(windowStyle);
            contractWindowStyle.normal.background = ChamferTex(HexColor("0D1116"), HexColor("59636D"), 6);
            contractWindowStyle.onNormal.background = contractWindowStyle.normal.background;
            contractWindowStyle.padding = new RectOffset(0, 0, 0, 0);
            contractWindowStyle.border = new RectOffset(10, 10, 10, 10);
            contractWindowStyle.contentOffset = Vector2.zero;

            contractHeaderStyle = new GUIStyle(GUI.skin.box);
            contractHeaderStyle.normal.background = BorderTex(HexColor("14191F"), HexColor("343D46"), 8);
            contractHeaderStyle.padding = new RectOffset(12, 12, 6, 6);
            contractHeaderStyle.margin = new RectOffset(10, 10, 4, 4);

            cardStyle = new GUIStyle(GUI.skin.box);
            cardStyle.normal.background = ChamferTex(HexColor("171C22"), ccBorder, 4);
            cardStyle.border = new RectOffset(8, 8, 8, 8);
            cardStyle.padding = new RectOffset(10, 10, 7, 7);
            cardStyle.margin = new RectOffset(3, 3, 3, 3);

            cardActiveStyle = new GUIStyle(cardStyle);
            cardActiveStyle.normal.background = ChamferTex(HexColor("29251B"), HexColor("A77C30"), 4);

            cardTitleStyle = new GUIStyle(labelStyle);
            cardTitleStyle.fontSize = 15;
            cardTitleStyle.fontStyle = FontStyle.Bold;
            cardTitleStyle.fixedHeight = 30f;
            cardTitleStyle.padding = new RectOffset(0, 0, 2, 4);
            cardTitleStyle.normal.textColor = HexColor("EDF0F2");

            contractMicroStyle = new GUIStyle(dimStyle);
            contractMicroStyle.fontSize = 11;
            contractMicroStyle.fixedHeight = 22f;
            contractMicroStyle.padding = new RectOffset(0, 0, 1, 3);
            contractMicroStyle.normal.textColor = HexColor("89939E");

            contractTitleStyle = new GUIStyle(labelStyle);
            contractTitleStyle.fontSize = 26;
            contractTitleStyle.fontStyle = FontStyle.Bold;
            contractTitleStyle.padding = new RectOffset(0, 0, 2, 4);
            contractTitleStyle.normal.textColor = HexColor("F1F3F5");

            contractEffectStyle = new GUIStyle(labelStyle);
            contractEffectStyle.fontSize = 13;
            contractEffectStyle.alignment = TextAnchor.MiddleLeft;
            contractEffectStyle.wordWrap = true;
            contractEffectStyle.fixedHeight = 0f;
            contractEffectStyle.padding = new RectOffset(0, 0, 2, 4);
            contractEffectStyle.normal.textColor = HexColor("9BA5AF");

            contractEffectActiveStyle = new GUIStyle(contractEffectStyle);
            contractEffectActiveStyle.fontStyle = FontStyle.Bold;
            contractEffectActiveStyle.normal.textColor = HexColor("FFD58A");

            contractRiskStyle = new GUIStyle(labelStyle);
            contractRiskStyle.fontSize = 38;
            contractRiskStyle.fontStyle = FontStyle.Bold;
            contractRiskStyle.alignment = TextAnchor.MiddleRight;
            contractRiskStyle.normal.textColor = ccAccent;

            contractStepperStyle = new GUIStyle(tabStyle);
            contractStepperStyle.fontSize = 17;
            contractStepperStyle.fontStyle = FontStyle.Bold;
            contractStepperStyle.alignment = TextAnchor.MiddleCenter;
            contractStepperStyle.normal.background = ChamferTex(HexColor("222930"), ccBorder, 3);
            contractStepperStyle.hover.background = ChamferTex(HexColor("55451F"), ccAccent, 3);
            contractStepperStyle.active.background = contractStepperStyle.hover.background;
            contractStepperStyle.border = new RectOffset(6, 6, 6, 6);
            contractStepperStyle.normal.textColor = HexColor("D9DEE3");
            contractStepperStyle.hover.textColor = HexColor("FFE0A3");

            contractPipsStyle = new GUIStyle(labelStyle);
            contractPipsStyle.fontSize = 16;
            contractPipsStyle.alignment = TextAnchor.MiddleCenter;
            contractPipsStyle.normal.textColor = ccAccent;

            contractPipsDimStyle = new GUIStyle(contractPipsStyle);
            contractPipsDimStyle.normal.textColor = HexColor("46505A");

            ratingStyle = new GUIStyle(labelStyle);
            ratingStyle.fontSize = 23;
            ratingStyle.fontStyle = FontStyle.Bold;
            ratingStyle.alignment = TextAnchor.MiddleCenter;
            ratingStyle.normal.textColor = HexColor("12161C");

            texBarBg = SolidTex(HexColor("252C33"));
            texContractAccent = SolidTex(ccAccent);
            texContractMuted = SolidTex(HexColor("4A545E"));

            if (uiFont != null)
            {
                windowStyle.font = uiFont;
                tabStyle.font = uiFont;
                tabActiveStyle.font = uiFont;
                entryStyle.font = uiFont;
                labelStyle.font = uiFont;
                dimStyle.font = uiFont;
                headerStyle.font = uiFont;
                searchStyle.font = uiFont;
                monsterHpStyle.font = uiFont;
                monsterHpShadowStyle.font = uiFont;
                cardTitleStyle.font = uiFont;
                ratingStyle.font = uiFont;
                contractWindowStyle.font = uiFont;
                contractMicroStyle.font = uiFont;
                contractTitleStyle.font = uiFont;
                contractEffectStyle.font = uiFont;
                contractEffectActiveStyle.font = uiFont;
                contractRiskStyle.font = uiFont;
                contractStepperStyle.font = uiFont;
                contractPipsStyle.font = uiFont;
                contractPipsDimStyle.font = uiFont;
            }
        }

        private static Color HexColor(string hex)
        {
            Color c;
            if (ColorUtility.TryParseHtmlString("#" + hex, out c))
            {
                return c;
            }
            return Color.white;
        }

        private static Texture2D SolidTex(Color c)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.DontSave;
            return t;
        }

        private static Texture2D BorderTex(Color fill, Color border, int size)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    t.SetPixel(x, y, edge ? border : fill);
                }
            }
            t.Apply();
            t.hideFlags = HideFlags.DontSave;
            return t;
        }

        private static Texture2D ChamferTex(Color fill, Color border, int cut)
        {
            const int size = 32;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int cornerA = x + y;
                    int cornerB = (size - 1 - x) + (size - 1 - y);
                    if (cornerA < cut || cornerB < cut)
                    {
                        t.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1
                        || cornerA == cut || cornerB == cut;
                    t.SetPixel(x, y, edge ? border : fill);
                }
            }
            t.Apply();
            t.hideFlags = HideFlags.DontSave;
            return t;
        }

        private static bool FontHasCJK(Font f)
        {
            try
            {
                if (f == null || f.fontNames == null || f.fontNames.Length == 0) return false;
                // CreateDynamicFontFromOSFont 返回的字体如果不支持 CJK, fontNames 里不会有任何中文名
                // 这里用 heuristic: fontNames 里出现了 "CJK"/"Han"/"YaHei"/"Hei" 就算过
                for (int i = 0; i < f.fontNames.Length; i++)
                {
                    string n = f.fontNames[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    string lower = n.ToLowerInvariant();
                    if (lower.Contains("cjk") || lower.Contains("han") || lower.Contains("yahei")
                        || lower.Contains("hei") || lower.Contains("song") || lower.Contains("ming")
                        || lower.Contains("fang") || lower.Contains("kai") || lower.Contains("pingfang")
                        || lower.Contains("hiragino") || lower.Contains("wenquanyi")
                        || lower.Contains("noto"))
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        // tab: 0=武器 1=护甲 2=被动 3=主动 4=收藏 5=最近
        private List<ItemEntry> CurrentEntries()
        {
            switch (tab)
            {
                case 0: return weaponEntries;
                case 1: return armorEntries;
                case 2: return passiveEntries;
                case 3: return activeEntries;
                case 4:
                    var favs = new List<ItemEntry>();
                    foreach (var n in favorites)
                    {
                        ItemEntry f = FindEntry(n);
                        if (f != null) favs.Add(f);
                    }
                    return favs;
                case 5:
                    var recents = new List<ItemEntry>();
                    foreach (var n in recentSpawns)
                    {
                        ItemEntry f = FindEntry(n);
                        if (f != null) recents.Add(f);
                    }
                    recents.Reverse();
                    return recents;
                default: return activeEntries;
            }
        }
        private ItemEntry FindEntry(string name)
        {
            ItemEntry f = FindInList(weaponEntries, name)
                       ?? FindInList(armorEntries, name)
                       ?? FindInList(passiveEntries, name)
                       ?? FindInList(activeEntries, name);
            return f;
        }
        private static ItemEntry FindInList(List<ItemEntry> list, string name)
        {
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++) if (list[i].Name == name) return list[i];
            return null;
        }

        private List<ItemEntry> Filtered(List<ItemEntry> source)
        {
            List<ItemEntry> baseList = source;

            // type:weapon/armor/passive/active 过滤
            if (!string.IsNullOrEmpty(search) && search.ToLowerInvariant().StartsWith("type:"))
            {
                string t = search.Substring(5).Trim().ToLowerInvariant();
                baseList = new List<ItemEntry>();
                var typelist = t == "weapon" ? weaponEntries
                             : t == "armor" ? armorEntries
                             : t == "passive" ? passiveEntries
                             : t == "active" ? activeEntries
                             : source;
                // 从原始 source 中取交集（保持 tab 内的条目）
                var set = new HashSet<string>();
                foreach (var e in typelist) set.Add(e.Name);
                foreach (var e in source) if (set.Contains(e.Name)) baseList.Add(e);
                return baseList;
            }

            // 无搜索词时直接返回
            if (string.IsNullOrEmpty(search))
            {
                return baseList;
            }

            string key = search.Trim().ToLowerInvariant();
            List<ItemEntry> result = new List<ItemEntry>();
            for (int i = 0; i < baseList.Count; i++)
            {
                ItemEntry e = baseList[i];
                if (e.Name.ToLowerInvariant().Contains(key) || e.Label.ToLowerInvariant().Contains(key))
                {
                    result.Add(e);
                }
            }
            return result;
        }

        private void DrawMaster(int id)
        {
            if (lastDrawnMasterTab != masterTab)
            {
                lastDrawnMasterTab = masterTab;
                if (masterTab == 1) SyncAttrFields();
                if (masterTab == 3)
                {
                    berserkDmgDraft = GodSwordBerserkDamage != null ? GodSwordBerserkDamage.Value : 1.5f;
                    berserkSpdDraft = GodSwordBerserkSpeed != null ? GodSwordBerserkSpeed.Value : 0.3f;
                    frameDraft = TargetFrameRate != null ? TargetFrameRate.Value : 240;
                    lunaticHpDraft = LunaticEnemyHp != null ? LunaticEnemyHp.Value : 3f;
                    lunaticSpeedDraft = LunaticSpeedAdd != null ? LunaticSpeedAdd.Value : 0.4f;
                    lunaticEnemyDmgDraft = LunaticEnemyDamage != null ? LunaticEnemyDamage.Value : 1.5f;
                    lunaticPlayerDmgDraft = LunaticPlayerDamage != null ? LunaticPlayerDamage.Value : 0.7f;
                }
            }
            GUILayout.BeginHorizontal();
            MasterTab("物品", 0);
            MasterTab("角色", 1);
            MasterTab("关卡", 2);
            MasterTab("调试开关", 3);
            MasterTab("日志", 4);
            MasterTab("性能", 5);
            MasterTab("Boss Rush", 6);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭 (F2)", tabStyle, GUILayout.Width(90), GUILayout.Height(30)))
            {
                SetBrowser(false);
            }
            GUILayout.EndHorizontal();
            // 页签下方的强调线
            Rect accentLine = GUILayoutUtility.GetRect(0f, 2f, GUILayout.ExpandWidth(true));
            if (texAccent != null)
            {
                GUI.DrawTexture(accentLine, texAccent);
            }

            GUILayout.BeginVertical(GUILayout.ExpandHeight(true));
            switch (masterTab)
            {
                case 0: DrawBrowserContent(); break;
                case 1: DrawAttrContent(); break;
                case 2: DrawSkipContent(); break;
                case 3:
                    cheatsScroll = GUILayout.BeginScrollView(cheatsScroll);
                    DrawCheatsContent();
                    GUILayout.EndScrollView();
                    break;
                case 4: DrawLogContent(); break;
                case 5: DrawPerfContent(); break;
                case 6: DrawBossRushContent(); break;
            }
            GUILayout.EndVertical();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Shift+点击 = 刷 5 个　·　♥ 收藏后自动置顶", dimStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("拖动页签栏空白处移动窗口　·　F2 开关", dimStyle);
            GUILayout.EndHorizontal();

            // 顶部拖动区（页签与空白处）
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 34f));
        }

        private void MasterTab(string text, int index)
        {
            bool isOn = masterTab == index;
            GUIStyle style = isOn ? tabActiveStyle : tabStyle;
            if (GUILayout.Button((isOn ? "● " : "") + text, style, GUILayout.Height(32), GUILayout.Width(104)))
            {
                masterTab = index;
            }
        }

        private static string Pct(int value)
        {
            return value > 0 ? "+" + value + "%" : value + "%";
        }

        /// <summary>合约词条定义；效果文案按当前等级实时计算总数值。</summary>
        private static ContractDef[] ContractDefs()
        {
            if (contractDefs == null)
            {
                contractDefs = new[]
                {
                    new ContractDef { Id = "#01", Name = "源石环境：活性", Effect = lv => "敌人生命 " + Pct(40 * lv), Entry = ContractHpLevel, Max = 5 },
                    new ContractDef { Id = "#02", Name = "源石环境：侵蚀", Effect = lv => "敌人伤害 " + Pct(30 * lv), Entry = ContractAtkLevel, Max = 5 },
                    new ContractDef { Id = "#03", Name = "源石环境：刺激", Effect = lv => "敌人速度 " + Pct(15 * lv), Entry = ContractSpeedLevel, Max = 5 },
                    new ContractDef { Id = "#04", Name = "战术限制：火力管制", Effect = lv => "玩家伤害 " + Pct(-15 * lv), Entry = ContractWeakLevel, Max = 5 },
                    new ContractDef { Id = "#05", Name = "源石环境：腐化", Effect = lv => "每秒损失 " + (0.1f * lv).ToString("0.0") + "% 最大生命 · 下限 40%", Entry = ContractCorrodeLevel, Max = 5 },
                    new ContractDef { Id = "#06", Name = "协同：重装甲", Effect = lv => "敌人防御 " + Pct(30 * lv), Entry = ContractArmorLevel, Max = 5 },
                    new ContractDef { Id = "#07", Name = "协同：精确打击", Effect = lv => "敌方攻击暴击率 " + Pct(5 * lv) + " · 暴击 1.5 倍伤害", Entry = ContractPrecisionLevel, Max = 5 },
                    new ContractDef { Id = "#08", Name = "战术限制：无防护", Effect = lv => "玩家承受伤害 " + Pct(10 * lv), Entry = ContractFragileLevel, Max = 5 },
                    new ContractDef { Id = "#09", Name = "协同：狂乱", Effect = lv => "敌人残血伤害 " + Pct(50 * lv), Entry = ContractFrenzyLevel, Max = 5 },
                    new ContractDef { Id = "#10", Name = "战术限制：时限", Effect = lv => lv <= 0 ? "未启用 · 可选限时 5 / 4 / 3 分钟" : "每关限时 " + (6 - lv) + " 分钟 · 超时 -1% 生命/秒", Entry = ContractTimeLimitLevel, Max = 3 },
                    new ContractDef { Id = "#11", Name = "协同：精英化", Effect = lv => "精英出现概率 " + Pct(8 * lv), Entry = ContractEliteLevel, Max = 5 },
                    new ContractDef { Id = "#12", Name = "战术限制：负重", Effect = lv => "我方移速 / 攻速 " + Pct(-8 * lv), Entry = ContractBurdenLevel, Max = 5 },
                    new ContractDef { Id = "#13", Name = "源石环境：荆棘", Effect = lv => "攻击反噬 " + Pct(3 * lv) + " 本次伤害 · 下限 40%", Entry = ContractReflectLevel, Max = 5 },
                    new ContractDef { Id = "#14", Name = "源石环境：自爆", Effect = lv => "死亡爆炸造成敌人最大生命 " + Pct(4 * lv) + " 的伤害", Entry = ContractSuicideLevel, Max = 5 },
                    new ContractDef { Id = "#15", Name = "环境：资源枯竭", Effect = lv => "金币 / 装备掉落 " + Pct(-12 * lv), Entry = ContractBarrenLevel, Max = 5 },
                    new ContractDef { Id = "#16", Name = "战术限制：技力迟滞", Effect = lv => "武器技能冷却时间 " + Pct(15 * lv), Entry = ContractCooldownLevel, Max = 5 },
                    new ContractDef { Id = "#17", Name = "战术限制：医疗管制", Effect = lv => "正向生命恢复效果 " + Pct(-15 * lv), Entry = ContractMedicalLevel, Max = 5 },
                    new ContractDef { Id = "#18", Name = "协同：斗争本能", Effect = lv => "全体真实攻击计时/间隔 " + Pct(-10 * lv) + " · 前后摇 " + Pct(-8 * lv) + " · Boss 施法距离 " + Pct(15 * lv), Entry = ContractAggressionLevel, Max = 5 },
                    new ContractDef { Id = "#19", Name = "源石环境：噩梦侵蚀", Effect = lv => lv > 0 ? "所有可用敌人强制变为噩梦变体" : "未启用 · 开启后全部适用敌人转化", Entry = ContractNightmareVariantLevel, Max = 1, Weight = 30 },
                    new ContractDef { Id = "#20", Name = "进化：上位替代", Effect = lv => "指定敌人生成时 " + Pct(lv >= 5 ? 100 : 15 * lv) + " 概率替换为其上位", Entry = ContractEvolutionLevel, Max = 5 },
                    new ContractDef { Id = "#21", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：精锐敕令", Effect = lv => lv > 0 ? "两种恶灵铠甲必定为精英" : "未启用", Entry = ContractSteelEliteLevel, Max = 1, Weight = 30 },
                    new ContractDef { Id = "#22", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：双人列阵", Effect = lv => lv > 0 ? "战斗房间初始随机位置生成 2 个恶灵铠甲" : "未启用", Entry = ContractSteelReinforcementLevel, Max = 1, Weight = 30 },
                    new ContractDef { Id = "#23", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：坚韧躯壳", Effect = lv => lv > 0 ? "恶灵铠甲生命值 " + Pct(40 * lv) + "（每级 +40%）" : "未启用", Entry = ContractSteelHpLevel, Max = 5 },
                    new ContractDef { Id = "#24", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：疾行战铠", Effect = lv => lv > 0 ? "恶灵铠甲移动速度 " + Pct(100) : "未启用", Entry = ContractSteelSpeedLevel, Max = 1, Weight = 20 },
                    new ContractDef { Id = "#25", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：破军锋刃", Effect = lv => lv > 0 ? "恶灵铠甲攻击力 " + Pct(30 * lv) + "（每级 +30%）" : "未启用", Entry = ContractSteelAttackLevel, Max = 5 },
                    new ContractDef { Id = "#26", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：不屈苏生", Effect = lv => lv > 0 ? "恶灵铠甲首次死亡后原地补生 1 次，补生体不再复活" : "未启用", Entry = ContractSteelReviveLevel, Max = 1, Weight = 30 },
                    new ContractDef { Id = "#27", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：千钧韧性", Effect = lv => lv > 0 ? "恶灵铠甲基础与当前韧性提升至 " + (200 * lv) : "未启用", Entry = ContractSteelToughnessLevel, Max = 5 },
                    new ContractDef { Id = "#28", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：迅捷攻势", Effect = lv => lv > 0 ? "真实攻击计时、攻击/技能间隔与前后摇 -" + (10 * lv) + "%（动作速度 x" + (1f / (1f - 0.1f * lv)).ToString("0.##") + "）" : "未启用", Entry = ContractSteelAttackSpeedLevel, Max = 5 },
                    new ContractDef { Id = "#29", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：疾风骤雨", Effect = lv => lv > 0 ? "全部技能冷却 " + Pct(-8 * lv) + " · 攻击计时推进 " + Pct(50 * lv) : "未启用", Entry = ContractOverlordCooldownLevel, Max = 5, Weight = 20 },
                    new ContractDef { Id = "#30", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：万箭齐发", Effect = lv => lv > 0 ? "箭雨 " + (30 + 6 * lv) + " 支 · 每波水晶弹 " + (8 + 2 * lv) + " 发 · 落点半径 " + Pct(10 * lv) : "未启用", Entry = ContractOverlordBarrageLevel, Max = 5, Weight = 20 },
                    new ContractDef { Id = "#31", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：烈焰扩散", Effect = lv => lv > 0 ? "二阶段贴身爆炸间隔 " + Pct(-12 * lv) + " · 落点偏移 " + Pct(12 * lv) : "未启用", Entry = ContractOverlordBlastLevel, Max = 5, Weight = 20 },
                    new ContractDef { Id = "#32", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：穷追猛打", Effect = lv => lv > 0 ? "突进判定距离 " + Pct(15 * lv) + (lv >= 3 ? " · 每次连段后换武器" : "") : "未启用", Entry = ContractOverlordPursuitLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#33", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：铁壁锋芒", Effect = lv => lv > 0 ? "伤害硬度 " + Pct(20 * lv) + "（每级 +20%）" : "未启用", Entry = ContractOverlordHardnessLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#34", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：不动如山", Effect = lv => lv > 0 ? "两阶段生命值 " + Pct(40 * lv) + "（每级 +40%）" : "未启用", Entry = ContractOverlordHpLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#35", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：灭世锋芒", Effect = lv => lv > 0 ? "两阶段攻击力 " + Pct(30 * lv) + "（每级 +30%）" : "未启用", Entry = ContractOverlordAttackLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#36", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：疾影随行", Effect = lv => lv > 0 ? "两阶段移动速度 " + Pct(20 * lv) + "（每级 +20%）" : "未启用", Entry = ContractOverlordSpeedLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#37", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：迅疾连斩", Effect = lv => lv > 0 ? "两阶段动作速度 " + Pct(5 * lv) + "（每级 +5%）" : "未启用", Entry = ContractOverlordAttackSpeedLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#38", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：穿云利箭", Effect = lv => lv > 0 ? "弓箭状态下射出的箭全部变为穿刺箭，命中后继续飞行" : "未启用", Entry = ContractOverlordPierceLevel, Max = 1, Weight = 10 },
                    new ContractDef { Id = "#39", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：不倒之躯", Effect = lv => lv > 0 ? "堕落的宝藏猎人不会因受击倒地" : "未启用", Entry = ContractOverlordNoFallLevel, Max = 1, Weight = 10 },
                    new ContractDef { Id = "#40", Group = "君临", Section = "堕落的宝藏猎人专属", Name = "君临：君威庇护", Effect = lv => lv > 0 ? "二阶段开始时获得 15 秒无敌" : "未启用", Entry = ContractOverlordPhaseGuardLevel, Max = 1, Weight = 30 },
                    new ContractDef { Id = "#41", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：亡者狂热", Effect = lv => lv > 0 ? "近战/最终阶段/魂首冷却 " + Pct(-12 * lv) + " · 计时 " + Pct(200 * lv) + "；一阶段范围技冷却 " + Pct(-6 * lv) + " · 计时 " + Pct(25 * lv) : "未启用", Entry = ContractNecromancerCooldownLevel, Max = 5 },
                    new ContractDef { Id = "#42", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：魂门轮回", Effect = lv => lv > 0 ? "每次魔弹门 " + Necromancer.AreaAttackTotal(lv) + " 道（原生 1 道）" : "未启用", Entry = ContractNecromancerSoulScytheLevel, Max = 5 },
                    new ContractDef { Id = "#43", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：万魂雷狱", Effect = lv => lv > 0 ? "每次邪雷 " + Necromancer.AreaAttackTotal(lv) + " 道（原生 1 道）" : "未启用", Entry = ContractNecromancerScytheArrayLevel, Max = 5 },
                    new ContractDef { Id = "#44", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：索命追魂", Effect = lv => lv > 0 ? "一阶段施法距离与魂首攻击范围 " + Pct(15 * lv) : "未启用", Entry = ContractNecromancerPursuitLevel, Max = 5 },
                    new ContractDef { Id = "#45", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：游魂杀阵", Effect = lv => lv > 0 ? "魂首移速 " + Pct(20 * lv) + " · 同时出手上限 +" + lv : "未启用", Entry = ContractNecromancerOffHandLevel, Max = 5 },
                    new ContractDef { Id = "#46", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：不灭魂躯", Effect = lv => lv > 0 ? "两阶段生命值 " + Pct(100 * lv) : "未启用", Entry = ContractNecromancerHpLevel, Max = 5 },
                    new ContractDef { Id = "#47", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：噬魂魔刃", Effect = lv => lv > 0 ? "两阶段攻击力 " + Pct(30 * lv) : "未启用", Entry = ContractNecromancerAttackLevel, Max = 5 },
                    new ContractDef { Id = "#48", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：幽魂疾行", Effect = lv => lv > 0 ? "两阶段移动速度 " + Pct(20 * lv) : "未启用", Entry = ContractNecromancerSpeedLevel, Max = 5 },
                    new ContractDef { Id = "#49", Group = "死灵", Section = "隐藏关亡灵之主专属", Name = "死灵：怨魂连击", Effect = lv => lv > 0 ? "两阶段动作速度 " + Pct(5 * lv) : "未启用", Entry = ContractNecromancerAttackSpeedLevel, Max = 5 },
                    new ContractDef { Id = "#50", Group = "钢甲", Section = "恶灵铠甲专属", Name = "钢甲：恶灵溢出", Effect = lv => lv > 0 ? "每 " + SteelOverflow.IntervalForLevel(lv).ToString("0.#") + " 秒释放 8 个环形魔爆 · 每发造成自身攻击 " + Pct(50 + 25 * lv) + " · 只伤害玩家与玩家方召唤物" : "未启用", Entry = ContractSteelOverflowLevel, Max = 5 },
                    new ContractDef { Id = "#51", Group = "黑幕", Section = "专属技能", Name = "黑幕：暗弹如雨", Effect = lv => lv > 0 ? "暗弹间隔 " + Pct(-8 * lv) + "（原生 3 秒）" : "未启用", Entry = ContractBlackBulletLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#52", Group = "黑幕", Section = "专属技能", Name = "黑幕：罪晶孵化", Effect = lv => lv > 0 ? "水晶冷却 " + Pct(-8 * lv) + " · 水晶弹间隔 " + Pct(-10 * lv) : "未启用", Entry = ContractBlackCrystalLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#53", Group = "黑幕", Section = "专属技能", Name = "黑幕：瞬影迷踪", Effect = lv => lv > 0 ? "瞬影间隔 " + Pct(-10 * lv) + "（原生 5 秒）" : "未启用", Entry = ContractBlackBlinkLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#54", Group = "黑幕", Section = "专属技能", Name = "黑幕：暗爆缠身", Effect = lv => lv > 0 ? "周身魔爆额外 +" + lv + " 圈 · 每圈 6 个落点" : "未启用", Entry = ContractBlackBurstLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#55", Group = "黑幕", Section = "专属技能", Name = "黑幕：地裂冲击", Effect = lv => lv > 0 ? "地裂冲击间隔 " + Pct(-8 * lv) + "（原生 6 秒）" : "未启用", Entry = ContractBlackShockwaveLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#56", Group = "黑幕", Section = "专属技能", Name = "黑幕：湮灭光柱", Effect = lv => lv > 0 ? "光柱间隔 " + Pct(-8 * lv) + " · 连射间隔 " + Pct(-8 * lv) : "未启用", Entry = ContractBlackLaserLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#57", Group = "黑幕", Section = "专属技能", Name = "黑幕：重锤裂地", Effect = lv => lv > 0 ? "重锤间隔 " + Pct(-8 * lv) + " · 震地伤害 " + Pct(20 * lv) : "未启用", Entry = ContractBlackClapLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#58", Group = "黑幕", Section = "专属技能", Name = "黑幕：魔爆覆盖", Effect = lv => lv > 0 ? "扇形魔爆判定概率 " + Mathf.Min(100, 60 + 8 * lv) + "%（原生 60%）" : "未启用", Entry = ContractBlackFanLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#59", Group = "黑幕", Section = "专属技能", Name = "黑幕：万魔弹幕", Effect = lv => lv > 0 ? "魔弹间隔 " + Pct(-10 * lv) + "（原生 0.5 秒）" : "未启用", Entry = ContractBlackStormLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#60", Group = "黑幕", Section = "专属技能", Name = "黑幕：魔能倾泻", Effect = lv => lv > 0 ? "每次魔爆 " + (3 + lv) + "~" + (4 + lv) + " 个（原生 3~4）· 间隔 " + Pct(-10 * lv) : "未启用", Entry = ContractBlackFloodLevel, Max = 5, Weight = 5 },
                    new ContractDef { Id = "#61", Group = "黑幕", Section = "基础四维", Name = "黑幕：不灭王躯", Effect = lv => lv > 0 ? "三阶段生命值 " + Pct(40 * lv) + "（每级 +40%）" : "未启用", Entry = ContractBlackHpLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#62", Group = "黑幕", Section = "基础四维", Name = "黑幕：暴君之刃", Effect = lv => lv > 0 ? "三阶段攻击力 " + Pct(30 * lv) + "（每级 +30%）" : "未启用", Entry = ContractBlackAttackLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#63", Group = "黑幕", Section = "基础四维", Name = "黑幕：疾行王威", Effect = lv => lv > 0 ? "三阶段移动速度 " + Pct(20 * lv) + "（每级 +20%）" : "未启用", Entry = ContractBlackSpeedLevel, Max = 5, Weight = 10 },
                    new ContractDef { Id = "#64", Group = "黑幕", Section = "基础四维", Name = "黑幕：崩碎连击", Effect = lv => lv > 0 ? "三阶段动作速度 " + Pct(5 * lv) + "（每级 +5%）" : "未启用", Entry = ContractBlackAttackSpeedLevel, Max = 5, Weight = 10 },
                };
                for (int i = 0; i < contractDefs.Length; i++)
                {
                    contractDefs[i].Group = ContractGroupFor(contractDefs[i].Id);
                    if (string.IsNullOrEmpty(contractDefs[i].Section))
                    {
                        contractDefs[i].Section = "通用词条";
                    }
                }
            }
            return contractDefs;
        }

        private static string ContractGroupFor(string id)
        {
            switch (id)
            {
                case "#04":
                case "#08":
                case "#12":
                case "#16":
                case "#17":
                    return "衰退";
                case "#05":
                case "#13":
                case "#14":
                    return "险地";
                case "#10":
                case "#15":
                    return "缺失";
                case "#21":
                case "#22":
                case "#23":
                case "#24":
                case "#25":
                case "#26":
                case "#27":
                case "#28":
                    return "钢甲";
                case "#29":
                case "#30":
                case "#31":
                case "#32":
                case "#33":
                case "#34":
                case "#35":
                case "#36":
                case "#37":
                case "#38":
                case "#39":
                case "#40":
                    return "君临";
                case "#41":
                case "#42":
                case "#43":
                case "#44":
                case "#45":
                case "#46":
                case "#47":
                case "#48":
                case "#49":
                    return "死灵";
                case "#50":
                    return "钢甲";
                case "#51":
                case "#52":
                case "#53":
                case "#54":
                case "#55":
                case "#56":
                case "#57":
                case "#58":
                case "#59":
                case "#60":
                case "#61":
                case "#62":
                case "#63":
                case "#64":
                    return "黑幕";
                default:
                    return "恶敌";
            }
        }

        private int SelectedContractCount()
        {
            int n = 0;
            ContractDef[] defs = ContractDefs();
            for (int i = 0; i < defs.Length; i++)
            {
                if (defs[i].Entry != null && defs[i].Entry.Value > 0)
                {
                    n++;
                }
            }
            return n;
        }

        private void ContractGroupSummary(string group, out int selected, out int risk,
            out int count, out int maxRisk)
        {
            selected = 0;
            risk = 0;
            count = 0;
            maxRisk = 0;
            ContractDef[] defs = ContractDefs();
            for (int i = 0; i < defs.Length; i++)
            {
                ContractDef d = defs[i];
                if (d.Group != group)
                {
                    continue;
                }
                int lv = d.Entry != null ? Mathf.Clamp(d.Entry.Value, 0, d.Max) : 0;
                count++;
                maxRisk += d.Max * d.Weight;
                risk += lv * d.Weight;
                if (lv > 0)
                {
                    selected++;
                }
            }
        }

        private static string ContractGroupDescription(string group)
        {
            switch (group)
            {
                case "衰退": return "我方输出、防御、机动、技能冷却与恢复";
                case "险地": return "持续腐蚀、攻击反噬与敌人死亡危害";
                case "缺失": return "作战时限与资源获取限制";
                case "钢甲": return "两种恶灵铠甲的专属精英、增援、属性与重生";
                case "死灵": return "隐藏关亡灵之主的魔弹门、邪雷、魂首、追猎与基础四维";
                case "黑幕": return "大领主哈伍德三阶段的暗弹、水晶、瞬影、地裂、光柱、震地与基础四维";
                default: return "敌人属性、精英、行为、噩梦变体与上位替代";
            }
        }

        private static Color RatingColor(string rating)
        {
            switch (rating)
            {
                case "SSS":
                case "S": return HexColor("FFD166");
                case "A": return HexColor("FF6B6B");
                case "B": return HexColor("4DABF7");
                case "C": return HexColor("63E6BE");
                default: return HexColor("8B94A5");
            }
        }

        private Texture2D RatingTex(string rating)
        {
            Texture2D t;
            if (ratingTex.TryGetValue(rating, out t) && t != null)
            {
                return t;
            }
            t = SolidTex(RatingColor(rating));
            ratingTex[rating] = t;
            return t;
        }

        private void DrawRatingBadge(string rating)
        {
            Rect r = GUILayoutUtility.GetRect(54f, 32f, GUILayout.Width(54f), GUILayout.Height(32f));
            GUI.DrawTexture(r, RatingTex(rating));
            GUI.Label(r, rating, ratingStyle);
        }

        private void DrawRiskBar()
        {
            Rect bar = GUILayoutUtility.GetRect(0f, 8f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(bar, texBarBg != null ? (Texture)texBarBg : Texture2D.whiteTexture);
            float ratio = Mathf.Clamp01((float)LunaticMode.RiskPoints / LunaticMode.MaxRisk);
            if (ratio > 0f)
            {
                Rect inner = new Rect(bar.x, bar.y, bar.width * ratio, bar.height);
                GUI.DrawTexture(inner, texContractAccent);
            }
            for (int i = 1; i < 4; i++)
            {
                Rect tick = new Rect(bar.x + bar.width * i * 0.25f, bar.y, 1f, bar.height);
                GUI.DrawTexture(tick, texContractMuted);
            }
            GUILayout.Space(4f);
        }

        private void DrawContractPips(int lv, int max)
        {
            lv = Mathf.Clamp(lv, 0, max);
            Rect r = GUILayoutUtility.GetRect(max * 22f, 28f,
                GUILayout.Width(max * 22f), GUILayout.Height(28f));
            for (int i = 0; i < max; i++)
            {
                Rect pip = new Rect(r.x + i * 22f, r.y, 22f, 28f);
                GUI.Label(pip, i < lv ? "◆" : "◇", i < lv ? contractPipsStyle : contractPipsDimStyle);
            }
        }

        private void DrawContractCard(ContractDef d)
        {
            if (d == null || d.Entry == null)
            {
                return;
            }
            int lv = Mathf.Clamp(d.Entry.Value, 0, d.Max);
            GUILayout.BeginVertical(lv > 0 ? cardActiveStyle : cardStyle, GUILayout.MinHeight(112f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(d.Id, contractMicroStyle, GUILayout.Width(40f));
            GUILayout.Label(d.Name, cardTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(lv > 0 ? "RISK +" + (lv * d.Weight) : "RISK --",
                lv > 0 ? contractEffectActiveStyle : contractMicroStyle, GUILayout.Width(78f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("总效果", contractMicroStyle, GUILayout.Width(48f));
            GUILayout.Label(d.Effect(lv), lv > 0 ? contractEffectActiveStyle : contractEffectStyle,
                GUILayout.ExpandWidth(true), GUILayout.MinHeight(28f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            DrawContractPips(lv, d.Max);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("−", contractStepperStyle, GUILayout.Width(32f), GUILayout.Height(30f)))
            {
                lv = Mathf.Max(0, lv - 1);
            }
            GUILayout.Label("LV." + lv + " ×" + d.Weight, lv > 0 ? contractEffectActiveStyle : contractMicroStyle,
                GUILayout.Width(76f), GUILayout.Height(30f));
            if (GUILayout.Button("＋", contractStepperStyle, GUILayout.Width(32f), GUILayout.Height(30f)))
            {
                lv = Mathf.Min(d.Max, lv + 1);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            if (lv != d.Entry.Value)
            {
                SetContractLevel(d, lv);
            }
        }

        /// <summary>设置单条词条等级；默认君临与黑幕互斥，Boss Rush 词条不互斥时两侧可同时点亮。</summary>
        private void SetContractLevel(ContractDef def, int lv)
        {
            def.Entry.Value = lv;
            if (lv <= 0 || BossRush.ContractExclusionDisabled)
            {
                return;
            }
            string other = def.Group == "君临" ? "黑幕" : (def.Group == "黑幕" ? "君临" : null);
            if (other == null)
            {
                return;
            }
            ContractDef[] all = ContractDefs();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Group == other && all[i].Entry != null && all[i].Entry.Value > 0)
                {
                    all[i].Entry.Value = 0;
                }
            }
        }

        private void DrawContractCardGrid(List<ContractDef> defs)
        {
            int half = (defs.Count + 1) / 2;
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            for (int i = 0; i < half; i++)
            {
                DrawContractCard(defs[i]);
            }
            GUILayout.EndVertical();
            GUILayout.Space(8f);
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            for (int i = half; i < defs.Count; i++)
            {
                DrawContractCard(defs[i]);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        /// <summary>按通用或怪物专属分区绘制卡片；新增分区不需要修改窗口布局。</summary>
        private void DrawContractSections(List<ContractDef> visibleContracts)
        {
            List<string> sections = new List<string>();
            for (int i = 0; i < visibleContracts.Count; i++)
            {
                string section = visibleContracts[i].Section;
                if (!sections.Contains(section))
                {
                    sections.Add(section);
                }
            }
            for (int i = 0; i < sections.Count; i++)
            {
                List<ContractDef> sectionDefs = new List<ContractDef>();
                for (int j = 0; j < visibleContracts.Count; j++)
                {
                    if (visibleContracts[j].Section == sections[i])
                    {
                        sectionDefs.Add(visibleContracts[j]);
                    }
                }
                GUILayout.Label("SECTION // " + sections[i], contractEffectActiveStyle,
                    GUILayout.Height(26f));
                DrawContractCardGrid(sectionDefs);
                GUILayout.Space(8f);
            }
        }

        /// <summary>危机合约独立界面：左侧指标集一键满级，右侧按通用或怪物专属分区。</summary>
        private void DrawContractWindow(int id)
        {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal(GUILayout.Height(28f));
            GUILayout.Space(12f);
            GUILayout.Label("CC // CONTINGENCY CONTRACT", contractMicroStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("×", contractStepperStyle, GUILayout.Width(36f), GUILayout.Height(24f)))
            {
                showContractPanel = false;
            }
            GUILayout.Space(6f);
            GUILayout.EndHorizontal();

            GUILayout.BeginVertical(contractHeaderStyle, GUILayout.Height(124f));
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("OPERATION // LUNATIC PROTOCOL", contractMicroStyle);
            GUILayout.Label("危机合约", contractTitleStyle, GUILayout.Height(40f));
            GUILayout.Label("选择作战限制条款，构筑最高风险挑战", contractMicroStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(245f));
            GUILayout.BeginHorizontal(GUILayout.Height(48f));
            GUILayout.Label("RISK", contractMicroStyle, GUILayout.Width(42f));
            GUILayout.Label(LunaticMode.RiskPoints.ToString("D2"), contractRiskStyle,
                GUILayout.Width(92f), GUILayout.Height(46f));
            GUILayout.Space(8f);
            DrawRatingBadge(LunaticMode.RiskRating);
            GUILayout.EndHorizontal();
            GUILayout.Label("风险上限 " + LunaticMode.MaxRisk + "  //  已选 "
                + SelectedContractCount() + " 项", contractMicroStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            DrawRiskBar();
            GUILayout.EndVertical();

            GUILayout.BeginHorizontal(GUILayout.Height(32f));
            GUILayout.Space(12f);
            if (LunaticEnabled == null || !LunaticEnabled.Value)
            {
                GUILayout.Label("警告 // 炼狱模式未开启，当前合约不会生效。", contractEffectActiveStyle);
            }
            else if (LunaticMode.TimeLimitLevel > 0)
            {
                if (LunaticMode.TimerPaused)
                {
                    GUILayout.Label("时限协议 // 准备房间或非战斗场景，倒计时暂停。", contractMicroStyle);
                }
                else
                {
                    int sec = Mathf.CeilToInt(LunaticMode.TimeRemaining);
                    GUILayout.Label("时限协议 // 剩余 " + (sec / 60) + ":" + (sec % 60).ToString("D2")
                        + " · 超时扣血最低保留 40% · 换房恢复", contractEffectActiveStyle);
                }
            }
            else
            {
                GUILayout.Label("协议状态 // 可配置 · 修改自动保存并即时刷新", contractMicroStyle);
            }
            if (BossRush.ContractExclusionDisabled)
            {
                GUILayout.Space(12f);
                GUILayout.Label("Boss Rush // 词条不互斥：君临与黑幕可同时点亮", contractEffectActiveStyle);
            }
            GUILayout.EndHorizontal();

            contractGroup = Mathf.Clamp(contractGroup, 0, ContractGroups.Length - 1);
            ContractDef[] allContractDefs = ContractDefs();
            GUILayout.BeginHorizontal(GUILayout.Height(344f));
            GUILayout.Space(8f);
            GUILayout.BeginVertical(contractHeaderStyle, GUILayout.Width(220f), GUILayout.Height(336f));
            GUILayout.Label("COMMAND SETS // 指标集", contractMicroStyle);
            contractSetScroll = GUILayout.BeginScrollView(contractSetScroll, false, false, GUILayout.Height(250f));
            for (int i = 0; i < ContractGroups.Length; i++)
            {
                int selected;
                int risk;
                int count;
                int maxRisk;
                ContractGroupSummary(ContractGroups[i], out selected, out risk, out count, out maxRisk);
                string text = "指标集：" + ContractGroups[i] + "\n已选 " + selected + "/" + count
                    + " · RISK " + risk + "/" + maxRisk;
                bool lit = count > 0 && selected >= count;
                GUIStyle groupStyle = lit
                    ? contractGroupGoldStyle
                    : (i == contractGroup ? tabActiveStyle : tabStyle);
                if (GUILayout.Button(text, groupStyle,
                    GUILayout.Height(48f), GUILayout.ExpandWidth(true)))
                {
                    contractGroup = i;
                    contractScroll = Vector2.zero;
                    for (int j = 0; j < allContractDefs.Length; j++)
                    {
                        ContractDef d = allContractDefs[j];
                        if (d.Group == ContractGroups[i] && d.Entry != null)
                        {
                            SetContractLevel(d, lit ? 0 : d.Max);
                        }
                    }
                    SingleLog.Log.LogInfo("[LUNATIC] contract set " + (lit ? "cleared " : "max ")
                        + ContractGroups[i]);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            GUILayout.Label("点击指标集：本组全部点亮（金色）", contractMicroStyle);
            GUILayout.Label("再次点击：本组全部取消", contractMicroStyle);
            GUILayout.EndVertical();
            GUILayout.Space(8f);

            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.Height(336f));
            GUILayout.Label("指标集：" + ContractGroups[contractGroup] + " // "
                + ContractGroupDescription(ContractGroups[contractGroup]), contractEffectActiveStyle,
                GUILayout.Height(28f));
            contractScroll = GUILayout.BeginScrollView(contractScroll, false, false, GUILayout.Height(300f));
            List<ContractDef> visibleContracts = new List<ContractDef>();
            for (int i = 0; i < allContractDefs.Length; i++)
            {
                if (allContractDefs[i].Group == ContractGroups[contractGroup])
                {
                    visibleContracts.Add(allContractDefs[i]);
                }
            }
            DrawContractSections(visibleContracts);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.Space(8f);
            GUILayout.EndHorizontal();

            GUILayout.BeginVertical(contractHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("SELECTED // 已选词条", contractEffectActiveStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("TOTAL RISK " + LunaticMode.RiskPoints + " / " + LunaticMode.MaxRisk,
                contractMicroStyle);
            GUILayout.EndHorizontal();

            contractOverviewScroll = GUILayout.BeginScrollView(contractOverviewScroll, false, false,
                GUILayout.Height(104f), GUILayout.ExpandWidth(true));
            bool any = false;
            ContractDef[] all = ContractDefs();
            for (int i = 0; i < all.Length; i++)
            {
                ContractDef d = all[i];
                int lv = d.Entry != null ? Mathf.Clamp(d.Entry.Value, 0, d.Max) : 0;
                if (lv <= 0)
                {
                    continue;
                }
                any = true;
                GUILayout.BeginHorizontal();
                GUILayout.Label(d.Id, contractMicroStyle, GUILayout.Width(40f));
                GUILayout.Label(d.Group, contractMicroStyle, GUILayout.Width(42f));
                GUILayout.Label(d.Name, labelStyle, GUILayout.Width(180f));
                GUILayout.Label("LV." + lv + " / " + d.Max, contractEffectActiveStyle, GUILayout.Width(78f));
                GUILayout.Label(d.Effect(lv), contractEffectStyle, GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
                GUILayout.Space(3f);
            }
            if (!any)
            {
                GUILayout.Label("尚未选择词条 // 点击上方卡片的 ＋ 提升风险等级", contractMicroStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.BeginHorizontal(GUILayout.Height(36f));
            GUILayout.Space(12f);
            if (GUILayout.Button("重置全部合约", contractStepperStyle, GUILayout.Height(30f), GUILayout.Width(150f)))
            {
                ContractDef[] resetDefs = ContractDefs();
                for (int i = 0; i < resetDefs.Length; i++)
                {
                    if (resetDefs[i].Entry != null)
                    {
                        resetDefs[i].Entry.Value = 0;
                    }
                }
                SingleLog.Log.LogInfo("[LUNATIC] contracts reset");
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭界面", contractStepperStyle, GUILayout.Height(30f), GUILayout.Width(120f)))
            {
                showContractPanel = false;
            }
            GUILayout.Space(12f);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, contractRect.width - 48f, 28f));
        }

        private void DrawBrowserContent()
        {
            GUILayout.BeginHorizontal();
            TabButton("武器 (" + weaponEntries.Count + ")", 0);
            TabButton("护甲 (" + armorEntries.Count + ")", 1);
            TabButton("被动 (" + passiveEntries.Count + ")", 2);
            TabButton("主动 (" + activeEntries.Count + ")", 3);
            TabButton("收藏 (" + favorites.Count + ")", 4);
            TabButton("最近 (" + recentSpawns.Count + ")", 5);
            GUILayout.FlexibleSpace();
            GUI.enabled = !granting;
            if (GUILayout.Button("一键获得所有被动", tabStyle, GUILayout.Width(150), GUILayout.Height(28)))
            {
                Hero hero = GetHero();
                if (hero != null)
                {
                    GrantAllPassives(hero);
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", labelStyle, GUILayout.Width(52));
            string newSearch = GUILayout.TextField(search == null ? "" : search, searchStyle);
            if (newSearch != search)
            {
                search = newSearch;
                scroll = Vector2.zero;
            }
            if (GUILayout.Button("清空", tabStyle, GUILayout.Width(60)))
            {
                search = "";
                scroll = Vector2.zero;
            }
            if (GUILayout.Button("type:武器", tabStyle, GUILayout.Width(70))) { search = "type:weapon"; scroll = Vector2.zero; }
            if (GUILayout.Button("type:护甲", tabStyle, GUILayout.Width(70))) { search = "type:armor"; scroll = Vector2.zero; }
            if (GUILayout.Button("全部", tabStyle, GUILayout.Width(48))) { search = ""; scroll = Vector2.zero; }
            GUILayout.EndHorizontal();

            List<ItemEntry> source = CurrentEntries();
            List<ItemEntry> list = Filtered(source);

            // 收藏项置顶 (武器/护甲/被动/主动 tab)
            List<ItemEntry> ordered = list;
            if (tab <= 3 && favorites.Count > 0)
            {
                ordered = new List<ItemEntry>(list.Count);
                for (int i = 0; i < list.Count; i++) if (favorites.Contains(list[i].Name)) ordered.Add(list[i]);
                for (int i = 0; i < list.Count; i++) if (!favorites.Contains(list[i].Name)) ordered.Add(list[i]);
            }

            GUILayout.Label("共 " + ordered.Count + " / " + source.Count + " 项   ★收藏 " + favorites.Count + "   最近 " + recentSpawns.Count, labelStyle);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < ordered.Count; i++)
            {
                ItemEntry e = ordered[i];
                bool faved = favorites.Contains(e.Name);
                string text = (faved ? "★ " : "   ") + (e.Label == e.Name ? e.Name : e.Label + "   (" + e.Name + ")");
                GUILayout.BeginHorizontal();
                bool clicked = GUILayout.Button(text, entryStyle, GUILayout.Height(26), GUILayout.ExpandWidth(true));
                if (GUILayout.Button(faved ? "♥" : "♡", entryStyle, GUILayout.Height(26), GUILayout.Width(28)))
                {
                    ToggleFavorite(e.Name);
                }
                if (clicked)
                {
                    bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    if (shiftHeld) SpawnWithCount(e.Name, 5);
                    else SpawnFromBrowser(e.Name);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (granting)
            {
                GUILayout.Label(grantProgress, labelStyle);
            }
        }

        private void TabButton(string text, int index)
        {
            bool isOn = tab == index;
            if (GUILayout.Button(isOn ? "> " + text : "  " + text, tabStyle, GUILayout.Height(28), GUILayout.Width(120)))
            {
                if (tab != index)
                {
                    tab = index;
                    scroll = Vector2.zero;
                }
            }
        }

        private void SpawnFromBrowser(string itemName)
        {
            DDSystem dd = DDSystem.Instance;
            Hero hero = GetHero();
            if (dd == null || hero == null)
            {
                return;
            }
            EnsurePools(dd);
            PushRecent(itemName);
            if (tab == 2)
            {
                GrantPassive(hero, itemName);
                return;
            }
            string kind = tab == 0 ? "weapon" : (tab == 1 ? "armor" : "active");
            Spawn(dd, hero, itemName, kind, -1, CurrentEntries().Count);
        }

        // === 日志 ===
        private void DrawLogContent()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("清空", tabStyle, GUILayout.Width(60))) { lock (ringLog) ringLog.Clear(); }
            if (GUILayout.Button("复制全部", tabStyle, GUILayout.Width(70)))
            {
                lock (ringLog)
                {
                    try { UnityEngine.TextEditor te = new UnityEngine.TextEditor(); te.text = string.Join("\n", ringLog); te.SelectAll(); te.Copy(); } catch { }
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Ring buffer " + RingLogCap + "，当前 " + ringLog.Count + " 条", labelStyle);
            GUILayout.EndHorizontal();
            logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.ExpandHeight(true));
            lock (ringLog)
            {
                for (int i = 0; i < ringLog.Count; i++)
                {
                    GUILayout.Label(ringLog[i], labelStyle);
                }
            }
            GUILayout.EndScrollView();
        }

        // === 角色属性 ===
        private string attrHp = "", attrAtk = "", attrDef = "", attrCrit = "", attrSpd = "";
        private float berserkDmgDraft = 1.5f;
        private float berserkSpdDraft = 0.3f;
        private float frameDraft = 240f;
        private float lunaticHpDraft = 3f;
        private float lunaticSpeedDraft = 0.4f;
        private float lunaticEnemyDmgDraft = 1.5f;
        private float lunaticPlayerDmgDraft = 0.7f;
        private int lastDrawnMasterTab = -1;

        private void SyncAttrFields()
        {
            Hero hero = GetHero();
            if (hero == null || hero.propertiesInspector == null) return;
            var pi = hero.propertiesInspector;
            attrHp = pi.CurrentHp.ToString();
            attrAtk = pi.attack.ToString();
            attrDef = pi.defence.ToString();
            attrCrit = pi.critical.ToString();
            attrSpd = hero.MoveSpeed.ToString("F1");
        }

        private void DrawAttrContent()
        {
            Hero hero = GetHero();
            if (hero == null || hero.propertiesInspector == null)
            {
                GUILayout.Label("未找到 Hero，进入关卡后再试", labelStyle);
                return;
            }
            var pi = hero.propertiesInspector;
            GUILayout.Label("当前 HP: " + pi.CurrentHp + " / " + pi.maxHp, labelStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("HP", labelStyle, GUILayout.Width(60));
            attrHp = GUILayout.TextField(attrHp ?? "", searchStyle, GUILayout.Width(90));
            if (GUILayout.Button("应用", tabStyle, GUILayout.Width(56)))
            {
                if (int.TryParse(attrHp, out int hp)) pi.CurrentHp = Mathf.Clamp(hp, 0, pi.maxHp);
            }
            if (GUILayout.Button("满血", tabStyle, GUILayout.Width(56))) ForceFullHp();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("攻击", labelStyle, GUILayout.Width(60));
            attrAtk = GUILayout.TextField(attrAtk ?? "", searchStyle, GUILayout.Width(90));
            GUILayout.Label("防御", labelStyle, GUILayout.Width(60));
            attrDef = GUILayout.TextField(attrDef ?? "", searchStyle, GUILayout.Width(90));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("暴击%", labelStyle, GUILayout.Width(60));
            attrCrit = GUILayout.TextField(attrCrit ?? "", searchStyle, GUILayout.Width(90));
            GUILayout.Label("移速", labelStyle, GUILayout.Width(60));
            attrSpd = GUILayout.TextField(attrSpd ?? "", searchStyle, GUILayout.Width(90));
            GUILayout.EndHorizontal();

            if (GUILayout.Button("应用全部", tabStyle, GUILayout.Height(28)))
            {
                if (int.TryParse(attrAtk, out int atk)) pi.attack = atk;
                if (int.TryParse(attrDef, out int def)) pi.defence = def;
                if (int.TryParse(attrCrit, out int crit)) pi.critical = crit;
                if (float.TryParse(attrSpd, out float spd)) hero.MoveSpeed = spd;
                SingleLog.Log.LogInfo("[ATTR] applied atk=" + pi.attack + " def=" + pi.defence + " crit=" + pi.critical + " spd=" + hero.MoveSpeed);
            }
        }

        // === 性能 ===
        private void DrawPerfContent()
        {
            GUILayout.Label("FPS: " + fpsValue.ToString("F1"), labelStyle);
            GUILayout.Label("Time.timeScale: " + Time.timeScale.ToString("F2"), labelStyle);
            GUILayout.Label("GC 总内存: " + (GC.GetTotalMemory(false) / 1024) + " KB", labelStyle);
            GUILayout.Label("武器池: " + weaponEntries.Count + "   护甲池: " + armorEntries.Count, labelStyle);
            GUILayout.Label("被动池: " + passiveEntries.Count + "   主动池: " + activeEntries.Count, labelStyle);
            GUILayout.Label("收藏夹: " + favorites.Count + "   最近: " + recentSpawns.Count, labelStyle);
            GUILayout.Label("时间倍速档位: " + TimeScaleLevels[timeScaleIndex] + "x", labelStyle);
        }

        // === 跳关 ===
        private void DrawSkipContent()
        {
            DDSystem dd = DDSystem.Instance;
            GameStageCtrl sc = dd != null ? dd.stageCtrl : null;
            if (sc == null || sc.cur_stage == null)
            {
                GUILayout.Label("未找到关卡控制器，进入关卡后再试", labelStyle);
                return;
            }
            GUILayout.Label("当前关卡: " + sc.cur_stage.name + "  level=" + sc.cur_stage.level, labelStyle);
            skipScroll = GUILayout.BeginScrollView(skipScroll, GUILayout.ExpandHeight(true));

            GUILayout.Label("—— 当前房间出口 ——", headerStyle);
            List<StageWay> ways = sc.cur_stage.exit_ways;
            if (ways == null || ways.Count == 0)
            {
                GUILayout.Label("当前房间没有出口，可使用下方入口换场景", dimStyle);
            }
            else
            {
                for (int i = 0; i < ways.Count; i++)
                {
                    StageWay w = ways[i];
                    if (w == null) continue;
                    string label = "[" + i + "] " + (w.to_scene_name ?? "(null)") + "  at " + w.transform.position;
                    if (GUILayout.Button(label, entryStyle, GUILayout.Height(26)))
                    {
                        try
                        {
                            sc.StageWayActive(w);
                            SingleLog.Log.LogInfo("[SKIP] Activated exit way: " + label);
                            SetBrowser(false);
                        }
                        catch (System.Exception ex)
                        {
                            SingleLog.Log.LogWarning("[SKIP] failed: " + ex.Message);
                        }
                    }
                }
            }

            GUILayout.Space(10f);
            GUILayout.Label("—— 章节直达（选择具体场景） ——", headerStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < SkipChapterNames.Length; i++)
            {
                if (i > 0 && i % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                if (GUILayout.Button(SkipChapterNames[i], i == skipChapter ? tabActiveStyle : tabStyle,
                    GUILayout.Height(28)) && skipChapter != i)
                {
                    skipChapter = i;
                    if (skipChapter == 5 && skipCategory == 1)
                    {
                        skipCategory = 0;
                    }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            for (int i = 0; i < SkipCategoryNames.Length; i++)
            {
                if (GUILayout.Button(SkipCategoryNames[i], i == skipCategory ? tabActiveStyle : tabStyle,
                    GUILayout.Height(26)))
                {
                    skipCategory = i;
                }
            }
            GUILayout.EndHorizontal();

            List<string> scenes = GetSkipScenes(sc);
            GUILayout.Label(SkipChapterNames[skipChapter] + " · " + SkipCategoryNames[skipCategory]
                + " · " + scenes.Count + " 个场景", dimStyle);
            for (int i = 0; i < scenes.Count; i++)
            {
                string scene = scenes[i];
                if (GUILayout.Button(scene, entryStyle, GUILayout.Height(26)))
                {
                    ActivateSkipScene(sc, scene);
                }
            }
            if (scenes.Count == 0)
            {
                GUILayout.Label("该章节没有此分类的原生场景", dimStyle);
            }
            GUILayout.EndScrollView();
        }

        private List<string> GetSkipScenes(GameStageCtrl sc)
        {
            List<string> scenes = new List<string>();
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            GameScenesHolder holder = Traverse.Create(sc).Field("gameScenesHolder")
                .GetValue<GameScenesHolder>();
            if (holder == null)
            {
                return scenes;
            }
            string prefix;
            switch (skipChapter)
            {
                case 0: prefix = "level_1"; break;
                case 1: prefix = "level_2"; break;
                case 2: prefix = "level_3"; break;
                case 3: prefix = "level_4"; break;
                case 4: prefix = "level_5"; break;
                case 5: prefix = "level_hidden"; break;
                case 6: prefix = "level_iceCave"; break;
                default: prefix = "level_ruin"; break;
            }
            if (skipCategory == 2)
            {
                AddSkipSceneField(scenes, unique, holder, prefix + "_boss");
            }
            else if (skipChapter == 5)
            {
                if (skipCategory == 0)
                {
                    AddSkipSceneField(scenes, unique, holder, "level_hidden_normal");
                }
            }
            else
            {
                string category = skipCategory == 0 ? "_scenes_" : "_rooms_";
                AddSkipSceneField(scenes, unique, holder, prefix + category + "LEFT");
                AddSkipSceneField(scenes, unique, holder, prefix + category + "UP");
                AddSkipSceneField(scenes, unique, holder, prefix + category + "DOWN");
            }
            return scenes;
        }

        private static void AddSkipSceneField(List<string> scenes, HashSet<string> unique,
            GameScenesHolder holder, string fieldName)
        {
            FieldInfo field = typeof(GameScenesHolder).GetField(fieldName);
            List<string> source = field != null ? field.GetValue(holder) as List<string> : null;
            if (source == null)
            {
                return;
            }
            for (int i = 0; i < source.Count; i++)
            {
                string scene = source[i];
                if (!string.IsNullOrEmpty(scene) && unique.Add(scene))
                {
                    scenes.Add(scene);
                }
            }
        }

        private void ActivateSkipScene(GameStageCtrl sc, string scene)
        {
            if (Traverse.Create(sc).Field("isStageChanging").GetValue<bool>())
            {
                SingleLog.Log.LogWarning("[SKIP] stage change already in progress");
                return;
            }
            try
            {
                bool room = scene.IndexOf("room", StringComparison.OrdinalIgnoreCase) >= 0;
                StageWay selected = null;
                List<StageWay> ways = sc.cur_stage.exit_ways;
                if (ways != null)
                {
                    for (int i = 0; i < ways.Count; i++)
                    {
                        if (ways[i] != null && ways[i].isRoomWay == room)
                        {
                            selected = ways[i];
                            break;
                        }
                    }
                    if (selected == null && ways.Count > 0)
                    {
                        selected = ways[0];
                    }
                }
                if (selected == null)
                {
                    selected = sc.cur_stage.entry_way;
                }
                if (selected == null)
                {
                    SingleLog.Log.LogWarning("[SKIP] no usable stage way for " + scene);
                    return;
                }

                StageLevel level = skipChapter <= 5 ? (StageLevel)skipChapter
                    : skipChapter == 6 ? StageLevel.level_2 : StageLevel.level_3;
                StageType type = skipChapter >= 6 ? StageType.DLC : StageType.Normal;
                int stageIndex = skipCategory == 2 ? (skipChapter == 5 ? 2 : 10) : 0;
                sc.setTestScene(scene, level, type, stageIndex);
                sc.StageWayActive(selected);
                SingleLog.Log.LogInfo("[SKIP] direct scene=" + scene + " level=" + level
                    + " type=" + type + " stageIndex=" + stageIndex);
                SetBrowser(false);
            }
            catch (System.Exception ex)
            {
                Traverse.Create(sc).Field("isTestScene").SetValue(false);
                SingleLog.Log.LogWarning("[SKIP] direct scene failed: " + ex);
            }
        }

        private void DrawBossRushContent()
        {
            bool previousEnabled = GUI.enabled;
            List<BossRushEntry> entries = BossRush.GetDisplayRoute();
            int total = BossRush.State != BossRushState.Idle ? BossRush.RouteCount : entries.Count;
            TimeSpan time = TimeSpan.FromSeconds(BossRush.Elapsed);

            GUILayout.Label("—— Boss Rush · 单人连续 Boss 战 ——", headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("状态：" + BossRush.StateText, labelStyle, GUILayout.Width(180));
            GUILayout.Label("进度：" + BossRush.CompletedCount + " / " + total, labelStyle, GUILayout.Width(160));
            GUILayout.Label("用时：" + time.ToString(@"mm\:ss"), labelStyle, GUILayout.Width(160));
            if (BossRush.State == BossRushState.Intermission)
            {
                GUILayout.Label("下一场：" + BossRush.IntermissionRemaining.ToString("0.0") + " 秒", labelStyle);
            }
            GUILayout.EndHorizontal();
            BossRushEntry current = BossRush.State != BossRushState.Idle ? BossRush.CurrentEntry : null;
            if (current != null)
            {
                GUILayout.Label("当前：" + current.Chapter + " · " + current.SceneName
                    + " · " + current.Level + " / " + current.Type, labelStyle);
            }
            GUILayout.Label(BossRush.StatusMessage, dimStyle);
            GUILayout.Label("保留当前装备、属性、炼狱与合约；隔离金箱、战役存档、图鉴、解锁和成就。", dimStyle);

            GUI.enabled = previousEnabled && !BossRush.IsRunning;
            GUILayout.BeginHorizontal();
            BossRushIncludeHidden.Value = GUILayout.Toggle(BossRushIncludeHidden.Value,
                "  隐藏关亡灵之主", tabStyle);
            BossRushIncludeIceCave.Value = GUILayout.Toggle(BossRushIncludeIceCave.Value,
                "  冰洞 DLC", tabStyle);
            BossRushIncludeRuin.Value = GUILayout.Toggle(BossRushIncludeRuin.Value,
                "  遗迹 DLC", tabStyle);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            BossRushNoContractExclusion.Value = GUILayout.Toggle(BossRushNoContractExclusion.Value,
                "  词条不互斥（君临与黑幕可同时开启）", tabStyle);
            BossRushSkipDuplicateBoss.Value = GUILayout.Toggle(BossRushSkipDuplicateBoss.Value,
                "  自动跳过重复 Boss", tabStyle);
            GUILayout.EndHorizontal();

            GUILayout.Label("每场进场恢复", labelStyle);
            string[] recoveryNames = { "不恢复", "最大生命 30%", "回满" };
            int recoveryMode = Mathf.Clamp(BossRushRecoveryMode.Value, 0, 2);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < recoveryNames.Length; i++)
            {
                if (GUILayout.Button(recoveryNames[i], recoveryMode == i ? tabActiveStyle : tabStyle,
                    GUILayout.Height(28)))
                {
                    BossRushRecoveryMode.Value = i;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Boss 间等待", labelStyle, GUILayout.Width(110));
            float seconds = Mathf.Clamp(BossRushIntermissionSeconds.Value, 0f, 60f);
            seconds = Mathf.Round(GUILayout.HorizontalSlider(seconds, 0f, 60f,
                GUILayout.Width(300)) * 2f) * 0.5f;
            if (Mathf.Abs(seconds - BossRushIntermissionSeconds.Value) > 0.01f)
            {
                BossRushIntermissionSeconds.Value = seconds;
            }
            GUILayout.Label(seconds.ToString("0.0") + " 秒", labelStyle, GUILayout.Width(70));
            GUILayout.EndHorizontal();

            GUI.enabled = previousEnabled;
            GUILayout.BeginHorizontal();
            GUI.enabled = previousEnabled && !BossRush.IsRunning;
            if (GUILayout.Button(BossRush.State == BossRushState.Idle ? "开始 Boss Rush" : "重新开始",
                tabActiveStyle, GUILayout.Width(170), GUILayout.Height(32)))
            {
                if (BossRush.StartRun())
                {
                    SetBrowser(false);
                }
            }
            GUI.enabled = previousEnabled && BossRush.State == BossRushState.Fighting;
            if (GUILayout.Button("跳过当前 Boss", tabStyle, GUILayout.Width(150), GUILayout.Height(32)))
            {
                BossRush.SkipCurrent();
            }
            GUI.enabled = previousEnabled && BossRush.State != BossRushState.Idle;
            if (GUILayout.Button(BossRush.IsRunning ? "中止 Rush" : "清除结果",
                tabStyle, GUILayout.Width(130), GUILayout.Height(32)))
            {
                BossRush.Abort();
            }
            GUI.enabled = previousEnabled;
            GUILayout.EndHorizontal();

            GUILayout.Label("路线（固定顺序；运行中为开始时的快照）", labelStyle);
            bossRushScroll = GUILayout.BeginScrollView(bossRushScroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < entries.Count; i++)
            {
                string prefix = BossRush.State != BossRushState.Idle && i < BossRush.CompletedCount
                    ? "[x] " : BossRush.State != BossRushState.Idle && i == BossRush.CurrentIndex ? "> " : "    ";
                GUILayout.Label(prefix + (i + 1).ToString("00") + ". " + entries[i].Chapter
                    + " · " + entries[i].SceneName,
                    i == BossRush.CurrentIndex && BossRush.State != BossRushState.Idle ? headerStyle : labelStyle);
            }
            if (entries.Count == 0)
            {
                GUILayout.Label("进入单人战役后可读取原生 Boss 路线。", dimStyle);
            }
            GUILayout.EndScrollView();
            GUI.enabled = previousEnabled;
        }

        // === 调试开关 ===
        private void DrawCheatsContent()
        {
            GUILayout.Label("—— 功能开关（点击立即生效并写入配置文件） ——", labelStyle);
            GodModeEnabled.Value = GUILayout.Toggle(GodModeEnabled.Value, "  无敌模式（免疫伤害与死亡，并保持满血）", tabStyle);
            AutoHealEnabled.Value = GUILayout.Toggle(AutoHealEnabled.Value, "  自动回血（每 0.5s 回满）", tabStyle);
            AutoPickupEnabled.Value = GUILayout.Toggle(AutoPickupEnabled.Value, "  自动拾取（6 米，不拾武器/防具，消耗品满额停止）", tabStyle);
            RepeatPassivePickupEnabled.Value = GUILayout.Toggle(RepeatPassivePickupEnabled.Value, "  被动道具重复拾取与叠加", tabStyle);
            MonsterHealthEnabled.Value = GUILayout.Toggle(MonsterHealthEnabled.Value,
                "  敌人血条与生命数值（小怪与 Boss）", tabStyle);
            MaxStatOverrideEnabled.Value = GUILayout.Toggle(MaxStatOverrideEnabled.Value, "  MaxStat 属性拉满", tabStyle);
            ForceDamageEnabled.Value = GUILayout.Toggle(ForceDamageEnabled.Value, "  ForceDamage 强制扣血（可能卡 Boss 结算）", tabStyle);
            NoSkillCdEnabled.Value = GUILayout.Toggle(NoSkillCdEnabled.Value, "  无技能冷却", tabStyle);
            ArmorSpeedEnabled.Value = GUILayout.Toggle(ArmorSpeedEnabled.Value, "  护甲移速补丁", tabStyle);
            GodSwordComboEnabled.Value = GUILayout.Toggle(GodSwordComboEnabled.Value, "  God/Holy Sword 强化连段", tabStyle);
            GodSwordBerserkEnabled.Value = GUILayout.Toggle(GodSwordBerserkEnabled.Value, "  God/Holy Sword 自带狂暴（持剑即生效）", tabStyle);
            if (GodSwordBerserkEnabled.Value)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("狂暴伤害 x" + berserkDmgDraft.ToString("F2"), labelStyle, GUILayout.Width(130));
                berserkDmgDraft = GUILayout.HorizontalSlider(berserkDmgDraft, 1f, 3f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("狂暴速度 +" + Mathf.RoundToInt(berserkSpdDraft * 100f) + "%", labelStyle, GUILayout.Width(130));
                berserkSpdDraft = GUILayout.HorizontalSlider(berserkSpdDraft, 0f, 1f);
                GUILayout.EndHorizontal();
                if (GUILayout.Button("应用狂暴参数", tabStyle, GUILayout.Height(26)))
                {
                    GodSwordBerserkDamage.Value = Mathf.Round(berserkDmgDraft * 100f) / 100f;
                    GodSwordBerserkSpeed.Value = Mathf.Round(berserkSpdDraft * 100f) / 100f;
                    SingleLog.Log.LogInfo("[BERSERK] params applied dmg=" + GodSwordBerserkDamage.Value
                        + " speed=+" + GodSwordBerserkSpeed.Value);
                }
                GUILayout.Label("当前状态：" + (GodSwordBerserk.IsApplied ? "狂暴中" : "未持 God/Holy Sword"), labelStyle);
            }
            BossForceExitEnabled.Value = GUILayout.Toggle(BossForceExitEnabled.Value, "  Boss 卡关强制出口", tabStyle);

            GUILayout.Space(8f);
            GUILayout.Label("—— 炼狱模式 LUNATIC ——", headerStyle);
            bool lunaticOn = GUILayout.Toggle(LunaticEnabled.Value, "  开启炼狱模式（敌人更强）", tabStyle);
            if (lunaticOn != LunaticEnabled.Value)
            {
                LunaticEnabled.Value = lunaticOn;
                if (!lunaticOn)
                {
                    LunaticMode.Reset();
                }
                SingleLog.Log.LogInfo("[LUNATIC] " + (lunaticOn ? "ON" : "OFF"));
            }
            if (LunaticEnabled.Value)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("敌人生命 x" + lunaticHpDraft.ToString("F1"), labelStyle, GUILayout.Width(130));
                lunaticHpDraft = GUILayout.HorizontalSlider(lunaticHpDraft, 1f, 10f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("敌人速度 +" + Mathf.RoundToInt(lunaticSpeedDraft * 100f) + "%", labelStyle, GUILayout.Width(130));
                lunaticSpeedDraft = GUILayout.HorizontalSlider(lunaticSpeedDraft, 0f, 1f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("敌人伤害 x" + lunaticEnemyDmgDraft.ToString("F2"), labelStyle, GUILayout.Width(130));
                lunaticEnemyDmgDraft = GUILayout.HorizontalSlider(lunaticEnemyDmgDraft, 1f, 5f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("玩家伤害 x" + lunaticPlayerDmgDraft.ToString("F2"), labelStyle, GUILayout.Width(130));
                lunaticPlayerDmgDraft = GUILayout.HorizontalSlider(lunaticPlayerDmgDraft, 0.2f, 2f);
                GUILayout.EndHorizontal();
                if (GUILayout.Button("应用炼狱参数", tabStyle, GUILayout.Height(26)))
                {
                    LunaticEnemyHp.Value = Mathf.Round(lunaticHpDraft * 10f) / 10f;
                    LunaticSpeedAdd.Value = Mathf.Round(lunaticSpeedDraft * 100f) / 100f;
                    LunaticEnemyDamage.Value = Mathf.Round(lunaticEnemyDmgDraft * 100f) / 100f;
                    LunaticPlayerDamage.Value = Mathf.Round(lunaticPlayerDmgDraft * 100f) / 100f;
                    SingleLog.Log.LogInfo("[LUNATIC] params hp=x" + LunaticEnemyHp.Value
                        + " speed=+" + LunaticSpeedAdd.Value
                        + " enemyDmg=x" + LunaticEnemyDamage.Value
                        + " playerDmg=x" + LunaticPlayerDamage.Value);
                }
                GUILayout.Label("生命/速度在敌人刷新时生效；伤害倍率即时生效；已存在的敌人需换关才会重新强化。", dimStyle);

                GUILayout.Space(8f);
                GUILayout.Label("—— 危机合约 RISK ——", headerStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("总风险：" + LunaticMode.RiskPoints + " / " + LunaticMode.MaxRisk
                    + "　评级：" + LunaticMode.RiskRating
                    + "　已选 " + SelectedContractCount() + " 条", labelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(showContractPanel ? "关闭合约界面" : "打开合约界面",
                    tabStyle, GUILayout.Width(140), GUILayout.Height(26)))
                {
                    showContractPanel = !showContractPanel;
                }
                GUILayout.EndHorizontal();
                GUILayout.Label("词条等级与效果请在独立合约界面中调整；界面底部会实时列出已选词条与等级。", dimStyle);
            }

            GUILayout.Space(6f);
            GUILayout.Label("—— 动作 ——", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("一键满血", tabStyle, GUILayout.Height(30))) ForceFullHp();
            if (GUILayout.Button("清场（非 Boss）", tabStyle, GUILayout.Height(30))) { BossTools.KillAllProperly(); SingleLog.Log.LogInfo("[CLEAR] KillAllProperly triggered"); }
            if (GUILayout.Button("强制 Boss 死亡", tabStyle, GUILayout.Height(30))) BossTools.ForceBossDeath(Logger);
            if (GUILayout.Button("瞬移到鼠标", tabStyle, GUILayout.Height(30))) TeleportToMouse();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("重载配置", tabStyle, GUILayout.Height(30))) ReloadConfig();
            if (GUILayout.Button("导出物品列表", tabStyle, GUILayout.Height(30))) ExportItemList();
            if (GUILayout.Button("清空收藏夹", tabStyle, GUILayout.Height(30))) { favorites.Clear(); SaveFavorites(); SingleLog.Log.LogInfo("[FAV] cleared"); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("—— 时间倍速 —— 当前 " + TimeScaleLevels[timeScaleIndex] + "x（关闭面板后生效）", labelStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TimeScaleLevels.Length; i++)
            {
                int idx = i;
                if (GUILayout.Button(TimeScaleLevels[i] + "x", tabStyle, GUILayout.Height(28), GUILayout.Width(80)))
                {
                    timeScaleIndex = idx;
                    savedTimeScale = TimeScaleLevels[idx];
                    if (!pausedByUs) Time.timeScale = savedTimeScale;
                    SingleLog.Log.LogInfo("[TIME] timeScale -> " + TimeScaleLevels[idx] + "x");
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("—— 帧率 —— 当前 targetFrameRate " + Application.targetFrameRate
                + " / vSync " + QualitySettings.vSyncCount, labelStyle);
            UnlockFrameRate.Value = GUILayout.Toggle(UnlockFrameRate.Value, "  解除帧率限制（关闭垂直同步）", tabStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("目标 " + Mathf.RoundToInt(frameDraft) + " FPS", labelStyle, GUILayout.Width(120));
            frameDraft = GUILayout.HorizontalSlider(frameDraft, 60f, 360f);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("应用帧率", tabStyle, GUILayout.Height(26)))
            {
                TargetFrameRate.Value = Mathf.RoundToInt(frameDraft);
                ApplyFrameRateLimit();
                SingleLog.Log.LogInfo("[FPS] targetFrameRate -> " + Application.targetFrameRate
                    + " vSync=" + QualitySettings.vSyncCount);
            }
            if (GUILayout.Button("60", tabStyle, GUILayout.Height(26), GUILayout.Width(50))) { frameDraft = 60f; TargetFrameRate.Value = 60; ApplyFrameRateLimit(); }
            if (GUILayout.Button("120", tabStyle, GUILayout.Height(26), GUILayout.Width(50))) { frameDraft = 120f; TargetFrameRate.Value = 120; ApplyFrameRateLimit(); }
            if (GUILayout.Button("240", tabStyle, GUILayout.Height(26), GUILayout.Width(50))) { frameDraft = 240f; TargetFrameRate.Value = 240; ApplyFrameRateLimit(); }
            if (GUILayout.Button("360", tabStyle, GUILayout.Height(26), GUILayout.Width(50))) { frameDraft = 360f; TargetFrameRate.Value = 360; ApplyFrameRateLimit(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("—— 收藏夹 ——", labelStyle);
            if (favorites.Count == 0)
            {
                GUILayout.Label("暂无收藏。在「物品」页点击 ♡ 即可收藏，收藏项会自动置顶。", labelStyle);
            }
            else
            {
                int shown = 0;
                foreach (var n in favorites)
                {
                    if (shown++ >= 15) break;
                    GUILayout.BeginHorizontal();
                    ItemEntry fe = FindEntry(n);
                    GUILayout.Label("★ " + (fe != null ? fe.Label : n), labelStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("移除", tabStyle, GUILayout.Width(56))) { ToggleFavorite(n); break; }
                    GUILayout.EndHorizontal();
                }
            }
        }
    }

}

