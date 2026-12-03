using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostCastleDebug
{
    internal enum BossRushState
    {
        Idle,
        WaitingForScene,
        Fighting,
        Intermission,
        Completed,
        Failed
    }

    internal sealed class BossRushEntry
    {
        internal string Chapter { get; private set; }
        internal string SceneName { get; private set; }
        internal StageLevel Level { get; private set; }
        internal StageType Type { get; private set; }
        internal int StageIndex { get; private set; }

        internal BossRushEntry(string chapter, string sceneName, StageLevel level,
            StageType type, int stageIndex)
        {
            Chapter = chapter;
            SceneName = sceneName;
            Level = level;
            Type = type;
            StageIndex = stageIndex;
        }
    }

    internal static class BossRush
    {
        private const float SceneReadyDelay = 0.5f;
        private const float BossSettledDelay = 0.75f;
        private const float SceneLoadTimeout = 60f;

        private static readonly List<BossRushEntry> route = new List<BossRushEntry>();
        private static BossRushState state;
        private static int currentIndex;
        private static int completedCount;
        private static float elapsed;
        private static float loadStartedAt;
        private static float sceneReadySince = -1f;
        private static float bossDeadSince = -1f;
        private static float intermissionAt;
        private static bool suppressNativeRewards;
        private static readonly HashSet<string> foughtBossKeys = new HashSet<string>();

        internal static BossRushState State => state;
        internal static int CurrentIndex => currentIndex;
        internal static int CompletedCount => completedCount;
        internal static int RouteCount => route.Count;
        internal static float Elapsed => elapsed;
        internal static string StatusMessage { get; private set; } = "配置路线后开始；首版仅支持单人游戏。";
        internal static bool IsRunning => state == BossRushState.WaitingForScene
            || state == BossRushState.Fighting || state == BossRushState.Intermission;
        internal static bool SuppressNativeRewards => suppressNativeRewards;
        internal static bool ContractExclusionDisabled
            => DebugPlugin.BossRushNoContractExclusion == null
                || DebugPlugin.BossRushNoContractExclusion.Value;
        internal static BossRushEntry CurrentEntry => currentIndex >= 0 && currentIndex < route.Count
            ? route[currentIndex] : null;
        internal static float IntermissionRemaining => state == BossRushState.Intermission
            ? Mathf.Max(0f, intermissionAt - Time.unscaledTime) : 0f;

        internal static string StateText
        {
            get
            {
                switch (state)
                {
                    case BossRushState.WaitingForScene: return "等待场景";
                    case BossRushState.Fighting: return "战斗中";
                    case BossRushState.Intermission: return "过场恢复";
                    case BossRushState.Completed: return "已完成";
                    case BossRushState.Failed: return "已失败";
                    default: return "未开始";
                }
            }
        }

        internal static bool StartRun()
        {
            if (IsRunning)
            {
                StatusMessage = "Boss Rush 已在运行。";
                return false;
            }

            DDSystem dd = DDSystem.Instance;
            GameStageCtrl sc = dd != null ? dd.stageCtrl : null;
            if (dd == null || sc == null || sc.cur_stage == null)
            {
                StatusMessage = "请先进入单人战役，再开始 Boss Rush。";
                return false;
            }
            if (GameSettingMgr.singleton == null
                || GameSettingMgr.singleton.gameType != GameType.SingelPlayer)
            {
                StatusMessage = "Boss Rush 首版仅支持单人游戏。";
                return false;
            }
            if (GameSettingMgr.singleton.isGameOver)
            {
                StatusMessage = "当前游戏已经结束，无法开始。";
                return false;
            }
            Hero hero = GetHero(dd);
            if (hero == null || !hero.IsAlive)
            {
                StatusMessage = "未找到存活的本机角色。";
                return false;
            }
            if (sc.IsStageChanging)
            {
                StatusMessage = "正在切换场景，请稍后再开始。";
                return false;
            }

            List<BossRushEntry> snapshot = BuildRoute(sc);
            if (snapshot.Count == 0)
            {
                StatusMessage = "原生 Boss 场景列表为空，无法开始。";
                return false;
            }

            route.Clear();
            route.AddRange(snapshot);
            currentIndex = 0;
            completedCount = 0;
            elapsed = 0f;
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            foughtBossKeys.Clear();
            suppressNativeRewards = true;
            SingleLog.Log.LogInfo("[BOSSRUSH] start routeCount=" + route.Count
                + " hidden=" + IncludeHidden() + " iceCave=" + IncludeIceCave()
                + " ruin=" + IncludeRuin() + " recovery=" + RecoveryMode());
            for (int i = 0; i < route.Count; i++)
            {
                SingleLog.Log.LogInfo("[BOSSRUSH] route " + (i + 1) + "/" + route.Count
                    + " " + route[i].Chapter + " " + route[i].SceneName);
            }
            return LoadCurrent(sc);
        }

        internal static void Abort()
        {
            if (state == BossRushState.Idle)
            {
                return;
            }
            GameStageCtrl sc = DDSystem.Instance != null ? DDSystem.Instance.stageCtrl : null;
            bool changing = sc != null && sc.IsStageChanging;
            state = BossRushState.Idle;
            currentIndex = 0;
            completedCount = 0;
            elapsed = 0f;
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            StatusMessage = "已中止；当前装备与属性保留，战役进度不会由 Rush 推进。";
            if (sc != null && !changing)
            {
                Traverse.Create(sc).Field("isTestScene").SetValue(false);
            }
            SingleLog.Log.LogInfo("[BOSSRUSH] abort changingScene=" + changing);
        }

        internal static void Reset()
        {
            state = BossRushState.Idle;
            route.Clear();
            currentIndex = 0;
            completedCount = 0;
            elapsed = 0f;
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            foughtBossKeys.Clear();
            suppressNativeRewards = false;
        }

        internal static bool SkipCurrent()
        {
            if (state != BossRushState.Fighting)
            {
                return false;
            }
            StatusMessage = "已请求跳过当前 Boss，等待原生多阶段死亡结算。";
            SingleLog.Log.LogInfo("[BOSSRUSH] skip requested index=" + currentIndex);
            BossTools.ForceBossDeath(SingleLog.Log);
            return true;
        }

        internal static void Tick()
        {
            if (!IsRunning || Time.timeScale <= 0f)
            {
                return;
            }
            float now = Time.unscaledTime;
            elapsed += Time.unscaledDeltaTime;
            try
            {
                DDSystem dd = DDSystem.Instance;
                GameStageCtrl sc = dd != null ? dd.stageCtrl : null;
                if (dd == null || sc == null || GameSettingMgr.singleton == null)
                {
                    Fail("游戏系统已离开，Rush 终止。", "game system missing");
                    return;
                }
                if (GameSettingMgr.singleton.gameType != GameType.SingelPlayer)
                {
                    Fail("游戏模式已改变，Rush 终止。", "game type changed");
                    return;
                }
                if (GameSettingMgr.singleton.isGameOver)
                {
                    Fail("角色死亡，本次 Boss Rush 结束。", "game over");
                    return;
                }

                switch (state)
                {
                    case BossRushState.WaitingForScene:
                        TickWaiting(dd, sc, now);
                        break;
                    case BossRushState.Fighting:
                        TickFighting(dd, sc, now);
                        break;
                    case BossRushState.Intermission:
                        TickIntermission(dd, sc, now);
                        break;
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BOSSRUSH] tick failed: " + ex);
                Fail("Rush 运行异常：" + ex.Message, "tick exception");
            }
        }

        internal static void OnSceneLoaded(string sceneName)
        {
            if (!IsRunning)
            {
                suppressNativeRewards = false;
                return;
            }
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            SingleLog.Log.LogInfo("[BOSSRUSH] sceneLoaded=" + sceneName
                + " state=" + state + " target=" + (CurrentEntry != null ? CurrentEntry.SceneName : "-"));
        }

        internal static List<BossRushEntry> GetDisplayRoute()
        {
            if (state != BossRushState.Idle && route.Count > 0)
            {
                return new List<BossRushEntry>(route);
            }
            GameStageCtrl sc = DDSystem.Instance != null ? DDSystem.Instance.stageCtrl : null;
            return sc != null ? BuildRoute(sc) : new List<BossRushEntry>();
        }

        private static void TickWaiting(DDSystem dd, GameStageCtrl sc, float now)
        {
            Hero existingHero = GetHero(dd);
            if (existingHero != null && !existingHero.IsAlive)
            {
                Fail("角色死亡，本次 Boss Rush 结束。", "hero died while loading");
                return;
            }
            if (now - loadStartedAt > SceneLoadTimeout)
            {
                Fail("场景加载超时：" + CurrentEntry.SceneName, "scene load timeout");
                return;
            }
            BossRushEntry entry = CurrentEntry;
            if (entry == null || !IsActiveScene(entry.SceneName) || sc.IsStageChanging
                || !sc.isEveryClientsLoadSceneOver || sc.cur_stage == null)
            {
                sceneReadySince = -1f;
                return;
            }
            Hero hero = GetHero(dd);
            BossStageCtrl ctrl = GetBossController(dd, sc);
            if (hero == null || hero.propertiesInspector == null
                || ctrl == null || ctrl.boss_list == null || ctrl.boss_list.Count == 0)
            {
                sceneReadySince = -1f;
                return;
            }
            if (sceneReadySince < 0f)
            {
                sceneReadySince = now;
                return;
            }
            if (now - sceneReadySince < SceneReadyDelay)
            {
                return;
            }

            List<string> keys = CollectBossKeys(ctrl);
            if (SkipDuplicateBoss() && IsDuplicateRoom(keys))
            {
                StatusMessage = "检测到重复 Boss，已跳过 " + entry.Chapter + " · " + entry.SceneName;
                SingleLog.Log.LogWarning("[BOSSRUSH] duplicate boss skipped index=" + currentIndex
                    + " scene=" + entry.SceneName + " key=" + string.Join("/", keys.ToArray())
                    + " fought=" + string.Join("/", new List<string>(foughtBossKeys).ToArray()));
                sceneReadySince = -1f;
                bossDeadSince = -1f;
                AdvanceAfterDuplicate(sc);
                return;
            }
            for (int i = 0; i < keys.Count; i++)
            {
                foughtBossKeys.Add(keys[i]);
            }

            ApplyRecovery(hero);
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            state = BossRushState.Fighting;
            StatusMessage = "击败当前 Boss；多阶段形态全部死亡后才会过场。";
            SingleLog.Log.LogInfo("[BOSSRUSH] fighting index=" + currentIndex
                + " scene=" + entry.SceneName + " boss=" + string.Join("/", keys.ToArray())
                + " hp=" + hero.propertiesInspector.CurrentHp);
        }

        /// <summary>整场 Boss 身份均可归一到已击败的 Boss 时判定为重复场景。</summary>
        private static bool IsDuplicateRoom(List<string> keys)
        {
            if (keys.Count == 0 || foughtBossKeys.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < keys.Count; i++)
            {
                if (!foughtBossKeys.Contains(keys[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static void AdvanceAfterDuplicate(GameStageCtrl sc)
        {
            if (currentIndex >= route.Count - 1)
            {
                state = BossRushState.Completed;
                StatusMessage = "剩余场景均为重复 Boss，Boss Rush 结束。";
                SingleLog.Log.LogInfo("[BOSSRUSH] completed with skipped duplicates");
                return;
            }
            currentIndex++;
            LoadCurrent(sc);
        }

        private static List<string> CollectBossKeys(BossStageCtrl ctrl)
        {
            List<string> keys = new List<string>();
            if (ctrl == null || ctrl.boss_list == null)
            {
                return keys;
            }
            for (int i = 0; i < ctrl.boss_list.Count; i++)
            {
                string key = NormalizeBossKey(ctrl.boss_list[i]);
                if (!string.IsNullOrEmpty(key) && !keys.Contains(key))
                {
                    keys.Add(key);
                }
            }
            return keys;
        }

        /// <summary>按怪物数据名归一：去掉节日皮肤等纯外观后缀；噩梦、II、P2 等独立战斗保留。</summary>
        private static string NormalizeBossKey(Monster boss)
        {
            if (boss == null)
            {
                return null;
            }
            string name = boss.monsterData != null ? boss.monsterData.Name : boss.name;
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            string lower = name.ToLowerInvariant();
            string[] variants =
            {
                "chinesenewyear", "christmasparty", "springfestival", "christmas",
                "halloween", "newyear", "party"
            };
            bool stripped = true;
            while (stripped)
            {
                stripped = false;
                for (int i = 0; i < variants.Length; i++)
                {
                    string suffix = "_" + variants[i];
                    if (lower.Length > suffix.Length && lower.EndsWith(suffix))
                    {
                        lower = lower.Substring(0, lower.Length - suffix.Length);
                        stripped = true;
                        break;
                    }
                }
            }
            return lower;
        }

        private static bool SkipDuplicateBoss()
        {
            return DebugPlugin.BossRushSkipDuplicateBoss == null
                || DebugPlugin.BossRushSkipDuplicateBoss.Value;
        }

        private static void TickFighting(DDSystem dd, GameStageCtrl sc, float now)
        {
            Hero hero = GetHero(dd);
            if (hero == null || !hero.IsAlive)
            {
                Fail("角色死亡，本次 Boss Rush 结束。", "hero died");
                return;
            }
            if (sc.IsStageChanging || CurrentEntry == null || !IsActiveScene(CurrentEntry.SceneName))
            {
                Fail("检测到 Rush 流程之外的切场。", "unexpected stage change");
                return;
            }
            BossStageCtrl ctrl = GetBossController(dd, sc);
            if (!IsFinalBossDead(ctrl, sc))
            {
                bossDeadSince = -1f;
                return;
            }
            if (bossDeadSince < 0f)
            {
                bossDeadSince = now;
                return;
            }
            if (now - bossDeadSince >= BossSettledDelay)
            {
                CompleteCurrent(now);
            }
        }

        private static void TickIntermission(DDSystem dd, GameStageCtrl sc, float now)
        {
            Hero hero = GetHero(dd);
            if (hero == null || !hero.IsAlive)
            {
                Fail("角色死亡，本次 Boss Rush 结束。", "hero died during intermission");
                return;
            }
            if (sc.IsStageChanging)
            {
                Fail("检测到 Rush 流程之外的切场。", "unexpected intermission stage change");
                return;
            }
            if (now < intermissionAt)
            {
                return;
            }
            currentIndex++;
            LoadCurrent(sc);
        }

        private static bool LoadCurrent(GameStageCtrl sc)
        {
            BossRushEntry entry = CurrentEntry;
            if (entry == null || sc == null || sc.cur_stage == null)
            {
                Fail("Rush 路线或当前场景无效。", "invalid route or stage");
                return false;
            }
            if (sc.IsStageChanging)
            {
                Fail("下一场景准备时已有切场进行中。", "stage change already active");
                return false;
            }
            try
            {
                StageWay selected = null;
                List<StageWay> ways = sc.cur_stage.exit_ways;
                if (ways != null)
                {
                    for (int i = 0; i < ways.Count; i++)
                    {
                        if (ways[i] != null && !ways[i].isRoomWay)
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
                    Fail("当前场景没有可用的原生出口。", "no stage way");
                    return false;
                }

                state = BossRushState.WaitingForScene;
                loadStartedAt = Time.unscaledTime;
                sceneReadySince = -1f;
                bossDeadSince = -1f;
                StatusMessage = "正在前往 " + entry.Chapter + " · " + entry.SceneName;
                sc.setTestScene(entry.SceneName, entry.Level, entry.Type, entry.StageIndex);
                sc.StageWayActive(selected);
                SingleLog.Log.LogInfo("[BOSSRUSH] load index=" + currentIndex
                    + " scene=" + entry.SceneName + " level=" + entry.Level
                    + " type=" + entry.Type + " stageIndex=" + entry.StageIndex);
                return true;
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BOSSRUSH] load failed: " + ex);
                Fail("切场失败：" + ex.Message, "load exception");
                return false;
            }
        }

        private static void CompleteCurrent(float now)
        {
            BossRushEntry entry = CurrentEntry;
            completedCount++;
            bossDeadSince = -1f;
            SingleLog.Log.LogInfo("[BOSSRUSH] cleared index=" + currentIndex
                + " scene=" + (entry != null ? entry.SceneName : "-")
                + " elapsed=" + elapsed.ToString("0.0"));
            if (currentIndex >= route.Count - 1)
            {
                state = BossRushState.Completed;
                StatusMessage = "全部 Boss 已击败，Boss Rush 完成！";
                SingleLog.Log.LogInfo("[BOSSRUSH] completed elapsed=" + elapsed.ToString("0.0"));
                return;
            }
            state = BossRushState.Intermission;
            intermissionAt = now + IntermissionSeconds();
            StatusMessage = "当前 Boss 已完成，即将连续切换到下一场。";
        }

        private static bool IsFinalBossDead(BossStageCtrl ctrl, GameStageCtrl sc)
        {
            if (ctrl == null || ctrl.boss_list == null || ctrl.boss_list.Count == 0
                || !Traverse.Create(ctrl).Field("isBossDie").GetValue<bool>())
            {
                return false;
            }
            for (int i = 0; i < ctrl.boss_list.Count; i++)
            {
                Monster boss = ctrl.boss_list[i];
                if (boss != null && boss.IsAlive)
                {
                    return false;
                }
            }
            if (sc.cur_stage == null || sc.cur_stage.monster_layer == null)
            {
                return false;
            }
            Monster[] stageMonsters = sc.cur_stage.monster_layer.GetComponentsInChildren<Monster>(true);
            for (int i = 0; i < stageMonsters.Length; i++)
            {
                Monster monster = stageMonsters[i];
                if (monster != null && monster.m_isBoss && monster.IsAlive
                    && monster.photonView != null && monster.photonView.isActived)
                {
                    return false;
                }
            }
            return true;
        }

        private static BossStageCtrl GetBossController(DDSystem dd, GameStageCtrl sc)
        {
            if (sc.cur_stage == null)
            {
                return null;
            }
            BossStageCtrl ctrl = sc.cur_stage.GetComponent<BossStageCtrl>();
            return ctrl != null ? ctrl : dd.bossStageCtrl;
        }

        private static Hero GetHero(DDSystem dd)
        {
            Hero hero = dd.GetLocalPlayer();
            if (hero != null)
            {
                return hero;
            }
            return dd.heros != null && dd.heros.Count > 0 ? dd.heros[0] : null;
        }

        private static void ApplyRecovery(Hero hero)
        {
            if (hero.propertiesInspector == null)
            {
                return;
            }
            int mode = RecoveryMode();
            int oldHp = hero.propertiesInspector.CurrentHp;
            int maxHp = hero.propertiesInspector.maxHp;
            if (mode == 1)
            {
                int amount = Mathf.Max(1, Mathf.CeilToInt(maxHp * 0.3f));
                hero.propertiesInspector.CurrentHp = Mathf.Min(maxHp, oldHp + amount);
            }
            else if (mode == 2)
            {
                hero.propertiesInspector.CurrentHp = maxHp;
            }
            SingleLog.Log.LogInfo("[BOSSRUSH] recovery mode=" + mode + " oldHp=" + oldHp
                + " newHp=" + hero.propertiesInspector.CurrentHp + " maxHp=" + maxHp);
        }

        private static bool IsActiveScene(string sceneName)
        {
            return string.Equals(SceneManager.GetActiveScene().name, sceneName,
                StringComparison.OrdinalIgnoreCase);
        }

        private static List<BossRushEntry> BuildRoute(GameStageCtrl sc)
        {
            List<BossRushEntry> result = new List<BossRushEntry>();
            GameScenesHolder holder = Traverse.Create(sc).Field("gameScenesHolder_No_Remove")
                .GetValue<GameScenesHolder>();
            if (holder == null)
            {
                holder = Traverse.Create(sc).Field("gameScenesHolder").GetValue<GameScenesHolder>();
            }
            if (holder == null)
            {
                return result;
            }

            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddScenes(result, unique, holder, "level_1_boss", "第一章", StageLevel.level_1, StageType.Normal, 10);
            AddScenes(result, unique, holder, "level_2_boss", "第二章", StageLevel.level_2, StageType.Normal, 10);
            AddScenes(result, unique, holder, "level_3_boss", "第三章", StageLevel.level_3, StageType.Normal, 10);
            AddScenes(result, unique, holder, "level_4_boss", "第四章", StageLevel.level_4, StageType.Normal, 10);
            AddScenes(result, unique, holder, "level_5_boss", "第五章", StageLevel.level_5, StageType.Normal, 10);
            if (IncludeHidden())
            {
                AddScenes(result, unique, holder, "level_hidden_boss", "隐藏关", StageLevel.level_hidden, StageType.Normal, 2);
            }
            if (IncludeIceCave())
            {
                AddScenes(result, unique, holder, "level_iceCave_boss", "冰洞 DLC", StageLevel.level_2, StageType.DLC, 10);
            }
            if (IncludeRuin())
            {
                AddScenes(result, unique, holder, "level_ruin_boss", "遗迹 DLC", StageLevel.level_3, StageType.DLC, 10);
            }
            return result;
        }

        private static void AddScenes(List<BossRushEntry> result, HashSet<string> unique,
            GameScenesHolder holder, string fieldName, string chapter, StageLevel level,
            StageType type, int stageIndex)
        {
            FieldInfo field = typeof(GameScenesHolder).GetField(fieldName);
            List<string> scenes = field != null ? field.GetValue(holder) as List<string> : null;
            if (scenes == null)
            {
                return;
            }
            for (int i = 0; i < scenes.Count; i++)
            {
                string scene = scenes[i];
                if (!string.IsNullOrEmpty(scene) && unique.Add(scene))
                {
                    result.Add(new BossRushEntry(chapter, scene, level, type, stageIndex));
                }
            }
        }

        private static int RecoveryMode()
        {
            return DebugPlugin.BossRushRecoveryMode != null
                ? Mathf.Clamp(DebugPlugin.BossRushRecoveryMode.Value, 0, 2) : 1;
        }

        private static float IntermissionSeconds()
        {
            return DebugPlugin.BossRushIntermissionSeconds != null
                ? Mathf.Clamp(DebugPlugin.BossRushIntermissionSeconds.Value, 0f, 60f) : 3f;
        }

        private static bool IncludeHidden()
        {
            return DebugPlugin.BossRushIncludeHidden == null || DebugPlugin.BossRushIncludeHidden.Value;
        }

        private static bool IncludeIceCave()
        {
            return DebugPlugin.BossRushIncludeIceCave != null && DebugPlugin.BossRushIncludeIceCave.Value;
        }

        private static bool IncludeRuin()
        {
            return DebugPlugin.BossRushIncludeRuin != null && DebugPlugin.BossRushIncludeRuin.Value;
        }

        private static void Fail(string message, string logReason)
        {
            state = BossRushState.Failed;
            sceneReadySince = -1f;
            bossDeadSince = -1f;
            StatusMessage = message;
            SingleLog.Log.LogWarning("[BOSSRUSH] failed reason=" + logReason
                + " index=" + currentIndex + " elapsed=" + elapsed.ToString("0.0"));
        }
    }
}
