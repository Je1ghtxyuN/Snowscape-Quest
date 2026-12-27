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
| 菜单选择 | 任一手柄射线悬停并扣下扳机，在原按钮上松开确认，移出取消。也可用左摇杆选择并按右手 A 确认 |
| 移动和跳跃 | 左摇杆移动，游戏中按右手 A 跳跃 |
| 投掷雪球 | 按住右手握把，挥臂时松手。暂停、切换武器时取消手中的雪球 |
| 冰剑 | 选到寒冰剑后按右手 B 切换。挥剑击中雪人，或用剑身挡下来袭的雪球 |
| 暂停与返回 | 左手菜单键，或场景原有的暂停键。桌面菜单可用方向键、Enter 和 Esc |

[左右手射线和菜单切换录像](Docs/Snowscape/menu.mp4) 使用场景里的 NearFarInteractor，手柄位姿和扳机输入由脚本模拟。

引导可以跳过。弹窗沿用 XR 模板的 LazyFollow 和音效。按住按钮时面板停止跟随，松开后恢复。玩家和雪人的血条、身体恢复图标、波次与剩余目标使用原版预制体。看到雪人抬手蓄力时可横移躲开投掷。完成最后一波后可继续探索，前往城门和传送门。

- 简单、普通、困难分别为 1、3、5 波。无尽模式每波目标最多 60 名，场上同时活动的敌人按难度限制为 3 至 6 名。
- 非最终波结束后，从三项强化中选择一项。每局初始可重抽一次，每收集 4 枚冰晶增加一次，最多储存 3 次。重开后局内强化清零。
- 武器、精灵、守护、探索四类常驻强化和一次性补给合计 18 项。先解锁寒冰剑再抽取冰棱反击，先强化精灵再抽取共鸣。常驻强化有等级上限。
- `GameRoundManager.upgradeSeed` 为 0 时每局随机。设为固定非零值，在装备、生命值与选牌路径一致时可复现抽取结果。该值不控制巡逻、位置与掉落。
- `ExperimentVisualControl` 保留原有 A 至 D 分组。水环境在 A/B 组启用，身体与视角相关的视觉反馈在 A/D 组启用。基础降雪和雪人的攻击动作对所有组可见。新版本调整了难度、反馈与节奏，跨版本比较前应重新确认实验条件。

### 远山雾效

[下载远山雾效对比](Docs/Snowscape/PeakFog.html)，用浏览器离线打开。10 组同帧对照覆盖清晨、正午、日落和极光，标有 V2 的 3 组还可以切换到历史参考图。V3 保留 Blender 地形，远山在浓雾中保留的原色比例从 68% 调回 V2 的 32%。以下旧图集保留各自拍摄时的雾效。

### 三版建模对比

[下载三版建模对比演示](Docs/Snowscape/Models.html)。用浏览器打开这一个 HTML 文件即可离线审阅 16 组 Unity 同机位日景。拖动两条分界线对比原版卡通、程序化精修和 Blender 精修，或选择并排模式同步放大。点击「播放演示」可依次浏览全部 48 张截图。

[下载远山与雪地离线演示](Docs/Snowscape/Horizon.html)。12 组三版同机位日景可用「看山脊」和「看雪面」同步放大。另有 12 组「山雪试调」，用同一机位比较 A 当前版与 B 试调版。B 采用 Blender 生成的连续山脊，调整远山雾效与平地积雪覆盖，仅用于审阅。补拍使用 Unity 的 PCVR 画质和 A 组水环境。游戏默认设置保持原样。

### 昼夜雪谷

[打开 27 个机位的离线图集](Docs/Snowscape/Valley/index.html) · [Blender 整图](Art/Blender/Valley/SnowVillage.blend) · [模型库和重新导出方法](Art/Blender/Valley/README.md)

| 正午 | 日落 | 极光 |
| --- | --- | --- |
| ![正午的钟楼](Docs/Snowscape/Valley/views/hamlet_0.jpg) | ![日落时的钟楼](Docs/Snowscape/Valley/views/hamlet_1.jpg) | ![极光下的钟楼](Docs/Snowscape/Valley/views/hamlet_2.jpg) |
| ![正午河湾](Docs/Snowscape/Valley/views/mist_0.jpg) | ![日落河湾](Docs/Snowscape/Valley/views/mist_1.jpg) | ![月光下的河湾](Docs/Snowscape/Valley/views/mist_2.jpg) |

