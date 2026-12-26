# Snowscape Quest

## Project Overview
Snowscape Quest is a VR therapy game designed for burn injury patients, providing a calming snowscape environment to aid pain management through distraction therapy.

## Current Status
The project is currently undergoing major game logic restructuring and continuous updates. Features and gameplay mechanics are subject to change during development.

## Technical Specifications
- **Engine**: Unity 2022 LTS
- **Render Pipeline**: Universal Render Pipeline (URP)
- **VR Framework**: XR Origin System
- **Platform**: SteamVR/OpenXR compatible devices
- **Development Status**: Active development

## Medical Application
Designed as a complementary therapy tool for burn injury rehabilitation. The game focuses on creating a peaceful, immersive experience to help patients manage pain through controlled VR interaction.

> **Medical Disclaimer**: This software is intended as a complementary therapy tool and should not replace professional medical treatment or advice.

---

# 雪境奇遇

## 项目概述
雪境奇遇是一款专为烧伤患者设计的VR治疗游戏，通过宁静的雪境环境，运用分心疗法帮助疼痛管理。

## 当前状态
项目目前正在进行大型游戏逻辑重构和持续更新。开发期间功能与游戏机制可能会有变动。

## 技术规格
- **引擎**: Unity 2022 LTS
- **渲染管线**: 通用渲染管线 (URP)
- **VR框架**: XR Origin 系统
- **平台**: 兼容 SteamVR/OpenXR 设备
- **开发状态**: 积极开发中

## 医疗应用
作为烧伤康复的辅助治疗工具设计。游戏专注于通过受控的VR交互，创造宁静的沉浸式体验来帮助患者管理疼痛。

> **医疗声明**: 本软件为辅助治疗工具，不能替代专业医疗治疗或建议。

## 游玩与验证

使用 Unity 2022.3.53f1c1 打开工程，从 `Assets/Scenes/SnowmanGame/主菜单.unity` 开始。直接运行 `1.unity` 时使用无尽模式，方便调试。

| 雪境奇遇 · 主菜单 | 波次结束 · 三选一强化 |
| --- | --- |
| ![雪地中的雪人和开始冒险按钮](Docs/Snowscape/home.png) | ![强化选择和重抽面板](Docs/Snowscape/upgrades.png) |

| 操作 | 手柄 |
| --- | --- |
| 菜单选择 | 射线指向后按扳机，或用左摇杆选择并按右手 A 确认 |
| 移动和跳跃 | 左摇杆移动，游戏中按右手 A 跳跃 |
| 投掷雪球 | 按住右手握把，挥臂时松手。暂停、切换武器时取消手中的雪球 |
| 冰剑 | 选到寒冰剑后按右手 B 切换。挥剑击中雪人，或用剑身挡下来袭的雪球 |
| 暂停与返回 | 左手菜单键，或场景原有的暂停键。桌面菜单可用方向键、Enter 和 Esc |

引导可以跳过。按照状态栏中的箭头和距离寻找雪人。血条下的蓄力条出现时，雪人已锁定投掷落点，可以横移躲开。完成最后一波后可继续探索，前往城门和传送门。

- 简单、普通、困难分别为 1、3、5 波。无尽模式每波目标最多 60 名，场上同时活动的敌人按难度限制为 3 至 6 名。
- 非最终波结束后，从三项强化中选择一项。每局初始可重抽一次，每收集 4 枚冰晶增加一次，最多储存 3 次。重开后局内强化清零。
- 武器、精灵、守护、探索四类常驻强化和一次性补给合计 18 项。先解锁寒冰剑再抽取冰棱反击，先强化精灵再抽取共鸣。常驻强化有等级上限。
- `GameRoundManager.upgradeSeed` 为 0 时每局随机。设为固定非零值，在装备、生命值与选牌路径一致时可复现抽取结果。该值不控制巡逻、位置与掉落。
- `ExperimentVisualControl` 保留原有 A 至 D 分组。水环境在 A/B 组启用，身体与视角相关的视觉反馈在 A/D 组启用。基础降雪和战斗预警对所有组可见。新版本调整了难度、反馈与节奏，跨版本比较前应重新确认实验条件。

### 模型和渲染

`Assets/Snowscape/Models/Resources/Snowscape/Frostfolk.snowfolk` 保存造型种子和细分参数。Unity 导入时生成 19 个可检查的网格子资源，雪人沿用原骨架和碰撞体，三个距离档位共享材质和颜色、法线贴图。雪球也共用一份网格。主菜单和游戏在启动时将原有的 266 株 SnowyTree 换成 3 种积雪冷杉，按距离切换网格，远处每株 368 个三角形。可在 `AlpineFir.snowfir` 中查看生成参数。雪人和树木的替换发生在 Play Mode，编辑场景时会看到源模型。

`AlpineGround` 通过世界坐标采样项目自带的 PureNature 贴图，依照坡度和风纹在石壁、积雪之间过渡。地形轮廓和原有碰撞保持不变，房屋、城堡、木车和精灵沿用原有造型。

`Snowfall` 在两个正式场景中替换旧的分区降雪，近景上限 460、远景上限 900，低画质取 60%。世界坐标中的雪花会在近眼处淡出。撞击雪粉、雪地脚印与空间撞击音分别最多保留 224 个粒子、28 枚脚印和 6 个音源。这些数字是配置上限，实际性能需在目标设备上测量。

### 回归检查

- 编辑器菜单 `Tools > Snowscape > Validate assets and game rules` 检查构建场景、材质、网格、固定种子抽取、重抽以及生命值边界。
- 编辑器关闭时，在工程根目录运行下列 PowerShell 命令。将 `$editor` 设为本机 Unity.exe 的绝对路径。批处理会打开主菜单并进入 Play Mode，使用普通难度的真实生成器，将第一名敌人移到玩家面前，检查预警、投掷与实际扣血，再通过脚本直接施加伤害验证三波共 18 次击杀、选牌、胜负与重开。测试完成自动退出，日志和可选桌面截图留在 `Logs/`。不要加 `-quit`。

```powershell
$editor = 'C:\Path\To\Unity.exe'
$root = (Get-Location).Path
$log = Join-Path $root 'Logs\Snowscape-test.log'
New-Item -ItemType Directory -Force -Path (Split-Path $log) | Out-Null
$arguments = '-batchmode -force-d3d11 -executeMethod SnowscapeChecks.Play -snowCapture -projectPath "' + $root + '" -logFile "' + $log + '"'
$job = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
Select-String -LiteralPath $log -Pattern '\[Snowscape\]'
if ($job.ExitCode -ne 0) { throw 'Unity 测试失败，请查看日志' }
```

交互检查会确认右手的握把动作有绑定，再创建临时的 XR Direct Interactor，调用和握把回调相同的抓取、释放方法。测试会检查重复握持只创建一个选中目标、持球时关闭碰撞、松手后恢复物理飞行。硬件输入事件需在头显中另行验证。

批处理截图使用主相机的单眼视角。雪人近照临时调整相机位置并隐藏 UI。可移除 `-snowCapture` 跳过截图。批处理不要求连接头显，未获得追踪时隐藏本地身体，避免默认骨骼位置遮住画面。

在目标设备上仍需实测左右眼的文字与雪花、两只手柄的射线、投掷手感、握把松开时机、触觉反馈、摘戴头显后的人体校准，以及无尽模式多敌人时的帧时间。
