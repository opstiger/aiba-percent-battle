# 场地动物

改编自 vinish.dev 的 [Herring Gull](https://vinish.dev/free-3d-models/birds#herring-gull)、[Dairy Cow](https://vinish.dev/free-3d-models/farm-animals#dairy-cow) 和 [Bay Horse](https://vinish.dev/free-3d-models/horses#bay-horse)，原作及这些 GLB 均按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 提供。

使用 Blender 5.2 减面和缩小贴图，保留海鸥的拍翅、滑翔，奶牛的吃草，以及马的奔跑。三份文件分别为 7,392、7,252、9,846 个三角面。游戏保留原作者的米制比例和 +Z 朝向，海鸥随海岸路线移动，牛马随城堡地形和牧群移动。

从上方原作页面分别下载 GLB，另存为 `gull.glb`、`cow.glb`、`horse.glb` 到同一源目录。在仓库根目录用 `blender --background --python-exit-code 1 --python scripts/build-venue-life.py -- <源目录> assets/venue-life` 重新导出。