图集包含 81 张 Unity 实拍和 8 张历史日景。下载后保留 `views` 和 `original` 文件夹，在浏览器打开 `index.html`。用左右方向键换机位，数字键 1、2、3 切换光照。标有“对比”的机位可以拖动分界线。历史画面和新版取自不同次运行，雪花、水波和粒子的位置会变化。新版水景在图形模式 A 组拍摄，拍摄时隐藏了游戏界面。宝箱开盖图使用原骨骼手动摆姿验证。

| 操作 | PICO 串流手柄 | 电脑键盘 |
| --- | --- | --- |
| 调时 | 短按左手 Y，依次切换至清晨 07:00、正午 12:00、日落 17:15 和夜晚 22:00 | 按住 `[` 调早或 `]` 调晚 |
| 启停自动昼夜 | 长按左手 Y 达 0.8 秒 | 按 `T` |

每次启动默认正午，手动调时会暂停自动循环。同一次运行中，菜单和关卡共用时间。自动循环默认每 24 分钟走完一天，按真实时间推进。Play Mode 下可在“雪境 · 飘雪与落雪”的 `ValleyTime` 组件中调节时间、极光强度和周期。昼夜共用一个投影方向光，窗户和营火在雪地上的暖光来自静态烘焙。

### 模型和渲染

| 原版雪人和精修模型 · 同光照 | 雪地木屋 · 同机位 |
| --- | --- |
| ![保留礼帽、围巾和肩刺的暴风雪人](Docs/Snowscape/storm.png) | ![木屋、门廊与积雪改造前后](Docs/Snowscape/cabin.png) |

`Frostfolk.snowfolk` 引用原版暴风雪人 FBX。导入器沿原模型的 16 个分件细分曲面，保留原顶点、蒙皮权重、骨骼绑定矩阵和 UV 接缝。身体、礼帽和围巾分别提供三档网格，全套近、中、远景约为 23,844、12,258、5,961 个三角面。雪人沿用原 Animator、右手 `joint16` 出手点和碰撞体。菜单显示完整装束，战斗沿用配件出现概率。手持与投出的雪球共用独立网格。

在编辑场景时可以看到源模型。进入 Play Mode 后，主菜单与关卡会挂载导入时生成的共享网格，原有交互、门洞和碰撞体保留。可在 `Assets/Snowscape` 下检查各组导入器与资源。

| 资源 | 用途 |
| --- | --- |
| `AlpineFir.snowfir` | 三种雪松、两种枯树、倒木和树桩，分别提供三档网格。针叶、积雪和切端年轮在导入时生成。 |
| `Lodge.cabin` | 四种房屋各有近远两档。窗光按建筑位置和窗格变化，木屋保留正面与侧面入口。 |
| `Workshop.winterprops` | 为木桶、手推车、集市摊位、石井、路牌、木桩、栈桥、帐篷和营火导入 19 种模型。石井、单桶和三桶堆使用三档细节，其余使用两档。每一档只有一个子网格。 |
| `Ridge.snowrelief` | 近景从 Blender 模型库导入，保留原有的远景网格生成流程。表面结合项目内的 ROCK-07 岩石贴图、PureNature 雪面法线和风纹，按坡度与凹陷分配积雪。 |
| `WinterSky.mat` | 沿用日间天空立方图，夜间从极光和星点纹理分开采样，光带随着时间移动。主光阴影距离在 Performance 和 Quality 配置中分别为 33 和 60 米。 |

`Snowfall` 在两个正式场景中替换旧的分区降雪，近景上限 580、远景上限 1330，低画质取 76%。世界坐标中的雪花会在近眼处淡出。撞击雪粉、雪地脚印与空间撞击音分别最多保留 224 个粒子、28 枚脚印和 6 个音源。这些数字是配置上限，实际性能需在目标设备上测量。

### Blender 近景道具

靠近集市石井和木桶时，Unity 会切换到 Blender 制作的近景网格。原有两档模型继续用于中、远景，碰撞体和交互保留在原物体上。下表列出每个实例各档的三角面数。

