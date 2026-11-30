using System;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>
    /// 挑战者大剑（God Sword）附带的狂暴效果。
    /// 复刻游戏内狂暴药水 (GoBallisticPotion) 的实现：
    /// attack_damage_factor *= 伤害倍率, moveSpeed_factor *= (1 + 速度加成),
    /// multiplyAnimSpeedFactor(1 + 速度加成), 并在 hero.tip 上挂一个狂暴光环特效。
    /// </summary>
    internal static class GodSwordBerserk
    {
        private static HeroBase hero;
        private static bool applied;
        private static float appliedDamage = 1f;
        private static float appliedSpeed;
        private static GameObject effectObj;
        private static GameObject effectPrefab;
        private static bool effectResolved;

        internal static bool IsApplied
        {
            get { return applied; }
        }

        internal static void Reset()
        {
            Stop();
            effectPrefab = null;
            effectResolved = false;
        }

        /// <summary>每帧调用；wanted=false 或英雄失效时自动撤销。</summary>
        internal static void Tick(HeroBase h, bool wanted, float damageFactor, float speedAdd)
        {
            if (!wanted || h == null || !h.IsAlive)
            {
                Stop();
                return;
            }
            damageFactor = Mathf.Max(0.01f, damageFactor);
            speedAdd = Mathf.Max(0f, speedAdd);
            if (applied && hero == h
                && Mathf.Approximately(appliedDamage, damageFactor)
                && Mathf.Approximately(appliedSpeed, speedAdd))
            {
                return;
            }
            Stop();
            Apply(h, damageFactor, speedAdd);
        }

        private static void Apply(HeroBase h, float damageFactor, float speedAdd)
        {
            hero = h;
            applied = true;
            appliedDamage = damageFactor;
            appliedSpeed = speedAdd;
            try
            {
                h.attack_damage_factor *= damageFactor;
                h.moveSpeed_factor *= (1f + speedAdd);
                h.multiplyAnimSpeedFactor(1f + speedAdd);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BERSERK] apply failed: " + ex.Message);
            }
            SpawnEffect(h);
            SingleLog.Log.LogInfo("[BERSERK] on dmg=x" + damageFactor + " speed=+" + speedAdd);
        }

        private static void Stop()
        {
            if (!applied)
            {
                return;
            }
            applied = false;
            try
            {
                if (hero != null)
                {
                    hero.attack_damage_factor /= Mathf.Max(0.01f, appliedDamage);
                    hero.moveSpeed_factor /= Mathf.Max(0.01f, 1f + appliedSpeed);
                    hero.multiplyAnimSpeedFactor(1f / Mathf.Max(0.01f, 1f + appliedSpeed));
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BERSERK] revert failed: " + ex.Message);
            }
            if (effectObj != null)
            {
                UnityEngine.Object.Destroy(effectObj);
                effectObj = null;
            }
            hero = null;
            SingleLog.Log.LogInfo("[BERSERK] off");
        }

        private static void SpawnEffect(HeroBase h)
        {
            GameObject prefab = ResolveEffectPrefab();
            if (prefab == null || h.tip == null)
            {
                return;
            }
            try
            {
                effectObj = UnityEngine.Object.Instantiate(prefab);
                effectObj.name = prefab.name;
                effectObj.transform.SetParent(h.tip, false);
                effectObj.transform.localPosition = new Vector3(0f, 0.3f, -0.1f);
                effectObj.transform.localScale = prefab.transform.localScale;
                effectObj.transform.localRotation = prefab.transform.localRotation;
                NeutralizeDamage(effectObj);
                SingleLog.Log.LogInfo("[BERSERK] effect spawned=" + prefab.name);
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BERSERK] effect spawn failed: " + ex.Message);
            }
        }

        /// <summary>优先从 EffectsMgr 的特效池里找狂暴/鼓舞类特效，其次尝试狂暴药水 prefab。</summary>
        private static GameObject ResolveEffectPrefab()
        {
            if (effectResolved)
            {
                return effectPrefab;
            }
            effectResolved = true;
            try
            {
                DDSystem dd = DDSystem.Instance;
                if (dd != null && dd.effectsMgr != null && dd.effectsMgr.effects_prefab != null)
                {
                    var list = dd.effectsMgr.effects_prefab;
                    for (int i = 0; i < list.Count; i++)
                    {
                        GameObject go = list[i];
                        if (go == null)
                        {
                            continue;
                        }
                        string n = go.name.ToLowerInvariant();
                        if (n.Contains("berserk") || n.Contains("inspire") || n.Contains("ballistic") || n.Contains("fury"))
                        {
                            effectPrefab = go;
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SingleLog.Log.LogWarning("[BERSERK] effect scan failed: " + ex.Message);
            }
            if (effectPrefab == null)
            {
                string[] names = { "GoBallisticPotion", "BerserkerPotion", "Potion_Berserker" };
                for (int i = 0; i < names.Length; i++)
                {
                    try
                    {
                        GameObject go = Resources.Load<GameObject>(names[i]);
                        if (go == null)
                        {
                            continue;
                        }
                        GoBallisticPotion potion = go.GetComponent<GoBallisticPotion>();
                        if (potion != null && potion.inspire_effect_prefab != null)
                        {
                            effectPrefab = potion.inspire_effect_prefab;
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            SingleLog.Log.LogInfo("[BERSERK] effect prefab = " + (effectPrefab != null ? effectPrefab.name : "none"));
            return effectPrefab;
        }

        private static void NeutralizeDamage(GameObject go)
        {
            try
            {
                DamageInfo[] list = go.GetComponentsInChildren<DamageInfo>(true);
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] == null)
                    {
                        continue;
                    }
                    list[i].damage = 0;
                    list[i].gameObject.SetActive(false);
                }
            }
            catch
            {
            }
        }
    }
}
