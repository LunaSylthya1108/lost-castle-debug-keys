# Lost Castle Debug Keys

基于 BepInEx 5 的《Lost Castle（失落城堡）》调试/辅助插件，覆盖 **属性刷满、Boss 连招、Boss 卡关修复、物品浏览器、一键被动、无技能 CD、移速加成** 等功能。

各功能的默认值见下表，可在 `BepInEx/config/local.lostcastle.debug.cfg` 或「调试开关」页中调整。

---

## 功能清单

| 模块 | 默认 | 说明 |
| --- | --- | --- |
| **F2 总调试面板** | ✅ 开 | 单窗口整合 物品/角色/关卡/开关/日志/性能 六个页签 |
| **物品浏览器** | ✅ 开 | 列出全部武器/防具/被动/主动，点击即刷；`♥` 收藏置顶 |
| **F9 属性刷满** | 读 | 选中物品后，生成满属性版本（仅对调试实例生效） |
| **敌人血条** | ✅ 开 | 在小怪与 Boss 脚下显示血条与 当前生命/最大生命；友军、死亡及镜头外单位不显示 |
| **God/Holy Sword 强化连段** | ✅ 开 | 保留武器原生技能，随后追加处决、圣剑、剑雨与 25 发范围魔爆；技能期间获得星钢系列原生「不朽守护」，连段结束即移除 |
| **Holy Sword 属性强化** | ✅ 开 | 保留单手剑分类、原技能和动画；属性对齐 God Sword 强化预设：攻击 150、防御 80、暴击 90、冷却缩减 60、移速 20，正常掉落与调试生成均生效 |
| **God/Holy Sword 狂暴** | ✅ 开 | 手持 God Sword 或 Holy Sword 时自动附加狂暴：伤害/移速/攻速提升 + 光环特效，换武器/死亡自动撤销 |
| **炼狱模式** | ✅ 开 | 比噩梦更狠：敌人生命 ×3、速度 +40%、伤害 ×1.5，玩家伤害 ×0.7；所有原生上限为 9 的道具堆叠上限提升到 99；每次清房保底掉落 4 个普通黄金宝箱（`goldenChest`，非黄金大宝箱）与 1 个随机被动 |
| **噩梦 NPC 联动** | ✅ 开 | 在噩梦祭坛/NPC 选择噩梦时自动开启炼狱模式 |
| **危机合约** | ✅ 可调 | 28 条可叠加词条（常规与专属等级、3 级时限及 0/1 开关），总风险 118，独立合约界面 |
| **掉落与被动调试** | ✅ 可调 | 6 米内非商店掉落物自动拾取：不拾武器/防具，消耗品、药水、投掷物满堆叠即停，背包格子满后只叠已有且未满的道具；四色宝石（红蓝黄紫）自动拾取、堆叠上限 999 且不占背包格子；同名被动可重复入包并按实例叠加 |
| **章节与场景直达** | ✅ 开 | 跳关页可选择当前出口，或跨章节选择普通场景、奖励房与 Boss；支持第五章、隐藏关、冰窟和废墟，使用原生场景加载流程 |
| **解锁帧率** | ✅ 开 | 关闭垂直同步 + 强制 `targetFrameRate`（默认 240，可在面板内调） |
| **Force Creature Damage** | ❌ 关 | 强制扣血，开启后会补调 `MonsterDie/Creature.die` 走完整死亡流程 |
| **无技能 CD** | ❌ 关 | 技能立即可释放 |
| **护甲移速加成** | ❌ 关 | Config 里 `MoveSpeedOverride=-1f` 关闭，设正数启用 |
| **Boss Force Exit** | ✅ 开 | 多阶段 Boss 卡关时在倒地处放置出口 |
| **一键被动** | 读 | 浏览器里 `[All Passives]` 按钮 |

---

## 总调试面板与快捷键

单个面板（`F2` 开关）包含六个页签：物品 / 角色 / 关卡 / 调试开关 / 日志 / 性能，打开时自动暂停游戏。