| 可编辑源文件 | 近景 | 中景 | 远景 |
| --- | ---: | ---: | ---: |
| [石井](Art/Blender/SnowyWell.blend) | 14,682 | 4,580 | 516 |
| [单桶](Art/Blender/SnowyBarrel1.blend) | 4,456 | 1,564 | 180 |
| [三桶堆](Art/Blender/SnowyBarrels3.blend) | 14,176 | 4,956 | 540 |

可在本地打开 [7 组同机位对比](Docs/Snowscape/Blender/index.html)，拖动分界线检查 Unity 运行画面。拍摄时关卡为 D 组，同一帧切换网格，隐藏界面与飘雪。另有 [Blender Cycles 棚拍预览](Docs/Snowscape/Blender/studio.jpg)，灯光和材质预览与游戏不同。

![上一版与 Blender 精修版在 Unity 中的画面](Docs/Snowscape/Blender/compare.png)

工程已包含 FBX，打开 Unity 无需安装 Blender。修改源文件后，在仓库根目录使用 Blender 5.3 重新导出。以下命令只更新石井，去掉末尾的 `-- SnowyWell` 可导出全部三款。

```powershell
blender --background --factory-startup --python-exit-code 1 --python Art/Blender/export_workshop.py -- SnowyWell
```

导出器合并可见网格，应用修改器与父级变换，保留 UV、分离法线和每个面的材质类别。材质的自定义整数属性 `finish` 对应 `PropMesh.cs` 中的 `Finish`。导出器把短距离环境遮蔽和底色写入顶点 RGB，把材质编号写入 Alpha。Unity 导入时为三桶堆补回原始轴心偏移，三种道具共用现有的 Workshop 着色器。修改后可在 Unity 的 `Tools / Snowscape / Validate assets and game rules` 检查材质编号、网格范围与面数。

### 查看水面和道具

在 `1.unity` 的 `GameManager` 上查看 `ExperimentVisualControl`。项目保存的是 D 组。A、B 组显示河流和瀑布，C、D 组按实验设计关闭水环境。审阅水景时可在编辑器中临时切换至 A 组，拍摄后恢复原组别。村镇部分栈桥位于浮冰上方。

用正常图形模式进入 Play Mode 查看水面。项目里的 Crest 会把 Unity 的 `-batchmode` 视为无头模式，即使有显卡也跳过水面网格生成。批处理测试可以核验道具、着色器和交互，水景需要在正常图形模式下另行检查。

下图在 A 组用相同机位拍摄。左侧使用原始模型与摆放，右侧使用新模型和修正后的摆放。两侧都启用了项目里的 Crest 水体。

| 河道、栈桥和营地 | 木桶、手推车、摊位和石井 |
| --- | --- |
| ![西岸桥头、营地和水面](Docs/Snowscape/Workshop-harbour.png) | ![雪镇道具近景](Docs/Snowscape/Workshop-details.png) |

### Windows 串流到 PICO Neo3

Windows 版默认使用 `PCVR`，保留 OpenXR、原始渲染比例、4 倍 MSAA 和完整雪量。主光阴影使用 2048 贴图、两级级联和 38 米覆盖范围，LOD Bias 为 1.12，关闭 HDR。A/B 组继续给 Crest 提供深度图。C/D 组确认本场景水环境已关闭后，相机才跟随渲染管线的深度设置。Android 默认画质不变。

先连接有线或无线串流，确认电脑上的 OpenXR 运行时已经识别头显和手柄，再启动 Windows 游戏。直接运行时不会采集帧时间。需要对照时，在可执行文件目录下用 PowerShell 分别启动两次，每次退出后再进行下一次。

```powershell
.\Snowscape.exe -snowStats -logFile "$PWD\PCVR.log"
.\Snowscape.exe -snowUltra -snowStats -logFile "$PWD\Ultra.log"
```

`-snowUltra` 只在本次运行选择原 Ultra 档。加上 `-snowStats` 后，同一场景内每 600 帧写入一条 `[PCVR]` 本地日志，无需打开游戏内面板。建议固定串流分辨率、刷新率和机位，分别在主菜单、树林、城门和多敌人战斗中对照。

