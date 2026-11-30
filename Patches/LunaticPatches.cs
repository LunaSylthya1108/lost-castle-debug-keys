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
}