| 按键 | 功能 |
| --- | --- |
| `F2` | 打开/关闭总调试面板（不带 Ctrl/Shift 时） |
| `Ctrl + F6` | 打开面板并切到「物品」 |
| `Ctrl + F9` | 打开面板并切到「角色」 |
| `Ctrl + Shift + F12` | 打开面板并切到「关卡」 |
| `Ctrl + Shift + L` | 打开面板并切到「日志」 |
| `Ctrl + Shift + P` | 打开面板并切到「性能」 |
| `Ctrl + F11` | 强制 Boss 死亡（走完整结算流程） |
| `Ctrl + Shift + F11` | 清场（击杀非 Boss 怪） |
| `Ctrl + F3` | 时间倍速 0.5x / 1x / 2x / 4x 循环 |
| `Ctrl + F5` | 重载配置文件 |
| `Ctrl + Shift + D` | 瞬移到鼠标位置 |
| `Ctrl + F2` | 导出物品列表到 `BepInEx/Export` |
| `Control + Shift + J` | 释放 God/Holy Sword 强化连段（需 Config 开启，保留原生技能） |
| `Shift + 点击物品` | 一次刷 5 个 |
| `点击 ♥` | 收藏/取消收藏（收藏项自动置顶） |

> 「调试开关」页可直接勾选所有作弊项，点击即写入配置文件，无需手动编辑 cfg。

---

## 目录结构（v2.7.4 起）

```
Plugin.cs                       BepInPlugin 入口 + DebugPlugin 主类 + SingleLog 日志统一
Core/ItemEntry.cs               浏览器里单条物品的 UI 数据
MaxStat/EquipOptimizer.cs       属性池构建、best 属性聚合
MaxStat/MaxStatTool.cs          WriteMax / WriteJustice、缓存管理、Apply 计划
BossFix/BossTools.cs            ForceBossDeath、KillAllProperly 反射封装
Combo/GodSwordCombo.cs          God/Holy Sword 强化连段 + ComboRunner 协程
Core/LunaticMode.cs             炼狱模式、危机合约与清房奖励主逻辑
Patches/LunaticPatches.cs       敌人属性、进攻欲望、噩梦变体等 HarmonyPatch
Patches/Patches.cs              武器强化、Boss 流程、角色与其他 HarmonyPatch
LostCastleDebug.csproj          项目文件
dist/LostCastleDebug.dll        编译产物
```

### 关键设计

- **不污染 Resources.Load prefab**：WriteMax/WriteJustice 只操作已生成的 Equipment 实例；Holy Sword 在自身 `Equipment.Start` 后应用强化，不修改全局武器资源、技能引用或武器分类。
- **不泄漏 EquipmentInfo.intro**：已删除 SyncInfo 调用，图鉴/商店文案不受调试注入影响。
- **静态缓存随场景失效**：`OnSceneLoaded` 统一调用 `MaxStatTool.ResetCache()`、`GodSwordCombo.ResetCache()`、`GodSwordBerserk.Reset()`、`EquipOptimizer.ResetLogged()`、`BossStageTracePatch.ResetRecovered()`。
- **日志统一单入口**：所有模块通过 `SingleLog.Log.LogInfo/Warning/Error` 写日志，BepInEx 中只产生一条 `[LostCastleDebug]` 日志源。

---

## BepInEx 配置项

首次运行自动生成 `BepInEx/config/local.lostcastle.debug.cfg`：

