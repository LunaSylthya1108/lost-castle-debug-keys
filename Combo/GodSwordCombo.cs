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

    internal sealed class ComboRunner : MonoBehaviour
    {
        private static ComboRunner instance;

        internal static ComboRunner Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("LC-ComboRunner");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<ComboRunner>();
                }
                return instance;
            }
        }
    }



    internal static class GodSwordCombo
    {
        

        private static readonly HashSet<int> Running = new HashSet<int>();
        private static readonly Dictionary<int, Skill_Immortal_Shield> ActiveImmortalGuards =
            new Dictionary<int, Skill_Immortal_Shield>();
        private static readonly List<UnityEngine.Object> KeepAlive = new List<UnityEngine.Object>();

        // P1-4: DealDamage 的 Creature 缓存, DealDamage 内部每次调用刷新一次, 高频场景减少全扫描
        private static List<Creature> cachedCreatures;
        private static float cachedCreaturesAt;

        private static List<Creature> GetAllCreatures()
        {
            // 每 0.2s 刷新一次缓存 (RainRoutine 内部 8 次 DealDamage 共用一次扫描)
            if (cachedCreatures != null && Time.unscaledTime - cachedCreaturesAt < 0.2f)
            {
                return cachedCreatures;
            }
            Creature[] arr = UnityEngine.Object.FindObjectsOfType<Creature>();
            cachedCreatures = new List<Creature>(arr);
            cachedCreaturesAt = Time.unscaledTime;
            return cachedCreatures;
        }

        private static ActionInfo holySkill;
        private static ActionInfo justiceSkill;
        private static ActionInfo explosionSkill;
        private static ActionInfo dashSkill;
        private static ActionInfo immortalSkill;
        private static bool skillsResolved;

        // 乌尔塔尔佩刀突进斩: 单次位移内结算固定连斩数
        private const int DashSlashHits = 50;
        private const float DashSlashInterval = 0.032f;
        private const float DashSlashDamageScale = 2f;

        // P0-3: 换关时重置所有技能引用, 避免 ActionMgr 重建后引用失效
        internal static void ResetCache()
        {
            StopAllImmortalGuards();
            Running.Clear();
            KeepAlive.Clear();
            holySkill = null;
            justiceSkill = null;
            explosionSkill = null;
            dashSkill = null;
            immortalSkill = null;
            skillsResolved = false;
            cachedCreatures = null;
            cachedCreaturesAt = 0f;
        }

        internal static bool IsGodSword(HeroBase hero)
        {
            Equipment eq = hero != null ? hero.Weapon : null;
            return eq != null && eq.itemName == "God Sword";
        }

        internal static bool IsEmpoweredSword(HeroBase hero)
        {
            Equipment eq = hero != null ? hero.Weapon : null;
            return eq != null && (eq.itemName == "God Sword" || eq.itemName == "Holy Sword");
        }

        internal static void TryStart(HeroBase hero)
        {
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.GodSwordComboEnabled == null || !DebugPlugin.GodSwordComboEnabled.Value) return;
            if (!IsEmpoweredSword(hero))
            {
                return;
            }
            int id = hero.GetInstanceID();
            if (!Running.Add(id))
            {
                return;
            }
            SingleLog.Log.LogInfo("[COMBO] start hero=" + hero.name + " weapon=" + hero.Weapon.itemName);
            ComboRunner.Instance.StartCoroutine(Routine(hero, id));
        }

        private static IEnumerator Routine(HeroBase hero, int id)
        {
            Animator animator = hero.anim != null ? hero.anim.animator : hero.GetComponent<Animator>();
            ActionInfo original = hero.Skill;
            AnimationClip originalClip = original != null ? original.anim_clip : null;
            try
            {
                ResolveSkills();
                StartImmortalGuard(hero, id);
                if (animator == null)
                {
                    yield break;
                }
                yield return new WaitForSeconds(StageWait(originalClip, 1f, 0.1f));
                SingleLog.Log.LogInfo("[COMBO] stage=1 clip=" + (originalClip != null ? originalClip.name : "null")
                    + " len=" + (originalClip != null ? originalClip.length : 0f)
                    + " hitAt=" + HitTime(originalClip, 0.7f));
                ResolveSkills();
                if (dashSkill != null)
                {
                    yield return PlayStage(hero, animator, dashSkill, original, 1);
                }
                yield return PlayStage(hero, animator, holySkill, original, 2);
                yield return PlayStage(hero, animator, justiceSkill, original, 3);
                yield return PlayStage(hero, animator, explosionSkill, original, 4);
            }
            finally
            {
                StopImmortalGuard(id);
                if (animator != null && originalClip != null)
                {
                    SetSkillClip(animator, originalClip);
                }
                Running.Remove(id);
                SingleLog.Log.LogInfo("[COMBO] finished");
            }
        }

        private static IEnumerator PlayStage(HeroBase hero, Animator animator, ActionInfo skill,
            ActionInfo fallback, int stage)
        {
            AnimationClip clip = skill != null ? skill.anim_clip : null;
            if (clip != null)
            {
                SetSkillClip(animator, clip);
                animator.Play("skill", 0, 0f);
                float hitAt = HitTime(clip, 0.7f);
                SingleLog.Log.LogInfo("[COMBO] stage=" + stage + " clip=" + clip.name + " len=" + clip.length
                    + " hitAt=" + hitAt);
                yield return new WaitForSeconds(hitAt);
            }
            else
            {
                SingleLog.Log.LogWarning("[COMBO] stage " + stage + " clip missing, damage only");
            }
            ActionInfo used = skill != null ? skill : fallback;
            bool nativeHandled = stage == 4 && TrySpawnAura(hero, used);
            if (!nativeHandled && stage != 4)
            {
                if (stage == 1)
                {
                    yield return DashMultiSlash(hero, used);
                }
                else
                {
                    Strike(hero, used, stage);
                }
            }
            if (stage == 3)
            {
                ComboRunner.Instance.StartCoroutine(RainRoutine(hero, used, 8));
            }
            if (stage == 4 && !nativeHandled)
            {
                EmitExplosions(hero, used);
            }
            if (clip != null)
            {
                float rest = clip.length - HitTime(clip, 0.7f) - 0.05f;
                yield return new WaitForSeconds(Mathf.Max(0.1f, rest));
            }
        }

        private static float HitTime(AnimationClip clip, float fallbackFactor)
        {
            if (clip == null)
            {
                return 0.5f;
            }
            AnimationEvent[] events = clip.events;
            float hit = -1f;
            if (events != null && events.Length > 0)
            {
                for (int i = 0; i < events.Length; i++)
                {
                    string fn = events[i].functionName;
                    if (string.IsNullOrEmpty(fn))
                    {
                        continue;
                    }
                    if (fn.IndexOf("DoAction", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hit = Mathf.Max(hit, events[i].time);
                    }
                }
            }
            if (hit < 0f)
            {
                hit = clip.length * fallbackFactor;
            }
            return Mathf.Clamp(hit, 0.05f, Mathf.Max(0.1f, clip.length - 0.05f));
        }

        private static float StageWait(AnimationClip clip, float factor, float cut)
        {
            if (clip == null)
            {
                return 1f;
            }
            return Mathf.Max(0.2f, clip.length * factor - cut);
        }

        private static void SetSkillClip(Animator animator, AnimationClip clip)
        {
            if (animator == null || clip == null)
            {
                return;
            }
            AnimatorOverrideController controller = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (controller == null)
            {
                SingleLog.Log.LogWarning("[COMBO] animator is not AnimatorOverrideController");
                return;
            }
            List<KeyValuePair<AnimationClip, AnimationClip>> overrides =
                new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                AnimationClip key = overrides[i].Key;
                if (key != null && key.name == "skill")
                {
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(key, clip);
                }
            }
            controller.ApplyOverrides(overrides);
        }

        private static void StartImmortalGuard(HeroBase hero, int id)
        {
            StopImmortalGuard(id);
            if (hero == null || immortalSkill == null || hero.photonView == null)
            {
                SingleLog.Log.LogWarning("[GUARD] immortal skill or owner missing");
                return;
            }
            try
            {
                GameObject prefab = immortalSkill.fly_prefab_inNet != null
                    ? immortalSkill.fly_prefab_inNet : immortalSkill.fly_prefab;
                if (prefab == null || prefab.GetComponentInChildren<Skill_Immortal_Shield>(true) == null)
                {
                    SingleLog.Log.LogWarning("[GUARD] native Immortal Shield prefab not found on " + immortalSkill.name);
                    return;
                }
                ExtraObjInNetToken token = new ExtraObjInNetToken();
                token.sync_view_id = hero.photonView.ViewID;
                token.sync_seed = UnityEngine.Random.Range(-100000000, 100000000);
                token.OwnerType = Creature.CreatureType.Player;
                token.TeamType = hero.MyTeamType;
                GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(prefab.name,
                    hero.transform.position, Quaternion.identity, 0, token.data);
                Skill_Immortal_Shield shield = go != null
                    ? go.GetComponentInChildren<Skill_Immortal_Shield>(true) : null;
                if (shield == null)
                {
                    SingleLog.Log.LogWarning("[GUARD] spawned object has no Immortal Shield component");
                    return;
                }
                ActiveImmortalGuards[id] = shield;
                SingleLog.Log.LogInfo("[GUARD] started hero=" + hero.name + " prefab=" + prefab.name);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[GUARD] start failed: " + ex.Message);
            }
        }

        private static void StopImmortalGuard(int id)
        {
            Skill_Immortal_Shield shield;
            if (!ActiveImmortalGuards.TryGetValue(id, out shield))
            {
                return;
            }
            ActiveImmortalGuards.Remove(id);
            try
            {
                if (shield != null)
                {
                    FieldInfo destroyedField = typeof(ExtraObjInNet).GetField("isDestroyed",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    bool destroyed = destroyedField != null && (bool)destroyedField.GetValue(shield);
                    if (!destroyed)
                    {
                        MethodInfo destroyMethod = typeof(Skill_Immortal_Shield).GetMethod("DestroyObj",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (destroyMethod != null)
                        {
                            destroyMethod.Invoke(shield, null);
                        }
                    }
                }
                SingleLog.Log.LogInfo("[GUARD] stopped heroId=" + id);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[GUARD] stop failed: " + ex.Message);
            }
        }

        private static void StopAllImmortalGuards()
        {
            List<int> ids = new List<int>(ActiveImmortalGuards.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                StopImmortalGuard(ids[i]);
            }
            ActiveImmortalGuards.Clear();
        }

        private static bool TrySpawnAura(HeroBase hero, ActionInfo skill)
        {
            try
            {
                if (hero == null || skill == null || hero.photonView == null)
                {
                    return false;
                }
                GameObject prefab = skill.fly_prefab_inNet != null ? skill.fly_prefab_inNet : skill.fly_prefab;
                if (prefab == null)
                {
                    SingleLog.Log.LogWarning("[AURA] prefab null for " + skill.name);
                    return false;
                }
                DamageInfo src = null;
                Transform srcT = hero.transform.Find("noumenon/damageObject");
                if (srcT != null)
                {
                    src = srcT.GetComponent<DamageInfo>();
                }
                ExtraObjInNetToken token = new ExtraObjInNetToken();
                token.sync_view_id = hero.photonView.ViewID;
                token.sync_seed = UnityEngine.Random.Range(-100000000, 100000000);
                token.OwnerType = Creature.CreatureType.Player;
                token.TeamType = hero.MyTeamType;
                GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(prefab.name,
                    hero.transform.position, Quaternion.identity, 0, token.data);
                if (go == null)
                {
                    SingleLog.Log.LogWarning("[AURA] spawn failed: " + prefab.name);
                    return false;
                }
                go.name = go.name.Replace("(Clone)", "");
                NeutralizeAuraSelfDamage(go, hero);
                SingleLog.Log.LogInfo("[AURA] spawned=" + prefab.name + " team=" + token.TeamType
                    + " heroTeam=" + hero.MyTeamType
                    + " srcTeam=" + (src != null ? src.attacker_team_type : Creature.TeamType.Team_1));
                return true;
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[AURA] failed: " + ex);
                return false;
            }
        }

        private static void NeutralizeAuraSelfDamage(GameObject go, HeroBase hero)
        {
            try
            {
                Transform own = go.transform.Find("noumenon/damageObject");
                if (own == null)
                {
                    return;
                }
                DamageInfo info = own.GetComponent<DamageInfo>();
                if (info != null)
                {
                    info.damage = 0;
                }
                own.gameObject.SetActive(false);
                SingleLog.Log.LogInfo("[AURA] aura self damageObject disabled");
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[AURA] neutralize failed: " + ex.Message);
            }
        }

        private static void ResolveSkills()
        {
            if (skillsResolved)
            {
                return;
            }
            skillsResolved = true;
            holySkill = LoadSkill("holy sword", "Holy Sword");
            justiceSkill = LoadSkill("sword of justice", "Sword Of Justice");
            explosionSkill = FindSkillByDisplayName("魔爆");
            dashSkill = FindSkillByDisplayName("厄运处决");
            immortalSkill = FindSkillByDisplayName("不朽守护");
            if (immortalSkill == null)
            {
                immortalSkill = FindSkillByDisplayName("Immortal");
            }
            SingleLog.Log.LogInfo("[COMBO] dash=" + Describe(dashSkill) + " holy=" + Describe(holySkill)
                + " justice=" + Describe(justiceSkill) + " explode=" + Describe(explosionSkill)
                + " immortal=" + Describe(immortalSkill));
        }

        private static ActionInfo FindSkillByDisplayName(string displayName)
        {
            ActionMgr mgr = UnityEngine.Object.FindObjectOfType<ActionMgr>();
            if (mgr == null)
            {
                return null;
            }
            Array categories = Enum.GetValues(typeof(Equipment.EquipCategory));
            for (int c = 0; c < categories.Length; c++)
            {
                List<ActionInfo> list;
                try
                {
                    list = mgr.GetSkillListByType((Equipment.EquipCategory)categories.GetValue(c));
                }
                catch (System.Exception)
                {
                    continue;
                }
                if (list == null)
                {
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    ActionInfo s = list[i];
                    if (s == null || s.anim_clip == null)
                    {
                        continue;
                    }
                    string name;
                    try
                    {
                        name = s.GetSkillName;
                    }
                    catch (System.Exception)
                    {
                        continue;
                    }
                    if (!string.IsNullOrEmpty(name) && name.IndexOf(displayName, System.StringComparison.Ordinal) >= 0)
                    {
                        KeepAlive.Add(s);
                        return s;
                    }
                }
            }
            SingleLog.Log.LogWarning("[COMBO] skill not found: " + displayName);
            return null;
        }

        private static string Describe(ActionInfo skill)
        {
            if (skill == null)
            {
                return "null";
            }
            return skill.name + "(dmg=" + skill.Damage + " size=" + skill.damage_size
                + " dir=" + skill.attackDir + " clip=" + (skill.anim_clip != null ? skill.anim_clip.name : "null") + ")";
        }

        private static ActionInfo LoadSkill(params string[] resourceNames)
        {
            for (int i = 0; i < resourceNames.Length; i++)
            {
                GameObject prefab = Resources.Load<GameObject>(resourceNames[i]);
                if (prefab == null)
                {
                    continue;
                }
                KeepAlive.Add(prefab);
                ActionInfo skill = prefab.GetComponent<ActionInfo>();
                if (skill != null && skill.anim_clip != null)
                {
                    return skill;
                }
                Equipment equip = prefab.GetComponent<Equipment>();
                if (equip != null)
                {
                    ActionInfo found = FindSkill(equip);
                    if (found != null)
                    {
                        return found;
                    }
                }
            }
            return null;
        }

        private static ActionInfo FindSkill(Equipment eq)
        {
            if (eq == null || string.IsNullOrEmpty(eq.skill))
            {
                return null;
            }
            ActionMgr mgr = UnityEngine.Object.FindObjectOfType<ActionMgr>();
            if (mgr == null)
            {
                return null;
            }
            List<ActionInfo> list = mgr.GetSkillListByType(eq.category);
            if (list == null)
            {
                return null;
            }
            for (int i = 0; i < list.Count; i++)
            {
                ActionInfo s = list[i];
                if (s != null && string.Equals(s.name, eq.skill, System.StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }
            return null;
        }

        private static void Strike(HeroBase hero, ActionInfo skill, int stage)
        {
            try
            {
                int dir = hero.getDir() >= 0 ? 1 : -1;
                SpawnEffect(skill, hero, dir);
                DealDamage(hero, skill, hero.transform.position, Mathf.Max(6f, skill.damage_size.x + 3f),
                    "stage=" + stage);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[COMBO] stage " + stage + " failed: " + ex);
            }
        }

        /// <summary>乌尔塔尔佩刀突进斩: 只播放一次突进，原地连续结算 50 次斩击，每斩生成一次特效。</summary>
        private static IEnumerator DashMultiSlash(HeroBase hero, ActionInfo skill)
        {
            if (hero == null || skill == null)
            {
                yield break;
            }
            GameObject prefab = skill.fly_prefab;
            if (prefab == null && !string.IsNullOrEmpty(skill.attack_effect))
            {
                prefab = Resources.Load<GameObject>(skill.attack_effect);
            }
            if (prefab == null)
            {
                SingleLog.Log.LogWarning("[COMBO] dash effect prefab missing, damage only");
            }
            float radius = Mathf.Max(6f, skill.damage_size.x + 3f);
            int executed = 0;
            int effects = 0;
            for (int i = 0; i < DashSlashHits; i++)
            {
                if (hero == null || !hero.IsAlive)
                {
                    break;
                }
                int dir = hero.getDir() >= 0 ? 1 : -1;
                if (prefab != null)
                {
                    // 50 斩沿突进方向由近到远铺开, 位置抖动放缓, 避免全部堆在角色身前
                    float t = DashSlashHits > 1 ? (float)i / (DashSlashHits - 1) : 0f;
                    float forward = Mathf.Lerp(2.2f, 5.6f, t) + UnityEngine.Random.Range(-0.35f, 0.35f);
                    Vector3 pos = hero.transform.position + new Vector3(
                        dir * forward,
                        0.4f + UnityEngine.Random.Range(-1.1f, 1.1f),
                        0f);
                    GameObject go = SpawnEffectFrom(prefab, pos, 3f);
                    if (go != null)
                    {
                        effects++;
                    }
                }
                DealDamage(hero, skill, hero.transform.position, radius,
                    "dash " + (i + 1) + "/" + DashSlashHits, false, DashSlashDamageScale);
                executed++;
                if (i < DashSlashHits - 1)
                {
                    yield return new WaitForSeconds(DashSlashInterval);
                }
            }
            SingleLog.Log.LogInfo("[COMBO] Ulthar dash multi-slash hits=" + executed
                + " effects=" + effects + " interval=" + DashSlashInterval
                + " damageScale=" + DashSlashDamageScale + " singleDash=true");
        }

        private static int DealDamage(HeroBase hero, ActionInfo skill, Vector3 center, float radius,
            string tag, bool verbose = true, float damageScale = 1f)
        {
            int dir = hero.getDir() >= 0 ? 1 : -1;
            int attack = hero.propertiesInspector.attack;
            float factor = skill.Damage;
            if (factor <= 0.01f)
            {
                factor = hero.Skill != null && hero.Skill.Damage > 0.01f ? hero.Skill.Damage : 1f;
            }
            int damage = Mathf.Max(1, Mathf.RoundToInt((float)attack * factor * hero.attack_damage_factor
                * damageScale));
            bool isCritical = UnityEngine.Random.Range(0, 100) < hero.propertiesInspector.critical;
            string actionName = string.IsNullOrEmpty(skill.anim_clip_name) ? skill.name : skill.anim_clip_name;
            int hit = 0;
            string hits = "";
            // P1-4: 改用 GetAllCreatures 缓存, 减少高频扫描
            List<Creature> allList = GetAllCreatures();
            for (int i = 0; i < allList.Count; i++)
            {
                Creature c = allList[i];
                if (c == null || !c.IsAlive || c is HeroBase)
                {
                    continue;
                }
                AI_Boss_DeathSpiritFinal_MainBody dormantPhase =
                    c.GetComponent<AI_Boss_DeathSpiritFinal_MainBody>();
                if (dormantPhase != null && !dormantPhase.isStartAI)
                {
                    continue;
                }
                Vector3 pos = c.transform.position;
                float dx = pos.x - center.x;
                float dy = pos.y - center.y;
                if (Mathf.Abs(dy) > 4f)
                {
                    continue;
                }
                if (dx * dx + dy * dy > radius * radius)
                {
                    continue;
                }
                AttackInfo info = new AttackInfo();
                info.origin_damage = damage;
                info.hard_value = skill.hard_value;
                info.isCritial = isCritical;
                info.attacker = hero.transform;
                info.injurer = c.transform;
                info.attack_dir = dx >= 0f ? DIR.RIGHT : DIR.LEFT;
                info.action_name = actionName;
                info.isCanBeAttacked = true;
                float backDis = dx >= 0f ? 0.2f : -0.2f;
                int hpBefore = c.propertiesInspector.CurrentHp;
                int realDamage = c.BeAttacked(info, backDis, true);
                if (realDamage > 0 && c.propertiesInspector.CurrentHp == hpBefore)
                {
                    try
                    {
                        c.DamageCalculateByDebuff(realDamage);
                        if (verbose)
                        {
                            SingleLog.Log.LogInfo("[COMBO] debuff-path damage " + realDamage + " on " + c.name
                                + " hp=" + c.propertiesInspector.CurrentHp);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        SingleLog.Log.LogWarning("[COMBO] debuff-path failed: " + ex.Message);
                    }
                }
                c.HardValueHandle(info.hard_value, backDis,
                    new Vector3(dx >= 0f ? 1f : -1f, 0f, 0f),
                    skill.fell_dwon_dis, realDamage, skill.fell_down_height);
                if (realDamage > 0 && c.propertiesInspector.CurrentHp == hpBefore)
                {
                    ForceCreatureDamage(c, realDamage);
                }
                hits += "[" + c.name + ":" + realDamage + "->" + c.propertiesInspector.CurrentHp
                    + " hpMax=" + c.propertiesInspector.maxHp + " alive=" + c.IsAlive + "]";
                hit++;
            }
            if (verbose)
            {
                SingleLog.Log.LogInfo("[COMBO] " + tag + " skill=" + skill.name + " dmg=" + damage
                    + " crit=" + isCritical + " hit=" + hit + " radius=" + radius + " dir=" + dir
                    + " scanned=" + allList.Count + " hits=" + hits);
            }
            return hit;
        }

        private static System.Reflection.MethodInfo creatureDamageCalculate;

        private static void ForceCreatureDamage(Creature c, int damage)
        {
            // P1-5: Config 门控, 默认关闭. 开启后仍会在下方 ForceCreatureDamageCleanup 尝试补死亡流程
            if (DebugPlugin.ForceDamageEnabled == null || !DebugPlugin.ForceDamageEnabled.Value)
            {
                // 默认: 完全不绕过死亡流程, 不调用 ForceCreatureDamage
                return;
            }
            try
            {
                int before = c.propertiesInspector.CurrentHp;
                if (creatureDamageCalculate == null)
                {
                    creatureDamageCalculate = typeof(Creature).GetMethod("DamageCalculate",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public,
                        null, new System.Type[] { typeof(int) }, null);
                }
                if (creatureDamageCalculate != null)
                {
                    creatureDamageCalculate.Invoke(c, new object[] { damage });
                }
                if (c.propertiesInspector.CurrentHp == before)
                {
                    int num = damage - c.propertiesInspector.WhiteHp;
                    if (num > 0)
                    {
                        c.propertiesInspector.CurrentHp = Mathf.Max(0, before - num);
                        c.propertiesInspector.WhiteHp = 0;
                    }
                }
                SingleLog.Log.LogInfo("[COMBO] force base damage " + damage + " on " + c.name
                    + " hp=" + c.propertiesInspector.CurrentHp + " max=" + c.propertiesInspector.maxHp
                    + " type=" + c.GetType().Name);
                // P1-5: ForceCreatureDamage 之后立刻尝试走完整死亡流程
                if (c.propertiesInspector.CurrentHp <= 0 && c.IsAlive)
                {
                    ForceCreatureDamageCleanup(c);
                }
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[COMBO] force damage failed: " + ex.Message);
            }
        }

        // P1-5: 强制扣血后尝试走死亡流程, 避免 HP=0 但 IsAlive 仍 true
        private static void ForceCreatureDamageCleanup(Creature c)
        {
            try
            {
                Monster m = c as Monster;
                if (m != null)
                {
                    System.Reflection.MethodInfo md = typeof(Monster).GetMethod("MonsterDie",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (md != null)
                    {
                        md.Invoke(m, null);
                        SingleLog.Log.LogInfo("[COMBO] force MonsterDie after ForceCreatureDamage: " + c.name);
                        return;
                    }
                }
                // 通用 Creature.die 兜底
                System.Reflection.MethodInfo die = typeof(Creature).GetMethod("die",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (die != null)
                {
                    die.Invoke(c, null);
                    SingleLog.Log.LogInfo("[COMBO] force Creature.die after ForceCreatureDamage: " + c.name);
                }
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[COMBO] force cleanup failed: " + ex.Message);
            }
        }

        private static IEnumerator RainRoutine(HeroBase hero, ActionInfo skill, int count)
        {
            GameObject prefab = skill.fly_prefab;
            if (prefab == null && !string.IsNullOrEmpty(skill.attack_effect))
            {
                prefab = Resources.Load<GameObject>(skill.attack_effect);
            }
            Vector3 basePos = hero.transform.position;
            List<Vector3> points = new List<Vector3>();
            Creature[] all = UnityEngine.Object.FindObjectsOfType<Creature>();
            List<Creature> targets = new List<Creature>();
            for (int i = 0; i < all.Length; i++)
            {
                Creature c = all[i];
                if (c == null || !c.IsAlive || c is HeroBase)
                {
                    continue;
                }
                Vector3 p = c.transform.position;
                if (Mathf.Abs(p.y - basePos.y) > 4f)
                {
                    continue;
                }
                if (Mathf.Abs(p.x - basePos.x) > 12f)
                {
                    continue;
                }
                targets.Add(c);
            }
            for (int i = 0; i < count; i++)
            {
                if (i < targets.Count)
                {
                    points.Add(targets[i].transform.position);
                }
                else
                {
                    float off = (i - targets.Count) * 2f + 2f;
                    float sign = (i % 2 == 0) ? 1f : -1f;
                    points.Add(new Vector3(basePos.x + off * sign, basePos.y, basePos.z));
                }
            }
            List<GameObject> drops = new List<GameObject>();
            for (int i = 0; i < points.Count; i++)
            {
                if (prefab != null)
                {
                    GameObject drop = UnityEngine.Object.Instantiate(prefab, points[i], Quaternion.identity);
                    drop.transform.position = points[i];
                    drops.Add(drop);
                }
            }
            SingleLog.Log.LogInfo("[RAIN] count=" + points.Count + " targets=" + targets.Count
                + " prefab=" + (prefab != null ? prefab.name : "null") + " skill=" + skill.name);
            float groundY = basePos.y;
            float elapsed = 0f;
            while (elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= 0.3f)
                {
                    bool landed = drops.Count == 0;
                    for (int i = 0; i < drops.Count; i++)
                    {
                        if (drops[i] == null || LowestY(drops[i]) <= groundY + 0.5f)
                        {
                            landed = true;
                            break;
                        }
                    }
                    if (landed)
                    {
                        break;
                    }
                }
                yield return null;
            }
            SingleLog.Log.LogInfo("[RAIN] impact after " + elapsed.ToString("0.00") + "s");
            for (int i = 0; i < points.Count; i++)
            {
                DealDamage(hero, skill, points[i], 3f, "rain=" + i);
            }
        }

        private static float LowestY(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            float min = float.MaxValue;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }
                min = Mathf.Min(min, renderers[i].bounds.min.y);
            }
            return min;
        }

        private static void EmitExplosions(HeroBase hero, ActionInfo skill)
        {
            try
            {
                string eff = null;
                GameObject prefab = skill.fly_prefab_inNet != null ? skill.fly_prefab_inNet : skill.fly_prefab;
                if (prefab != null)
                {
                    Teran.Skill_Evil_Explosion comp = prefab.GetComponent<Teran.Skill_Evil_Explosion>();
                    if (comp != null)
                    {
                        eff = comp.explosion_effect_name;
                    }
                }
                if (string.IsNullOrEmpty(eff))
                {
                    eff = "demon_power_explode";
                }
                DDSystem dd = DDSystem.Instance;
                bool canSpawnEffects = dd != null && dd.effectsMgr != null;
                if (!canSpawnEffects)
                {
                    SingleLog.Log.LogWarning("[BOOM] effectsMgr missing; continuing with damage only");
                }
                int dir = hero.getDir() >= 0 ? 1 : -1;
                Vector3 p = hero.transform.position;
                List<Creature> targets = new List<Creature>();
                List<Creature> all = GetAllCreatures();
                for (int i = 0; i < all.Count; i++)
                {
                    Creature c = all[i];
                    if (c == null || !c.IsAlive || c is HeroBase)
                    {
                        continue;
                    }
                    Vector3 tp = c.transform.position;
                    if (Mathf.Abs(tp.y - p.y) <= 4f && Mathf.Abs(tp.x - p.x) <= 12f)
                    {
                        targets.Add(c);
                    }
                }
                List<Vector3> pts = new List<Vector3>();
                if (targets.Count > 0)
                {
                    // 以实际目标为中心分配全部 25 发，避免大型 Boss 的 pivot 落在固定圆环之外
                    for (int i = 0; i < 25; i++)
                    {
                        Vector3 tp = targets[i % targets.Count].transform.position;
                        float ang = (float)i / 25f * Mathf.PI * 2f;
                        float spread = i < targets.Count ? 0f : 0.75f;
                        pts.Add(tp + new Vector3(Mathf.Cos(ang) * spread, Mathf.Sin(ang) * spread * 0.55f, 0f));
                    }
                }
                else
                {
                    pts.Add(p);
                    const int outer = 16;
                    const float ringRadius = 4f;
                    for (int i = 0; i < outer; i++)
                    {
                        float ang = (float)i / outer * Mathf.PI * 2f;
                        pts.Add(p + new Vector3(Mathf.Cos(ang) * ringRadius, Mathf.Sin(ang) * ringRadius * 0.55f, 0f));
                    }
                    const int inner = 8;
                    for (int i = 0; i < inner; i++)
                    {
                        float ang = ((float)i / inner + 0.0625f) * Mathf.PI * 2f;
                        pts.Add(p + new Vector3(Mathf.Cos(ang) * 2f, Mathf.Sin(ang) * 2f * 0.55f, 0f));
                    }
                }
                int totalHits = 0;
                int spawned = 0;
                int effectFailures = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (canSpawnEffects)
                    {
                        try
                        {
                            GameObject go = dd.effectsMgr.getEffectByName(eff);
                            if (go != null)
                            {
                                go.transform.position = pts[i];
                                // 禁用特效原生伤害，统一走 DealDamage，避免自伤与重复阵营判定
                                NeutralizeDamage(go);
                                spawned++;
                            }
                        }
                        catch (System.Exception ex)
                        {
                            effectFailures++;
                            if (effectFailures == 1)
                            {
                                SingleLog.Log.LogWarning("[BOOM] effect pool failed; synchronized damage continues: " + ex.Message);
                            }
                        }
                    }
                    // 与当前这一发特效在同一帧结算；特效池异常不会跳过后续伤害
                    totalHits += DealDamage(hero, skill, pts[i], 1.8f, "boom=" + i);
                }
                SingleLog.Log.LogInfo("[BOOM] eff=" + eff + " spawned=" + spawned
                    + " effectFailures=" + effectFailures + " hits=" + totalHits
                    + " targets=" + targets.Count + " points=" + pts.Count);
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[BOOM] failed: " + ex.Message);
            }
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
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[BOOM] neutralize failed: " + ex.Message);
            }
        }

        private static void SpawnEffect(ActionInfo skill, HeroBase hero, int dir)
        {
            if (skill == null || hero == null)
            {
                return;
            }
            Vector3 pos = hero.transform.position + new Vector3(dir * 1.5f, 0.3f, 0f);
            GameObject go = null;
            if (skill.fly_prefab != null)
            {
                go = UnityEngine.Object.Instantiate(skill.fly_prefab, pos, Quaternion.identity);
            }
            else if (!string.IsNullOrEmpty(skill.attack_effect))
            {
                GameObject effect = Resources.Load<GameObject>(skill.attack_effect);
                if (effect != null)
                {
                    go = UnityEngine.Object.Instantiate(effect, pos, Quaternion.identity);
                }
            }
            if (go != null)
            {
                NeutralizeDamage(go);
            }
        }

        /// <summary>按预制体生成单个斩击特效, 并安排自动销毁, 避免 50 连斩残留对象。</summary>
        private static GameObject SpawnEffectFrom(GameObject prefab, Vector3 pos, float lifetime)
        {
            if (prefab == null)
            {
                return null;
            }
            try
            {
                GameObject go = UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity);
                if (go == null)
                {
                    return null;
                }
                NeutralizeDamage(go);
                if (lifetime > 0f && ComboRunner.Instance != null)
                {
                    ComboRunner.Instance.StartCoroutine(DestroyLater(go, lifetime));
                }
                return go;
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[COMBO] dash effect spawn failed: " + ex.Message);
                return null;
            }
        }

        private static IEnumerator DestroyLater(GameObject go, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (go != null)
            {
                UnityEngine.Object.Destroy(go);
            }
        }
    }

}
