# Lost Castle Debug Keys

《Lost Castle（失落城堡）》的 BepInEx 调试与改造插件，当前版本 **2.5.4**。

## 功能

| 快捷键 | 功能 |
| --- | --- |
| Ctrl + F6 | 物品浏览器（全量物品池，含本体/DLC/未解锁） |
| Ctrl + F7 | 一键获取全部被动道具（自动过滤已拥有） |
| F8 | 刷武器（默认最高附魔 + 最高档黄字攻击） |
| F9 | 刷护甲（每次打开界面强制全量重扫护甲池） |
| F3 | 清场 |
| Ctrl + F11 | 击杀当前 Boss |

## 属性规则

- 刷出的武器、护甲默认附带当前物品池内数值最高的附魔。
- 黄字（appendAttributes）固定取 `attribute_rare3` 稀有度，只出正值攻击力。
- 重甲、中甲的移动速度统一为轻甲的固定值，换甲提示同步一致。
- 裁决之剑（Sword Of Justice）与挑战者大剑（God Sword）为 攻击+150 / 防御+80 / 暴击+90% / 冷却-60% / 移速+20，不含生命。
- 武器技能无冷却，仅影响角色武器技能，不影响主动道具。

## 三连技能

挑战者大剑（God Sword）释放武器技能时，串行播放三段技能动画：

1. 挑战者大剑自身技能（原生判定）
2. 圣剑「正义裁决者」
3. 裁决之剑「正义制裁」

实现要点：

- 动画通过修改 `AnimatorOverrideController` 中 `skill` 状态的 clip 串行切换，结束后在 `finally` 中还原，不污染后续武器。
- 每段伤害在 `AnimationClip.events` 中 `HeroDoAction` 事件的真实时间点结算，与挥砍同步。
- 伤害走原生链路 `Creature.BeAttacked` + `Creature.HardValueHandle`，因此伤害数字、击退、受击表现、死亡与 Boss 死亡流程均与游戏原生一致。
- 裁决落地时额外在周身落下 8 把剑，落点优先锁定 12 格内最近的敌人，剑尖触地后才结算伤害。

## 目录结构

```
Plugin.cs                 插件全部逻辑（Harmony 补丁 + UI + 刷装 + Boss 兜底 + 三连技能）
LostCastleDebug.csproj    项目文件
dist/LostCastleDebug.dll  编译产物（2.5.4）
spec.md / tasks.md        方案与任务记录
```

## 构建

需要 .NET SDK（`netstandard2.1`）。`csproj` 中 `HintPath` 指向本机游戏安装目录，请按实际情况修改：

```
<HintPath>...\Lost Castle\Lost_Castle_Data\Managed\Assembly-CSharp.dll</HintPath>
```

构建并部署：

```
dotnet build LostCastleDebug.csproj -c Release
copy bin\Release\netstandard2.1\LostCastleDebug.dll <游戏目录>\BepInEx\plugins\
```

依赖 BepInEx 5（x64）。

## 日志

BepInEx 日志 `LogOutput.log` 中按来源过滤：

- `LC-Combo`：三连技能、落剑、命中数量与时间轴
- `LC-Trace`：Boss 死亡流程追踪

## 版本记录

- 2.5.4 三段伤害改为按动画事件真实命中帧结算；第一段等整段播完再切换
- 2.5.3 落剑改为剑尖触地后结算
- 2.5.2 落剑落点锁定最近敌人，半径 3.0
- 2.5.1 落剑位置修正为角色所在地面高度，间距 ±2/±4/±6/±8
- 2.5.0 裁决落地时周身追加 8 把剑
- 2.4.4 命中补齐原生 `HardValueHandle`，修复击杀后无死亡动画
- 2.4.3 判定改为圆形范围，覆盖木桩（ScareCrow）等非 Monster 单位
- 2.4.0 三连技能上线；裁决之剑属性强化
- 2.3.x 多阶段 Boss 死亡兜底、第四章与隐藏关强制出口