| Section | Key | 默认 | 说明 |
| --- | --- | --- | --- |
| `Debug` | `ForceDamage` | `false` | 强制扣血（连招内调用），开启后补走死亡流程 |
| `Debug` | `NoSkillCd` | `false` | 技能无冷却 |
| `Debug` | `ArmorSpeed` | `false` | 强制护甲移速（UI 显示层） |
| `Debug` | `ArmorMoveSpeedOverride` | `-1.0` | 实际 MoveSpeed，-1 关闭，建议 `5.0` |
| `Debug` | `GodSwordCombo` | `true` | God/Holy Sword 原生技能后的强化连段 |
| `Debug` | `GodSwordBerserk` | `true` | 持 God Sword 或 Holy Sword 时附加狂暴 |
| `Debug` | `GodSwordBerserkDamage` | `1.5` | 狂暴伤害倍率（1.5 = +50%） |
| `Debug` | `GodSwordBerserkSpeed` | `0.3` | 狂暴速度加成（0.3 = +30%） |
| `Debug` | `MaxStatOverride` | `true` | F9 属性刷满 |
| `Cheats` | `AutoPickup` | `false` | 每 0.15 秒原生拾取 6 米内非商店掉落物 |
| `Cheats` | `RepeatPassivePickup` | `false` | 同名被动绕过原生去重，独立实例加入 `passive_props` 并叠加逐实例效果 |
| `Cheats` | `ShowMonsterHealth` | `true` | 小怪与 Boss 脚下血条及生命数值，可在调试开关页切换 |
| `Debug` | `BossForceExit` | `true` | Boss 卡关时在倒地处放置出口 |
| `Debug` | `BossExitOffsetX` | `18.0` | 出口相对 Boss 死亡位置的 X 偏移 |
| `Debug` | `ExitWayNearBosses` | `AI_Boss_EvilHunter_P2,AI_Boss_DemonLord_Final,AI_Boss_EvilEarl_P3` | 需要放置出口的 Boss 类名，逗号分隔 |
| `Performance` | `UnlockFrameRate` | `true` | 关闭垂直同步并强制目标帧率 |
| `Performance` | `TargetFrameRate` | `240` | 目标帧率（60~360） |
| `Lunatic` | `Enabled` | `true` | 炼狱模式总开关 |
| `Lunatic` | `EnemyHpMult` | `3` | 敌人最大生命倍率（刷新时生效） |
| `Lunatic` | `EnemySpeedAdd` | `0.4` | 敌人移速/攻速加成（刷新时生效） |
| `Lunatic` | `EnemyDamageMult` | `1.5` | 敌人对玩家伤害倍率（即时生效） |
| `Lunatic` | `PlayerDamageMult` | `0.7` | 玩家造成伤害倍率（即时生效） |
| `Contracts` | `HpLevel` | `0` | 生命膨胀：敌人生命额外 +40%/级（0~3） |
| `Contracts` | `AtkLevel` | `0` | 火力压制：敌人伤害额外 +30%/级（0~3） |
| `Contracts` | `SpeedLevel` | `0` | 疾行：敌人速度额外 +15%/级（0~3） |
| `Contracts` | `WeakLevel` | `0` | 虚弱：玩家伤害额外 -15%/级（0~3） |
| `Contracts` | `CorrodeLevel` | `0` | 腐蚀：每秒 -0.1% 最大生命/级（0~5，最低保留 40%） |
| `Contracts` | `ArmorLevel` | `0` | 重甲：敌人防御 +30%/级（0~5） |
| `Contracts` | `PrecisionLevel` | `0` | 精确打击：敌方攻击暴击率 +5%/级，原生 1.5 倍暴击伤害（0~5） |
| `Contracts` | `FragileLevel` | `0` | 脆弱：玩家受到伤害 +10%/级（0~5） |
| `Contracts` | `FrenzyLevel` | `0` | 狂乱：敌人残血时伤害 +50%/级（0~5） |
| `Contracts` | `TimeLimitLevel` | `0` | 时限：每关限时 5/4/3 分钟（0~3，最低保留 40%） |
| `Contracts` | `EliteLevel` | `0` | 精英化：8%/级 概率精英（0~5） |
| `Contracts` | `BurdenLevel` | `0` | 负重：我方移速/攻速 -8%/级（0~5） |
| `Contracts` | `ReflectLevel` | `0` | 荆棘：攻击反伤 3%/级（0~5，最低保留 40%） |
| `Contracts` | `SuicideLevel` | `0` | 自爆：敌人死亡爆炸 4% 生命/级（0~5） |
| `Contracts` | `BarrenLevel` | `0` | 资源枯竭：掉落 -12%/级（0~5） |
| `Contracts` | `CooldownLevel` | `0` | 技力迟滞：武器技能冷却时间 +15%/级（0~5，最高 75%） |
| `Contracts` | `MedicalLevel` | `0` | 医疗管制：正向生命恢复效果 -15%/级（0~5，最高 75%） |
| `Contracts` | `AggressionLevel` | `0` | 斗争本能：攻击/技能间隔 -10%、攻击前后摇 -8%、Boss 施法距离 +15%/级（0~5） |
| `Contracts` | `NightmareVariantLevel` | `0` | 噩梦侵蚀：所有拥有原生噩梦变体的敌人生成后强制转化（0~1） |
| `Contracts` | `EvolutionLevel` | `0` | 上位替代：指定敌人生成时有 15%/级概率替换为上位；测试期 5 级为 100% |
| `Contracts.SteelArmor` | `EliteLevel` | `0` | 钢甲：两种恶灵铠甲必定精英（0/1） |
| `Contracts.SteelArmor` | `ReinforcementLevel` | `0` | 钢甲：战斗房间初始随机位置生成共 2 个铠甲（0/1） |
| `Contracts.SteelArmor` | `HpLevel` | `0` | 钢甲：恶灵铠甲生命值每级 +40%，5 级 +200%（0~5） |
| `Contracts.SteelArmor` | `SpeedLevel` | `0` | 钢甲：恶灵铠甲移动速度 +100%（0/1） |
| `Contracts.SteelArmor` | `AttackLevel` | `0` | 钢甲：恶灵铠甲攻击力每级 +30%，5 级 +150%（0~5） |
| `Contracts.SteelArmor` | `ReviveLevel` | `0` | 钢甲：恶灵铠甲首次死亡后在原地生成一个同类型新个体，补生体不再复活（0/1） |
| `Contracts.SteelArmor` | `ToughnessLevel` | `0` | 钢甲：基础与当前韧性每级 200，5 级 1000（0~5） |
| `Contracts.SteelArmor` | `AttackSpeedLevel` | `0` | 钢甲：攻击/技能间隔与前后摇每级 -10%，5 级 -50%（0~5） |

