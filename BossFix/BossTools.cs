using System;
using System.Collections;
using System.Collections.Generic;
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

    internal static class BossTools
    {
        private static MethodInfo monsterDieMethod;
        private static FieldInfo isHadDeadField;
        private static readonly HashSet<string> settledBosses = new HashSet<string>();

        internal static void ForceBossDeath(BepInEx.Logging.ManualLogSource log)
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.stageCtrl == null || dd.stageCtrl.cur_stage == null || dd.stageCtrl.cur_stage.monster_layer == null)
            {
                return;
            }
            BossAI[] bosses = dd.stageCtrl.cur_stage.monster_layer.GetComponentsInChildren<BossAI>(true);
            for (int i = 0; i < bosses.Length; i++)
            {
                BossAI boss = bosses[i];
                if (boss == null)
                {
                    continue;
                }
                Monster monster = boss.GetComponent<Monster>();
                if (monster != null && !IsHadDead(monster))
                {
                    InvokeMonsterDie(monster);
                    if (log != null)
                    {
                        log.LogInfo("force killed boss: " + monster.name);
                    }
                }
                else if (monster != null && settledBosses.Add(monster.name))
                {
                    BossKilledSub.GetInstance().BossKilled(monster);
                    if (log != null)
                    {
                        log.LogInfo("force settle boss: " + monster.name);
                    }
                }
                else if (monster == null)
                {
                    boss.BossDie();
                    if (log != null)
                    {
                        log.LogInfo("force boss die (no monster): " + boss.name);
                    }
                }
            }
        }

        internal static bool KillAllProperly()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.stageCtrl == null || dd.stageCtrl.cur_stage == null || dd.stageCtrl.cur_stage.monster_layer == null)
            {
                return false;
            }
            Monster[] monsters = dd.stageCtrl.cur_stage.monster_layer.GetComponentsInChildren<Monster>();
            for (int i = 0; i < monsters.Length; i++)
            {
                Monster monster = monsters[i];
                if (monster != null && !IsHadDead(monster))
                {
                    InvokeMonsterDie(monster);
                }
            }
            return true;
        }

        private static bool IsHadDead(Monster monster)
        {
            if (isHadDeadField == null)
            {
                isHadDeadField = typeof(Monster).GetField("isHadDead", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (isHadDeadField == null)
            {
                return false;
            }
            return (bool)isHadDeadField.GetValue(monster);
        }

        private static void InvokeMonsterDie(Monster monster)
        {
            if (monsterDieMethod == null)
            {
                monsterDieMethod = typeof(Monster).GetMethod("MonsterDie", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (monsterDieMethod != null)
            {
                monsterDieMethod.Invoke(monster, null);
            }
        }
    }

}
