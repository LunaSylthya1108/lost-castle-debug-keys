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

    internal static class MaxStatTool
    {
        private static readonly Equipment.EquipAttributeType[] AllTypes =
        {
            Equipment.EquipAttributeType.ATTACK,
            Equipment.EquipAttributeType.DEFENCE,
            Equipment.EquipAttributeType.HP,
            Equipment.EquipAttributeType.CRITICAL,
            Equipment.EquipAttributeType.ReductionOfCD,
            Equipment.EquipAttributeType.Speed,
            Equipment.EquipAttributeType.AnimSpeed
        };

        internal sealed class Best
        {
            internal int Value;
            internal string Owner = "";
        }

        internal static void Run(BepInEx.Logging.ManualLogSource log, List<string> weapons, List<string> armors,
            string[] targetWeapons, string targetArmor, string challenger = null)
        {
            try
            {
                bool firstScan = false;
                if (cachedWeaponBest == null || cachedArmorBest == null)
                {
                    cachedWeaponBest = new Dictionary<Equipment.EquipAttributeType, Best>();
                    cachedArmorBest = new Dictionary<Equipment.EquipAttributeType, Best>();
                    firstScan = true;
                    int weaponLoaded = 0;
                    int weaponFailed = 0;
                    int armorLoaded = 0;
                    int armorFailed = 0;
                    Collect(weapons, cachedWeaponBest, ref weaponLoaded, ref weaponFailed);
                    Collect(armors, cachedArmorBest, ref armorLoaded, ref armorFailed);
                    log.LogInfo("[MAX] scanned weapon=" + weaponLoaded + " (fail " + weaponFailed
                        + ") armor=" + armorLoaded + " (fail " + armorFailed + ")");
                    Dump(log, "weapon", cachedWeaponBest);
                    Dump(log, "armor", cachedArmorBest);
                }
                if (targetWeapons != null)
                {
                    log.LogInfo("[MAX] game language: " + GameSettingMgr.singleton.language);
                    for (int i = 0; i < weapons.Count; i++)
                    {
                        string name = weapons[i];
                        if (name.IndexOf("Justice", System.StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf("Holy", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            log.LogInfo("[MAX] pool weapon: " + name);
                        }
                    }
                    for (int i = 0; i < armors.Count; i++)
                    {
                        if (armors[i].IndexOf("Dragon", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            log.LogInfo("[MAX] pool armor: " + armors[i]);
                        }
                    }
                    for (int i = 0; i < targetWeapons.Length; i++)
                    {
                        int bonus = 0;
                        if (targetWeapons[i] == "Sword Of Justice")
                        {
                            bonus = 20;
                        }
                        else if (challenger != null && targetWeapons[i] == challenger)
                        {
                            bonus = 78;
                        }
                        Apply(log, targetWeapons[i], cachedWeaponBest, firstScan, bonus);
                    }
                }
                Apply(log, targetArmor, cachedArmorBest, firstScan, 0);
            }
            catch (Exception ex)
            {
                log.LogError("[MAX] failed: " + ex);
            }
        }

        private static readonly List<Equipment> keepAlive = new List<Equipment>();

        internal static Dictionary<Equipment.EquipAttributeType, Best> cachedWeaponBest;
        internal static Dictionary<Equipment.EquipAttributeType, Best> cachedArmorBest;

        // P0-3: 清静态状态, 换关时调用
        internal static void ResetCache()
        {
            keepAlive.Clear();
            cachedWeaponBest = null;
            cachedArmorBest = null;
        }

        private static void Collect(List<string> names,
            Dictionary<Equipment.EquipAttributeType, Best> best, ref int loaded, ref int failed)
        {
            if (names == null)
            {
                return;
            }
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }
                Equipment equip = LoadEquipment(name);
                if (equip == null)
                {
                    failed++;
                    continue;
                }
                loaded++;
                Dictionary<Equipment.EquipAttributeType, int> sums = SumByType(equip);
                foreach (KeyValuePair<Equipment.EquipAttributeType, int> pair in sums)
                {
                    Best entry;
                    if (!best.TryGetValue(pair.Key, out entry))
                    {
                        entry = new Best();
                        best[pair.Key] = entry;
                    }
                    if (entry.Owner.Length == 0 || pair.Value > entry.Value)
                    {
                        entry.Value = pair.Value;
                        entry.Owner = name;
                    }
                }
            }
        }

        private static Equipment LoadEquipment(string name)
        {
            try
            {
                GameObject prefab = Resources.Load<GameObject>(name);
                return prefab == null ? null : prefab.GetComponent<Equipment>();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Dictionary<Equipment.EquipAttributeType, int> SumByType(Equipment equip)
        {
            Dictionary<Equipment.EquipAttributeType, int> sums =
                new Dictionary<Equipment.EquipAttributeType, int>();
            AddAttributes(sums, equip.basicAttributes);
            AddAttributes(sums, equip.weaponAdditionAttributes);
            return sums;
        }

        private static void AddAttributes(Dictionary<Equipment.EquipAttributeType, int> sums,
            List<Equipment.EquipAttribute> list)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Equipment.EquipAttribute attr = list[i];
                if (attr == null)
                {
                    continue;
                }
                int current;
                sums.TryGetValue(attr.type, out current);
                sums[attr.type] = current + attr.value;
            }
        }

        private static void Dump(BepInEx.Logging.ManualLogSource log, string tag,
            Dictionary<Equipment.EquipAttributeType, Best> best)
        {
            string text = "[MAX] " + tag + ":";
            for (int i = 0; i < AllTypes.Length; i++)
            {
                Best entry;
                if (best.TryGetValue(AllTypes[i], out entry))
                {
                    text += " " + AllTypes[i] + "=" + entry.Value + "(" + entry.Owner + ")";
                }
                else
                {
                    text += " " + AllTypes[i] + "=none";
                }
            }
            log.LogInfo(text);
        }

        // P0-1: Apply 不再修改 Resources.Load 的 prefab, 只做读 + debug 确认
        // WriteMax/WriteJustice 仅在 InstantiateItem 生成的实例上被调用 (见 DebugPlugin.InstantiateItem)
        private static void Apply(BepInEx.Logging.ManualLogSource log, string targetName,
            Dictionary<Equipment.EquipAttributeType, Best> best, bool verbose, int attackBonus)
        {
            if (string.IsNullOrEmpty(targetName))
            {
                return;
            }
            // 仅用于 debug 确认, 不做任何写操作
            Equipment equip = LoadEquipment(targetName);
            if (equip == null)
            {
                log.LogWarning("[MAX] target not found: " + targetName);
                return;
            }
            if (verbose)
            {
                // 打印 prefab 原始属性 (仅读数)
                List<Equipment.EquipAttribute> raw = equip.basicAttributes;
                string desc = "[MAX] prefab raw " + targetName + " ->";
                if (raw != null)
                {
                    for (int i = 0; i < raw.Count; i++)
                    {
                        desc += " " + raw[i].type + "=" + raw[i].value;
                    }
                }
                log.LogInfo(desc);

                // 展示计算后的 best (实际注入值)
                if (targetName == "Sword Of Justice" || targetName == "God Sword" || targetName == "Holy Sword")
                {
                    log.LogInfo("[MAX] will inject Justice preset to instance of " + targetName);
                }
                else if (best != null)
                {
                    string plan = "[MAX] will inject best attrs to " + targetName + " ->";
                    for (int i = 0; i < AllTypes.Length; i++)
                    {
                        Best entry;
                        if (best.TryGetValue(AllTypes[i], out entry) && entry.Value > 0)
                        {
                            int v = entry.Value;
                            if (AllTypes[i] == Equipment.EquipAttributeType.ATTACK && attackBonus != 0)
                            {
                                v += attackBonus;
                            }
                            plan += " " + AllTypes[i] + "=" + v + "(from " + entry.Owner + ")";
                        }
                    }
                    log.LogInfo(plan);
                }
            }
        }

        internal static void WriteJustice(BepInEx.Logging.ManualLogSource log, Equipment equip)
        {
            if (equip == null)
            {
                return;
            }
            if (!keepAlive.Contains(equip))
            {
                keepAlive.Add(equip);
            }
            List<Equipment.EquipAttribute> list = new List<Equipment.EquipAttribute>();
            AddAttr(list, Equipment.EquipAttributeType.ATTACK, 150);
            AddAttr(list, Equipment.EquipAttributeType.DEFENCE, 80);
            AddAttr(list, Equipment.EquipAttributeType.CRITICAL, 90);
            AddAttr(list, Equipment.EquipAttributeType.ReductionOfCD, 60);
            AddAttr(list, Equipment.EquipAttributeType.Speed, 20);
            equip.basicAttributes = list;
            RewriteIntro(log, equip, list);
        }

        private static void AddAttr(List<Equipment.EquipAttribute> list,
            Equipment.EquipAttributeType type, int value)
        {
            Equipment.EquipAttribute attr = new Equipment.EquipAttribute();
            attr.type = type;
            attr.value = value;
            list.Add(attr);
        }

        internal static List<Equipment.EquipAttribute> WriteMax(BepInEx.Logging.ManualLogSource log,
            Equipment equip, Dictionary<Equipment.EquipAttributeType, Best> best, int attackBonus)
        {
            if (equip == null || best == null)
            {
                return null;
            }
            if (!keepAlive.Contains(equip))
            {
                keepAlive.Add(equip);
            }
            List<Equipment.EquipAttribute> list = new List<Equipment.EquipAttribute>();
            for (int i = 0; i < AllTypes.Length; i++)
            {
                Best entry;
                if (!best.TryGetValue(AllTypes[i], out entry) || entry.Value <= 0)
                {
                    continue;
                }
                Equipment.EquipAttribute attr = new Equipment.EquipAttribute();
                attr.type = AllTypes[i];
                attr.value = entry.Value;
                if (attr.type == Equipment.EquipAttributeType.ATTACK && attackBonus != 0)
                {
                    attr.value += attackBonus;
                }
                list.Add(attr);
            }
            equip.basicAttributes = list;
            RewriteIntro(log, equip, list);
            return list;
        }

        private static void RewriteIntro(BepInEx.Logging.ManualLogSource log, Equipment equip,
            List<Equipment.EquipAttribute> list)
        {
            if (equip.intro == null)
            {
                return;
            }
            RewriteOne(log, equip, GameLanguage.SimplifiedChinese, list, true);
            RewriteOne(log, equip, GameLanguage.Traditional_Chinese, list, true);
            RewriteOne(log, equip, GameLanguage.English, list, false);
            RewriteOne(log, equip, GameLanguage.None, list, false);
        }

        private static void RewriteOne(BepInEx.Logging.ManualLogSource log, Equipment equip,
            GameLanguage language, List<Equipment.EquipAttribute> list, bool cn)
        {
            string old;
            equip.intro.TryGetValue(language, out old);
            if (string.IsNullOrEmpty(old))
            {
                log.LogInfo("[MAX] intro missing " + language + " for " + equip.itemName);
                return;
            }
            string text = ReplaceAttributes(old, list, cn);
            SetIntro(equip, language, text);
            // P0-2: 不再调 SyncInfo, 避免污染全局 EquipmentInfo.intro
            log.LogInfo("[MAX] intro " + equip.itemName + " " + language + " -> " + text);
        }

        private static string ReplaceAttributes(string text, List<Equipment.EquipAttribute> list, bool cn)
        {
            string result = text;
            string missing = "";
            for (int i = 0; i < list.Count; i++)
            {
                Equipment.EquipAttribute attr = list[i];
                string value = AttrValue(attr);
                System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex(
                    "(" + AttrPattern(attr.type, cn) + ")\\s*[:：]?\\s*[+\\-]?\\s*\\d+%?");
                if (regex.IsMatch(result))
                {
                    result = regex.Replace(result, m => m.Groups[1].Value + value, 1);
                }
                else
                {
                    missing += AttrName(attr.type, cn) + value + "  ";
                }
            }
            if (missing.Length > 0)
            {
                int skill = result.LastIndexOf("SKILL", System.StringComparison.Ordinal);
                if (skill < 0)
                {
                    skill = result.LastIndexOf("技能", System.StringComparison.Ordinal);
                }
                if (skill < 0)
                {
                    skill = result.LastIndexOf("HABILIDAD", System.StringComparison.Ordinal);
                }
                if (skill >= 0)
                {
                    result = result.Insert(skill, missing);
                }
                else
                {
                    int line = result.IndexOf("\\n", System.StringComparison.Ordinal);
                    if (line >= 0)
                    {
                        result = result.Substring(0, line).TrimEnd() + "  " + missing.TrimEnd()
                            + result.Substring(line);
                    }
                    else
                    {
                        result = result.TrimEnd() + "  " + missing.TrimEnd();
                    }
                }
            }
            return result;
        }

        private static string AttrPattern(Equipment.EquipAttributeType type, bool cn)
        {
            switch (type)
            {
                case Equipment.EquipAttributeType.ATTACK:
                    return cn ? "攻击速度|攻击力|攻击" : "Attack Speed|ATK";
                case Equipment.EquipAttributeType.DEFENCE:
                    return cn ? "防御力|防御" : "DEF";
                case Equipment.EquipAttributeType.HP:
                    return cn ? "生命值|生命" : "HP";
                case Equipment.EquipAttributeType.CRITICAL:
                    return cn ? "暴击率|暴击" : "CRIT";
                case Equipment.EquipAttributeType.ReductionOfCD:
                    return cn ? "冷却缩减|冷却" : "CD";
                case Equipment.EquipAttributeType.Speed:
                    return cn ? "移动速度|移速" : "SPD";
                default:
                    return cn ? "攻击速度|攻速" : "ASP";
            }
        }

        private static string AttrValue(Equipment.EquipAttribute attr)
        {
            if (attr.type == Equipment.EquipAttributeType.ReductionOfCD)
            {
                return (attr.value > 0 ? "-" : "+") + System.Math.Abs(attr.value) + "%";
            }
            if (attr.type == Equipment.EquipAttributeType.CRITICAL)
            {
                return (attr.value > 0 ? "+" : "") + attr.value + "%";
            }
            return (attr.value > 0 ? "+" : "") + attr.value;
        }

        // P0-2: SyncInfo/SyncList 已删除. 实例级 intro 由 SetIntro 写入 equip.intro (实例字段)

        private static void SetIntro(Equipment equip, GameLanguage language, string text)
        {
            try
            {
                equip.intro[language] = text;
            }
            catch (Exception)
            {
            }
        }

        private static string BodyText(List<Equipment.EquipAttribute> list, bool cn)
        {
            string text = "";
            for (int i = 0; i < list.Count; i++)
            {
                Equipment.EquipAttribute attr = list[i];
                string value;
                if (attr.type == Equipment.EquipAttributeType.ReductionOfCD)
                {
                    value = (attr.value > 0 ? "-" : "+") + System.Math.Abs(attr.value) + "%";
                }
                else if (attr.type == Equipment.EquipAttributeType.CRITICAL)
                {
                    value = (attr.value > 0 ? "+" : "") + attr.value + "%";
                }
                else
                {
                    value = (attr.value > 0 ? "+" : "") + attr.value;
                }
                text += AttrName(attr.type, cn) + value + "  ";
            }
            return text.TrimEnd() + "  ";
        }

        private static string AttrName(Equipment.EquipAttributeType type, bool cn)
        {
            switch (type)
            {
                case Equipment.EquipAttributeType.ATTACK:
                    return cn ? "攻击" : "ATK";
                case Equipment.EquipAttributeType.DEFENCE:
                    return cn ? "防御" : "DEF";
                case Equipment.EquipAttributeType.HP:
                    return cn ? "生命" : "HP";
                case Equipment.EquipAttributeType.CRITICAL:
                    return cn ? "暴击" : "CRIT";
                case Equipment.EquipAttributeType.ReductionOfCD:
                    return cn ? "冷却" : "CD";
                case Equipment.EquipAttributeType.Speed:
                    return cn ? "移速" : "SPD";
                default:
                    return cn ? "攻速" : "ASP";
            }
        }

        private static string ExtractSkill(string old)
        {
            if (string.IsNullOrEmpty(old))
            {
                return "";
            }
            int start = old.LastIndexOf("SKILL", System.StringComparison.Ordinal);
            if (start < 0)
            {
                start = old.LastIndexOf("技能", System.StringComparison.Ordinal);
            }
            if (start < 0)
            {
                return "";
            }
            int end = old.IndexOf('.', start);
            if (end < 0)
            {
                end = System.Math.Min(old.Length - 1, start + 60);
            }
            return old.Substring(start, System.Math.Min(end - start + 1, old.Length - start));
        }
    }

}