### 危机合约

`F2` →「调试开关」→ 炼狱模式下方点击「打开合约界面」，会弹出一个独立的合约窗口：

- 左侧可滚动列表排列「恶敌 / 衰退 / 险地 / 缺失 / 钢甲 / 君临」六个指令集，显示本组已选数量与风险小计；点击指令集会将对应词条全部点亮并升至最高等级，本组全部点亮时按钮变为金色；再次点击同一指令集会取消本组全部词条。
- 右侧按「通用词条 / 怪物专属词条」等分区组织两列卡片；后续新增怪物或 Boss 专属词条只需指定指令集与分区，无需修改窗口布局。
- 较长的词条效果支持自动换行和卡片增高，滚动区域不会挤压底部总览。
- 每张卡片显示编号、词条名、当前等级总效果、菱形等级刻度与 `－ / ＋` 按钮，即时生效；中文标题、正文与小字分别使用 30/26/22 px 明确行高，避免字体下缘被裁剪。
- 顶部显示总风险与 D/C/B/A/S/SSS 评级徽章，并有风险进度条。
- 底部「已选词条总览」实时列出当前勾选的所有词条与等级，随点击变化。
- 「重置全部合约」一键清零。

总风险按等级累加（每级 1 点，当前上限 166），并换算为 D/C/B/A/S 评级；达到当前风险上限时为 SSS。以后扩展词条并提高上限后，SSS 仍只对应新的满风险。

