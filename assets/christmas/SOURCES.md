# 雪松平安夜球场模型

`lodge-and-sleigh.glb` 是项目原创资产，由 Blender 生成。含木屋、积雪瓦面、窗扇和双滑板雪橇，以米为单位，模型枢轴在地面，正面朝 glTF 的正 Z。项目使用 r187 GLTFLoader 在进入圣诞场时加载。

可编辑源为 [build-christmas-architecture.py](../../scripts/build-christmas-architecture.py)。在仓库根目录用 Blender 后台运行该脚本可重建模型。木纹与粒雪贴图由脚本生成并打入 GLB。

`sequoia-bark*.png` 和 `cedar-bark*.png` 是项目原创的树皮颜色图与高度图，由 [build-christmas-bark.py](../../scripts/build-christmas-bark.py) 在 Blender 中生成。树身、根部和伤疤几何由 [christmas-court.js](../../src/rendering/christmas-court.js) 在游戏中生成。巨杉的纤维、深沟和旧火疤参考[美国国家公园管理局](https://www.nps.gov/seki/learn/nature/bigtrees.htm)，雪松的灰褐色裂片参考[北卡州立大学的雪松资料](https://plants.ces.ncsu.edu/plants/cedrus-deodara/)。

雪松造型参考 [日本东北森林管理局的树皮实拍](https://www.rinya.maff.go.jp/tohoku/sidou/jumoku/shubetu/himarayasugi.html)和 [Hudson River Park 的树皮与枝基近照](https://hudsonriverpark.org/the-park/gardens-and-trees/trees-of-hudson-river-park/deodar-cedar/) 中灰白裂片的比例与开裂边缘。树形参考 [爱丁堡皇家植物园的整树照片](https://stories.rbge.org.uk/archives/25678)。可复查的开放照片还有 [David J. Stang 的树皮近照](https://commons.wikimedia.org/wiki/File:Cedrus_deodara_7zz.jpg)（CC BY-SA 4.0）和 [John Tann 的野外整树照片](https://commons.wikimedia.org/wiki/File:Cedrus_deodara,_Himalayan_cedar_(5890363586).jpg)（CC BY 2.0）。这些照片用于观察形态，游戏中的网格和贴图由项目生成。


`westie-groomed.glb` 是项目原创的西高地白梗，由 Blender 5.2 生成，以米为单位，肩高约 0.27 米。造型用用户提供的红围巾参考图确定脸和毛流，用 [AKC 的正脸、侧身和毛发实拍](https://www.akc.org/dog-breeds/west-highland-white-terrier/pictures/metrics/aggregate/) 、[英国西高地俱乐部的修剪图](https://www.thewesthighlandwhiteterrierclubofengland.co.uk/grooming) 和 [Skovam 的赛犬侧面实拍](https://skovam.com/west-highland-white-terriers) 核对圆脸、低身短背和梳毛方向。实拍仅供观察。[建模源脚本](../../scripts/build-christmas-westie.py) 保留头、下巴、耳朵、四肢关节、尾巴和围巾的枢轴。毛绺按分区贴着塑好的体表梳出，风和步态分别驱动毛尖；围巾的针织色图和法线图由脚本生成并打包。游戏按雪地高度解算脚掌落点。原有 ElevenLabs 铜铃录音通过分段选择和变速处理随击球变化。

游戏使用的 `coy-westie.glb` 改编自 lindaxdiva 的 [Coy by the lake](https://sketchfab.com/3d-models/coy-by-the-lake-e69abb6769784558997ba1c3512f1a82)。原作及改编 GLB 均按 [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) 提供。aiBA 从原作中分离小狗的立体笔触，精简网格，将毛色调为暖白与浅灰白，减弱笔触法线，在毛束下加一层随骨架形变的白色底绒，绑定比赛动作和毛发形变，并加上红围巾。游戏帮助页和 GLB 内含署名。

使用 Blender 5.2 及其自带的 NumPy 可重建。将[原始 GLB 的 Objaverse 副本](https://huggingface.co/datasets/allenai/objaverse/resolve/main/glbs/000-060/e69abb6769784558997ba1c3512f1a82.glb) 保存为 `/tmp/coy.glb`（SHA-256 为 `586a8008e78a3e4c666d8643cfa09c64dc8101a8b141b149e09644b69358564e`），在仓库根目录执行 `blender --background --python-exit-code 1 --python scripts/adapt-christmas-coy.py -- /tmp/coy.glb`。脚本在后台复用旧模型的关节位置和针织围巾。
