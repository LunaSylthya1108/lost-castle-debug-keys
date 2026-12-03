using System.Collections;
using HarmonyLib;
using Teran;

namespace LostCastleDebug
{
    /// <summary>Rush 中保留原生死亡标记，但跳过金箱、战役存档、解锁与成就结算。</summary>
    [HarmonyPatch(typeof(BossStageCtrl), "bossDie")]
    internal static class BossRushBossDiePatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(BossStageCtrl), "BornChestOnStart")]
    internal static class BossRushBornChestPatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(ProfileMgr), "SaveProfile")]
    internal static class BossRushProfileSavePatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(GameDataMgr), "SaveData")]
    internal static class BossRushGameDataSavePatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(ManualDataMgr), "AddKilledBoss")]
    internal static class BossRushKilledBossPatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(AchievementMgr), "GainAchievement")]
    internal static class BossRushAchievementPatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    [HarmonyPatch(typeof(Monster), "ItemUnLock")]
    internal static class BossRushItemUnlockPatch
    {
        private static bool Prefix()
        {
            return !BossRush.SuppressNativeRewards;
        }
    }

    /// <summary>隐藏关结算不播放清存档并进入统计界面的原生结局。</summary>
    [HarmonyPatch(typeof(AI_Boss_DeathSpiritFinal_Head_Main), "ShowLastStory")]
    internal static class BossRushLastStoryPatch
    {
        private static bool Prefix(ref IEnumerator __result)
        {
            if (!BossRush.SuppressNativeRewards)
            {
                return true;
            }
            __result = EmptyStory();
            return false;
        }

        private static IEnumerator EmptyStory()
        {
            yield break;
        }
    }
}