| 指令集 | 同类词条 | 风险上限 |
| --- | --- | ---: |
| 恶敌 | 敌人属性、精英、进攻欲望、噩梦变体与上位替代 | 46 |
| 衰退 | 我方伤害、防御、机动、技能冷却与治疗 | 25 |
| 险地 | 腐蚀、荆棘与自爆 | 15 |
| 缺失 | 时限与资源枯竭 | 8 |
| 钢甲 | 两种恶灵铠甲的精英、增援、属性、重生、韧性与攻速 | 24 |
| 君临 | 堕落的宝藏猎人的基础四维、冷却、弹幕、爆炸、突进与专属机制 | 48 |

炼狱模式自带清房保底：原生 `GameStage.MasterConfirmStageClear` 结算后，每个有入口的战斗房间实例发放一次 4 个普通黄金宝箱（`goldenChest`，非黄金大宝箱）与 1 个随机被动；初始准备房和无入口初始房不发放，奖励不参与危机合约计分，也不修改出口或清房判定。
「时限」词条只在真正的关卡场景计时，准备房间（StartStage）、主菜单与剧情场景会暂停倒计时；超时扣掉的生命会在进入下一个房间后恢复。

| 编号 | 词条 | 每级效果 | 上限 |
|---|---|---|---|
| #01 | 源石环境：活性 | 敌人生命 +40% | Lv.5 |
| #02 | 源石环境：侵蚀 | 敌人伤害 +30% | Lv.5 |
| #03 | 源石环境：刺激 | 敌人速度 +15% | Lv.5 |
| #04 | 战术限制：火力管制 | 玩家伤害 -15% | Lv.5 |
| #05 | 源石环境：腐化 | 每秒损失 0.1% 最大生命（最低保留 40%） | Lv.5 |
| #06 | 协同：重装甲 | 敌人防御 +30% | Lv.5 |
| #07 | 协同：精确打击 | 敌方攻击暴击率 +5%/级，暴击造成 1.5 倍伤害 | Lv.5 |
| #08 | 战术限制：无防护 | 玩家受到伤害 +10% | Lv.5 |
| #09 | 协同：狂乱 | 敌人生命低于 30% 时伤害 +50% | Lv.5 |
| #10 | 战术限制：时限 | 每关限时 5/4/3 分钟，超时每秒 -1% 最大生命（最低 40%，换房恢复） | Lv.3 |
| #11 | 协同：精英化 | 8% 概率刷新精英（生命×2、攻击×1.5、体型×1.2、金色） | Lv.5 |
| #12 | 战术限制：负重 | 我方移速与攻速 -8% | Lv.5 |
| #13 | 源石环境：荆棘 | 我方攻击敌人时反噬 3% 伤害（最低保留 40%） | Lv.5 |
| #14 | 源石环境：自爆 | 敌人死亡时对 3 格内英雄造成 4% 最大生命伤害 | Lv.5 |
| #15 | 环境：资源枯竭 | 金币/装备掉落概率 -12% | Lv.5 |
| #16 | 战术限制：技力迟滞 | 武器技能冷却时间 +15%（满级 +75%） | Lv.5 |
| #17 | 战术限制：医疗管制 | 正向生命恢复效果 -15%（满级 -75%） | Lv.5 |
| #18 | 协同：斗争本能 | 敌人攻击/技能间隔 -10%、攻击前后摇 -8%、Boss 施法距离 +15% | Lv.5 |
| #19 | 源石环境：噩梦侵蚀 | 所有拥有原生噩梦变体的敌人强制转化，保留原生外观、属性强化和专属招式 | Lv.1 |
| #20 | 进化：上位替代 | 指定敌人生成时有 15%/级概率替换为上位；测试期满级 100% | Lv.5 |
| #21 | 钢甲：精锐敕令 | 两种恶灵铠甲必定精英 | 0/1 |
| #22 | 钢甲：双人列阵 | 战斗房间初始随机位置生成共 2 个铠甲，类型独立随机 | 0/1 |
| #23 | 钢甲：坚韧躯壳 | 恶灵铠甲生命值每级 +40%，5 级 +200% | Lv.5 |
| #24 | 钢甲：疾行战铠 | 恶灵铠甲移动速度 +100% | 0/1 |
| #25 | 钢甲：破军锋刃 | 恶灵铠甲攻击力每级 +30%，5 级 +150% | Lv.5 |
| #26 | 钢甲：不屈苏生 | 首次死亡后在死亡位置生成同类型新铠甲，补生体正常死亡结算 | 0/1 |
| #27 | 钢甲：千钧韧性 | 基础与当前受击韧性每级 200，5 级 1000，击倒累积清零 | Lv.5 |
| #28 | 钢甲：迅捷攻势 | 攻击/技能间隔与前后摇每级 -10%，5 级 -50%（攻击动作速度 2 倍） | Lv.5 |
| #29 | 君临：疾风骤雨 | 两阶段全部技能冷却每级 -8%，攻击计时推进速度每级 +50% | Lv.5 |
| #30 | 君临：万箭齐发 | 箭雨 30+6/级 支、每波水晶弹 8+2/级 发、箭雨落点半径 +10%/级 | Lv.5 |
| #31 | 君临：烈焰扩散 | 二阶段贴身爆炸间隔每级 -12%、落点横向偏移每级 +12% | Lv.5 |
| #32 | 君临：穷追猛打 | 突进判定距离每级 +15%；3 级起每次连段后更换武器 | Lv.5 |
| #33 | 君临：铁壁锋芒 | 两阶段伤害硬度每级 +20% | Lv.5 |
| #34 | 君临：不动如山 | 两阶段生命值每级 +40%，5 级 +200% | Lv.5 |
| #35 | 君临：灭世锋芒 | 两阶段攻击力每级 +30%，5 级 +150% | Lv.5 |
| #36 | 君临：疾影随行 | 两阶段移动速度每级 +20%，5 级 +100% | Lv.5 |
| #37 | 君临：迅疾连斩 | 两阶段动作速度每级 +5%，5 级 +25% | Lv.5 |
| #38 | 君临：穿云利箭 | 弓箭状态下射出的箭全部变为穿刺箭，命中后继续飞行 | 0/1 |
| #39 | 君临：不倒之躯 | 堕落的宝藏猎人不会因受击倒地 | 0/1 |
| #40 | 君临：君威庇护 | 二阶段开始时获得 15 秒无敌 | 0/1 |