| 日志项 | 读法 |
| --- | --- |
| `XR`、`eye`、`Hz` | XR 显示是否运行、应用眼纹理尺寸和刷新率。XR 为 False 时只代表桌面运行。 |
| `intervalMs(p50/p95)` | 游戏帧间隔中位数与第 95 百分位，包含等待运行时的时间。90 Hz 对应 11.11 ms，72 Hz 对应 13.89 ms。 |
| `appGpuMs(p95)`、`gpuSamples` | XR 报告的应用 GPU 耗时第 95 百分位及有效样本数。 |
| `droppedTotal` | XR 运行时报告的累计丢帧，比较同一连接前后两条记录的增量。 |

运行时没有提供的指标显示为 `n/a`。应用统计不含头显端解码或网络延迟。若本地耗时平稳但无线串流仍卡顿，在相同刷新率和分辨率下对照有线串流，并查看串流软件的编码与传输数据。

### 回归检查

- 编辑器菜单 `Tools > Snowscape > Validate assets and game rules` 检查构建场景、材质、网格、固定种子抽取、重抽以及生命值边界。还会在独立预览场景取原攻击动画的 6 个时刻，逐档核对原始顶点变形与右手关节运动。
- 编辑器关闭时，在工程根目录运行下列 PowerShell 命令。将 `$editor` 设为本机 Unity.exe 的绝对路径。批处理会打开主菜单并进入 Play Mode，使用普通难度的真实生成器，将第一名敌人移到玩家面前，检查蓄力、投掷与实际扣血，再通过脚本直接施加伤害验证三波共 18 次击杀、选牌、胜负与重开。测试完成自动退出，日志和可选桌面截图留在 `Logs/`。不要加 `-quit`。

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

额外检查可在上面的 `$arguments` 中加入下列参数。

- `-snowModes` 在普通模式通关、穿过城门、进入传送门、重开与失败回归后，追加简单、困难、无尽模式。每波等待至少一个实际敌人生成，再用计分回调推进目标。无尽模式检查第三波后主动结束。A、B、C 组只在测试运行中切换，正式场景仍使用保存的分组。
- `-snowBenchmark` 在功能检查后单独加载普通模式。请断开头显并保留图形设备。测试冻结战斗，在四个固定视角下交错渲染 Ultra 和 PCVR，各重复四轮。每个视角按 1832 × 1920 单视角渲染，预热 6 组，再取 25 组的中位数。每组连续渲染 3 次，等待 GPU 回读后将总用时除以 3。结果见日志中的 `BENCH` 和 `Logs/SnowscapeBench` 下的 PNG。两个画质档共享场景优化。结果包含编辑器开销，不能折算成双眼串流帧率。
- 附加 `-snowNight` 可测 22:00 的起点、灯火村镇、林间极光和营火。夜间与白天的机位不同，报告按各自场景解读。夜景输出在 `Logs/SnowscapeBench/Night`。
- [本轮渲染记录](Docs/Snowscape/Valley/benchmark.csv) 来自 RTX 4060 Laptop 的 Windows 编辑器。PCVR 档按每个机位四轮的中位数统计，日间为 1.92 至 2.29 毫秒，夜间为 2.40 至 2.60 毫秒。除起点外，两组取景不同。测试使用默认 D 组，未覆盖 A/B 组动态水体、双眼合成、多敌人战斗负荷或 PICO 串流。

射线测试通过 XRUIInputModule 注册两个模拟手柄，经 TrackedDeviceGraphicRaycaster 逐帧检查悬停、按下移出、松开、返回和双手同时提交。握把测试会确认右手动作有绑定，再创建临时的 XR Direct Interactor，调用和握把回调相同的抓取、释放方法。测试会检查重复握持只创建一个选中目标、持球时关闭碰撞、松手后恢复物理飞行。硬件输入事件需在头显中另行验证。

本工程的 Crest 在批处理模式下跳过水面网格。审阅水景时请在编辑器正常运行模式临时选择 A 或 B 组，关卡默认 D 组。批处理截图使用主相机的单眼视角。雪人近照临时调整相机位置并隐藏 UI。可移除 `-snowCapture` 跳过截图。批处理不要求连接头显，未获得追踪时隐藏本地身体，避免默认骨骼位置遮住画面。

在目标设备上仍需实测左右眼的文字与雪花、两只手柄的射线、投掷手感、握把松开时机、触觉反馈、摘戴头显后的人体校准，以及无尽模式多敌人时的帧时间。
