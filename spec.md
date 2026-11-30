# Spec：挑战者大剑（God Sword）三连技能「最完美方案」+ 裁决之剑属性

## 1. 目标
1. 挑战者大剑基础属性恢复原版（2.3.6 已完成，未部署）。
2. 裁决之剑（Sword Of Justice）基础属性改为 攻击150 / 防御80 / 暴击90 / 冷却缩减60 / 移速20，无生命（2.3.6 已完成，未部署）。
3. 挑战者大剑释放武器技能时，串行播放三段技能动画（自身 → 圣剑 → 裁决之剑），每段都用**游戏原生伤害结算**叠加伤害，不强制判死、不手写伤害数字弹窗。

## 2. 硬约束（来自项目记忆）
- 不得直接调用 MonsterDie/die 强制怪物死亡，必须走原生伤害接口。
- 武器技能无 CD（现有 `NoSkillCdPatch` 保留）。
- 装备属性修改需同时覆盖预制体与实例（现有 `Apply` + `InstantiateItem` 双路径保留）。
- 描述仅替换数值部分（现有 `RewriteIntro` 保留）。

## 3. 技术方案（已确认的 API 事实）
### 3.1 动画侧
- `HeroBase.UseSkill()`（HeroBase.cs:653）返回 bool，成功时 `anim.skill()` 已 `CrossFade("skill")`。
- 技能动画通过 `HeroAnim.ChangeStateClip("skill", clip)` 覆写 AnimatorOverrideController 中 key 名为 `skill` 的 clip（HeroAnim.cs:1001/1025）。
- 可自行同步实现：`AnimatorOverrideController.GetOverrides(list)` → 替换 Key.name=="skill" 的项 → `ApplyOverrides(list)`（仿 HeroAnim.ChangeStateClip_Obsolete，HeroAnim.cs:1006）。
- 三段切换用 `animator.Play("skill", 0, 0f)` 立即重播，等待 `clip.length` 后进入下一段。
- 结束（含异常）后必须把 `skill` 覆写恢复为原 `hero.Skill.anim_clip`，避免影响后续武器。

### 3.2 伤害侧（原生）
- `ActionInfo` 公开字段：`anim_clip`、`anim_clip_name`、`hard_value`、`damage_size`、`attack_effect`、`attackDir`；属性 `Damage`；方法 `IsHitPerson(selfPos, otherPos, otherSize, dir)`。
- `AttackInfo` 为公开 POCO：`origin_damage / hard_value / isCritial / attacker / injurer / attack_dir / action_name / isCanBeAttacked`。
- `Creature.BeAttacked(AttackInfo, float backDis, bool isCalculDamage)`（Creature.cs:1243，public virtual）→ 内部走 `calPureDamange`（防御减伤、暴击1.5倍）+ 伤害数字 + 统计 + `DamageCalculate` + 死亡流程。**这是本方案唯一的伤害入口**。
- 伤害公式对齐原生 `DoAction_GetDamageInfo`：`origin_damage = attack * skill.Damage * attack_damage_factor`；暴击按 `propertiesInspector.critical` 百分比掷骰。
- 命中筛选：`skill.IsHitPerson(heroPos, monsterPos, monster.BodySize, dir)` + `|dy| < 3f`（同层）。
- 朝向统一用 `hero.transform.localScale.x >= 0 ? 1 : -1`（避免依赖 `getDir()` 的可见性）。
- backDis 符号沿用原生约定：`backDis = dir > 0 ? 0.2f : -0.2f`。

### 3.3 段与节奏
| 段 | 动画 clip | 伤害来源 |
|---|---|---|
| 1 | 挑战者大剑自身 skill clip（原生，无需干预） | 原生（动画事件自带） |
| 2 | 圣剑（`holy sword`）skill clip | 圣剑 ActionInfo：`Damage`/`hard_value`/`damage_size` |
| 3 | 裁决之剑（`sword of justice`）skill clip | 裁决 ActionInfo |

- 段1 等待 `min(0.9 * len, len - 0.15)`；段2/3 在 `Play` 后立刻结算一次，再等待 `clip.length - 0.1`（最小 0.2s）。
- 若某段 clip 缺失，跳过该段不中断序列。
- 同一 Hero 用 `HashSet<int>`（instanceID）防重入；协程 finally 中移除并恢复 clip。

### 3.4 代码落点（唯一改动文件）
`C:\Users\user1\AppData\Local\Temp\lc_plugin\Plugin.cs`
1. 版本号 `2.3.6` → `2.4.0`。
2. 新增 `internal static class GodSwordCombo`：
   - `TryStart(HeroBase)`、`Routine(HeroBase, int)`、`SetSkillClip(Animator, AnimationClip)`、`Strike(HeroBase, ActionInfo)`、`LoadSkill(string resName)`。
   - 复用现有 `NoSkillCdPatch.FindSkill` / `SpawnComboEffect`（改为 `internal` 可见）。
   - 自带 `ComboRunner : MonoBehaviour` 单例承载协程（`new GameObject("LC-Combo")` + `DontDestroyOnLoad`），不依赖 DebugPlugin 实例。
3. 新增 `[HarmonyPatch(typeof(HeroBase), "UseSkill")] internal static class GodSwordComboPatch`：`Postfix(HeroBase __instance, bool __result)` → `__result && IsGodSword` 时 `GodSwordCombo.TryStart(__instance)`。
4. 删除 2.3.5 遗留死代码：`TriggerCombo`、`DamageNearby`；`IsGodSword` 移入 `GodSwordCombo`。
5. 日志源 `LC-Combo` 输出每段 `[COMBO] stage=2 skill=xxx dmg=NNN hit=M`，便于验证。

## 4. 验证
1. 编译：`dotnet build`（或现有构建脚本），0 error。
2. 部署：结束 Lost Castle 进程 → 覆盖 `BepInEx/plugins/LostCastleDebug.dll` → 启动游戏 → 日志出现 `Lost Castle Debug Keys 2.4.0`。
3. 游戏内：F8 刷出挑战者大剑 → 装备 → 释放技能：
   - 视觉：三段技能动画连续播放，无卡帧、无回 idle。
   - 伤害：BepInEx 日志出现 stage=2/3 的 hit 数；怪物正常掉血、正常死亡动画。
   - 释放后继续普攻/换武器/再用技能均正常（clip 已恢复），技能无 CD。
4. 用 Ctrl+F6 或装备界面确认裁决之剑面板为 150/80/90/60/20 且无生命，挑战者大剑为基础原版数值。

## 5. 需要确认
- 三段顺序是否按「挑战者大剑 → 圣剑 → 裁决之剑」。
- 是否接受段2/3 的伤害即 `攻击力 × 该技能伤害倍率`（与原生一致），不加额外固定值。
