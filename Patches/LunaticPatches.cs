using System;
using HarmonyLib;
using Teran;

namespace LostCastleDebug
{
    /// <summary>炼狱模式：怪物初始化属性时强化 HP 与速度。</summary>
    [HarmonyPatch(typeof(Monster), "initPropertiesInspector")]
    internal static class LunaticMonsterStatsPatch
    {
        private static void Postfix(Monster __instance)
        {
            LunaticMode.ScaleMonster(__instance);
        }
    }

    /// <summary>炼狱模式：受击时按阵营缩放伤害。</summary>
    [HarmonyPatch(typeof(Creature), "BeAttacked", new Type[] { typeof(AttackInfo), typeof(float), typeof(bool) })]
    internal static class LunaticDamagePatch
    {
        private static void Prefix(Creature __instance, AttackInfo __0)
        {
            LunaticMode.ScaleDamage(__instance, __0);
        }
    }

    /// <summary>自爆合约：怪物死亡时对周围英雄造成范围伤害。</summary>
    [HarmonyPatch(typeof(Monster), "die")]
    internal static class LunaticMonsterDiePatch
    {
        private static void Postfix(Monster __instance)
        {
            LunaticMode.OnMonsterDied(__instance);
        }
    }

    /// <summary>炼狱保底：原生清房结算后发放黄金宝箱与随机被动。</summary>
    [HarmonyPatch(typeof(GameStage), "MasterConfirmStageClear")]
    internal static class LunaticRoomRewardPatch
    {
        private static void Postfix(GameStage __instance)
        {
            LunaticMode.OnRoomClear(__instance);
        }
    }

    /// <summary>资源枯竭合约：按概率抑制敌人金币掉落。</summary>
    [HarmonyPatch(typeof(CoinDropSys), "EnemyKilled")]
    internal static class LunaticCoinDropPatch
    {
        private static bool Prefix(ref Coin __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = null;
                return false;
            }
            return true;
        }
    }

    /// <summary>资源枯竭合约：按概率抑制破坏物金币掉落。</summary>
    [HarmonyPatch(typeof(CoinDropSys), "EntityBreak")]
    internal static class LunaticCoinBreakPatch
    {
        private static bool Prefix(ref Coin __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = null;
                return false;
            }
            return true;
        }
    }

    /// <summary>资源枯竭合约：按概率抑制装备掉落。</summary>
    [HarmonyPatch(typeof(EquipmentDropSys), "isDropEquip")]
    internal static class LunaticEquipDropPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (LunaticMode.ShouldSuppressDrop())
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>技力迟滞合约：降低玩家当前武器技能的充能速度。</summary>
    [HarmonyPatch(typeof(ActionInfo), "UpdateCoolingTime")]
    internal static class LunaticWeaponCooldownPatch
    {
        private static void Prefix(ActionInfo __instance, ref float __0)
        {
            if (!LunaticMode.Enabled || LunaticMode.CooldownLevel <= 0)
            {
                return;
            }
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null)
            {
                return;
            }
            for (int i = 0; i < dd.heros.Count; i++)
            {
                HeroBase hero = dd.heros[i];
                if (hero != null && hero.Skill == __instance)
                {
                    __0 /= LunaticMode.FinalWeaponCooldownMult;
                    return;
                }
            }
        }
    }

    /// <summary>医疗管制合约：按比例降低正向生命恢复。</summary>
    [HarmonyPatch(typeof(Hero), "RecoverHp")]
    internal static class LunaticMedicalPatch
    {
        private static void Prefix(ref int hp)
        {
            if (hp > 0 && LunaticMode.Enabled && LunaticMode.MedicalLevel > 0)
            {
                hp = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(hp * LunaticMode.FinalHealingMult));
            }
        }
    }
}
