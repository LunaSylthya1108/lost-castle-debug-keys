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
    // P3-12: 统一日志入口
    internal static class SingleLog
    {
        internal static ManualLogSource Log = Logger.CreateLogSource("LostCastleDebug");
    }

    [BepInPlugin("local.lostcastle.debug", "Lost Castle Debug Keys", "2.7.4")]
    public class DebugPlugin : BaseUnityPlugin
    {
        private TestThings attached;
        private MethodInfo dropItemMethod;
        private Harmony harmony;

        private bool poolsReady;
        private int poolSignature = int.MinValue;
        private float nextPoolCheck;  // P2-8: 节流
        private readonly List<ItemEntry> armorEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> weaponEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> passiveEntries = new List<ItemEntry>();
        private readonly List<ItemEntry> activeEntries = new List<ItemEntry>();

        private readonly HashSet<string> spawnedArmors = new HashSet<string>();
        private readonly HashSet<string> spawnedWeapons = new HashSet<string>();

        private bool showBrowser;
        private int tab;
        private string search = "";
        private Vector2 scroll;
        private Rect windowRect = new Rect(80f, 50f, 760f, 620f);
        private bool granting;
        private string grantProgress = "";
        private bool maxStatApplied;

        private GUIStyle windowStyle;
        private GUIStyle tabStyle;
        private GUIStyle entryStyle;
        private GUIStyle labelStyle;
        private GUIStyle searchStyle;
        private Font uiFont;

        private float savedTimeScale = 1f;
        private bool savedCursorVisible;
        private CursorLockMode savedCursorLock;
        private bool pausedByUs;

        // ===== Config entries (P1-5, P1-6, P2-10, P3-13) =====
        internal static ConfigEntry<bool> ForceDamageEnabled;
        internal static ConfigEntry<bool> NoSkillCdEnabled;
        internal static ConfigEntry<bool> ArmorSpeedEnabled;
        internal static ConfigEntry<float> ArmorMoveSpeedOverride;
        internal static ConfigEntry<bool> GodSwordComboEnabled;
        internal static ConfigEntry<bool> MaxStatOverrideEnabled;
        internal static ConfigEntry<bool> BossForceExitEnabled;
        internal static ConfigEntry<float> BossExitOffsetX;

        private void Awake()
        {
            // BepInEx config
            ForceDamageEnabled = Config.Bind("Cheats", "ForceDamage", false,
                "ForceCreatureDamage 开启 (会绕过死亡流程, 可能导致 Boss 卡关)");
            NoSkillCdEnabled = Config.Bind("Cheats", "NoSkillCd", false,
                "无技能冷却 (默认关闭)");
            ArmorSpeedEnabled = Config.Bind("Cheats", "ArmorSpeedPatch", false,
                "强制护甲速度补丁 (默认关闭)");
            ArmorMoveSpeedOverride = Config.Bind("Cheats", "MoveSpeedOverride", -1f,
                "覆盖护甲移动速度. -1 = 关闭. 5 = 强制 5f");
            GodSwordComboEnabled = Config.Bind("Cheats", "GodSwordCombo", true,
                "神剑三连/裁决天降技能 (默认开启)");
            MaxStatOverrideEnabled = Config.Bind("Cheats", "MaxStatOverride", true,
                "MaxStatTool 开启 (默认开启)");
            BossForceExitEnabled = Config.Bind("Cheats", "BossForceExit", true,
                "BossStageTracePatch 强制出口修复 (默认开启)");
            BossExitOffsetX = Config.Bind("Cheats", "BossExitOffsetX", 18f,
                "Boss 强制出口相对位置偏移 X");

            harmony = new Harmony("local.lostcastle.debug");
            harmony.PatchAll(typeof(DebugPlugin).Assembly);
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach();
        }

        private void OnDestroy()
        {
            RestorePause();
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttach();
            maxStatApplied = false;
            if (showBrowser)
            {
                SetBrowser(false);
            }
            // P0-3: 清静态缓存, 防止换关后污染
            MaxStatTool.ResetCache();
            GodSwordCombo.ResetCache();
            EquipOptimizer.ResetLogged();
            BossStageTracePatch.ResetRecovered();
        }

        private void Update()
        {
            if (attached == null)
            {
                TryAttach();
            }
            TryApplyMaxStats();
            HandleItemKeys();
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.F6))
            {
                SetBrowser(!showBrowser);
            }
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.F11))
            {
                BossTools.ForceBossDeath(Logger);
            }
        }

        private void TryAttach()
        {
            GameObject system = GameObject.Find("system");
            if (system == null)
            {
                return;
            }
            if (system.GetComponent<DDSystem>() == null)
            {
                return;
            }
            attached = system.GetComponent<TestThings>();
            if (attached == null)
            {
                attached = system.AddComponent<TestThings>();
                if (attached != null)
                {
                    Logger.LogInfo("debug keys attached to 'system'");
                }
            }
        }

        private Hero GetHero()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null || dd.heros.Count == 0)
            {
                return null;
            }
            return dd.heros[0];
        }

        private void HandleItemKeys()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.heros == null || dd.heros.Count == 0)
            {
                return;
            }
            Hero hero = dd.heros[0];
            if (hero == null)
            {
                return;
            }
            if (Input.GetKey(KeyCode.LeftControl))
            {
                return;
            }

            // P2-8: EnsurePools 节流, 每 0.5s 最多一次
            if (Time.unscaledTime >= nextPoolCheck)
            {
                nextPoolCheck = Time.unscaledTime + 0.5f;
                EnsurePools(dd);
            }

            if (Input.GetKeyDown(KeyCode.F7))
            {
                SpawnRandomPassive(dd, hero);
            }
            else if (Input.GetKeyDown(KeyCode.F8))
            {
                SpawnRandom(dd, hero, NamesOf(armorEntries), spawnedArmors, "armor");
            }
            else if (Input.GetKeyDown(KeyCode.F9))
            {
                SpawnRandom(dd, hero, NamesOf(weaponEntries), spawnedWeapons, "weapon");
            }
            else if (Input.GetKeyDown(KeyCode.F10))
            {
                SpawnRandom(dd, hero, NamesOf(activeEntries), null, "active");
            }
        }

        private void TryApplyMaxStats()
        {
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.MaxStatOverrideEnabled == null || !DebugPlugin.MaxStatOverrideEnabled.Value)
            {
                return;
            }
            if (maxStatApplied)
            {
                return;
            }
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.equipMgr == null || dd.propsMgr == null)
            {
                return;
            }
            if (dd.equipMgr.weapons == null || dd.equipMgr.weapons.Count == 0)
            {
                return;
            }
            EnsurePools(dd);
            if (!poolsReady)
            {
                return;
            }
            maxStatApplied = true;
            Logger.LogInfo("[MAX] justice overrides enabled");
            MaxStatTool.Run(Logger, NamesOf(weaponEntries), NamesOf(armorEntries),
                new[] { "Holy Sword", "Sword Of Justice", "God Sword" }, "DragonKnight");
        }

        private static List<string> NamesOf(List<ItemEntry> entries)
        {
            List<string> names = new List<string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                names.Add(entries[i].Name);
            }
            return names;
        }

        private void EnsurePools(DDSystem dd)
        {
            EnsurePools(dd, false);
        }

        private void EnsurePools(DDSystem dd, bool force)
        {
            if (dd == null || dd.equipMgr == null || dd.propsMgr == null)
            {
                return;
            }
            int signature = PoolsSignature(dd);
            if (!force && poolsReady && signature == poolSignature)
            {
                return;
            }
            poolSignature = signature;
            weaponEntries.Clear();
            armorEntries.Clear();
            passiveEntries.Clear();
            activeEntries.Clear();

            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.cthulhu_weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.mysteriousSmithInShop_weapons, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.dailyTaskRewardWeaponList, null);
            AddEntries(weaponEntries, new HashSet<string>(), dd.equipMgr.LockList, Equipment.EquipType.WEAPON);

            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.armors, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.outcrop_armors, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.dailyTaskRewardArmorList, null);
            AddEntries(armorEntries, new HashSet<string>(), dd.equipMgr.LockList, Equipment.EquipType.ARMOR);

            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_common_list);
            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_elf_list);
            AddEntries(passiveEntries, new HashSet<string>(), dd.propsMgr.passive_treasure_list);
            AddEntries(activeEntries, new HashSet<string>(), dd.propsMgr.active_props_list);

            poolsReady = true;
            weaponEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            armorEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            passiveEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            activeEntries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            Logger.LogInfo("pools: armor=" + armorEntries.Count + " weapon=" + weaponEntries.Count
                + " passive=" + passiveEntries.Count + " active=" + activeEntries.Count
                + " | armorSrc: armors=" + CountOf(dd.equipMgr.armors)
                + " outcrop=" + CountOf(dd.equipMgr.outcrop_armors)
                + " daily=" + CountOf(dd.equipMgr.dailyTaskRewardArmorList)
                + " lockArmor=" + CountLock(dd, Equipment.EquipType.ARMOR)
                + " || weaponSrc: weapons=" + CountOf(dd.equipMgr.weapons)
                + " cthulhu=" + CountOf(dd.equipMgr.cthulhu_weapons)
                + " smith=" + CountOf(dd.equipMgr.mysteriousSmithInShop_weapons)
                + " daily=" + CountOf(dd.equipMgr.dailyTaskRewardWeaponList)
                + " lockWeapon=" + CountLock(dd, Equipment.EquipType.WEAPON));
        }

        private static int PoolsSignature(DDSystem dd)
        {
            int h = 17;
            h = h * 31 + CountOf(dd.equipMgr.weapons);
            h = h * 31 + CountOf(dd.equipMgr.cthulhu_weapons);
            h = h * 31 + CountOf(dd.equipMgr.mysteriousSmithInShop_weapons);
            h = h * 31 + CountOf(dd.equipMgr.dailyTaskRewardWeaponList);
            h = h * 31 + CountOf(dd.equipMgr.armors);
            h = h * 31 + CountOf(dd.equipMgr.outcrop_armors);
            h = h * 31 + CountOf(dd.equipMgr.dailyTaskRewardArmorList);
            h = h * 31 + CountOf(dd.equipMgr.LockList);
            h = h * 31 + CountOf(dd.propsMgr.passive_common_list);
            h = h * 31 + CountOf(dd.propsMgr.passive_elf_list);
            h = h * 31 + CountOf(dd.propsMgr.passive_treasure_list);
            h = h * 31 + CountOf(dd.propsMgr.active_props_list);
            return h;
        }

        private static int CountOf<T>(List<T> list)
        {
            return list == null ? 0 : list.Count;
        }

        private static int CountLock(DDSystem dd, Equipment.EquipType type)
        {
            List<EquipmentInfo> list = dd.equipMgr.LockList;
            if (list == null)
            {
                return 0;
            }
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].type == type)
                {
                    n++;
                }
            }
            return n;
        }

        private static void AddEntries(List<ItemEntry> dest, HashSet<string> seen, List<EquipmentInfo> list, Equipment.EquipType? onlyType)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                EquipmentInfo info = list[i];
                if (info == null || string.IsNullOrEmpty(info.itemName))
                {
                    continue;
                }
                if (onlyType.HasValue && info.type != onlyType.Value)
                {
                    continue;
                }
                if (!seen.Add(info.itemName))
                {
                    continue;
                }
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info), info));
            }
        }

        private static void AddEntries(List<ItemEntry> dest, HashSet<string> seen, List<PropsInfo> list)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                PropsInfo info = list[i];
                if (info == null || string.IsNullOrEmpty(info.itemName))
                {
                    continue;
                }
                if (!seen.Add(info.itemName))
                {
                    continue;
                }
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info), info));
            }
        }

        private static string SafeShowName(ItemInfo info)
        {
            try
            {
                string s = info.GetItemNameForShow();
                if (!string.IsNullOrEmpty(s))
                {
                    return s;
                }
            }
            catch
            {
            }
            return info.itemName;
        }

        private void SpawnRandomPassive(DDSystem dd, Hero hero)
        {
            EnsurePools(dd);
            BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
            HashSet<string> owned = new HashSet<string>();
            if (bag != null && bag.passive_props != null)
            {
                for (int i = 0; i < bag.passive_props.Count; i++)
                {
                    Props p = bag.passive_props[i];
                    if (p != null)
                    {
                        owned.Add(p.itemName);
                    }
                }
            }
            List<string> pool = new List<string>();
            for (int i = 0; i < passiveEntries.Count; i++)
            {
                if (!owned.Contains(passiveEntries[i].Name))
                {
                    pool.Add(passiveEntries[i].Name);
                }
            }
            if (pool.Count == 0)
            {
                Logger.LogInfo("all passives already owned");
                return;
            }
            string name = pool[UnityEngine.Random.Range(0, pool.Count)];
            Spawn(dd, hero, name, "passive", owned.Count, passiveEntries.Count);
        }

        private void SpawnRandom(DDSystem dd, Hero hero, List<string> pool, HashSet<string> spawned, string kind)
        {
            if (pool == null || pool.Count == 0)
            {
                Logger.LogWarning(kind + " pool empty");
                return;
            }
            List<string> remain = new List<string>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (spawned == null || !spawned.Contains(pool[i]))
                {
                    remain.Add(pool[i]);
                }
            }
            if (remain.Count == 0 && spawned != null)
            {
                spawned.Clear();
                remain.AddRange(pool);
                Logger.LogInfo(kind + " pool exhausted, reset");
            }
            string name = remain[UnityEngine.Random.Range(0, remain.Count)];
            if (spawned != null)
            {
                spawned.Add(name);
            }
            Spawn(dd, hero, name, kind, remain.Count - 1, pool.Count);
        }

        private GameObject InstantiateItem(string itemName, Vector3 position)
        {
            EntityToken token = new EntityToken();
            // P2-9: 用 int.MinValue~int.MaxValue 范围, Random.Range 对 int 重载左闭右开
            token.sync_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            GameObject go = PunGameLobbyCtrl.InstantiateMasterObject(
                itemName,
                position,
                Quaternion.identity,
                0,
                token.data);
            if (go != null)
            {
                go.SetActive(true);
                Equipment spawned = go.GetComponent<Equipment>();
                if (spawned != null)
                {
                    if (itemName == "Holy Sword")
                    {
                        MaxStatTool.WriteMax(Logger, spawned, MaxStatTool.cachedWeaponBest, 0);
                    }
                    else if (itemName == "Sword Of Justice" || itemName == "God Sword")
                    {
                        MaxStatTool.WriteJustice(Logger, spawned);
                    }
                    else if (itemName == "DragonKnight")
                    {
                        MaxStatTool.WriteMax(Logger, spawned, MaxStatTool.cachedArmorBest, 0);
                    }
                }
                if (spawned != null && spawned.intro != null)
                {
                    string cn;
                    spawned.intro.TryGetValue(GameLanguage.SimplifiedChinese, out cn);
                    Logger.LogInfo("[MAX] spawned " + itemName + " intro=" + cn
                        + " atk=" + (spawned.basicAttributes.Count > 0
                            ? spawned.basicAttributes[0].value.ToString() : "none"));
                }
            }
            return go;
        }

        private void Spawn(DDSystem dd, Hero hero, string itemName, string kind, int remain, int total)
        {
            try
            {
                GameObject go = InstantiateItem(itemName, hero.transform.position);
                if (go == null)
                {
                    Logger.LogWarning("instantiate failed: " + itemName);
                    return;
                }
                Item item = go.GetComponent<Item>();
                if (item == null)
                {
                    Logger.LogWarning("no Item component: " + itemName);
                    return;
                }
                Equipment equip = item as Equipment;
                if (equip != null)
                {
                    equip.EnchantAttributeIndex = GetBestEnchantIndex(dd);
                    EquipOptimizer.Attach(go);
                }
                DropItem(dd, hero, item, kind, remain, total);
            }
            catch (Exception ex)
            {
                Logger.LogError("spawn failed: " + itemName + " " + ex);
            }
        }

        private static int GetBestEnchantIndex(DDSystem dd)
        {
            if (dd.attrsMgr == null || dd.attrsMgr.attribute_enchant == null || dd.attrsMgr.attribute_enchant.Length == 0)
            {
                return -1;
            }
            Equipment.EquipAttribute[] arr = dd.attrsMgr.attribute_enchant;
            int bestAttack = -1;
            int bestAttackValue = int.MinValue;
            int bestAny = 0;
            int bestAnyValue = int.MinValue;
            for (int i = 0; i < arr.Length; i++)
            {
                Equipment.EquipAttribute attr = arr[i];
                if (attr == null)
                {
                    continue;
                }
                if (attr.value > bestAnyValue)
                {
                    bestAnyValue = attr.value;
                    bestAny = i;
                }
                if (attr.type == Equipment.EquipAttributeType.ATTACK && attr.value > bestAttackValue)
                {
                    bestAttackValue = attr.value;
                    bestAttack = i;
                }
            }
            return bestAttack >= 0 ? bestAttack : bestAny;
        }

        private void DropItem(DDSystem dd, Hero hero, Item item, string kind, int remain, int total)
        {
            try
            {
                if (dropItemMethod == null)
                {
                    dropItemMethod = typeof(BagSystem).GetMethod(
                        "DropItem",
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new[] { typeof(Item), typeof(bool) },
                        null);
                }
                if (dropItemMethod == null)
                {
                    Logger.LogWarning("BagSystem.DropItem not found");
                    return;
                }
                BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
                if (bag == null)
                {
                    Logger.LogWarning("bag system not found");
                    return;
                }
                dropItemMethod.Invoke(bag, new object[] { item, false });
                Logger.LogInfo("dropped " + kind + ": " + item.name + " (remaining " + remain + "/" + total + ")");
            }
            catch (Exception ex)
            {
                Logger.LogError("drop failed: " + ex);
            }
        }

        private readonly HashSet<string> grantingItems = new HashSet<string>();

        private void GrantPassive(Hero hero, string itemName)
        {
            // P1-7: 单项防重入, 浏览器连点不会重复
            if (!grantingItems.Add(itemName))
            {
                Logger.LogWarning("already granting: " + itemName);
                return;
            }
            StartCoroutine(GrantPassiveRoutine(hero, itemName));
        }

        private IEnumerator GrantPassiveRoutine(Hero hero, string itemName)
        {
            try
            {
                yield return GrantOne(hero, itemName);
            }
            finally
            {
                grantingItems.Remove(itemName);
            }
        }

        private IEnumerator GrantOne(Hero hero, string itemName)
        {
            if (hero == null)
            {
                yield break;
            }
            GameObject go = null;
            try
            {
                go = InstantiateItem(itemName, hero.transform.position);
            }
            catch (Exception ex)
            {
                Logger.LogError("grant instantiate failed: " + itemName + " " + ex);
                yield break;
            }
            if (go == null)
            {
                Logger.LogWarning("grant instantiate failed: " + itemName);
                yield break;
            }
            yield return null;
            Item item = go.GetComponent<Item>();
            Props props = item as Props;
            if (props == null)
            {
                Logger.LogWarning("not a props: " + itemName);
                yield break;
            }
            try
            {
                props.GetWithoutPick(hero.NetId);
                Logger.LogInfo("granted passive: " + itemName);
            }
            catch (Exception ex)
            {
                Logger.LogError("grant failed: " + itemName + " " + ex);
            }
        }

        private void GrantAllPassives(Hero hero)
        {
            if (granting)
            {
                return;
            }
            StartCoroutine(GrantAllPassivesRoutine(hero));
        }

        private IEnumerator GrantAllPassivesRoutine(Hero hero)
        {
            granting = true;
            grantProgress = "准备中...";
            DDSystem dd = DDSystem.Instance;
            int granted = 0;
            int skipped = 0;
            try
            {
                EnsurePools(dd);
                for (int i = 0; i < passiveEntries.Count; i++)
                {
                    // P1-7: 循环内重查 owned, 避免 bag 在循环中变化导致跳过/重复
                    HashSet<string> owned = new HashSet<string>();
                    BagSystem bag = dd.bagMgr.GetBagSystem(hero.NetId);
                    if (bag != null && bag.passive_props != null)
                    {
                        for (int j = 0; j < bag.passive_props.Count; j++)
                        {
                            Props p = bag.passive_props[j];
                            if (p != null)
                            {
                                owned.Add(p.itemName);
                            }
                        }
                    }
                    string name = passiveEntries[i].Name;
                    if (owned.Contains(name))
                    {
                        skipped++;
                        continue;
                    }
                    grantProgress = "获得被动 " + (i + 1) + "/" + passiveEntries.Count + "：" + passiveEntries[i].Label;
                    yield return GrantOne(hero, name);
                    granted++;
                    yield return null;
                }
            }
            finally
            {
                granting = false;
                grantProgress = "";
                Logger.LogInfo("grant all passives done: granted=" + granted + " skipped=" + skipped);
            }
        }

        private void SetBrowser(bool open)
        {
            if (showBrowser == open)
            {
                return;
            }
            showBrowser = open;
            if (open)
            {
                savedTimeScale = Time.timeScale;
                pausedByUs = true;
                Time.timeScale = 0f;
                savedCursorVisible = Cursor.visible;
                savedCursorLock = Cursor.lockState;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                Hero hero = GetHero();
                if (hero != null)
                {
                    EnsurePools(DDSystem.Instance, true);
                }
            }
            else
            {
                RestorePause();
            }
        }

        private void RestorePause()
        {
            if (!pausedByUs)
            {
                return;
            }
            pausedByUs = false;
            Time.timeScale = savedTimeScale;
            Cursor.visible = savedCursorVisible;
            Cursor.lockState = savedCursorLock;
        }

        private void OnGUI()
        {
            if (!showBrowser)
            {
                return;
            }
            EnsureStyles();
            windowRect = GUILayout.Window(918273, windowRect, DrawWindow, "Lost Castle 物品浏览器  (Ctrl+F6 关闭)", windowStyle);
        }

        private void EnsureStyles()
        {
            if (windowStyle != null)
            {
                return;
            }
            // P2-11: 跨平台字体 fallback (Windows 微软雅黑 / Linux Noto Sans CJK / Steam Deck)
            string[] fontNames = new[]
            {
                "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun",
                "Noto Sans CJK SC", "Noto Sans CJK", "WenQuanYi Micro Hei", "WenQuanYi Zen Hei",
                "Source Han Sans SC", "Source Han Sans CN", "Source Han Sans",
                "PingFang SC", "Hiragino Sans GB",
                "Arial Unicode MS", "DejaVu Sans", "Arial"
            };
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(fontNames, 15);
                // 验证字体真的被解析, 否则退到系统里第一个含 CJK 字形的字体
                if (uiFont == null || !FontHasCJK(uiFont))
                {
                    string[] allFonts = Font.GetOSInstalledFontNames();
                    for (int i = 0; i < allFonts.Length; i++)
                    {
                        string f = allFonts[i];
                        if (f == null) continue;
                        string lower = f.ToLowerInvariant();
                        if (lower.Contains("cjk") || lower.Contains("han") || lower.Contains("yahei")
                            || lower.Contains("ming") || lower.Contains("hei") || lower.Contains("song")
                            || lower.Contains("fang") || lower.Contains("kai") || lower.Contains("pingfang")
                            || lower.Contains("hiragino") || lower.Contains("wenquanyi"))
                        {
                            uiFont = Font.CreateDynamicFontFromOSFont(f, 15);
                            if (uiFont != null && FontHasCJK(uiFont)) break;
                        }
                    }
                }
            }
            catch
            {
                uiFont = null;
            }
            windowStyle = new GUIStyle(GUI.skin.window);
            tabStyle = new GUIStyle(GUI.skin.button);
            entryStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            searchStyle = new GUIStyle(GUI.skin.textField);
            if (uiFont != null)
            {
                windowStyle.font = uiFont;
                tabStyle.font = uiFont;
                entryStyle.font = uiFont;
                labelStyle.font = uiFont;
                searchStyle.font = uiFont;
            }
            windowStyle.fontSize = 15;
            tabStyle.fontSize = 14;
            entryStyle.fontSize = 14;
            labelStyle.fontSize = 14;
            searchStyle.fontSize = 14;
        }

        private static bool FontHasCJK(Font f)
        {
            try
            {
                if (f == null || f.fontNames == null || f.fontNames.Length == 0) return false;
                // CreateDynamicFontFromOSFont 返回的字体如果不支持 CJK, fontNames 里不会有任何中文名
                // 这里用 heuristic: fontNames 里出现了 "CJK"/"Han"/"YaHei"/"Hei" 就算过
                for (int i = 0; i < f.fontNames.Length; i++)
                {
                    string n = f.fontNames[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    string lower = n.ToLowerInvariant();
                    if (lower.Contains("cjk") || lower.Contains("han") || lower.Contains("yahei")
                        || lower.Contains("hei") || lower.Contains("song") || lower.Contains("ming")
                        || lower.Contains("fang") || lower.Contains("kai") || lower.Contains("pingfang")
                        || lower.Contains("hiragino") || lower.Contains("wenquanyi")
                        || lower.Contains("noto"))
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private List<ItemEntry> CurrentEntries()
        {
            switch (tab)
            {
                case 0: return weaponEntries;
                case 1: return armorEntries;
                case 2: return passiveEntries;
                default: return activeEntries;
            }
        }

        private List<ItemEntry> Filtered(List<ItemEntry> source)
        {
            if (string.IsNullOrEmpty(search))
            {
                return source;
            }
            string key = search.Trim().ToLowerInvariant();
            List<ItemEntry> result = new List<ItemEntry>();
            for (int i = 0; i < source.Count; i++)
            {
                ItemEntry e = source[i];
                if (e.Name.ToLowerInvariant().Contains(key) || e.Label.ToLowerInvariant().Contains(key))
                {
                    result.Add(e);
                }
            }
            return result;
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            TabButton("武器 (" + weaponEntries.Count + ")", 0);
            TabButton("护甲 (" + armorEntries.Count + ")", 1);
            TabButton("被动 (" + passiveEntries.Count + ")", 2);
            TabButton("主动 (" + activeEntries.Count + ")", 3);
            GUILayout.FlexibleSpace();
            GUI.enabled = !granting;
            if (GUILayout.Button("一键获得所有被动", tabStyle, GUILayout.Width(150), GUILayout.Height(28)))
            {
                Hero hero = GetHero();
                if (hero != null)
                {
                    GrantAllPassives(hero);
                }
            }
            if (GUILayout.Button("关闭", tabStyle, GUILayout.Width(58), GUILayout.Height(28)))
            {
                SetBrowser(false);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", labelStyle, GUILayout.Width(52));
            string newSearch = GUILayout.TextField(search == null ? "" : search, searchStyle);
            if (newSearch != search)
            {
                search = newSearch;
                scroll = Vector2.zero;
            }
            if (GUILayout.Button("清空", tabStyle, GUILayout.Width(60)))
            {
                search = "";
                scroll = Vector2.zero;
            }
            GUILayout.EndHorizontal();

            if (tab == 2)
            {
                GUILayout.Label("点击被动直接获得（不落地）；装备/主动点击后掉落在脚下。", labelStyle);
            }
            else
            {
                GUILayout.Label("点击条目刷出到脚下，装备自动带最高紫字与最优黄字。", labelStyle);
            }

            List<ItemEntry> source = CurrentEntries();
            List<ItemEntry> list = Filtered(source);
            GUILayout.Label("共 " + list.Count + " / " + source.Count + " 项", labelStyle);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < list.Count; i++)
            {
                ItemEntry e = list[i];
                string text = e.Label == e.Name ? e.Name : e.Label + "   (" + e.Name + ")";
                if (GUILayout.Button(text, entryStyle, GUILayout.Height(26)))
                {
                    SpawnFromBrowser(e.Name);
                }
            }
            GUILayout.EndScrollView();

            if (granting)
            {
                GUILayout.Label(grantProgress, labelStyle);
            }
            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void TabButton(string text, int index)
        {
            bool isOn = tab == index;
            if (GUILayout.Button(isOn ? "> " + text : "  " + text, tabStyle, GUILayout.Height(28), GUILayout.Width(120)))
            {
                if (tab != index)
                {
                    tab = index;
                    scroll = Vector2.zero;
                }
            }
        }

        private void SpawnFromBrowser(string itemName)
        {
            DDSystem dd = DDSystem.Instance;
            Hero hero = GetHero();
            if (dd == null || hero == null)
            {
                return;
            }
            EnsurePools(dd);
            if (tab == 2)
            {
                GrantPassive(hero, itemName);
                return;
            }
            string kind = tab == 0 ? "weapon" : (tab == 1 ? "armor" : "active");
            Spawn(dd, hero, itemName, kind, -1, CurrentEntries().Count);
        }
    }

}
