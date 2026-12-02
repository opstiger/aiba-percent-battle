# 球馆篮架

`modern.glb` 和 `vintage.glb` 是项目原创模型，以米为单位。地面原点在篮板正下方，模型朝篮板的方向是 glTF 正 Z。两个资产只定支撑结构，篮板动作、投篮物理和比分仍沿用游戏代码。

- **现代 NBA 场**按 [Spalding Arena Renegade 产品图与剖面](https://ftlstaticweb.blob.core.windows.net/spalding-website/resources/catalogs/2024%20Spalding%20-%20Product%20Brochure.pdf#page=4)取弯折大臂、前防撞垫和压低的底座轮廓。连杆、铰座和液压件结合游戏的场地空间布局。
- **90 年代复古场**参考 [NBA 1998 总决赛档案](https://www.nba.com/watch/video/1998-finals-game-6-bulls-vs-jazz-mjs-last-title)的厚护垫和比赛设备外观，以及 [Porter 1995 年图纸](https://patents.google.com/patent/US5390914A/en)的移动配重、支撑和锁定结构。造型为时代复原，项目自行配色与建模。
- **木板篮板**的灰化、顺纹裂缝和端部深裂参考 [USDA 木材风化图示](https://research.fs.usda.gov/download/treesearch/22122.pdf#page=3)。游戏贴图和凹凸图由代码生成。

建模源为 [build-arena-backstops.py](../../scripts/build-arena-backstops.py)。用 Blender 5.2 和 Sand3D 1.7.0 重建，后台命令参见[城堡试样说明](../../experiments/castle-hoop-craft/README.md#重建)，将 Python 脚本路径换成 `scripts/build-arena-backstops.py`。
