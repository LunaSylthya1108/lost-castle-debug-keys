# Lost Castle Boss Fix

修复《Lost Castle（失落城堡）》中**击杀 Boss 后不出死亡动画、无法结算、卡在关卡里无法进入出口**的 bug。

仅包含击杀与结算逻辑的修复，不包含任何武器、装备、道具或属性改动。

## 问题表现

- 多阶段 Boss 血量清空后不播放死亡动画，站在原地不动。
- Boss 已死但关卡不结算，出口不激活或无法交互。
- 第四章、隐藏关（亡灵之主）因两个分支出口位置不固定而无法正常进入下一关。
- 二阶段 Boss 在死亡动画未执行到最后一帧时，输入层被锁为 `IGNORE`，玩家无法进门。

## 修复内容

| 目标 | 处理 |
| --- | --- |
| Boss 血量清空但 `isHadDead == false` | 补调 `Monster.MonsterDie()`，走完整死亡流程（动画、掉落、结算） |
| `isHadDead == true` 但未结算 | 补调 `BossAI.BossDie()`；异常时直接补播 `monsterAnim.die()` |
| 死亡动画未执行到末尾 | 显式调用 `EvtDieOver()` / `EvilHunterDieOver()`，失败时恢复输入层为 `GAME` |
| 二阶段 Boss（`AI_Boss_DeathLord_II`） | 额外补播死亡动画 |
| 第四章、隐藏关出口不固定 | 全灭 8 秒后调用关卡真实出口对象 `StageWayActive()` 结算，不使用硬编码场景名 |
| 其他章节出口偏移 | 将 `exit_ways` 移动到 Boss 倒地处，由玩家自行进门结算 |

设计原则：**不强制触发结算、不跳过章节与 DLC 选择**，只补播动画与移动/激活出口，最终结算仍由玩家进门完成。

兜底判定基于 `BossStageCtrl.boss_list` 全灭状态（每秒采样，先拷贝快照再遍历，避免遍历中修改导致越界），等待 8 秒执行死亡兜底，30 秒仍无结算则强制激活出口。

## 目录结构

```
src/BossFix.cs            修复逻辑（Harmony 补丁）
src/BossFix.csproj        项目文件
dist/LostCastleBossFix.dll  编译产物
```

## 构建

需要 .NET SDK（`netstandard2.1`）。`csproj` 中的 `HintPath` 指向本机游戏安装目录，请按实际路径修改：

```
<HintPath>...\Lost Castle\Lost_Castle_Data\Managed\Assembly-CSharp.dll</HintPath>
```

```
dotnet build src\BossFix.csproj -c Release
copy src\bin\Release\netstandard2.1\LostCastleBossFix.dll <游戏目录>\BepInEx\plugins\
```

依赖 BepInEx 5（x64）。与任何其他修改类插件独立，可单独安装。

## 日志

来源 `LC-Trace`，在 `BepInEx/LogOutput.log` 中过滤 `[TRACE]` 与 `[FIX]`：

- `[TRACE] bosslist ... isBossDie=...` 每秒的 Boss 存活状态
- `[FIX] forced MonsterDie ...` 补调标准死亡流程
- `[FIX] replayed BossDie ...` 补播 Boss 死亡流程
- `[FIX] invoked EvtDieOver ...` 补触发死亡结束事件
- `[FIX] <level> force exit, scene=...` 第四章/隐藏关强制出口
