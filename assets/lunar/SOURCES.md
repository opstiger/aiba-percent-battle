# 月球陨石坑航天器资产

月球篮板是项目原创的程序化石板。其气孔、碎边和断口参考[阿波罗 17 号月海玄武岩样本 70017](https://www.lpi.usra.edu/lunar/samples/atlas/detail/?mission=Apollo+17&sample=70017)，可见板缘与游戏碰撞共用同一圈轮廓点。

本目录包含 `lunarCrater` 球场的三组 Blender 原创 GLB 模型，均以米为单位、正 Y 向上、glTF 正 Z 为正前方，由本机 Blender 5.2 LTS 后台脚本生成：

- **`apollo-lander.glb`**（[build-lunar-lander.py](../../scripts/build-lunar-lander.py)）：仿阿波罗 11 号登月舱（LM-5 *Eagle*），含等比皱褶亮金 Kapton / 亮银 Inconel 隔热箔下降段、加强环碳化下降发动机喷管、四组三脚桁架起落架、独立贴地脚垫（`Footpad_0..3`）与触地探针、前廊护栏与九级梯（含梯间铭牌）、不对称多舱段上升段、内凹三角舷窗、四角四联 RCS 喷口、后部散热百叶与双抛物面雷达/天线。
- **`lunar-rover.glb`**（[build-lunar-vehicles.py](../../scripts/build-lunar-vehicles.py)）：阿耳忒弥斯/阿波罗 LRV 风格六轮月球车，含钛合金桁架底盘、金箔电池舱、太阳能后甲板、摇臂悬架与弧形挡泥板、双目导航相机桅杆、独立可旋转天线（`RoverDish`）与 6 个镂空人字纹钛网轮（`Wheel_0..5`）。
- **`supply-lander.glb`**（[build-lunar-vehicles.py](../../scripts/build-lunar-vehicles.py)）：轨道补给着陆器，含皱褶亮金箔八角货舱、开放前登舱口、双侧太阳翼、四组伸缩起落架与反推喷管，以及独立铰链坡道门（`SupplyHatch`）。

重建命令：

```bash
/opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
  --python scripts/build-lunar-lander.py
/opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
  --python scripts/build-lunar-vehicles.py
```