### #20 上位替换池

| 下位敌人 | 上位敌人与分配概率 |
| --- | --- |
| 哥布林盗贼 | 哥布林狂战士 |
| 骷髅、骷髅斥候 | 骷髅铁卫 / 骷髅士兵（剑）/ 骷髅士兵（斧），各占三分之一 |
| 屠夫铠甲 | 两种恶灵铠甲（`demonArmor_spear` / `demonArmor_sword`），各占二分之一 |
| 僵尸野猪 | 野猪骑士；座下野猪继承原生噩梦外观与攻击强化 |
| 恶魔猎犬 | 地狱恶犬 |
| 恶魔士兵 | 恶魔人马 |

召唤物在 `PunGameLobbyCtrl.InstantiateMasterObject` 实例化前替换；正常房间的场景预置怪在最外层原生 AI `Start()` 前由主机替换，保留原父节点并跳过旧怪完整启动。野猪替换标记随 Photon 数据同步，保留第五章必变、噩梦难度 20% 与强制噩梦词条规则。

词条与炼狱模式基础倍率**乘法叠加**，例如 5 级生命膨胀 = 敌人生命 ×3 ×(1+2.0) = ×9。

---

## Boss 卡关修复（原 Lost Castle Boss Fix 功能）

### 问题

- 多阶段 Boss 血量清空后不播放死亡动画，站在原地不动。
- Boss 已死但关卡不结算，出口不激活或无法交互。
- 第四章、隐藏关（亡灵之主）因两个分支出口位置不固定而无法正常进入下一关。
- 二阶段 Boss 在死亡动画未执行到最后一帧时，输入层被锁为 `IGNORE`，玩家无法进门。

