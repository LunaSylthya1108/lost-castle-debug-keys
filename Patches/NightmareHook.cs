using HarmonyLib;
using Teran;

namespace LostCastleDebug
{
    /// <summary>噩梦祭坛/NPC 切换难度时，同步开启炼狱模式。</summary>
    [HarmonyPatch(typeof(GameDifficultyMode), "ChangeModeInGame")]
    internal static class NightmareNpcIngamePatch
    {
        private static void Postfix(GameDifficultyMode.DifficultyMode __0)
        {
            if (__0 == GameDifficultyMode.DifficultyMode.Nightmare)
            {
                DebugPlugin.SetLunaticFromNpc(true);
            }
        }
    }

    /// <summary>开局菜单选择噩梦时同样联动。</summary>
    [HarmonyPatch(typeof(GameDifficultyMode), "SetModeBeforeGame")]
    internal static class NightmareNpcBeforeGamePatch
    {
        private static void Postfix(GameDifficultyMode.DifficultyMode __0)
        {
            if (__0 == GameDifficultyMode.DifficultyMode.Nightmare)
            {
                DebugPlugin.SetLunaticFromNpc(true);
            }
        }
    }

    /// <summary>断粮合约：禁止使用补给品。</summary>
    [HarmonyPatch(typeof(Supply), "UseItem")]
    internal static class NoSupplyUsePatch
    {
        private static bool Prefix()
        {
            return !LunaticMode.NoSupplyUse;
        }
    }
}
