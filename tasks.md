# Tasks：God Sword 三连技能（2.4.0）

## T1 代码：版本与清理
- [x] `Plugin.cs` 版本号改为 `2.4.0`。
- [x] 删除死代码 `TriggerCombo`、`DamageNearby`、`ComboLog`、`holyEq/justiceEq/comboResolved`、`ChallengerName`。

## T2 代码：GodSwordCombo
- [x] 新增 `ComboRunner : MonoBehaviour` 单例（协程宿主，DontDestroyOnLoad）。
- [x] 新增 `GodSwordCombo.TryStart(HeroBase)`：`IsGodSword` 判定 + `HashSet<int>` 防重入 + 启动 `Routine`。
- [x] 新增 `Routine`：段1 原生 → 段2 圣剑 → 段3 裁决；finally 恢复原 skill clip 并移出 running。
- [x] 新增 `SetSkillClip(Animator, AnimationClip)`：`GetOverrides` → 替换 `Key.name=="skill"` → `ApplyOverrides`。
- [x] 新增 `LoadSkill("holy sword" / "sword of justice")`：取 prefab 上的 ActionInfo，保留 Asset 引用防卸载。
- [x] 新增 `Strike`：`AttackInfo` + `Monster.BeAttacked(ai, backDis, true)`，用 `skill.IsHitPerson` 判定。
- [x] 新增 `SpawnEffect`：fly_prefab / attack_effect 存在时生成。
- [x] 新增 `GodSwordComboPatch`：`HeroBase.UseSkill` Postfix。

## T3 构建
- [x] csproj 增加 `UnityEngine.AnimationModule` 引用。
- [x] 编译 0 error 0 warning。

## T4 部署
- [x] 备份上一版为 `LostCastleDebug.dll.bak`。
- [x] 覆盖 `BepInEx/plugins/LostCastleDebug.dll`。
- [x] 启动游戏，日志确认 `Loading [Lost Castle Debug Keys 2.4.0]`，无异常。

## T5 游戏内验证（待用户实测）
- [ ] F8 刷挑战者大剑并装备，释放技能：三段动画串行。
- [ ] 日志出现 `[COMBO] stage=2 ...`、`[COMBO] stage=3 ...`、`[COMBO] finished`。
- [ ] 怪物正常掉血 + 原生死亡动画；释放后普攻/切武器/再放技能正常。
- [ ] 裁决之剑面板 150/80/90/60/20 无生命（日志已确认描述正确）。

## 回滚
- `BepInEx/plugins/LostCastleDebug.dll.bak` 直接改回 `LostCastleDebug.dll` 即可。
