# 雪谷模型库

用 Blender 5.3 打开 [SnowVillage.blend](SnowVillage.blend)。场景列表中的 `01   Snow Village` 是主关卡，`02   Menu clearing` 是菜单。默认镜头俯瞰集市。主图 904 处、菜单 25 处使用集合实例，复用八个相对路径链接的模型库。请保留整个仓库的目录结构及松针贴图。Blender 中的预览材质便于检查构图和几何形状，最终光照、极光、动态河流、传送门、角色骨骼和交互由 Unity 处理。

| 源文件 | 数量 | 内容 |
| --- | ---: | --- |
| [Lodges.blend](Lodges.blend) | 4 | 门廊、民居、塔楼和檐口 |
| [Forest.blend](Forest.blend) | 10 | 雪松、原生松林、枯树、倒木、树桩 |
| [Terrain.blend](Terrain.blend) | 13 | 山脊、悬崖、冰川、地表、街道和城堡 |
| [Market.blend](Market.blend) | 16 | 市集、手推车、营火、路牌、木桩、码头和帐篷 |
| [Landmarks.blend](Landmarks.blend) | 11 | 冰屋、瀑布水帘、城门三件、宝箱和金币、装饰雪人及底座 |
| [石井](../SnowyWell.blend)、[单桶](../SnowyBarrel1.blend)、[三桶堆](../SnowyBarrels3.blend) | 3 | 沿用三个独立的 Blender 近景模型 |

## 修改后同步到 Unity

整图用于查看布局。布置以 Unity 场景中的变换为准，移动 Blender 实例不会覆盖 Unity 场景。编辑几何时打开对应的库，切换集合可见性，一次查看一种模型。保留模型的局部原点、`asset` 自定义属性、UV、`Color` 颜色属性和材质槽顺序。顶点色编码了遮蔽、材质、积雪和灯光信息。宝箱用颜色 Alpha 字节的最高位区分固定箱体和可动箱盖，剩余位用于材质。导入器复用原 `Bone001` 和 `Bone002` 的绑定矩阵。

仓库已包含导出的 FBX，运行游戏无需 Blender。以下命令从项目根目录执行。

```powershell
blender --background --factory-startup --python-exit-code 1 --python Art/Blender/Valley/pipeline.py -- Lodges
blender --background --factory-startup --python-exit-code 1 --python Art/Blender/Valley/porches.py
```

第一行只导出房屋，省略 `-- Lodges` 可导出上表前五个库。最后三件道具使用 [export_workshop.py](../export_workshop.py)。第二行根据整图窗口和营火在地面上的投影重烘焙暖光。若在 Unity 移动房屋，需同步整图实例位置后再烘焙。要调整极光带和星空的分布，可用安装了 NumPy 和 Pillow 的 Python 执行 `python Art/Blender/Valley/polar.py`。

Unity 的资源导入器从 `Assets/Snowscape/Valley/Editor/Models` 读取模型。进入 Play Mode 时替换外观，继续使用原碰撞体、骨骼和场景树。中远景继续使用轻量网格。运行 `Tools > Snowscape > Validate assets and game rules` 检查全部 54 项新网格、原三款近景道具、绑定和天空贴图。