### 处理

| 目标 | 处理 |
| --- | --- |
| Boss 血量清空但 `isHadDead == false` | 补调 `Monster.MonsterDie()`，走完整死亡流程（动画、掉落、结算） |
| `isHadDead == true` 但未结算 | 补调 `BossAI.BossDie()`；异常时直接补播 `monsterAnim.die()` |
| 死亡动画未执行到末尾 | 显式调用 `EvtDieOver()` / `EvilHunterDieOver()`，失败时恢复输入层为 `GAME` |
| 二阶段 Boss（`AI_Boss_DeathLord_II`） | 额外补播死亡动画 |
| 亡灵之主双阶段 | 原生事件失效时补跑 `BornSickle()`；按原生顺序完成一阶段退场、二阶段出生、`ChangeBossUI()` 血条/Boss 列表切换和 `StartAI()`，不直接击杀二阶段或提前开门 |
| 原生击杀通知异常 | 隔离 `LifeStealGenius.MonsterDead()` 的越界异常，避免中断死亡动画、Boss 死亡标记与结算 |
| 第四章、隐藏关出口不固定 | 全灭 8 秒后调用关卡真实出口对象 `StageWayActive()` 结算，不使用硬编码场景名 |
| 其他章节出口偏移 | 将 `exit_ways` 移动到 Boss 倒地处（`ai.transform.position + (BossExitOffsetX, 0, 0)`） |

设计原则：**不强制触发结算、不跳过章节与 DLC 选择**，只补播动画与移动/激活出口，最终结算仍由玩家进门完成。

---

## 构建

需要 .NET SDK（`netstandard2.1`）。`csproj` 中的 `HintPath` 指向本机游戏安装目录，请按实际路径修改：

```
<HintPath>...\Lost Castle\Lost_Castle_Data\Managed\Assembly-CSharp.dll</HintPath>
```

```
dotnet build LostCastleDebug.csproj -c Release
copy bin\Release\netstandard2.1\LostCastleDebug.dll <游戏目录>\BepInEx\plugins\
```

依赖 BepInEx 5（x64）。

---

## 日志

统一来源 `LostCastleDebug`，在 `BepInEx/LogOutput.log` 中过滤 `[LostCastleDebug]`：

| 前缀 | 含义 |
| --- | --- |
| `[TRACE]` | Boss 存活状态每秒采样 |
| `[FIX]` | 补调死亡流程 / 补播死亡动画 / 强制出口 |
| `[MAX]` | 属性刷满计划（仅打印，不写全局资源） |
| `[COMBO]` | God/Holy Sword 原生技能名称、强化连段与伤害结算 |
| `[WEAPON]` | Holy Sword 属性强化及原生技能保留信息 |
| `[LUNATIC]` | 炼狱属性、合约、上位替换、野猪噩梦继承与变体转化 |
| `[SKIP]` | 当前出口与跨章节场景直达 |
| `[BROWSER]` | 物品浏览器加载 |

---

## 版本

- **当前更新**：28 条危机合约、「钢甲」与「君临」专属词条（钢甲首次死亡原地补生；君临强化堕落的宝藏猎人两阶段的生命、攻击、移速、攻速、冷却、弹幕、爆炸与突进）、炼狱模式 99 堆叠上限、四色宝石 999 堆叠与自动拾取、按格子与堆叠判定的附近自动拾取、同名被动叠加、跨章节场景直达、亡灵之主完整双阶段流程，以及保留原生技能的 Holy Sword 属性与强化连段
- **v2.7.4**：P0-P3 修复 + 文件拆分（7 文件 + SingleLog 统一 + Config 门控）
- **v2.6**：BOSS 多阶段卡关修复 + 鸿蒙剑连招 + MaxStat 属性计算
- **v2.5**：物品浏览器 / 被动一键获取 / 无技能 CD
- **v1.0**：初始版 Boss 结算修复
