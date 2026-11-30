using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleBossFix
{
    [BepInPlugin("local.lostcastle.bossfix", "Lost Castle Boss Fix", "1.0.0")]
    public class BossFixPlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Harmony.CreateAndPatchAll(typeof(BossFixPlugin).Assembly, "local.lostcastle.bossfix");
            Logger.LogInfo("Lost Castle Boss Fix 1.0.0 loaded");
        }
    }

    internal static class MonsterDieTracePatch
    {
        private static readonly BepInEx.Logging.ManualLogSource Trace =
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace");

        private static void Postfix(Monster __instance)
        {
            Trace.LogInfo("[TRACE] MonsterDie " + __instance.name + " boss=" + __instance.m_isBoss
                + " dead=" + __instance.isHadDead);
        }
    }

    [HarmonyPatch(typeof(Monster), "die")]
    internal static class MonsterDieTrace2Patch
    {
        private static void Postfix(Monster __instance)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] die " + __instance.name
                + " boss=" + __instance.m_isBoss + " dead=" + __instance.isHadDead);
        }
    }

    [HarmonyPatch(typeof(BossAI), "BossDie")]
    internal static class BossDieTracePatch
    {
        private static void Postfix(BossAI __instance)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] BossDie "
                + __instance.gameObject.name + " ai=" + __instance.GetType().Name);
        }
    }

    [HarmonyPatch(typeof(BossKilledSub), "BossKilled")]
    internal static class BossKilledTracePatch
    {
        private static void Postfix(Monster m)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] BossKilled notified: "
                + (m == null ? "null" : m.name));
        }
    }

    [HarmonyPatch(typeof(BossStageCtrl), "Update")]
    internal static class BossStageTracePatch
    {
        private static readonly BepInEx.Logging.ManualLogSource Trace =
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace");
        private static float nextTime;
        private static float allDeadSince = -1f;
        private static int allDeadPhase = 0;
        private static readonly HashSet<string> recoveredBosses = new HashSet<string>();
        private static string chapter4ForcedStage = "";

        private static void ForceChapter4Exit()
        {
            try
            {
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc == null || sc.cur_stage == null)
                {
                    return;
                }
                if (sc.cur_stage.level != StageLevel.level_4 && sc.cur_stage.level != StageLevel.level_hidden)
                {
                    return;
                }
                string sn = sc.cur_stage.name;
                if (sn == chapter4ForcedStage)
                {
                    return;
                }
                if (sc.cur_stage.exit_ways == null || sc.cur_stage.exit_ways.Count == 0)
                {
                    Trace.LogWarning("[FIX] chapter4 no exit way");
                    return;
                }
                StageWay way = sc.cur_stage.exit_ways[0];
                if (way == null)
                {
                    Trace.LogWarning("[FIX] chapter4 exit way null");
                    return;
                }
                chapter4ForcedStage = sn;
                Trace.LogInfo("[FIX] " + sc.cur_stage.level + " force exit, scene=" + way.to_scene_name);
                sc.StageWayActive(way);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] chapter4 force exit failed: " + ex.Message);
            }
        }

        private static void PlayBossDieAnim(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.FieldInfo f = null;
                while (t != null && f == null)
                {
                    f = t.GetField("monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (f == null)
                    {
                        f = t.GetField("_monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    }
                    t = t.BaseType;
                }
                object anim = f == null ? null : f.GetValue(ai);
                if (anim == null)
                {
                    Trace.LogWarning("[FIX] no monsterAnim field on " + ai.GetType().Name);
                    return;
                }
                System.Reflection.MethodInfo die = anim.GetType().GetMethod("die", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
                if (die == null)
                {
                    Trace.LogWarning("[FIX] no die() on " + anim.GetType().Name);
                    return;
                }
                die.Invoke(anim, null);
                Trace.LogInfo("[FIX] played die anim " + ai.GetType().Name);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] play die anim failed: " + ex.Message);
            }
        }

        private static void InvokeBossDieOver(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                System.Reflection.MethodInfo mi = t.GetMethod("EvtDieOver", bf);
                if (mi == null)
                {
                    mi = t.GetMethod("EvilHunterDieOver", bf);
                }
                if (mi != null)
                {
                    mi.Invoke(ai, null);
                    Trace.LogInfo("[FIX] invoked " + mi.Name + " on " + t.Name);
                    return;
                }
                RestoreInputLayer();
                Trace.LogInfo("[FIX] no dieOver method on " + t.Name + ", input restored");
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] invoke dieOver failed: " + ex.Message);
                RestoreInputLayer();
            }
        }

        private static void RestoreInputLayer()
        {
            try
            {
                if (DDSystem.Instance != null && DDSystem.Instance.inputCtrl != null)
                {
                    DDSystem.Instance.inputCtrl.inputLayer = InputController.InputLayer.GAME;
                }
            }
            catch (System.Exception)
            {
            }
        }

        private static void PlaceExitWaysNear(BossAI ai)
        {
            try
            {
                string tn = ai.GetType().Name;
                if (tn != "AI_Boss_EvilHunter_P2" && tn != "AI_Boss_DemonLord_Final" && tn != "AI_Boss_EvilEarl_P3")
                {
                    return;
                }
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc != null && sc.cur_stage != null
                    && (sc.cur_stage.level == StageLevel.level_4 || sc.cur_stage.level == StageLevel.level_hidden))
                {
                    return;
                }
                if (sc == null || sc.cur_stage == null || sc.cur_stage.exit_ways == null)
                {
                    Trace.LogWarning("[FIX] no stage / exit_ways");
                    return;
                }
                int n = sc.cur_stage.exit_ways.Count;
                for (int i = 0; i < n; i++)
                {
                    StageWay way = sc.cur_stage.exit_ways[i];
                    if (way != null)
                    {
                        way.transform.position = new Vector3(18f, 0f, 0f);
                    }
                }
                Trace.LogInfo("[FIX] exit_ways=" + n + " moved near for " + tn);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] place exit failed: " + ex.Message);
            }
        }

        private static void Postfix(BossStageCtrl __instance)
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now < nextTime)
            {
                return;
            }
            nextTime = now + 1f;
            try
            {
                List<Monster> list = HarmonyLib.Traverse.Create(__instance)
                    .Field("boss_list").GetValue<List<Monster>>();
                if (list == null)
                {
                    return;
                }
                string s = "";
                bool allDead = list.Count > 0;
                for (int i = 0; i < list.Count; i++)
                {
                    Monster m = list[i];
                    if (m == null)
                    {
                        s += "[null]";
                        allDead = false;
                        continue;
                    }
                    bool active = m.photonView != null && m.photonView.isActived;
                    if (!active || m.IsAlive)
                    {
                        allDead = false;
                    }
                    s += "[" + m.name + " alive=" + m.IsAlive + " pv=" + active
                        + " had=" + m.isHadDead + "]";
                }
                HarmonyLib.Traverse t = HarmonyLib.Traverse.Create(__instance);
                bool isBossDie = t.Field("isBossDie").GetValue<bool>();
                Trace.LogInfo("[TRACE] bosslist " + s + " isBossDie=" + isBossDie
                    + " gameOver=" + GameSettingMgr.singleton.isGameOver
                    + " sceneOver=" + (DDSystem.Instance != null && DDSystem.Instance.stageCtrl != null
                        && DDSystem.Instance.stageCtrl.isEveryClientsLoadSceneOver));
                if (!allDead)
                {
                    allDeadSince = -1f;
                    return;
                }
                if (allDeadSince < 0f)
                {
                    allDeadSince = now;
                    allDeadPhase++;
                    return;
                }
                float needWait = allDeadPhase <= 1 ? 8f : 6f;
                if (now - allDeadSince > needWait)
                {
                    List<Monster> snapshot = new List<Monster>(list);
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        Monster m = snapshot[i];
                        if (m == null || recoveredBosses.Contains(m.name))
                        {
                            continue;
                        }
                        if (!m.isHadDead)
                        {
                            try
                            {
                                System.Reflection.MethodInfo md = typeof(Monster).GetMethod("MonsterDie",
                                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                if (md == null)
                                {
                                    Trace.LogWarning("[FIX] no MonsterDie method");
                                    continue;
                                }
                                md.Invoke(m, null);
                                recoveredBosses.Add(m.name);
                                Trace.LogInfo("[FIX] forced MonsterDie " + m.name);
                            }
                            catch (System.Exception ex)
                            {
                                Trace.LogWarning("[FIX] force MonsterDie failed " + m.name + ": " + ex);
                            }
                            continue;
                        }
                        BossAI ai = m.GetComponent<BossAI>();
                        if (ai == null)
                        {
                            ai = m.GetComponentInChildren<BossAI>(true);
                        }
                        if (ai == null)
                        {
                            Trace.LogWarning("[FIX] no BossAI on " + m.name);
                            recoveredBosses.Add(m.name);
                            continue;
                        }
                        try
                        {
                            ai.BossDie();
                            recoveredBosses.Add(m.name);
                            Trace.LogInfo("[FIX] replayed BossDie " + m.name);
                        }
                        catch (System.Exception ex)
                        {
                            Trace.LogWarning("[FIX] BossDie failed " + m.name + ": " + ex);
                            recoveredBosses.Add(m.name);
                            PlayBossDieAnim(ai);
                        }
                        PlaceExitWaysNear(ai);
                        InvokeBossDieOver(ai);
                        if (ai.GetType().Name == "AI_Boss_DeathLord_II")
                        {
                            PlayBossDieAnim(ai);
                        }
                    }
                }
                if (now - allDeadSince > 30f)
                {
                    ForceChapter4Exit();
                }
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[TRACE] bosslist error " + ex);
            }
        }
    }
}

