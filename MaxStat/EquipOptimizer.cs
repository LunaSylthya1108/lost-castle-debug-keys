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

    internal sealed class EquipOptimizer : MonoBehaviour
    {
        

        private static readonly FieldInfo AppendField = typeof(Equipment).GetField(
            "appendAttributes", BindingFlags.Instance | BindingFlags.NonPublic);

        private Equipment equip;
        private bool applied;
        private static bool loggedPools;

        internal static void Attach(GameObject go)
        {
            if (go == null)
            {
                return;
            }
            EquipOptimizer optimizer = go.AddComponent<EquipOptimizer>();
            optimizer.equip = go.GetComponent<Equipment>();
        }

        internal static void ResetLogged()
        {
            loggedPools = false;
        }

        private void Update()
        {
            if (applied)
            {
                return;
            }
            if (equip == null)
            {
                applied = true;
                return;
            }
            if (!equip.IsInit)
            {
                return;
            }
            applied = true;
            try
            {
                Optimize(equip);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("optimize failed: " + ex);
            }
        }

        private static void Optimize(Equipment equipment)
        {
            if (AppendField == null)
            {
                return;
            }
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.attrsMgr == null)
            {
                return;
            }
            List<Equipment.EquipAttribute> current =
                AppendField.GetValue(equipment) as List<Equipment.EquipAttribute>;
            int want = current == null ? 1 : Mathf.Max(1, current.Count);

            if (!loggedPools)
            {
                loggedPools = true;
                LogPool("rare1", dd.attrsMgr.attribute_rare1);
                LogPool("rare2", dd.attrsMgr.attribute_rare2);
                LogPool("rare3", dd.attrsMgr.attribute_rare3);
            }

            List<Equipment.EquipAttribute> pool = BuildPool(dd.attrsMgr.attribute_rare3);
            MergePool(pool, BuildPool(dd.attrsMgr.attribute_rare2));
            MergePool(pool, BuildPool(dd.attrsMgr.attribute_rare1));
            if (pool.Count == 0)
            {
                SingleLog.Log.LogWarning("no positive rare attribute found for " + equipment.itemName);
                return;
            }

            List<Equipment.EquipAttribute> result = new List<Equipment.EquipAttribute>();
            Equipment.EquipAttribute attack = null;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].type == Equipment.EquipAttributeType.ATTACK
                    && (attack == null || pool[i].value > attack.value))
                {
                    attack = pool[i];
                }
            }
            if (attack != null)
            {
                result.Add(attack.clone());
            }
            for (int i = 0; i < pool.Count && result.Count < want; i++)
            {
                bool duplicated = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (result[j].type == pool[i].type)
                    {
                        duplicated = true;
                        break;
                    }
                }
                if (!duplicated)
                {
                    result.Add(pool[i].clone());
                }
            }
            AppendField.SetValue(equipment, result);

            string desc = "";
            for (int i = 0; i < result.Count; i++)
            {
                desc += " " + result[i].type + "=" + result[i].value;
            }
            SingleLog.Log.LogInfo("append attrs of " + equipment.itemName + " ->" + desc);
        }

        private static List<Equipment.EquipAttribute> BuildPool(Equipment.EquipAttribute[] arr)
        {
            List<Equipment.EquipAttribute> pool = new List<Equipment.EquipAttribute>();
            if (arr == null)
            {
                return pool;
            }
            Dictionary<int, Equipment.EquipAttribute> bestByType = new Dictionary<int, Equipment.EquipAttribute>();
            for (int i = 0; i < arr.Length; i++)
            {
                Equipment.EquipAttribute attr = arr[i];
                if (attr == null || attr.value <= 0)
                {
                    continue;
                }
                int type = (int)attr.type;
                Equipment.EquipAttribute existing;
                if (!bestByType.TryGetValue(type, out existing) || attr.value > existing.value)
                {
                    bestByType[type] = attr;
                }
            }
            pool.AddRange(bestByType.Values);
            pool.Sort((a, b) => b.value.CompareTo(a.value));
            return pool;
        }

        private static void MergePool(List<Equipment.EquipAttribute> target, List<Equipment.EquipAttribute> source)
        {
            for (int i = 0; i < source.Count; i++)
            {
                Equipment.EquipAttribute incoming = source[i];
                bool merged = false;
                for (int j = 0; j < target.Count; j++)
                {
                    if (target[j].type == incoming.type)
                    {
                        if (incoming.value > target[j].value)
                        {
                            target[j] = incoming;
                        }
                        merged = true;
                        break;
                    }
                }
                if (!merged)
                {
                    target.Add(incoming);
                }
            }
            target.Sort((a, b) => b.value.CompareTo(a.value));
        }

        private static void LogPool(string tag, Equipment.EquipAttribute[] arr)
        {
            if (arr == null)
            {
                SingleLog.Log.LogInfo("attr " + tag + ": null");
                return;
            }
            string text = "attr " + tag + ":";
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == null)
                {
                    text += " [null]";
                }
                else
                {
                    text += " " + arr[i].type + "=" + arr[i].value;
                }
            }
            SingleLog.Log.LogInfo(text);
        }
    }

}
