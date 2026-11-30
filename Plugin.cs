using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostCastleDebug
{
    [BepInPlugin("local.lostcastle.debug", "Lost Castle Debug Keys", "2.7.3")]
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
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info)));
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
                dest.Add(new ItemEntry(info.itemName, SafeShowName(info)));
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

    internal sealed class ItemEntry
    {
        internal readonly string Name;
        internal readonly string Label;

        internal ItemEntry(string name, string label)
        {
            Name = name;
            Label = label;
        }
    }

    internal sealed class EquipOptimizer : MonoBehaviour
    {
        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("LostCastleDebug.EquipOptimizer");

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
                Log.LogWarning("optimize failed: " + ex);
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
                Log.LogWarning("no positive rare attribute found for " + equipment.itemName);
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
            Log.LogInfo("append attrs of " + equipment.itemName + " ->" + desc);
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
                Log.LogInfo("attr " + tag + ": null");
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
            Log.LogInfo(text);
        }
    }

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
                if (targetName == "Sword Of Justice" || targetName == "God Sword")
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

    internal static class BossTools
    {
        private static MethodInfo monsterDieMethod;
        private static FieldInfo isHadDeadField;
        private static readonly HashSet<string> settledBosses = new HashSet<string>();

        internal static void ForceBossDeath(BepInEx.Logging.ManualLogSource log)
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.stageCtrl == null || dd.stageCtrl.cur_stage == null || dd.stageCtrl.cur_stage.monster_layer == null)
            {
                return;
            }
            BossAI[] bosses = dd.stageCtrl.cur_stage.monster_layer.GetComponentsInChildren<BossAI>(true);
            for (int i = 0; i < bosses.Length; i++)
            {
                BossAI boss = bosses[i];
                if (boss == null)
                {
                    continue;
                }
                Monster monster = boss.GetComponent<Monster>();
                if (monster != null && !IsHadDead(monster))
                {
                    InvokeMonsterDie(monster);
                    if (log != null)
                    {
                        log.LogInfo("force killed boss: " + monster.name);
                    }
                }
                else if (monster != null && settledBosses.Add(monster.name))
                {
                    BossKilledSub.GetInstance().BossKilled(monster);
                    if (log != null)
                    {
                        log.LogInfo("force settle boss: " + monster.name);
                    }
                }
                else if (monster == null)
                {
                    boss.BossDie();
                    if (log != null)
                    {
                        log.LogInfo("force boss die (no monster): " + boss.name);
                    }
                }
            }
        }

        internal static bool KillAllProperly()
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.stageCtrl == null || dd.stageCtrl.cur_stage == null || dd.stageCtrl.cur_stage.monster_layer == null)
            {
                return false;
            }
            Monster[] monsters = dd.stageCtrl.cur_stage.monster_layer.GetComponentsInChildren<Monster>();
            for (int i = 0; i < monsters.Length; i++)
            {
                Monster monster = monsters[i];
                if (monster != null && !IsHadDead(monster))
                {
                    InvokeMonsterDie(monster);
                }
            }
            return true;
        }

        private static bool IsHadDead(Monster monster)
        {
            if (isHadDeadField == null)
            {
                isHadDeadField = typeof(Monster).GetField("isHadDead", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (isHadDeadField == null)
            {
                return false;
            }
            return (bool)isHadDeadField.GetValue(monster);
        }

        private static void InvokeMonsterDie(Monster monster)
        {
            if (monsterDieMethod == null)
            {
                monsterDieMethod = typeof(Monster).GetMethod("MonsterDie", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (monsterDieMethod != null)
            {
                monsterDieMethod.Invoke(monster, null);
            }
        }
    }

    [HarmonyPatch(typeof(TestThings), "CleanScene")]
    internal static class CleanSceneBossPatch
    {
        private static bool Prefix()
        {
            return !BossTools.KillAllProperly();
        }
    }

    [HarmonyPatch(typeof(HeroBase), "GetArmorSpeed")]
    internal static class ArmorSpeedTipPatch
    {
        private static bool Prefix(ref float __result)
        {
            // P2-10 + P3-13: 由 Config 控制, 默认关闭
            if (DebugPlugin.ArmorSpeedEnabled == null || !DebugPlugin.ArmorSpeedEnabled.Value) return true;
            __result = 5f;
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroBase), "ResetHardValueByArmor")]
    internal static class ArmorMoveSpeedPatch
    {
        private static void Postfix(HeroBase __instance)
        {
            if (__instance == null) return;
            // P2-10: 默认 -1f 关闭, 用户开启则覆盖
            if (DebugPlugin.ArmorMoveSpeedOverride == null || DebugPlugin.ArmorMoveSpeedOverride.Value < 0f) return;
            __instance.MoveSpeed = DebugPlugin.ArmorMoveSpeedOverride.Value;
        }
    }

    [HarmonyPatch(typeof(ActionInfo), "UsedSkill")]
    internal static class NoSkillCdPatch
    {
        private static void Postfix(ActionInfo __instance)
        {
            // P3-13: 默认关闭
            if (DebugPlugin.NoSkillCdEnabled == null || !DebugPlugin.NoSkillCdEnabled.Value) return;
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
                    __instance.CurChargeValue = __instance.MaxChargeValue;
                    return;
                }
            }
        }

    }

    [HarmonyPatch(typeof(HeroBase), "UseSkill")]
    internal static class GodSwordComboPatch
    {
        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("LC-Combo");

        private static void Postfix(HeroBase __instance, bool __result)
        {
            Equipment eq = __instance != null ? __instance.Weapon : null;
            Log.LogInfo("[COMBO] useskill result=" + __result + " weapon="
                + (eq != null ? eq.itemName : "null") + " cat="
                + (eq != null ? eq.category.ToString() : "-"));
            if (__result)
            {
                GodSwordCombo.TryStart(__instance);
            }
        }
    }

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
        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("LC-Combo");

        private static readonly HashSet<int> Running = new HashSet<int>();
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
        private static bool skillsResolved;

        // P0-3: 换关时重置所有技能引用, 避免 ActionMgr 重建后引用失效
        internal static void ResetCache()
        {
            Running.Clear();
            KeepAlive.Clear();
            holySkill = null;
            justiceSkill = null;
            explosionSkill = null;
            dashSkill = null;
            skillsResolved = false;
            cachedCreatures = null;
            cachedCreaturesAt = 0f;
        }

        internal static bool IsGodSword(HeroBase hero)
        {
            Equipment eq = hero != null ? hero.Weapon : null;
            return eq != null && eq.itemName == "God Sword";
        }

        internal static void TryStart(HeroBase hero)
        {
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.GodSwordComboEnabled == null || !DebugPlugin.GodSwordComboEnabled.Value) return;
            if (!IsGodSword(hero))
            {
                return;
            }
            int id = hero.GetInstanceID();
            if (!Running.Add(id))
            {
                return;
            }
            Log.LogInfo("[COMBO] start hero=" + hero.name);
            ComboRunner.Instance.StartCoroutine(Routine(hero, id));
        }

        private static IEnumerator Routine(HeroBase hero, int id)
        {
            Animator animator = hero.anim != null ? hero.anim.animator : hero.GetComponent<Animator>();
            ActionInfo original = hero.Skill;
            AnimationClip originalClip = original != null ? original.anim_clip : null;
            try
            {
                if (animator == null)
                {
                    yield break;
                }
                yield return new WaitForSeconds(StageWait(originalClip, 1f, 0.1f));
                Log.LogInfo("[COMBO] stage=1 clip=" + (originalClip != null ? originalClip.name : "null")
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
                if (animator != null && originalClip != null)
                {
                    SetSkillClip(animator, originalClip);
                }
                Running.Remove(id);
                Log.LogInfo("[COMBO] finished");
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
                Log.LogInfo("[COMBO] stage=" + stage + " clip=" + clip.name + " len=" + clip.length
                    + " hitAt=" + hitAt);
                yield return new WaitForSeconds(hitAt);
            }
            else
            {
                Log.LogWarning("[COMBO] stage " + stage + " clip missing, damage only");
            }
            ActionInfo used = skill != null ? skill : fallback;
            bool nativeHandled = stage == 4 && TrySpawnAura(hero, used);
            if (!nativeHandled)
            {
                Strike(hero, used, stage);
            }
            if (stage == 3)
            {
                ComboRunner.Instance.StartCoroutine(RainRoutine(hero, used, 8));
            }
            if (stage == 4 && !nativeHandled)
            {
                EmitExplosionVisuals(hero, used);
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
                Log.LogWarning("[COMBO] animator is not AnimatorOverrideController");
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
                    Log.LogWarning("[AURA] prefab null for " + skill.name);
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
                    Log.LogWarning("[AURA] spawn failed: " + prefab.name);
                    return false;
                }
                go.name = go.name.Replace("(Clone)", "");
                NeutralizeAuraSelfDamage(go, hero);
                Log.LogInfo("[AURA] spawned=" + prefab.name + " team=" + token.TeamType
                    + " heroTeam=" + hero.MyTeamType
                    + " srcTeam=" + (src != null ? src.attacker_team_type : Creature.TeamType.Team_1));
                return true;
            }
            catch (System.Exception ex)
            {
                Log.LogWarning("[AURA] failed: " + ex);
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
                Log.LogInfo("[AURA] aura self damageObject disabled");
            }
            catch (System.Exception ex)
            {
                Log.LogWarning("[AURA] neutralize failed: " + ex.Message);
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
            Log.LogInfo("[COMBO] dash=" + Describe(dashSkill) + " holy=" + Describe(holySkill)
                + " justice=" + Describe(justiceSkill) + " explode=" + Describe(explosionSkill));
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
            Log.LogWarning("[COMBO] skill not found: " + displayName);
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
                Log.LogWarning("[COMBO] stage " + stage + " failed: " + ex);
            }
        }

        private static int DealDamage(HeroBase hero, ActionInfo skill, Vector3 center, float radius, string tag)
        {
            int dir = hero.getDir() >= 0 ? 1 : -1;
            int attack = hero.propertiesInspector.attack;
            float factor = skill.Damage;
            if (factor <= 0.01f)
            {
                factor = hero.Skill != null && hero.Skill.Damage > 0.01f ? hero.Skill.Damage : 1f;
            }
            int damage = Mathf.Max(1, Mathf.RoundToInt((float)attack * factor * hero.attack_damage_factor));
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
                        Log.LogInfo("[COMBO] debuff-path damage " + realDamage + " on " + c.name
                            + " hp=" + c.propertiesInspector.CurrentHp);
                    }
                    catch (System.Exception ex)
                    {
                        Log.LogWarning("[COMBO] debuff-path failed: " + ex.Message);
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
            Log.LogInfo("[COMBO] " + tag + " skill=" + skill.name + " dmg=" + damage
                + " crit=" + isCritical + " hit=" + hit + " radius=" + radius + " dir=" + dir
                + " scanned=" + allList.Count + " hits=" + hits);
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
                Log.LogInfo("[COMBO] force base damage " + damage + " on " + c.name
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
                Log.LogWarning("[COMBO] force damage failed: " + ex.Message);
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
                        Log.LogInfo("[COMBO] force MonsterDie after ForceCreatureDamage: " + c.name);
                        return;
                    }
                }
                // 通用 Creature.die 兜底
                System.Reflection.MethodInfo die = typeof(Creature).GetMethod("die",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (die != null)
                {
                    die.Invoke(c, null);
                    Log.LogInfo("[COMBO] force Creature.die after ForceCreatureDamage: " + c.name);
                }
            }
            catch (System.Exception ex)
            {
                Log.LogWarning("[COMBO] force cleanup failed: " + ex.Message);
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
            Log.LogInfo("[RAIN] count=" + points.Count + " targets=" + targets.Count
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
            Log.LogInfo("[RAIN] impact after " + elapsed.ToString("0.00") + "s");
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

        private static void EmitExplosionVisuals(HeroBase hero, ActionInfo skill)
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
                if (dd == null || dd.effectsMgr == null)
                {
                    Log.LogWarning("[BOOM] effectsMgr missing");
                    return;
                }
                int dir = hero.getDir() >= 0 ? 1 : -1;
                Vector3 p = hero.transform.position;
                List<Vector3> pts = new List<Vector3>();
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
                int spawned = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    GameObject go = dd.effectsMgr.getEffectByName(eff);
                    if (go == null)
                    {
                        continue;
                    }
                    go.transform.position = pts[i];
                    NeutralizeDamage(go);
                    spawned++;
                }
                Log.LogInfo("[BOOM] eff=" + eff + " spawned=" + spawned + " radius=" + ringRadius);
            }
            catch (System.Exception ex)
            {
                Log.LogWarning("[BOOM] failed: " + ex.Message);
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
                Log.LogWarning("[BOOM] neutralize failed: " + ex.Message);
            }
        }

        private static void SpawnEffect(ActionInfo skill, HeroBase hero, int dir)
        {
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
    }

    internal static class MonsterDieTracePatch
    {
        private static readonly BepInEx.Logging.ManualLogSource Trace =
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace");

        private static void Postfix(Monster __instance)
        {
            Trace.LogInfo("[TRACE] MonsterDie " + __instance.name + " boss=" + __instance.m_isBoss
                + " dead=" + __instance.isHadDead);
        }
    }

    [HarmonyPatch(typeof(Monster), "die")]
    internal static class MonsterDieTrace2Patch
    {
        private static void Postfix(Monster __instance)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] die " + __instance.name
                + " boss=" + __instance.m_isBoss + " dead=" + __instance.isHadDead);
        }
    }

    [HarmonyPatch(typeof(BossAI), "BossDie")]
    internal static class BossDieTracePatch
    {
        private static void Postfix(BossAI __instance)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] BossDie "
                + __instance.gameObject.name + " ai=" + __instance.GetType().Name);
        }
    }

    [HarmonyPatch(typeof(BossKilledSub), "BossKilled")]
    internal static class BossKilledTracePatch
    {
        private static void Postfix(Monster m)
        {
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace").LogInfo("[TRACE] BossKilled notified: "
                + (m == null ? "null" : m.name));
        }
    }

    [HarmonyPatch(typeof(BossStageCtrl), "Update")]
    internal static class BossStageTracePatch
    {
        private static readonly BepInEx.Logging.ManualLogSource Trace =
            BepInEx.Logging.Logger.CreateLogSource("LC-Trace");
        private static float nextTime;
        private static float allDeadSince = -1f;
        private static int allDeadPhase = 0;
        private static readonly HashSet<string> recoveredBosses = new HashSet<string>();
        private static string chapter4ForcedStage = "";

        // P0-3: 换关时清 recovered 集合
        internal static void ResetRecovered()
        {
            recoveredBosses.Clear();
            allDeadSince = -1f;
            allDeadPhase = 0;
            chapter4ForcedStage = "";
        }

        // P1-6: 可通过 BepInExConfig 扩展. 默认列表与原硬编码一致
        // "AI_Boss_EvilHunter_P2", "AI_Boss_DemonLord_Final", "AI_Boss_EvilEarl_P3"
        private static readonly string[] ExitWayNearBosses = new[]
        {
            "AI_Boss_EvilHunter_P2",
            "AI_Boss_DemonLord_Final",
            "AI_Boss_EvilEarl_P3"
        };

        private static void ForceChapter4Exit()
        {
            try
            {
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc == null || sc.cur_stage == null)
                {
                    return;
                }
                if (sc.cur_stage.level != StageLevel.level_4 && sc.cur_stage.level != StageLevel.level_hidden)
                {
                    return;
                }
                string sn = sc.cur_stage.name;
                if (sn == chapter4ForcedStage)
                {
                    return;
                }
                if (sc.cur_stage.exit_ways == null || sc.cur_stage.exit_ways.Count == 0)
                {
                    Trace.LogWarning("[FIX] chapter4 no exit way");
                    return;
                }
                StageWay way = sc.cur_stage.exit_ways[0];
                if (way == null)
                {
                    Trace.LogWarning("[FIX] chapter4 exit way null");
                    return;
                }
                chapter4ForcedStage = sn;
                Trace.LogInfo("[FIX] " + sc.cur_stage.level + " force exit, scene=" + way.to_scene_name);
                sc.StageWayActive(way);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] chapter4 force exit failed: " + ex.Message);
            }
        }

        private static void PlayBossDieAnim(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.FieldInfo f = null;
                while (t != null && f == null)
                {
                    f = t.GetField("monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (f == null)
                    {
                        f = t.GetField("_monsterAnim", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    }
                    t = t.BaseType;
                }
                object anim = f == null ? null : f.GetValue(ai);
                if (anim == null)
                {
                    Trace.LogWarning("[FIX] no monsterAnim field on " + ai.GetType().Name);
                    return;
                }
                System.Reflection.MethodInfo die = anim.GetType().GetMethod("die", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
                if (die == null)
                {
                    Trace.LogWarning("[FIX] no die() on " + anim.GetType().Name);
                    return;
                }
                die.Invoke(anim, null);
                Trace.LogInfo("[FIX] played die anim " + ai.GetType().Name);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] play die anim failed: " + ex.Message);
            }
        }

        private static void InvokeBossDieOver(BossAI ai)
        {
            try
            {
                System.Type t = ai.GetType();
                System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                System.Reflection.MethodInfo mi = t.GetMethod("EvtDieOver", bf);
                if (mi == null)
                {
                    mi = t.GetMethod("EvilHunterDieOver", bf);
                }
                if (mi != null)
                {
                    mi.Invoke(ai, null);
                    Trace.LogInfo("[FIX] invoked " + mi.Name + " on " + t.Name);
                    return;
                }
                RestoreInputLayer();
                Trace.LogInfo("[FIX] no dieOver method on " + t.Name + ", input restored");
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] invoke dieOver failed: " + ex.Message);
                RestoreInputLayer();
            }
        }

        private static void RestoreInputLayer()
        {
            try
            {
                if (DDSystem.Instance != null && DDSystem.Instance.inputCtrl != null)
                {
                    DDSystem.Instance.inputCtrl.inputLayer = InputController.InputLayer.GAME;
                }
            }
            catch (System.Exception)
            {
            }
        }

        private static void PlaceExitWaysNear(BossAI ai)
        {
            try
            {
                // P1-6: 用列表 + 相对位置偏移, 支持 Config.BossExitOffsetX 覆盖
                string tn = ai.GetType().Name;
                bool matched = false;
                for (int i = 0; i < ExitWayNearBosses.Length; i++)
                {
                    if (tn == ExitWayNearBosses[i]) { matched = true; break; }
                }
                if (!matched)
                {
                    return;
                }
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc != null && sc.cur_stage != null
                    && (sc.cur_stage.level == StageLevel.level_4 || sc.cur_stage.level == StageLevel.level_hidden))
                {
                    return;
                }
                if (sc == null || sc.cur_stage == null || sc.cur_stage.exit_ways == null)
                {
                    Trace.LogWarning("[FIX] no stage / exit_ways");
                    return;
                }
                // P1-6: 相对玩家或 Boss 位置偏移, 避免硬编码 (18,0,0) 落进墙里
                Vector3 center = ai.transform.position;
                float offsetX = DebugPlugin.BossExitOffsetX != null ? DebugPlugin.BossExitOffsetX.Value : 18f;
                int n = sc.cur_stage.exit_ways.Count;
                for (int i = 0; i < n; i++)
                {
                    StageWay way = sc.cur_stage.exit_ways[i];
                    if (way != null)
                    {
                        way.transform.position = center + new Vector3(offsetX, 0f, 0f);
                    }
                }
                Trace.LogInfo("[FIX] exit_ways=" + n + " moved near " + tn
                    + " center=" + center + " offsetX=" + offsetX);
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[FIX] place exit failed: " + ex.Message);
            }
        }

        private static bool HasLivingBossInStage()
        {
            try
            {
                GameStageCtrl sc = DDSystem.Instance == null ? null : DDSystem.Instance.stageCtrl;
                if (sc == null || sc.cur_stage == null || sc.cur_stage.monster_layer == null)
                {
                    return false;
                }
                Monster[] arr = sc.cur_stage.monster_layer.GetComponentsInChildren<Monster>(true);
                for (int i = 0; i < arr.Length; i++)
                {
                    Monster m = arr[i];
                    if (m == null || !m.m_isBoss || !m.IsAlive)
                    {
                        continue;
                    }
                    if (m.photonView != null && m.photonView.isActived)
                    {
                        return true;
                    }
                }
            }
            catch (System.Exception)
            {
            }
            return false;
        }

        private static void Postfix(BossStageCtrl __instance)
        {
            // P3-13: Config 开关, 默认开启
            if (DebugPlugin.BossForceExitEnabled == null || !DebugPlugin.BossForceExitEnabled.Value) return;

            float now = UnityEngine.Time.unscaledTime;
            if (now < nextTime)
            {
                return;
            }
            nextTime = now + 1f;
            try
            {
                List<Monster> list = HarmonyLib.Traverse.Create(__instance)
                    .Field("boss_list").GetValue<List<Monster>>();
                if (list == null)
                {
                    return;
                }
                string s = "";
                bool allDead = list.Count > 0;
                for (int i = 0; i < list.Count; i++)
                {
                    Monster m = list[i];
                    if (m == null)
                    {
                        s += "[null]";
                        allDead = false;
                        continue;
                    }
                    bool active = m.photonView != null && m.photonView.isActived;
                    if (!active || m.IsAlive)
                    {
                        allDead = false;
                    }
                    s += "[" + m.name + " alive=" + m.IsAlive + " pv=" + active
                        + " had=" + m.isHadDead + "]";
                }
                HarmonyLib.Traverse t = HarmonyLib.Traverse.Create(__instance);
                bool isBossDie = t.Field("isBossDie").GetValue<bool>();
                Trace.LogInfo("[TRACE] bosslist " + s + " isBossDie=" + isBossDie
                    + " gameOver=" + GameSettingMgr.singleton.isGameOver
                    + " sceneOver=" + (DDSystem.Instance != null && DDSystem.Instance.stageCtrl != null
                        && DDSystem.Instance.stageCtrl.isEveryClientsLoadSceneOver));
                if (!allDead)
                {
                    allDeadSince = -1f;
                    return;
                }
                if (allDeadSince < 0f)
                {
                    allDeadSince = now;
                    allDeadPhase++;
                    return;
                }
                if (HasLivingBossInStage())
                {
                    Trace.LogInfo("[FIX] another boss/phase still alive, skip repair");
                    allDeadSince = -1f;
                    return;
                }
                float needWait = isBossDie ? (allDeadPhase <= 1 ? 8f : 6f) : 20f;
                if (now - allDeadSince > needWait)
                {
                    List<Monster> snapshot = new List<Monster>(list);
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        Monster m = snapshot[i];
                        if (m == null || recoveredBosses.Contains(m.name))
                        {
                            continue;
                        }
                        if (!m.isHadDead)
                        {
                            try
                            {
                                System.Reflection.MethodInfo md = typeof(Monster).GetMethod("MonsterDie",
                                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                if (md == null)
                                {
                                    Trace.LogWarning("[FIX] no MonsterDie method");
                                    continue;
                                }
                                md.Invoke(m, null);
                                recoveredBosses.Add(m.name);
                                Trace.LogInfo("[FIX] forced MonsterDie " + m.name);
                            }
                            catch (System.Exception ex)
                            {
                                Trace.LogWarning("[FIX] force MonsterDie failed " + m.name + ": " + ex);
                            }
                            continue;
                        }
                        BossAI ai = m.GetComponent<BossAI>();
                        if (ai == null)
                        {
                            ai = m.GetComponentInChildren<BossAI>(true);
                        }
                        if (ai == null)
                        {
                            Trace.LogWarning("[FIX] no BossAI on " + m.name);
                            recoveredBosses.Add(m.name);
                            continue;
                        }
                        try
                        {
                            ai.BossDie();
                            recoveredBosses.Add(m.name);
                            Trace.LogInfo("[FIX] replayed BossDie " + m.name);
                        }
                        catch (System.Exception ex)
                        {
                            Trace.LogWarning("[FIX] BossDie failed " + m.name + ": " + ex);
                            recoveredBosses.Add(m.name);
                            PlayBossDieAnim(ai);
                        }
                        if (!isBossDie)
                        {
                            Trace.LogInfo("[FIX] boss fight not ended yet (phase pending), replay death only: " + m.name);
                            continue;
                        }
                        PlaceExitWaysNear(ai);
                        InvokeBossDieOver(ai);
                        if (ai.GetType().Name == "AI_Boss_DeathLord_II")
                        {
                            PlayBossDieAnim(ai);
                        }
                    }
                }
                if (now - allDeadSince > 45f || (isBossDie && now - allDeadSince > 30f))
                {
                    ForceChapter4Exit();
                }
            }
            catch (System.Exception ex)
            {
                Trace.LogWarning("[TRACE] bosslist error " + ex);
            }
        }
    }
}
