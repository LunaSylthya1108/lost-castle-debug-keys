using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>炼狱模式：怪物初始化属性时强化 HP 与速度。</summary>
    [HarmonyPatch(typeof(Monster), "initPropertiesInspector")]
    internal static class LunaticMonsterStatsPatch
    {
        private static void Postfix(Monster __instance)
        {
            LunaticMode.ScaleMonster(__instance);
            Overlord.ApplyMonsterStats(__instance);
            Necromancer.InspectMonster(__instance);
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

    /// <summary>实际死亡入口：钢甲首次死亡时原地补生，原个体与补生体的死亡均走原生结算。</summary>
    [HarmonyPatch(typeof(Monster), "die")]
    internal static class LunaticMonsterDiePatch
    {
        private static void Prefix(Monster __instance)
        {
            LunaticMode.RespawnSteelArmor(__instance);
        }

        private static void Postfix(Monster __instance)
        {
            if (!__instance.IsAlive)
            {
                LunaticMode.OnMonsterDied(__instance);
            }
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

    /// <summary>炼狱模式：原生堆叠上限为 9 的道具全部放宽到 99。</summary>
    [HarmonyPatch(typeof(BagSystem), "IsItemFull")]
    internal static class LunaticBagStackPatch
    {
        private static bool Prefix(BagSystem __instance, Item item, int delta_num, ref bool __result)
        {
            if (!LunaticMode.Enabled || __instance == null || item == null
                || !__instance.isHasItemInBagByName(item.itemName)
                || !__instance.item_stack.ContainsKey(item.itemName))
            {
                return true;
            }
            int count = __instance.item_stack[item.itemName];
            __result = count + delta_num > LunaticMode.NativeStackLimit();
            return false;
        }
    }

    /// <summary>改写原生 PickupItem 内写死的堆叠判定：道具上限随炼狱模式，四色宝石固定 999。</summary>
    [HarmonyPatch(typeof(BagSystem), "PickupItem")]
    internal static class LunaticBagPickupStackPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            MethodInfo limit = AccessTools.Method(typeof(LunaticMode), nameof(LunaticMode.NativeStackLimit));
            int patched = 0;
            int gems = 0;
            for (int i = 0; i < list.Count - 1; i++)
            {
                CodeInstruction ci = list[i];
                if (ci.opcode != OpCodes.Ldc_I4_S)
                {
                    continue;
                }
                int value = Convert.ToInt32(ci.operand);
                OpCode next = list[i + 1].opcode;
                if (value == 10 && (next == OpCodes.Bge || next == OpCodes.Bge_S))
                {
                    // 四色宝石走 common_stack，原生上限为 10。
                    ci.opcode = OpCodes.Ldc_I4;
                    ci.operand = DebugPlugin.GemStackLimit;
                    gems++;
                    continue;
                }
                if (value != 9)
                {
                    continue;
                }
                bool isStore = next == OpCodes.Stloc || next == OpCodes.Stloc_S
                    || next == OpCodes.Stloc_0 || next == OpCodes.Stloc_1
                    || next == OpCodes.Stloc_2 || next == OpCodes.Stloc_3;
                bool isCompare = next == OpCodes.Blt || next == OpCodes.Blt_S;
                if (!isStore && !isCompare)
                {
                    continue;
                }
                ci.opcode = OpCodes.Call;
                ci.operand = limit;
                patched++;
            }
            SingleLog.Log.LogInfo("[LUNATIC] pickup stack limit patched sites=" + patched + " gems=" + gems);
            return list;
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

    /// <summary>上位替代：覆盖场景预置怪的各派生 AI 启动入口，替换成功时跳过旧怪完整 Start。</summary>
    [HarmonyPatch]
    internal static class LunaticSceneUpperReplacementPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            List<MethodBase> methods = new List<MethodBase>();
            Type baseType = typeof(MonsterAI);
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!assembly.GetName().Name.Contains("Assembly-CSharp")) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                for (int i = 0; i < types.Length; i++)
                {
                    Type type = types[i];
                    if (type == null || !baseType.IsAssignableFrom(type)) continue;
                    BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    MethodInfo method = type.GetMethod("Start", flags, null, Type.EmptyTypes, null);
                    if (method != null && !method.IsAbstract) methods.Add(method);
                }
            }
            return methods;
        }

        private static bool Prefix(MonsterAI __instance, MethodBase __originalMethod)
        {
            if (__instance == null)
            {
                return true;
            }
            Type outerType = __instance.GetType();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            while (outerType != null && typeof(MonsterAI).IsAssignableFrom(outerType))
            {
                if (outerType.GetMethod("Start", flags, null, Type.EmptyTypes, null) != null)
                {
                    break;
                }
                outerType = outerType.BaseType;
            }
            if (outerType == null || __originalMethod.DeclaringType != outerType)
            {
                return true;
            }
            return !LunaticMode.TryReplaceSceneMonster(__instance);
        }
    }



    /// <summary>解除原生 MoveSpeed 对怪物的 1.4 倍封顶，让玩家实际移动速度吃到完整倍率。</summary>
    [HarmonyPatch(typeof(Creature), "get_MoveSpeed")]
    internal static class LunaticMonsterMoveSpeedCapPatch
    {
        private static void Postfix(Creature __instance, ref float __result)
        {
            if (!LunaticMode.Enabled || !(__instance is Monster) || __instance.moveSpeed_factor <= 1.4f)
            {
                return;
            }
            __result = __result / 1.4f * __instance.moveSpeed_factor;
        }
    }

    /// <summary>攻击后的 beginRest 是真实逻辑后摇，必须与冷却和动画一起缩短。</summary>
    [HarmonyPatch(typeof(MonsterAI), "beginRest")]
    internal static class LunaticMonsterRestPatch
    {
        private static void Prefix(MonsterAI __instance, ref float __0)
        {
            if (LunaticMode.Enabled)
            {
                __0 *= LunaticMode.ActionIntervalMult(__instance);
            }
        }
    }

    /// <summary>上位替代：在原生网络实例化前替换 prefab，保留下位生成位置与场景登记流程。</summary>
    [HarmonyPatch(typeof(PunGameLobbyCtrl), "InstantiateMasterObject")]
    internal static class LunaticUpperReplacementPatch
    {
        private static void Prefix(ref string prefabName, ref object[] data, out string __state)
        {
            __state = null;
            if (!Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return;
            }
            string target;
            if (!LunaticMode.TryGetUpperReplacement(prefabName, out target))
            {
                return;
            }
            __state = prefabName;
            if (prefabName == "zombie_boar" && target == "skull_boarRider")
            {
                data = LunaticMode.AddBoarReplacementMarker(data);
            }
            prefabName = target;
        }

        private static void Postfix(string prefabName, string __state, GameObject __result)
        {
            if (__state != null && __result != null)
            {
                SingleLog.Log.LogInfo("[LUNATIC] upper replacement " + __state + " -> " + prefabName
                    + " level=" + LunaticMode.EvolutionLevel);
            }
        }
    }



    /// <summary>钢甲专属动作速度在原生 AI 初始化完成后叠加。</summary>
    [HarmonyPatch(typeof(MonsterAI), "Start")]
    internal static class LunaticAggressionPatch
    {
        private static void Postfix(MonsterAI __instance)
        {
            LunaticMode.OnUpperReplacementSpawn(__instance);
            if (LunaticMode.Enabled && LunaticMode.SteelAttackSpeedLevel > 0
                && LunaticMode.IsDemonArmor(__instance))
            {
                __instance.StartCoroutine(LunaticMode.ApplyAggressionNextFrame(__instance));
            }
            if (LunaticMode.Enabled && LunaticMode.NightmareVariantLevel > 0)
            {
                // 等派生 AI 的 Start 也结束后再判断 isCanSoulErosive；与原生入口通过实例 ID 去重。
                __instance.StartCoroutine(LunaticMode.ForceNightmareVariant(__instance));
            }
        }
    }

    /// <summary>斗争本能：普通敌人与 Boss 的所有攻击类真实计时统一额外推进。</summary>
    [HarmonyPatch]
    internal static class LunaticEnemyAttackTimerPatch
    {
        private static readonly Dictionary<Type, FieldInfo[]> timerFields = new Dictionary<Type, FieldInfo[]>();
        private static readonly HashSet<int> boostedThisFrame = new HashSet<int>();
        private static readonly HashSet<Type> loggedTypes = new HashSet<Type>();
        private static int boostFrame = -1;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] types = typeof(MonsterAI).Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (!typeof(MonsterAI).IsAssignableFrom(type) && !typeof(BossAI).IsAssignableFrom(type))
                {
                    continue;
                }
                MethodInfo method = type.GetMethod("Update",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                    null, Type.EmptyTypes, null);
                if (method != null && !method.IsAbstract)
                {
                    yield return method;
                }
            }
        }

        private static void Postfix(object __instance)
        {
            Component component = __instance as Component;
            if (component == null || !LunaticMode.Enabled || !Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                return;
            }
            float boost = 1f / LunaticMode.ActionIntervalMult(component) - 1f;
            if (boost <= 0f)
            {
                return;
            }
            if (boostFrame != Time.frameCount)
            {
                boostFrame = Time.frameCount;
                boostedThisFrame.Clear();
            }
            if (!boostedThisFrame.Add(component.GetInstanceID()))
            {
                return;
            }
            Type type = component.GetType();
            FieldInfo[] fields = GetTimerFields(type);
            float delta = Time.deltaTime * boost;
            for (int i = 0; i < fields.Length; i++)
            {
                float value = (float)fields[i].GetValue(component);
                if (value > 0f)
                {
                    fields[i].SetValue(component, value - delta);
                }
            }
            if (fields.Length > 0 && loggedTypes.Add(type))
            {
                SingleLog.Log.LogInfo("[LUNATIC] aggression timers " + type.Name
                    + " fields=" + fields.Length + " tick=x" + (1f + boost).ToString("F2"));
            }
        }

        private static FieldInfo[] GetTimerFields(Type type)
        {
            FieldInfo[] cached;
            if (timerFields.TryGetValue(type, out cached))
            {
                return cached;
            }
            List<FieldInfo> fields = new List<FieldInfo>();
            Type current = type;
            while (current != null)
            {
                FieldInfo[] declared = current.GetFields(BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < declared.Length; i++)
                {
                    FieldInfo field = declared[i];
                    if (field.FieldType == typeof(float) && !field.IsInitOnly && IsAttackTimer(field.Name))
                    {
                        fields.Add(field);
                    }
                }
                if (current == typeof(MonsterAI) || current == typeof(BossAI))
                {
                    break;
                }
                current = current.BaseType;
            }
            cached = fields.ToArray();
            timerFields[type] = cached;
            return cached;
        }

        private static bool IsAttackTimer(string fieldName)
        {
            string name = fieldName.ToLowerInvariant();
            if (!name.EndsWith("timer", StringComparison.Ordinal)
                || name.Contains("target") || name.Contains("move") || name.Contains("rest")
                || name.Contains("hard") || name.Contains("stun") || name.Contains("born")
                || name.Contains("die") || name.Contains("phase") || name.Contains("invincible"))
            {
                return false;
            }
            return name.Contains("attack") || name.Contains("atk") || name.Contains("skill")
                || name.Contains("cast") || name.Contains("reaphook") || name.Contains("shoot")
                || name.Contains("throw") || name.Contains("fire");
        }
    }

    /// <summary>噩梦侵蚀：保留原生变体外观、属性与额外招式，强制通过变体判定。</summary>
    [HarmonyPatch(typeof(MonsterAI), "DelayWaitSyncSeed")]
    internal static class LunaticNightmareVariantPatch
    {
        private static bool Prefix(MonsterAI __instance, ref IEnumerator __result)
        {
            if (!LunaticMode.Enabled || LunaticMode.NightmareVariantLevel <= 0
                || !__instance.isCanSoulErosive)
            {
                return true;
            }
            __result = LunaticMode.ForceNightmareVariant(__instance);
            return false;
        }
    }

    /// <summary>Boss 攻击决策中的目标距离按合约倍率折算，从而允许更远施法。</summary>
    [HarmonyPatch]
    internal static class LunaticBossSkillRangePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] types = typeof(BossAI).Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (type == typeof(BossAI) || !typeof(BossAI).IsAssignableFrom(type))
                {
                    continue;
                }
                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int j = 0; j < methods.Length; j++)
                {
                    MethodInfo method = methods[j];
                    if (!method.ContainsGenericParameters && method.GetMethodBody() != null
                        && IsRangeDecisionMethod(method.Name))
                    {
                        yield return method;
                    }
                }
            }
        }

        private static bool IsRangeDecisionMethod(string name)
        {
            if (name == "Update" || name == "ChoiceAttackMode" || name == "UpdateNearbyExplosion"
                || name.StartsWith("UpdateCast", StringComparison.Ordinal))
            {
                return true;
            }
            return name.StartsWith("Attack", StringComparison.Ordinal)
                && name.IndexOf("Move", StringComparison.OrdinalIgnoreCase) < 0
                && name.IndexOf("End", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            MethodInfo scale = AccessTools.Method(typeof(LunaticMode), nameof(LunaticMode.ScaleBossRangeValue));
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                {
                    continue;
                }
                MethodBase called = instruction.operand as MethodBase;
                if (called == null)
                {
                    continue;
                }
                bool distance = called.DeclaringType == typeof(MyMath)
                    && (called.Name == "Distance" || called.Name == "DistanceYHalf");
                bool abs = __originalMethod.Name != "Update" && called.DeclaringType == typeof(Mathf)
                    && called.Name == "Abs" && called is MethodInfo
                    && ((MethodInfo)called).ReturnType == typeof(float);
                if (distance || abs)
                {
                    yield return new CodeInstruction(OpCodes.Call, scale);
                    Type declaring = __originalMethod.DeclaringType;
                    if (declaring == typeof(AI_Boss_DeathSpirit)
                        || declaring == typeof(AI_Boss_DeathSpiritFinal_MainBody))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Call,
                            AccessTools.Method(typeof(Necromancer), nameof(Necromancer.ScalePursuitDistance)));
                    }
                }
            }
        }
    }
}
